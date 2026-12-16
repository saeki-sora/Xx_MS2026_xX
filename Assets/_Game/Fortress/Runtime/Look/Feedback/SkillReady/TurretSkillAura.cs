using System.Collections.Generic;
using MS2026.Fortress.Billboards;
using UnityEngine;
using UnityEngine.Rendering;

namespace MS2026.Fortress.Feedback
{
    /// <summary>
    /// 1台の砲台の「虹色の炎」と「床の流れる波紋」を描く（<see cref="SkillReadyAura"/> が持って毎フレーム動かす。2026-12-13 見本 A＋1）。
    /// ・炎: 砲台の今見えている絵（本体と砲身の SpriteRenderer、最大2枚。キャラの絵に差し替えているときはキャラの絵）の透明度から形を作り、そのまわりに虹色の炎を描く板を1枚、砲台の絵の奥に置く。
    ///   左下の札の炎（MS2026/UI/RainbowFlame）と同じ考え方で、絵が差し替わっても形に沿う。炎はこのPCのカメラの「画面の上」へ伸びる。
    /// ・波紋: 床に寝かせた板を1枚。何本もの輪をシェーダーの中で数えて描く（輪ごとの物は作らない）。
    /// 板は砲台の子に置くので、砲台と一緒に動き、砲台と一緒に消える。シーンには保存しない。各PCが自分で描く（通信しない）。
    /// </summary>
    internal sealed class TurretSkillAura
    {
        private const string FlameShaderPath = "Fortress/SkillFlame";
        private const string RippleShaderPath = "Fortress/SkillRipple";
        private const float RippleLift = 0.02f;

        private static readonly int BodyTexId = Shader.PropertyToID("_BodyTex");
        private static readonly int BodyUId = Shader.PropertyToID("_BodyU");
        private static readonly int BodyVId = Shader.PropertyToID("_BodyV");
        private static readonly int BodyRectId = Shader.PropertyToID("_BodyRect");
        private static readonly int PartTexId = Shader.PropertyToID("_PartTex");
        private static readonly int PartUId = Shader.PropertyToID("_PartU");
        private static readonly int PartVId = Shader.PropertyToID("_PartV");
        private static readonly int PartRectId = Shader.PropertyToID("_PartRect");
        private static readonly int UpId = Shader.PropertyToID("_Up");
        private static readonly int ParamsId = Shader.PropertyToID("_Params");
        private static readonly int LookId = Shader.PropertyToID("_Look");
        private static readonly int FlameId = Shader.PropertyToID("_Flame");
        private static readonly int GeoId = Shader.PropertyToID("_Geo");
        private static readonly int WaveId = Shader.PropertyToID("_Wave");
        private static readonly int ClockId = Shader.PropertyToID("_Clock");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private static Material _flameMaterial;
        private static Material _rippleMaterial;
        private static Mesh _quad;

        private readonly LaserTurret _turret;
        private readonly Transform _root;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly float _seed;
        private readonly Vector3[] _corners = new Vector3[4];

        private SpriteRenderer _body;
        private SpriteRenderer _part;
        private MeshRenderer _flame;
        private Mesh _flameMesh;
        private Vector4 _flameRect;
        private MeshRenderer _ripple;
        private bool _built;
        private float _nextPick;

        private const float RepickSeconds = 0.25f;
        private static readonly List<SpriteRenderer> Scratch = new List<SpriteRenderer>();

        public TurretSkillAura(LaserTurret turret)
        {
            _turret = turret;
            _root = turret.transform;
            _seed = Mathf.Abs(turret.GetInstanceID() % 97) * 0.0137f;
        }

        public LaserTurret Turret => _turret;

        /// <summary>
        /// 1フレーム描く。<paramref name="flame"/> は炎の強さ（1 = ふだん、0 で消す。1 より大きいと炎が大きくなる）、
        /// <paramref name="flameStrength"/> は炎の明るさの倍率（ほかの人の分を控えめにする）、<paramref name="rippleAge"/> は溜まってからの秒数、
        /// <paramref name="rippleStopAge"/> は輪を生まなくなった時点（溜まってからの秒数。溜まっている間は大きな値）、
        /// <paramref name="rippleAmount"/> は波紋の強さ（0 で消す）、<paramref name="intervalScale"/> は波紋の間隔の倍率。
        /// </summary>
        public void Draw(SkillAuraSettings s, Color color, float flame, float flameStrength, float rippleAge, float rippleStopAge, float rippleAmount, float intervalScale)
        {
            if (_turret == null || !EnsureBuilt())
            {
                return;
            }

            PickArt();
            DrawFlame(s, flame, flameStrength);
            DrawRipple(s, color, rippleAge, rippleStopAge, rippleAmount, intervalScale);
        }

