using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>
    /// とどめの合体ビームの見た目（<see cref="BossFinaleController"/> が作る。各PCで出す。2026-12-13 見本ページの ② B「溜めて、ドン」）。
    /// 握っている間（<see cref="ShowCharge"/>。2026-12-13 見本ページの ① C「砲台から光の線」）: 握って溜まった分だけ、各砲台から前の1点へ光の線が伸びる。
    ///   線の先に白い光、集まる所に小さな光の玉（4人の溜まり具合の平均でふくらむ）。満タンの人の線は太く脈打つ。全員届くとそのまま下の溜めへ。
    /// 0〜0.4 秒: 4人のレーザーが前の1点へ伸びる（握っている間に届いていれば、伸びた所から始まる） → 〜1.6 秒: 光の玉が4色の粒を吸い込んでふくらむ → 〜1.78 秒: 一瞬すべて止まり、玉が真っ白 →
    /// 1.78 秒: 極太の光が一気にボスまで伸び、集まった所から衝撃の輪。当たってから 0.5 秒で細くなって消える。
    /// コードで作った帯と丸の絵。実時間で動く（止めの間もビームは見せたまま）。
    /// </summary>
    [AddComponentMenu("")]
    internal sealed class BossFinaleBeams : MonoBehaviour
    {
        private const int Motes = 28;

        private readonly SpriteRenderer[] _thinGlow = new SpriteRenderer[4];
        private readonly SpriteRenderer[] _thin = new SpriteRenderer[4];
        private readonly SpriteRenderer[] _thinCore = new SpriteRenderer[4];
        private readonly SpriteRenderer[] _bigStripes = new SpriteRenderer[4];
        private readonly SpriteRenderer[] _orbLights = new SpriteRenderer[4];
        private readonly SpriteRenderer[] _tips = new SpriteRenderer[4];
        private readonly SpriteRenderer[] _motes = new SpriteRenderer[Motes];
        private SpriteRenderer _bigGlow;
        private SpriteRenderer _bigCore;
        private SpriteRenderer _orb;
        private SpriteRenderer _orbHalo;
        private SpriteRenderer _ring;
        private float _z;
        private float _bossRadius;
        private bool _charged; // 握っている間に線が集まる所まで届いた（合体はそこから始める）

        public static BossFinaleBeams Create(float z, float bossRadius)
        {
            var go = new GameObject("[Boss] Finale Beams");
            var beams = go.AddComponent<BossFinaleBeams>();
            beams._z = z;
            beams._bossRadius = Mathf.Max(0.5f, bossRadius);
            beams.Build();
            return beams;
        }

        private void Build()
        {
            for (var i = 0; i < 4; i++)
            {
                var color = FortressColors.PlayerColor(i);
                _thinGlow[i] = Part($"Thin{i}Glow", BossArt.BeamSoft, new Color(color.r, color.g, color.b, 0.35f), 30);
                _thin[i] = Part($"Thin{i}", BossArt.BeamSoft, color, 31);
                _thinCore[i] = Part($"Thin{i}Core", BossArt.BeamSoft, Color.white, 32);
                _bigStripes[i] = Part($"Big{i}", BossArt.BeamSoft, color, 35);
                _orbLights[i] = Part($"Orb{i}", BossArt.SoftDisc, color, 38);
                _tips[i] = Part($"Tip{i}", BossArt.SoftDisc, Color.white, 33);
            }

            for (var j = 0; j < Motes; j++)
            {
                _motes[j] = Part($"Mote{j}", BossArt.SoftDisc, FortressColors.PlayerColor(j % 4), 39);
            }

            _bigGlow = Part("BigGlow", BossArt.BeamSoft, new Color(1f, 1f, 1f, 0.3f), 34);
            _bigCore = Part("BigCore", BossArt.BeamSoft, Color.white, 36);
            _orbHalo = Part("OrbHalo", BossArt.SoftDisc, new Color(1f, 1f, 1f, 0.5f), 36);
            _orb = Part("Orb", BossArt.SoftDisc, Color.white, 37);
            _ring = Part("Ring", BossArt.Ring, Color.white, 40);
        }

        private SpriteRenderer Part(string name, Sprite sprite, Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = color;
            renderer.sortingOrder = order;
            renderer.enabled = false;
            return renderer;
        }

        /// <summary>握っている間の見た目（gauges は 4人の溜まり具合 0〜1）。</summary>
        public void ShowCharge(float[] gauges, Vector2[] muzzles, Vector2 merge, float appear01)
        {
            var now = Time.unscaledTime;
            var baseWidth = _bossRadius * 0.12f;
            var sum = 0f;
            for (var i = 0; i < 4; i++)
            {
                var g = gauges != null && i < gauges.Length ? Mathf.Clamp01(gauges[i]) : 0f;
                sum += g;
                var from = muzzles != null && i < muzzles.Length ? muzzles[i] : merge;
                var to = Vector2.Lerp(from, merge, g);
                var full = g >= 1f;
                var width = baseWidth * (full ? 1f + 0.15f * Mathf.Sin(now * 12f + i) : 0.7f) * appear01;
                var on = g > 0.002f && appear01 > 0f;
                Segment(_thinGlow[i], from, to, width * 2.2f, on);
                Segment(_thin[i], from, to, width, on);
                Segment(_thinCore[i], from, to, width * 0.35f, on);
                Disc(_tips[i], to, width * (full ? 0.9f : 1.3f), Color.white, on && !full, -0.01f);
            }

            var avg = sum / 4f;
            var orbRadius = _bossRadius * (0.03f + 0.09f * avg) * appear01;
            var orbOn = avg > 0.002f;
            Disc(_orb, merge, orbRadius * 1.6f, new Color(1f, 0.98f, 0.9f, 1f), orbOn, -0.01f);
            Disc(_orbHalo, merge, orbRadius * 3f, new Color(1f, 1f, 1f, 0.5f), orbOn, 0f);
            _charged = avg >= 0.999f;
        }

        /// <summary>集まり始めてから t 秒の見た目にする。</summary>
        public void Show(float t, Vector2[] muzzles, Vector2 merge, Vector2 target)
        {
            for (var i = 0; i < 4; i++)
            {
                _tips[i].enabled = false;
            }

            var hit = BossDefinition.MergeToHitSeconds;
            var bang = BossFinaleMath.BangTime;
            var frozen = t >= BossFinaleMath.ChargeEnd && t < bang;
            var tt = Mathf.Min(t, BossFinaleMath.ChargeEnd); // 止まっている間は動かさない

            // 細い4本（撃つまで）
            var thinOn = t < bang + 0.05f;
            var thinWidth = _bossRadius * 0.12f;
            var grow = _charged ? 1f : EaseOut(t / BossFinaleMath.ConvergeSeconds);
            for (var i = 0; i < 4; i++)
            {
                var from = muzzles != null && i < muzzles.Length ? muzzles[i] : merge;
                var to = Vector2.Lerp(from, merge, grow);
                Segment(_thinGlow[i], from, to, thinWidth * 2.2f, thinOn);
                Segment(_thin[i], from, to, thinWidth, thinOn);
                Segment(_thinCore[i], from, to, thinWidth * 0.35f, thinOn);
            }

            // 光の玉（4色の粒を吸い込んでふくらむ。止まっている間は真っ白）
            var charge = EaseOut((tt - BossFinaleMath.ConvergeSeconds) / (BossFinaleMath.ChargeEnd - BossFinaleMath.ConvergeSeconds));
            var orbOn = (t >= BossFinaleMath.ConvergeSeconds || _charged) && t < bang + 0.07f;
            var orbRadius = _bossRadius * (0.12f + 0.42f * charge) * (frozen ? 1.08f : 1f);
            Disc(_orb, merge, orbRadius * 1.6f, frozen ? Color.white : new Color(1f, 0.98f, 0.9f, 1f), orbOn, -0.01f);
            Disc(_orbHalo, merge, orbRadius * 3f, new Color(1f, 1f, 1f, 0.5f), orbOn, 0f);
            for (var i = 0; i < 4; i++)
            {
                var angle = tt * 5f + i * Mathf.PI * 0.5f;
                var p = merge + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * orbRadius * 0.85f;
                Disc(_orbLights[i], p, orbRadius * 0.45f, FortressColors.PlayerColor(i), orbOn, -0.02f);
            }

            var motesOn = t >= BossFinaleMath.ConvergeSeconds && !frozen && t < bang;
            for (var j = 0; j < Motes; j++)
            {
                var k = Mathf.Repeat(tt * 1.4f + Hash(j), 1f);
                var a = Hash(j + 40) * Mathf.PI * 2f;
                var d = (1f - k) * _bossRadius * 1.6f + orbRadius;
                var p = merge + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
                Disc(_motes[j], p, _bossRadius * (0.06f + 0.05f * k), FortressColors.PlayerColor(j % 4), motesOn, -0.03f);
            }

            // 極太の1本（撃った瞬間に、ボスまで一気に伸びる。4色の帯を束ねて、真ん中は白）
            var fade = t < hit + 0.1f ? 1f : Mathf.Clamp01(1f - (t - hit - 0.1f) / 0.4f);
            var show = t >= bang && fade > 0f;
            var width = _bossRadius * 0.7f * Mathf.Lerp(0.4f, 1f, fade);
            Segment(_bigGlow, merge, target, width * 2.2f, show);
            var dir = target - merge;
            var normal = dir.sqrMagnitude > 1e-6f ? new Vector2(-dir.y, dir.x).normalized : Vector2.up;
            for (var i = 0; i < 4; i++)
            {
                var offset = normal * ((i - 1.5f) * width * 0.2f + Mathf.Sin(Time.unscaledTime * 30f + i) * width * 0.02f);
                Segment(_bigStripes[i], merge + offset, target + offset, width * 0.26f, show);
            }

            Segment(_bigCore, merge, target, width * 0.45f, show);

            // 衝撃の輪（撃った所から広がって消える）
            var ringK = (t - bang) / 0.35f;
            var ringOn = ringK >= 0f && ringK < 1f;
            Disc(_ring, merge, _bossRadius * Mathf.Lerp(0.3f, 1.9f, EaseOut(ringK)), new Color(1f, 1f, 1f, 1f - Mathf.Clamp01(ringK)), ringOn, -0.04f);
        }

        // scale: 丸の絵は 2 単位の大きさなので、半径と同じ値になる。
        private void Disc(SpriteRenderer renderer, Vector2 center, float scale, Color color, bool visible, float zOffset)
        {
            renderer.enabled = visible && scale > 0.001f;
            if (!renderer.enabled)
            {
                return;
            }

            renderer.color = color;
            renderer.transform.position = new Vector3(center.x, center.y, _z + zOffset);
            renderer.transform.rotation = Quaternion.identity;
            renderer.transform.localScale = Vector3.one * scale;
        }

        private void Segment(SpriteRenderer renderer, Vector2 a, Vector2 b, float width, bool visible)
        {
            var d = b - a;
            var length = d.magnitude;
            renderer.enabled = visible && length > 0.01f && width > 0.001f;
            if (!renderer.enabled)
            {
                return;
            }

            // 帯の絵は 2×2 単位。横を長さ、縦を太さに合わせる。
            var t = renderer.transform;
            t.position = new Vector3((a.x + b.x) * 0.5f, (a.y + b.y) * 0.5f, _z);
            t.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            t.localScale = new Vector3(length * 0.5f + width * 0.5f, width * 0.5f, 1f);
        }

        private static float Hash(int n)
        {
            var s = Mathf.Sin(n * 127.1f + 311.7f) * 43758.5453f;
            return s - Mathf.Floor(s);
        }

        private static float EaseOut(float t)
        {
            t = Mathf.Clamp01(t);
            return 1f - (1f - t) * (1f - t) * (1f - t);
        }
    }
}
