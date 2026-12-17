using System.Collections.Generic;
using UnityEngine;

namespace MS2026.Fortress.Feedback
{
    /// <summary>
    /// 目玉ブレイクの演出で飛び散る物（2026-12-11 見本ページの A＋E）: 破片・しぶき・火花・光の星。
    /// 絵はコードで作り（紺のふち付き。明るい床でも紫のボスの上でも読めるように）、使い回す。各PCが自分で出す（通信なし）。
    /// ゲームの時間で動く。大きさ・速さはメートル（呼ぶ側がボスの半径を掛けて渡す）。
    /// </summary>
    [AddComponentMenu("")]
    internal sealed class BossBreakBurst : MonoBehaviour
    {
        private const int SortingOrder = 22;

        private enum Kind
        {
            Shard,
            Goo,
            Spark,
            Star
        }

        private sealed class Bit
        {
            public SpriteRenderer Renderer;
            public Kind Kind;
            public Vector3 Position;
            public Vector2 Velocity;
            public float Gravity;
            public float Rotation;
            public float Spin;
            public float Size;
            public Color Color;
            public float Life;
            public float Time;
        }

        private static BossBreakBurst _instance;
        private static Sprite _shard;
        private static Sprite _goo;
        private static Sprite _spark;
        private static Sprite _star;

        private readonly List<Bit> _bits = new List<Bit>();
        private readonly Stack<SpriteRenderer> _pool = new Stack<SpriteRenderer>();

        private static BossBreakBurst Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new GameObject("[Feedback] BossBreakBurst").AddComponent<BossBreakBurst>();
                }