        public void Hide()
        {
            if (_flame != null)
            {
                _flame.enabled = false;
            }

            if (_ripple != null)
            {
                _ripple.enabled = false;
            }
        }

        public void Destroy()
        {
            if (_flame != null)
            {
                Object.Destroy(_flame.gameObject);
            }

            if (_ripple != null)
            {
                Object.Destroy(_ripple.gameObject);
            }

            if (_flameMesh != null)
            {
                Object.Destroy(_flameMesh);
            }

            _flame = null;
            _ripple = null;
            _flameMesh = null;
            _built = false;
        }

        // ───────── 炎 ─────────

        private const float MinFlameSize = 0.3f;
        private const float MaxFlameSize = 1.6f;

        private void DrawFlame(SkillAuraSettings s, float amount, float strength)
        {
            var body = Usable(_body) ? _body : null;
            var part = Usable(_part) ? _part : null;
            var show = s.flame && amount > 0.001f && strength > 0.001f && (body != null || part != null) && _root.gameObject.activeInHierarchy;
            _flame.enabled = show;
            if (!show)
            {
                return;
            }

            // 炎の長さはワールド単位で決めているので、砲台の大きさ（ローカル）に直す。
            var scale = Mathf.Max(1e-4f, Mathf.Abs(_root.lossyScale.x));
            var perLocal = 1f / scale;
            // 「ボッ」: 燃え始めは小さく、溜まった瞬間・使った瞬間は大きく（1 より大きい分は大きさで見せる）。
            var size = Mathf.Clamp(amount, MinFlameSize, MaxFlameSize);
            var radius = s.flameRadius * perLocal;
            var rise = s.flameRise * perLocal;
            var wobble = s.flameWobble * perLocal;

            // 板の大きさ: 絵の外形に、炎が届く所まで足す（画面の上はカメラで変わるので、どの向きにも同じだけ）。
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            if (body != null)
            {
                Encapsulate(body, ref min, ref max);
            }

            if (part != null)
            {
                Encapsulate(part, ref min, ref max);
            }

            var pad = (radius * 2.2f + rise) * MaxFlameSize + wobble;
            min -= new Vector2(pad, pad);
            max += new Vector2(pad, pad);
            UpdateFlameMesh(min, max);

            var bodyFirst = body ?? part;
            var lowest = Mathf.Min(body != null ? body.sortingOrder : int.MaxValue, part != null ? part.sortingOrder : int.MaxValue);
            _flame.sortingLayerID = bodyFirst.sortingLayerID;
            _flame.sortingOrder = lowest - 2;

            _flame.GetPropertyBlock(_block);
            SetLayer(body, BodyTexId, BodyUId, BodyVId, BodyRectId);
            SetLayer(part, PartTexId, PartUId, PartVId, PartRectId);

            var up = ScreenUpLocal();
            _block.SetVector(UpId, new Vector4(up.x, up.y, up.y, -up.x));
            _block.SetVector(ParamsId, new Vector4(radius * size, rise * size, wobble, s.flameNoiseScale * scale));
            _block.SetVector(LookId, new Vector4(s.hueSpeed, s.hueSpread * scale, s.saturation, s.core));
            _block.SetVector(FlameId, new Vector4(Mathf.Min(1f, amount) * strength * s.flameIntensity, s.flameSpeed, s.flameStretch, _seed));
            _flame.SetPropertyBlock(_block);
        }

