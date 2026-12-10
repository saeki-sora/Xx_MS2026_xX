using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MS2026.ImpactFx
{
    /// <summary>図形の種類（シェーダー Hidden/MS2026/ImpactFx/Shapes の uv1.x）。</summary>
    public enum ImpactShapeKind
    {
        Disc = 0,
        Sparkle = 1,
        Shard = 2,
        Ring = 3,
        Star = 4,
        Glow = 5
    }

    /// <summary>1つの図形（飛ぶ・回る・大きさと色が変わる）。位置はワールド（床が XY、カメラ側が -Z）。</summary>
    public struct ImpactShape
    {
        public ImpactShapeKind Kind;
        public Vector3 Position;
        public Vector3 Velocity;
        public float Drag;          // 1秒あたりの速さの減り（大きいほどすぐ止まる）
        public float Gravity;       // +Z（床）へ引く強さ。0 なら浮いたまま
        public float Angle;         // ラジアン
        public float Spin;          // ラジアン/秒
        public float SizeStart;     // 半分の長さ（m）
        public float SizeEnd;
        public float Aspect;        // 幅 / 長さ（1 で正方形）
        public Color Color;
        public Color ColorEnd;
        public float Param;
        public float ParamEnd;
        public float Life;
        public float Delay;         // 出るまで待つ秒数
        public float Age;
        public bool AlignToVelocity; // 進む向きに向ける（光の筋）
        public float FadeIn;        // この割合までに出てくる（0 ならすぐ）
        public bool OnTop;          // 物に隠れず、いつも手前に描く（コアの演出: 土台の器に隠れないように）
    }

    /// <summary>
    /// ワールドに図形をまとめて描く係（1枚のメッシュ・1つのマテリアル）。コアの被弾・撃破の演出の両方が使う。
    /// 見た目だけで通信しない。上限を超えたら古い物から消す。
    /// </summary>
    [DefaultExecutionOrder(1030)]
    public sealed class ImpactShapes : MonoBehaviour
    {
        private const string ShaderName = "Hidden/MS2026/ImpactFx/Shapes";

        private static ImpactShapes _instance;
        private static ImpactShapes _top;

        private readonly List<ImpactShape> _shapes = new List<ImpactShape>(512);
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Color> _colors = new List<Color>();
        private readonly List<Vector2> _uv0 = new List<Vector2>();
        private readonly List<Vector2> _uv1 = new List<Vector2>();
        private readonly List<int> _indices = new List<int>();

        private Mesh _mesh;
        private MeshRenderer _renderer;
        private Material _material;
        private bool _missingLogged;
        private bool _onTop;

        /// <summary>同時に出す図形の最大数（設定から入れる）。</summary>
        public static int MaxShapes = 1600;

        public static int Count => (_instance != null ? _instance._shapes.Count : 0) + (_top != null ? _top._shapes.Count : 0);

        public static void Ensure(Transform parent)
        {
            if (_instance == null)
            {
                var go = new GameObject("[ImpactFx] Shapes");
                go.transform.SetParent(parent, false);
                _instance = go.AddComponent<ImpactShapes>();
            }

            if (_top == null)
            {
                var go = new GameObject("[ImpactFx] Shapes (On Top)");
                go.transform.SetParent(parent, false);
                _top = go.AddComponent<ImpactShapes>();
                _top._onTop = true;
            }
        }

        public static void Add(in ImpactShape shape)
        {
            var target = shape.OnTop ? _top : _instance;
            if (target == null)
            {
                return;
            }

            var list = target._shapes;
            if (list.Count >= MaxShapes)
            {
                list.RemoveAt(0);
            }

            list.Add(shape);
        }

        public static void Clear()
        {
            if (_instance != null)
            {
                _instance._shapes.Clear();
            }

            if (_top != null)
            {
                _top._shapes.Clear();
            }
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }

            if (_top == this)
            {
                _top = null;
            }

            if (_mesh != null) Destroy(_mesh);
            if (_material != null) Destroy(_material);
        }

        private void LateUpdate()
        {
            var active = EnsureResources();
            if (_renderer != null)
            {
                _renderer.enabled = active && _shapes.Count > 0;
            }

            if (!active)
            {
                _shapes.Clear();
                return;
            }

            var dt = Time.deltaTime;
            for (var i = _shapes.Count - 1; i >= 0; i--)
            {
                var s = _shapes[i];
                if (s.Delay > 0f)
                {
                    s.Delay -= dt;
                    _shapes[i] = s;
                    continue;
                }

                s.Age += dt;
                if (s.Age >= s.Life)
                {
                    _shapes.RemoveAt(i);
                    continue;
                }

                if (s.Drag > 0f)
                {
                    s.Velocity *= Mathf.Exp(-s.Drag * dt);
                }

                if (s.Gravity != 0f)
                {
                    s.Velocity.z += s.Gravity * dt;
                }

                s.Position += s.Velocity * dt;
                if (s.Gravity > 0f && s.Position.z > -0.02f)
                {
                    // 床に落ちたら、跳ねずに滑って止まる。
                    s.Position.z = -0.02f;
                    s.Velocity.z = 0f;
                    s.Velocity.x *= 0.6f;
                    s.Velocity.y *= 0.6f;
                }

                s.Angle += s.Spin * dt;
                _shapes[i] = s;
            }

            BuildMesh();
        }

        private bool EnsureResources()
        {
            if (_material != null)
            {
                return true;
            }

            var shader = Shader.Find(ShaderName);
            if (shader == null)
            {
                if (!_missingLogged)
                {
                    _missingLogged = true;
                    Debug.LogWarning($"[ImpactFx] シェーダー '{ShaderName}' が見つからないので、当たり・撃破の図形は出しません。");
                }

                return false;
            }

            _material = new Material(shader) { name = _onTop ? "ImpactFxShapesOnTop" : "ImpactFxShapes", hideFlags = HideFlags.DontSave };
            _material.SetFloat("_ZTest", _onTop ? 8f : 4f);
            if (_onTop)
            {
                _material.renderQueue = 3080;
            }

            _mesh = new Mesh { name = "ImpactFxShapes", hideFlags = HideFlags.DontSave };
            _mesh.MarkDynamic();
            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            transform.localScale = Vector3.one;
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = gameObject.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = _material;
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.lightProbeUsage = LightProbeUsage.Off;
            _renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return true;
        }

        private void BuildMesh()
        {
            _vertices.Clear();
            _colors.Clear();
            _uv0.Clear();
            _uv1.Clear();
            _indices.Clear();

            foreach (var s in _shapes)
            {
                if (s.Delay > 0f)
                {
                    continue;
                }

                var k = s.Life > 0f ? Mathf.Clamp01(s.Age / s.Life) : 1f;
                var size = Mathf.Lerp(s.SizeStart, s.SizeEnd, k);
                if (s.FadeIn > 0f && k < s.FadeIn)
                {
                    size *= k / s.FadeIn;
                }

                if (size <= 0.0001f)
                {
                    continue;
                }

                var color = Color.Lerp(s.Color, s.ColorEnd, k);
                if (color.a <= 0.002f)
                {
                    continue;
                }

                var angle = s.Angle;
                if (s.AlignToVelocity)
                {
                    var v = new Vector2(s.Velocity.x, s.Velocity.y);
                    if (v.sqrMagnitude > 1e-6f)
                    {
                        angle = Mathf.Atan2(v.y, v.x);
                    }
                }

                AddQuad(s.Position, angle, size, size * (s.Aspect > 0f ? s.Aspect : 1f), color, (float)s.Kind, Mathf.Lerp(s.Param, s.ParamEnd, k));
            }

            _mesh.Clear();
            if (_vertices.Count == 0)
            {
                return;
            }

            _mesh.SetVertices(_vertices);
            _mesh.SetColors(_colors);
            _mesh.SetUVs(0, _uv0);
            _mesh.SetUVs(1, _uv1);
            _mesh.SetTriangles(_indices, 0, true);
        }

        // 床と平行な四角形（中心・向き・半分の長さ・半分の幅）。
        private void AddQuad(Vector3 centre, float angle, float halfLength, float halfWidth, Color color, float kind, float param)
        {
            var axis = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * halfLength;
            var side = new Vector3(-Mathf.Sin(angle), Mathf.Cos(angle), 0f) * halfWidth;
            var start = _vertices.Count;
            _vertices.Add(centre - axis - side);
            _vertices.Add(centre + axis - side);
            _vertices.Add(centre + axis + side);
            _vertices.Add(centre - axis + side);
            _uv0.Add(new Vector2(-1f, -1f));
            _uv0.Add(new Vector2(1f, -1f));
            _uv0.Add(new Vector2(1f, 1f));
            _uv0.Add(new Vector2(-1f, 1f));
            var extra = new Vector2(kind, param);
            for (var i = 0; i < 4; i++)
            {
                _colors.Add(color);
                _uv1.Add(extra);
            }

            _indices.Add(start);
            _indices.Add(start + 1);
            _indices.Add(start + 2);
            _indices.Add(start);
            _indices.Add(start + 2);
            _indices.Add(start + 3);
        }
    }
}
