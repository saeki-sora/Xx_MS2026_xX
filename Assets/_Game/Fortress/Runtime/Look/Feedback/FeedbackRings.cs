using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MS2026.Fortress.Feedback
{
    /// <summary>
    /// 床に広がる光の輪（コアの警告の輪と同じシェーダー Resources/Fortress/CoreHitRing を使い回す）。
    /// このPCの画面にだけ出る（各PCが自分で出す）。初めて使われたときに「[Feedback] Rings」を今のシーンに作る。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FeedbackRings : MonoBehaviour
    {
        private const string ShaderResourcePath = "Fortress/CoreHitRing";

        private static readonly int ProgressId = Shader.PropertyToID("_Progress");
        private static readonly int InnerId = Shader.PropertyToID("_Inner");
        private static readonly int WidthId = Shader.PropertyToID("_Width");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private sealed class Ring
        {
            public MeshRenderer renderer;
            public Transform follow;
            public Vector3 position;
            public float age;
            public float delay;
            public float seconds;
            public float radius;
            public float inner01;
            public float width;
            public Color color;
        }

        private static FeedbackRings _instance;
        private static Material _material;
        private static Mesh _quad;

        private readonly List<Ring> _rings = new List<Ring>();
        private MaterialPropertyBlock _block;

        private static FeedbackRings Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new GameObject("[Feedback] Rings").AddComponent<FeedbackRings>();
                }

                return _instance;
            }
        }

        /// <summary>
        /// 輪を1つ出す。<paramref name="radius"/> まで <paramref name="seconds"/> かけて広がって消える。
        /// <paramref name="inner01"/> は広がり始める半径（最大に対する割合）、<paramref name="width"/> はワールド単位の太さ。
        /// <paramref name="follow"/> があれば付いていく。<paramref name="delay"/> 秒あとに出す。
        /// </summary>
        public static void Spawn(Vector3 position, Transform follow, float radius, float inner01, float width, Color color, float seconds, float delay = 0f)
        {
            var self = Instance;
            if (!self.EnsureAssets())
            {
                return;
            }

            var ring = self.Rent();
            ring.follow = follow;
            ring.position = position;
            ring.age = 0f;
            ring.delay = Mathf.Max(0f, delay);
            ring.seconds = Mathf.Max(0.05f, seconds);
            ring.radius = Mathf.Max(0.1f, radius);
            ring.inner01 = Mathf.Clamp01(inner01);
            ring.width = Mathf.Max(0.01f, width);
            ring.color = color;
            ring.renderer.enabled = false;
            ring.renderer.gameObject.SetActive(true);
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }
        }

        private void LateUpdate()
        {
            var dt = Time.unscaledDeltaTime;
            foreach (var ring in _rings)
            {
                if (ring.renderer == null || !ring.renderer.gameObject.activeSelf)
                {
                    continue;
                }

                ring.age += dt;
                var t = ring.age - ring.delay;
                if (t < 0f)
                {
                    continue;
                }

                if (t >= ring.seconds)
                {
                    ring.renderer.gameObject.SetActive(false);
                    continue;
                }

                var p = ring.follow != null ? ring.follow.position : ring.position;
                // カメラは +Z を向いているので、床より少しだけ手前(-Z)に置く。
                ring.renderer.transform.SetPositionAndRotation(new Vector3(p.x, p.y, p.z - 0.04f), Quaternion.identity);
                ring.renderer.transform.localScale = new Vector3(ring.radius * 2f, ring.radius * 2f, 1f);
                ring.renderer.GetPropertyBlock(_block);
                _block.SetFloat(ProgressId, t / ring.seconds);
                _block.SetFloat(InnerId, ring.inner01);
                _block.SetFloat(WidthId, ring.width / ring.radius);
                _block.SetColor(ColorId, ring.color);
                ring.renderer.SetPropertyBlock(_block);
                ring.renderer.enabled = true;
            }
        }

        private Ring Rent()
        {
            foreach (var ring in _rings)
            {
                if (ring.renderer != null && !ring.renderer.gameObject.activeSelf)
                {
                    return ring;
                }
            }

            var go = new GameObject("Ring");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = _quad;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var created = new Ring { renderer = renderer };
            _rings.Add(created);
            return created;
        }

        private bool EnsureAssets()
        {
            _block ??= new MaterialPropertyBlock();
            if (_material == null)
            {
                var shader = Resources.Load<Shader>(ShaderResourcePath);
                if (shader == null)
                {
                    return false;
                }

                _material = new Material(shader) { name = "FeedbackRing (runtime)", hideFlags = HideFlags.DontSave };
            }

            if (_quad == null)
            {
                _quad = new Mesh
                {
                    name = "FeedbackRingQuad",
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

            return true;
        }
    }
}