        // 砲台の中（ローカル）の位置 → その絵のテクスチャの uv、を2行の式（U・V）にして渡す。絵が無いときは範囲を空にする。
        private void SetLayer(SpriteRenderer renderer, int texId, int uId, int vId, int rectId)
        {
            if (renderer == null)
            {
                _block.SetTexture(texId, Texture2D.blackTexture);
                _block.SetVector(uId, Vector4.zero);
                _block.SetVector(vId, Vector4.zero);
                _block.SetVector(rectId, new Vector4(1f, 1f, 0f, 0f));
                return;
            }

            var sprite = renderer.sprite;
            DrawnBox(renderer, out var vMin, out var vMax, out var uvMin, out var uvMax);
            var toSprite = renderer.transform.worldToLocalMatrix * _root.localToWorldMatrix;
            var flipX = renderer.flipX ? -1f : 1f;
            var flipY = renderer.flipY ? -1f : 1f;
            var ax = (uvMax.x - uvMin.x) / Mathf.Max(1e-5f, vMax.x - vMin.x);
            var ay = (uvMax.y - uvMin.y) / Mathf.Max(1e-5f, vMax.y - vMin.y);
            var bx = uvMin.x - vMin.x * ax;
            var by = uvMin.y - vMin.y * ay;
            var kx = ax * flipX;
            var ky = ay * flipY;

            _block.SetTexture(texId, sprite.texture);
            _block.SetVector(uId, new Vector4(kx * toSprite.m00, kx * toSprite.m01, kx * toSprite.m03 + bx, 0f));
            _block.SetVector(vId, new Vector4(ky * toSprite.m10, ky * toSprite.m11, ky * toSprite.m13 + by, 0f));
            _block.SetVector(rectId, new Vector4(uvMin.x, uvMin.y, uvMax.x, uvMax.y));
        }

