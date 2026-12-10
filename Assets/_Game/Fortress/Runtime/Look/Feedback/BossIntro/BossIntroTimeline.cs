using UnityEngine;

namespace MS2026.Fortress.Feedback
{
    /// <summary>
    /// 「ボスウェーブ突入」の演出（見本ページの B）の時間割。見本ページと同じ数字（2.95 秒でボスが入りはじめる）。
    /// 終わり方は見本の A（2026-12-10 ユーザー決定）: アイコンがその場で縮んで消え、テープが斜めの線に沿って抜け、帯が左へ抜ける。
    /// 位置・大きさは「画面の高さ ＝ 1080」の単位で、画面の真ん中が 0（右・上がプラス）。絵を置くのは <see cref="BossIntroView"/>。
    /// </summary>
    public static class BossIntroTimeline
    {
        /// <summary>見本ページの長さ（この秒数でボスが入りはじめる）。ボスの設定の秒数に合わせて伸び縮みさせる。</summary>
        public const float DesignSeconds = 2.95f;

        /// <summary>これより後は何も出さない。</summary>
        public const float EndSeconds = 2.95f;

        /// <summary>音を鳴らす時刻（見本の秒）。</summary>
        public const float PopAt = 0.4f, EyesAt = 0.8f, TapeAt = 1.0f, BubblesAt = 1.5f, OutroAt = 2.6f;

        /// <summary>アイコンの真ん中（見本の高さ 540 のうち上から 250）。</summary>
        public static readonly Vector2 IconCenter = new Vector2(0f, 40f);

        public const float IconSize = 400f;
        public const float TapeHeight = 124f;
        public const float TapeAngle = 21.8f;
        public const float BandY = -390f;
        public const float BandHeight = 172f;
        public const float TextHeight = 124f;

        /// <summary>アイコンのまわりで光る星（アイコンの真ん中から）。</summary>
        public static readonly Vector2[] SparkleOffsets = { new Vector2(-300f, 180f), new Vector2(280f, 220f), new Vector2(340f, -140f), new Vector2(-320f, -180f) };

        /// <summary>泡の数（見本の 16 ＋ 四隅と上下の 6）。</summary>
        public const int BubbleCount = 22;

        /// <summary>ボスの設定の秒数（WARNING を見せる秒数）から、見本の秒に直す。</summary>
        public static float ToDesignTime(float elapsed, float warningSeconds)
        {
            return elapsed * DesignSeconds / Mathf.Max(0.5f, warningSeconds);
        }

        public static float Seg(float t, float a, float b) => Mathf.Clamp01((t - a) / (b - a));

        public static float EaseOut(float u) => 1f - Mathf.Pow(1f - u, 3f);

        public static float EaseIn(float u) => u * u * u;

        /// <summary>行き過ぎて戻る（ポンと出る）。</summary>
        public static float EaseOutBack(float u)
        {
            const float c = 1.9f;
            var v = u - 1f;
            return 1f + (c + 1f) * v * v * v + c * v * v;
        }

        // ---- 幕 ----

        /// <summary>最初に閉じる丸い穴の大きさ（1 = 画面がすべて見えている、0 = 閉じた）。</summary>
        public static float IrisOpen01(float t) => 1f - EaseOut(Seg(t, 0f, 0.35f));

        /// <summary>泡 i のふくらみ（0〜1）。</summary>
        public static float Bubble01(float t, int i) => Seg(t, BubblesAt + BubbleDelay(i), BubblesAt + 0.5f + BubbleDelay(i));

        public static float BubbleDelay(int i) => i < 16 ? i * 0.035f : 0.3f + (i - 16) * 0.04f;

        /// <summary>泡 i の中心と半径（画面の高さ = 1、左下が 0。aspect は画面の横長さ）。</summary>
        public static Vector3 BubbleCircle(int i, float aspect)
        {
            if (i < 16)
            {
                // 見本ページ（960×540）と同じ並び。横は画面の幅に合わせて広げる。
                var x = 60f + (i * 173) % 880;
                var y = 40f + (i * 97) % 470;
                var r = 220f + (i * 53) % 120;
                return new Vector3(x / 960f * aspect, 1f - y / 540f, r / 540f);
            }

            var k = i - 16;
            var cx = k == 1 || k == 3 ? aspect : k >= 4 ? aspect * 0.5f : 0f;
            var cy = k == 2 || k == 3 || k == 5 ? 0f : 1f;
            return new Vector3(cx, cy, 330f / 540f);
        }

        /// <summary>幕を出すか（閉じはじめから、泡が開ききるまで）。</summary>
        public static bool CurtainVisible(float t) => t >= 0f && t < BubblesAt + 0.5f + BubbleDelay(BubbleCount - 1) + 0.05f;

        // ---- 顔アイコン ----

        /// <summary>終わりにアイコンがその場で縮んで消える進み（0〜1。見本の A）。</summary>
        public static float IconOut01(float t) => EaseIn(Seg(t, OutroAt, OutroAt + 0.2f));

        public static bool IconVisible(float t) => t > PopAt && t < OutroAt + 0.2f;

        public static float IconScale(float t) => EaseOutBack(Seg(t, PopAt, 0.6f)) * (1f - IconOut01(t));

        /// <summary>羽・足の横の広がり（頭の後ろから広がる）。</summary>
        public static float LegsSpread(float t) => Mathf.Lerp(0.2f, 1f, EaseOutBack(Seg(t, 0.55f, 0.75f)));

        /// <summary>目の開き（縦の大きさ。閉じているときは細い線）。</summary>
        public static float EyesOpen(float t) => t < EyesAt ? 0.08f : Mathf.Max(0.08f, EaseOutBack(Seg(t, EyesAt, 0.95f)));

        public static float MouthScale(float t) => EaseOutBack(Seg(t, 0.85f, 1f));

        /// <summary>目が開いたときに広がる輪（直径と濃さ）。</summary>
        public static Vector2 Burst(float t)
        {
            var u = Seg(t, 0.95f, 1.35f);
            return u <= 0f || u >= 1f ? Vector2.zero : new Vector2(Mathf.Lerp(300f, 660f, EaseOut(u)), 1f - u);
        }

        /// <summary>まわりの星 i の大きさ（半径）と回転（度）。</summary>
        public static Vector2 Sparkle(float t, int i)
        {
            var u = Seg(t, 0.85f + i * 0.06f, 1.35f + i * 0.06f);
            return new Vector2(52f * Mathf.Sin(u * Mathf.PI), u * 115f);
        }

        // ---- 警告テープ ----

        /// <summary>テープの長さ（画面の対角の何倍か）。</summary>
        public static float TapeLength01(float t) => TapeExit01(t) < 1f ? EaseOut(Seg(t, TapeAt, 1.35f)) : 0f;

        /// <summary>終わりにテープが斜めの線に沿って抜けていく進み（0〜1。1 でテープの長さぶん動いて画面の外。見本の A）。</summary>
        public static float TapeExit01(float t) => EaseIn(Seg(t, OutroAt, OutroAt + 0.3f));

        // ---- 下の帯「BOSS出現!!」 ----

        /// <summary>帯の横の位置（画面の幅 width のとき）。null なら出さない。</summary>
        public static float? BandX(float t, float width)
        {
            var enter = EaseOut(Seg(t, 1.7f, 2.0f));
            if (enter <= 0f || t >= EndSeconds)
            {
                return null;
            }

            var leave = Seg(t, OutroAt, OutroAt + 0.25f);
            return leave >= 1f ? null : Mathf.Lerp(-width * 1.1f, 0f, enter) - (width + 200f) * EaseIn(leave);
        }
    }
}