                return _instance;
            }
        }

        /// <summary>三角の破片（くるくる回って落ちる）。</summary>
        public static void Shards(Vector3 position, int count, Color[] colors, float speed, float size, float gravity)
        {
            for (var i = 0; i < count; i++)
            {
                var v = Random.insideUnitCircle.normalized * speed * Random.Range(0.35f, 1.2f);
                v.y += speed * 0.25f;
                Instance.Add(Kind.Shard, position, v, gravity, size * Random.Range(0.6f, 1.5f), colors[i % colors.Length], Random.Range(0.8f, 1.3f));
            }
        }

        /// <summary>丸いしぶき（落ちながら小さくなる）。</summary>
        public static void Goo(Vector3 position, int count, Color color, float speed, float size, float gravity)
        {
            for (var i = 0; i < count; i++)
            {
                var v = Random.insideUnitCircle.normalized * speed * Random.Range(0.4f, 1.1f);
                v.y += speed * 0.35f;
                Instance.Add(Kind.Goo, position, v, gravity, size * Random.Range(0.6f, 1.2f), color, Random.Range(0.8f, 1.2f));
            }
        }

        /// <summary>まっすぐ飛ぶ細い火花（進む向きに伸びる）。</summary>
        public static void Sparks(Vector3 position, int count, Color color, float speed, float length)
        {
            for (var i = 0; i < count; i++)
            {
                var v = Random.insideUnitCircle.normalized * speed * Random.Range(0.5f, 1.3f);
                Instance.Add(Kind.Spark, position, v, speed * 0.3f, length, color, Random.Range(0.25f, 0.5f));
            }
        }

        /// <summary>決まった向きへ扇に飛ぶ細い火花（<paramref name="spreadDegrees"/> は扇の半分の角度）。</summary>
        public static void SparksToward(Vector3 position, int count, Color color, float speed, float length, Vector2 direction, float spreadDegrees, float life = 0.35f)
        {
            var baseAngle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            for (var i = 0; i < count; i++)
            {
                var a = (baseAngle + Random.Range(-spreadDegrees, spreadDegrees)) * Mathf.Deg2Rad;
                var v = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * speed * Random.Range(0.55f, 1.25f);
                Instance.Add(Kind.Spark, position, v, speed * 0.25f, length, color, life * Random.Range(0.7f, 1.3f));
            }
        }

        /// <summary>はじける光の星（広がって消える。白い芯付き）。</summary>
        public static void Star(Vector3 position, float radius, Color color, float seconds)
        {
            Instance.Add(Kind.Star, position, Vector2.zero, 0f, radius, color, seconds);
            var core = Color.white;
            Instance.Add(Kind.Star, position + new Vector3(0f, 0f, -0.001f), Vector2.zero, 0f, radius * 0.55f, core, seconds * 0.85f);
        }

        private void Add(Kind kind, Vector3 position, Vector2 velocity, float gravity, float size, Color color, float life)
        {
            var renderer = _pool.Count > 0 ? _pool.Pop() : MakeRenderer();
            renderer.enabled = true;
            renderer.sprite = SpriteOf(kind);
            _bits.Add(new Bit
            {
                Renderer = renderer,
                Kind = kind,
                Position = position + new Vector3(0f, 0f, -0.3f),
                Velocity = velocity,
                Gravity = gravity,
                Rotation = Random.Range(0f, 360f),
                Spin = Random.Range(-900f, 900f),
                Size = Mathf.Max(0.01f, size),
                Color = color,
                Life = Mathf.Max(0.05f, life)
            });
        }

        private SpriteRenderer MakeRenderer()
        {
            var go = new GameObject("Bit");
            go.transform.SetParent(transform, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = SortingOrder;
            return renderer;
        }

        private void Update()
        {
            var dt = Time.deltaTime;
            for (var i = _bits.Count - 1; i >= 0; i--)
            {
                var b = _bits[i];
                b.Time += dt;
                var u = b.Time / b.Life;
                if (u >= 1f || b.Renderer == null)
                {
                    if (b.Renderer != null)
                    {
                        b.Renderer.enabled = false;
                        _pool.Push(b.Renderer);
                    }

                    _bits.RemoveAt(i);
                    continue;
                }

                b.Velocity.y -= b.Gravity * dt;
                b.Position += (Vector3)(b.Velocity * dt);
                b.Rotation += b.Spin * dt;
                var t = b.Renderer.transform;
                t.position = b.Position;
                var c = b.Color;
                c.a *= 1f - u * u;
                switch (b.Kind)
                {
                    case Kind.Shard:
                        t.rotation = Quaternion.Euler(0f, 0f, b.Rotation);
                        t.localScale = Vector3.one * b.Size;
                        break;
                    case Kind.Goo:
                        t.rotation = Quaternion.identity;
                        t.localScale = Vector3.one * (b.Size * (1f - u * 0.5f));
                        break;
                    case Kind.Spark:
                        var speed = b.Velocity.magnitude;
                        t.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(b.Velocity.y, b.Velocity.x) * Mathf.Rad2Deg);
                        t.localScale = new Vector3(b.Size * Mathf.Clamp(speed * 0.06f, 0.4f, 2.5f), b.Size * 0.22f, 1f);
                        break;
                    default:
                        var grow = 1f - (1f - Mathf.Clamp01(u * 2.2f)) * (1f - Mathf.Clamp01(u * 2.2f)) * (1f - Mathf.Clamp01(u * 2.2f));
                        t.rotation = Quaternion.Euler(0f, 0f, b.Rotation * 0.05f);
                        t.localScale = Vector3.one * (b.Size * 2f * grow);
                        c.a = b.Color.a * (1f - u);
                        break;
                }

                b.Renderer.color = c;
            }
        }

        private static Sprite SpriteOf(Kind kind)
        {
            switch (kind)
            {
                case Kind.Shard:
                    return _shard != null ? _shard : _shard = Make("BossBreakShard", 64, ShardPixel);
                case Kind.Goo:
                    return _goo != null ? _goo : _goo = Make("BossBreakGoo", 64, GooPixel);
                case Kind.Spark:
                    return _spark != null ? _spark : _spark = Make("BossBreakSpark", 64, SparkPixel);
                default:
                    return _star != null ? _star : _star = Make("BossBreakStar", 128, StarPixel);
            }
        }

        // 1×1 単位の絵を作る。pixel は -1〜1 の座標で色を返す。
        private static Sprite Make(string name, int size, System.Func<float, float, Color> pixel)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    pixels[y * size + x] = pixel((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            sprite.name = name;
            return sprite;
        }

        private static readonly Color Ink = new Color(0.14f, 0.15f, 0.35f, 1f);

        // 中は白（色は SpriteRenderer で付ける）、ふちは紺。d は形の中で負になる距離（-1〜1 の座標で）。
        private static Color Filled(float d, float outline)
        {
            const float aa = 0.04f;
            var inside = Mathf.Clamp01(0.5f - d / aa);
            var fill = Mathf.Clamp01(0.5f - (d + outline) / aa);
            var c = Color.Lerp(Ink, Color.white, fill);
            c.a = inside;
            return c;
        }

        private static Color ShardPixel(float x, float y)
        {
            // 三角形（頂点 (0,0.9) (0.8,-0.55) (-0.7,-0.45)）の内側を、辺までの距離で測る。
            var d = Mathf.Max(Edge(x, y, 0f, 0.9f, 0.8f, -0.55f), Mathf.Max(Edge(x, y, 0.8f, -0.55f, -0.7f, -0.45f), Edge(x, y, -0.7f, -0.45f, 0f, 0.9f)));
            return Filled(d, 0.16f);
        }

        private static float Edge(float x, float y, float ax, float ay, float bx, float by)
        {
            // 時計回りの三角形なので、辺 a→b の右側が内側。内側で負になるように符号を返す。
            var ex = bx - ax;
            var ey = by - ay;
            var len = Mathf.Sqrt(ex * ex + ey * ey);
            return -((x - ax) * ey - (y - ay) * ex) / Mathf.Max(1e-4f, len);
        }

        private static Color GooPixel(float x, float y) => Filled(Mathf.Sqrt(x * x + y * y) - 0.85f, 0.2f);

        private static Color SparkPixel(float x, float y)
        {
            var a = Mathf.Clamp01(1f - Mathf.Abs(y) / 0.9f) * Mathf.Clamp01(1f - Mathf.Abs(x));
            return new Color(1f, 1f, 1f, a * a * (3f - 2f * a));
        }

        private static Color StarPixel(float x, float y)
        {
            var r = Mathf.Sqrt(x * x + y * y);
            var angle = Mathf.Atan2(y, x);
            // 8本のとげ（細く尖る）＋やわらかい光。
            var spikes = Mathf.Pow(Mathf.Abs(Mathf.Cos(angle * 4f)), 6f);
            var radius = Mathf.Lerp(0.32f, 0.98f, spikes);
            var shape = Mathf.Clamp01((radius - r) / 0.05f);
            var glow = Mathf.Pow(Mathf.Clamp01(1f - r), 2f) * 0.5f;
            return new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Max(shape, glow)));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
        }
    }
}