        private void Encapsulate(SpriteRenderer renderer, ref Vector2 min, ref Vector2 max)
        {
            DrawnBox(renderer, out var vMin, out var vMax, out _, out _);
            var toRoot = _root.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
            _corners[0] = new Vector3(vMin.x, vMin.y, 0f);
            _corners[1] = new Vector3(vMax.x, vMin.y, 0f);
            _corners[2] = new Vector3(vMin.x, vMax.y, 0f);
            _corners[3] = new Vector3(vMax.x, vMax.y, 0f);
            foreach (var corner in _corners)
            {
                var c = corner;
                c.x *= renderer.flipX ? -1f : 1f;
                c.y *= renderer.flipY ? -1f : 1f;
                var p = toRoot.MultiplyPoint3x4(c);
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
        }

        private void UpdateFlameMesh(Vector2 min, Vector2 max)
        {
            var rect = new Vector4(min.x, min.y, max.x, max.y);
            if (_flameMesh != null && (rect - _flameRect).sqrMagnitude < 1e-6f)
            {
                return;
            }

            _flameRect = rect;
            if (_flameMesh == null)
            {
                _flameMesh = new Mesh { name = "SkillFlameQuad", hideFlags = HideFlags.DontSave };
                _flame.GetComponent<MeshFilter>().sharedMesh = _flameMesh;
            }

            _flameMesh.Clear();
            _flameMesh.vertices = new[]
            {
                new Vector3(min.x, min.y, 0f), new Vector3(max.x, min.y, 0f),
                new Vector3(min.x, max.y, 0f), new Vector3(max.x, max.y, 0f)
            };
            _flameMesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            _flameMesh.RecalculateBounds();
        }

        // このPCの画面の「上」を、砲台の中（ローカル）の向きにする。
        private Vector2 ScreenUpLocal()
        {
            var camera = FeedbackOverlay.ViewCamera; // 研修の練習のシーンではそのカメラ（リグも Main Camera も別の画面のもの）
            var upWorld = camera != null ? camera.transform.up : Vector3.up;
            var local = _root.InverseTransformDirection(upWorld);
            var up = new Vector2(local.x, local.y);
            return up.sqrMagnitude > 1e-6f ? up.normalized : Vector2.up;
        }

        // ───────── 波紋 ─────────

        private void DrawRipple(SkillAuraSettings s, Color color, float age, float stopAge, float amount, float intervalScale)
        {
            var show = s.ripple && amount > 0.001f && _root.gameObject.activeInHierarchy;
            _ripple.enabled = show;
            if (!show)
            {
                return;
            }

            var outer = Mathf.Max(s.rippleOuter, s.rippleInner + 0.1f);
            var size = (outer + s.rippleWobble + s.rippleGlowWidth) * 2f;
            var t = _ripple.transform;
            var p = _root.position;
            t.SetPositionAndRotation(new Vector3(p.x, p.y, p.z - RippleLift), Quaternion.identity);
            var parentScale = _root.lossyScale;
            t.localScale = new Vector3(size / Mathf.Max(1e-4f, Mathf.Abs(parentScale.x)), size / Mathf.Max(1e-4f, Mathf.Abs(parentScale.y)), 1f);

            var lowest = int.MaxValue;
            var layer = 0;
            if (Usable(_part))
            {
                lowest = _part.sortingOrder;
                layer = _part.sortingLayerID;
            }

            if (Usable(_body))
            {
                lowest = Mathf.Min(lowest, _body.sortingOrder);
                layer = _body.sortingLayerID;
            }

            _ripple.sortingLayerID = layer;
            _ripple.sortingOrder = (lowest == int.MaxValue ? 0 : lowest) - 3;

            var c = color * (s.rippleBrightness * amount);
            c.a = 1f;
            _ripple.GetPropertyBlock(_block);
            _block.SetVector(GeoId, new Vector4(size, s.rippleInner, outer, s.rippleWidth));
            _block.SetVector(WaveId, new Vector4(Mathf.Max(0.05f, s.rippleInterval * intervalScale), Mathf.Max(0.1f, s.rippleLife), s.rippleWobble, s.rippleGlowWidth));
            _block.SetVector(ClockId, new Vector4(age, stopAge, s.rippleGlowStrength, _seed * 100f));
            _block.SetColor(ColorId, c);
            _ripple.SetPropertyBlock(_block);
        }

        // ───────── 作る ─────────

        private bool EnsureBuilt()
        {
            if (_built)
            {
                return true;
            }

            if (_flameMaterial == null)
            {
                var shader = Resources.Load<Shader>(FlameShaderPath);
                if (shader == null)
                {
                    return false;
                }

                _flameMaterial = new Material(shader) { name = "SkillFlame (runtime)", hideFlags = HideFlags.DontSave };
            }

            if (_rippleMaterial == null)
            {
                var shader = Resources.Load<Shader>(RippleShaderPath);
                if (shader == null)
                {
                    return false;
                }

                _rippleMaterial = new Material(shader) { name = "SkillRipple (runtime)", hideFlags = HideFlags.DontSave };
            }

            if (_quad == null)
            {
                _quad = new Mesh
                {
                    name = "SkillRippleQuad",
                    hideFlags = HideFlags.DontSave,
                    vertices = new[]
                    {
                        new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
                        new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f)
                    },
                    triangles = new[] { 0, 2, 1, 2, 3, 1 }
                };
                _quad.RecalculateBounds();
            }

            _flame = MakeRenderer("[SkillFlame]", _flameMaterial, null);
            _ripple = MakeRenderer("[SkillRipple]", _rippleMaterial, _quad);
            _built = true;
            return true;
        }

        // 炎の形にする絵（本体と、もう1枚）を選ぶ。今見えている絵だけから選ぶ（実行中に足された絵＝輪・影・重ね絵は除く）。本体＝砲台そのものに付いた絵。
        // 砲台の絵をキャラの絵に差し替えて元の絵を隠しているとき（スキルの SkillTurretPortrait の「[SkillPortrait]」）は、
        // 見えているキャラの絵に沿わせる（2026-12-16。元の絵を拾ったままだと、隠れていて炎が出なかった）。
        // 絵は途中でも出たり隠れたりするので、選んだ絵が見えなくなったらすぐ、そうでなくても少しごとに選び直す。
        private void PickArt()
        {
            var now = Time.unscaledTime;
            if (now < _nextPick && (Usable(_body) || Usable(_part)))
            {
                return;
            }

            _nextPick = now + RepickSeconds;
            Scratch.Clear();
            _root.GetComponentsInChildren(true, Scratch);
            SpriteRenderer body = null;
            SpriteRenderer first = null;
            SpriteRenderer second = null;
            foreach (var source in Scratch)
            {
                if ((source.gameObject.hideFlags & HideFlags.DontSave) != 0 || source.GetComponent<BillboardIgnore>() != null || !Usable(source))
                {
                    continue;
                }

                if (source.transform == _root)
                {
                    body = source;
                }
                else if (first == null)
                {
                    first = source;
                }
                else if (second == null)
                {
                    second = source;
                }
            }

            Scratch.Clear();
            _body = body != null ? body : first;
            _part = body != null ? first : second;
        }

