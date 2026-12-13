using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>
    /// ボスの大爆発の「光る泡」（2026-12-13 見本ページの ③ A「連鎖爆発 → 光る泡になって消える」）。
    /// 白い閃光と衝撃の輪が広がり、4人の色まじりの泡がふわっと広がって、ゆっくり浮きながら1つずつはじけて消える。
    /// 見た目だけ（各PCが自分で出す）。止め・スローに関係なく実時間で動き、全部消えたら自分も消える。
    /// </summary>
    [AddComponentMenu("")]
    internal sealed class BossFoamBurst : MonoBehaviour
    {
        private const int Order = 45;

        private struct Bubble
        {
            public SpriteRenderer Renderer;
            public Vector2 Position;
            public Vector2 Velocity;
            public float Size;
            public float Life;
            public float Delay;
            public Color Color;
            public float Phase;
        }

        private Bubble[] _bubbles;
        private SpriteRenderer _flash;
        private SpriteRenderer _ring;
        private SpriteRenderer _ring2;
        private Vector2 _center;
        private float _radius;
        private float _z;
        private float _time;

        /// <summary><paramref name="center"/> から、半径 <paramref name="radius"/> のボスの大きさに合わせて泡を出す。</summary>
        public static void Spawn(Vector3 center, float radius, int count)
        {
            var go = new GameObject("[Boss] Foam Burst");
            var burst = go.AddComponent<BossFoamBurst>();
            burst.Build(center, Mathf.Max(0.3f, radius), Mathf.Max(4, count));
        }

        private void Build(Vector3 center, float radius, int count)
        {
            _center = center;
            _radius = radius;
            _z = center.z - 0.2f;
            _flash = Part("Flash", BossArt.SoftDisc, Order + 2);
            _ring = Part("Ring", BossArt.Ring, Order + 1);
            _ring2 = Part("Ring2", BossArt.Ring, Order + 1);
            _bubbles = new Bubble[count];
            for (var i = 0; i < count; i++)
            {
                var angle = Random.value * Mathf.PI * 2f;
                var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                var big = Random.value < 0.25f;
                var color = i % 5 == 4 ? Color.white : Color.Lerp(FortressColors.PlayerColor(i % 4), Color.white, 0.45f);
                _bubbles[i] = new Bubble
                {
                    Renderer = Part("Bubble" + i, BossArt.Bubble, Order),
                    Position = _center + dir * radius * Random.Range(0f, 0.5f),
                    Velocity = dir * radius * Random.Range(1.6f, 4.2f),
                    Size = radius * (big ? Random.Range(0.28f, 0.42f) : Random.Range(0.1f, 0.24f)),
                    Life = Random.Range(1.1f, 2.4f),
                    Delay = Random.Range(0f, 0.12f),
                    Color = color,
                    Phase = Random.value * 10f
                };
            }
        }

        private SpriteRenderer Part(string name, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            renderer.enabled = false;
            return renderer;
        }

        private void Update()
        {
            var dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            _time += dt;
            var t = _time;

            // 白い閃光（一瞬大きく光って消える）
            var f = t / 0.35f;
            Disc(_flash, _center, _radius * Mathf.Lerp(1.2f, 3.4f, EaseOut(f)), new Color(1f, 1f, 1f, 0.95f * (1f - Mathf.Clamp01(f))), f < 1f);

            // 衝撃の輪（2重。白 → 少し遅れて薄い紫）
            var r1 = t / 0.5f;
            Disc(_ring, _center, _radius * Mathf.Lerp(0.6f, 4.2f, EaseOut(r1)), new Color(1f, 1f, 1f, 1f - Mathf.Clamp01(r1)), r1 < 1f);
            var r2 = (t - 0.08f) / 0.6f;
            Disc(_ring2, _center, _radius * Mathf.Lerp(0.4f, 3.2f, EaseOut(r2)), new Color(0.85f, 0.8f, 1f, 0.8f * (1f - Mathf.Clamp01(r2))), r2 >= 0f && r2 < 1f);

            var alive = f < 1f || r2 < 1f;
            for (var i = 0; i < _bubbles.Length; i++)
            {
                ref var b = ref _bubbles[i];
                var u = t - b.Delay;
                if (u < 0f)
                {
                    b.Renderer.enabled = false;
                    alive = true;
                    continue;
                }

                if (u > b.Life + 0.14f)
                {
                    b.Renderer.enabled = false;
                    continue;
                }

                alive = true;
                // ぱっと広がって、すぐ空気にとまり、ゆっくり浮く（ゆらゆら）
                b.Velocity *= Mathf.Exp(-dt * 4.5f);
                b.Velocity += new Vector2(Mathf.Sin(u * 3f + b.Phase) * 0.6f, 1.2f) * (_radius * 0.25f * dt);
                b.Position += b.Velocity * dt;

                var grow = EaseOut(u / 0.18f);
                var size = b.Size * grow;
                var color = b.Color;
                var wobble = 1f + 0.06f * Mathf.Sin(u * 9f + b.Phase);
                if (u > b.Life)
                {
                    // はじける: 少し大きくなって一瞬で消える
                    var p = (u - b.Life) / 0.14f;
                    size *= 1f + 0.35f * p;
                    color.a = 1f - p;
                }

                b.Renderer.enabled = true;
                b.Renderer.color = color;
                var tr = b.Renderer.transform;
                tr.position = new Vector3(b.Position.x, b.Position.y, _z);
                tr.localScale = new Vector3(size * wobble, size / wobble, 1f);
            }

            if (!alive)
            {
                Destroy(gameObject);
            }
        }

        private void Disc(SpriteRenderer renderer, Vector2 center, float scale, Color color, bool visible)
        {
            renderer.enabled = visible && color.a > 0.005f;
            if (!renderer.enabled)
            {
                return;
            }

            renderer.color = color;
            renderer.transform.position = new Vector3(center.x, center.y, _z - 0.01f);
            renderer.transform.localScale = Vector3.one * scale;
        }

        private static float EaseOut(float t)
        {
            t = Mathf.Clamp01(t);
            return 1f - (1f - t) * (1f - t) * (1f - t);
        }
    }
}