        private MeshRenderer MakeRenderer(string name, Material material, Mesh mesh)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(_root, false);
            go.AddComponent<BillboardIgnore>();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
            return renderer;
        }

        private static bool Usable(SpriteRenderer renderer)
        {
            return renderer != null && renderer.enabled && renderer.gameObject.activeInHierarchy && renderer.sprite != null && renderer.sprite.texture != null;
        }

        // 描いている絵の外形（ローカル）と、それに当たる uv の範囲。
        // ふつう（Simple）は絵の頂点から。伸ばして出す絵（Sliced・Tiled。キャラの絵は Sliced で size に伸ばしている）は、
        // 絵の基準点を中心に size の大きさで、絵全体（Full Rect）を伸ばしたものとして数える（2026-12-16）。
        private static void DrawnBox(SpriteRenderer renderer, out Vector2 vMin, out Vector2 vMax, out Vector2 uvMin, out Vector2 uvMax)
        {
            var sprite = renderer.sprite;
            if (renderer.drawMode == SpriteDrawMode.Simple)
            {
                SpriteUvBox(sprite, out vMin, out vMax, out uvMin, out uvMax);
                return;
            }

            var rect = sprite.rect;
            var size = renderer.size;
            var pivot = new Vector2(sprite.pivot.x / Mathf.Max(1f, rect.width), sprite.pivot.y / Mathf.Max(1f, rect.height));
            vMin = -Vector2.Scale(pivot, size);
            vMax = vMin + size;
            var texture = sprite.texture;
            var area = sprite.packed && sprite.packingMode == SpritePackingMode.Rectangle ? sprite.textureRect : rect;
            var w = Mathf.Max(1f, texture.width);
            var h = Mathf.Max(1f, texture.height);
            uvMin = new Vector2(area.xMin / w, area.yMin / h);
            uvMax = new Vector2(area.xMax / w, area.yMax / h);
        }

        // 絵の頂点の外形（ローカル）と、それに当たる uv の範囲（アトラスの中でも合う）。絵ごとに1回だけ数える。
        private static void SpriteUvBox(Sprite sprite, out Vector2 vMin, out Vector2 vMax, out Vector2 uvMin, out Vector2 uvMax)
        {
            if (BoxCache.TryGetValue(sprite, out var box))
            {
                vMin = box.VMin;
                vMax = box.VMax;
                uvMin = box.UvMin;
                uvMax = box.UvMax;
                return;
            }

            MeasureSprite(sprite, out vMin, out vMax, out uvMin, out uvMax);
            if (BoxCache.Count > 64)
            {
                BoxCache.Clear();
            }

            BoxCache[sprite] = new Box { VMin = vMin, VMax = vMax, UvMin = uvMin, UvMax = uvMax };
        }

        private struct Box
        {
            public Vector2 VMin;
            public Vector2 VMax;
            public Vector2 UvMin;
            public Vector2 UvMax;
        }

        private static readonly Dictionary<Sprite, Box> BoxCache = new Dictionary<Sprite, Box>();

        private static void MeasureSprite(Sprite sprite, out Vector2 vMin, out Vector2 vMax, out Vector2 uvMin, out Vector2 uvMax)
        {
            vMin = new Vector2(float.MaxValue, float.MaxValue);
            vMax = new Vector2(float.MinValue, float.MinValue);
            uvMin = vMin;
            uvMax = vMax;
            var vertices = sprite.vertices;
            var uvs = sprite.uv;
            for (var i = 0; i < vertices.Length && i < uvs.Length; i++)
            {
                vMin = Vector2.Min(vMin, vertices[i]);
                vMax = Vector2.Max(vMax, vertices[i]);
                uvMin = Vector2.Min(uvMin, uvs[i]);
                uvMax = Vector2.Max(uvMax, uvs[i]);
            }

            if (vertices.Length == 0)
            {
                var b = sprite.bounds;
                vMin = b.min;
                vMax = b.max;
                uvMin = Vector2.zero;
                uvMax = Vector2.one;
            }
        }
    }
}
