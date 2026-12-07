using UnityEngine;

namespace MS2026.Fortress.Feedback
{
    /// <summary>
    /// HUD のスキルのゲージに「見せる」量（見た目だけ。2026-12-07 見本ページ ④ の B）。
    /// 泡（スマッシュボール）を割ると、光の玉が砲台へ飛んでいる間はゲージを割る前の量のまま止めておき（<see cref="Hold"/>）、
    /// 着いたら <see cref="Release"/> で今の本当の量まで伸ばす。止めている間は「スキルが使える」も見せない（着いた時に弾ませるため）。
    /// 本当のゲージ（<see cref="PlayerSkillGauge"/>）・スキルが撃てるかどうかには一切さわらない。
    /// </summary>
    public static class SkillGaugeShow
    {
        private const int Count = 4;

        private static readonly bool[] Held = new bool[Count];
        private static readonly float[] HeldValue = new float[Count];
        private static readonly float[] HeldUntil = new float[Count];
        private static readonly float[] RampStart = new float[Count];
        private static readonly float[] RampFrom = new float[Count];
        private static readonly float[] RampSeconds = new float[Count];

        /// <summary>
        /// ゲージを <paramref name="value"/> のまま止める。<paramref name="maxSeconds"/> たっても <see cref="Release"/> されなければ自分で戻る（止まったままにならないように）。
        /// </summary>
        public static void Hold(int player, float value, float maxSeconds)
        {
            if (!Valid(player))
            {
                return;
            }

            Held[player] = true;
            HeldValue[player] = Mathf.Clamp01(value);
            HeldUntil[player] = Time.unscaledTime + Mathf.Max(0.1f, maxSeconds);
            RampSeconds[player] = 0f;
        }

        /// <summary>止めていたゲージを、<paramref name="fillSeconds"/> かけて本当の量まで伸ばす。</summary>
        public static void Release(int player, float fillSeconds)
        {
            if (!Valid(player) || !Held[player])
            {
                return;
            }

            Held[player] = false;
            RampFrom[player] = HeldValue[player];
            RampStart[player] = Time.unscaledTime;
            RampSeconds[player] = Mathf.Max(0f, fillSeconds);
        }

        /// <summary>止めているか（光の玉が飛んでいる間）。</summary>
        public static bool IsHeld(int player)
        {
            if (!Valid(player) || !Held[player])
            {
                return false;
            }

            if (Time.unscaledTime >= HeldUntil[player])
            {
                Release(player, 0f);
                return false;
            }

            return true;
        }

        /// <summary>HUD に見せる量。<paramref name="real"/> は本当の量。</summary>
        public static float Shown01(int player, float real)
        {
            if (!Valid(player))
            {
                return real;
            }

            if (IsHeld(player))
            {
                return HeldValue[player];
            }

            var p = RampProgress(player);
            return p < 0f ? real : Mathf.Lerp(RampFrom[player], real, Mathf.SmoothStep(0f, 1f, p));
        }

        /// <summary>HUD に見せる「スキルが使える」。止めている間は false。</summary>
        public static bool ShownReady(int player, bool real)
        {
            return real && !IsHeld(player);
        }

        /// <summary>伸ばしている途中なら 0〜1、伸ばしていなければ -1。</summary>
        public static float RampProgress(int player)
        {
            if (!Valid(player) || Held[player] || RampSeconds[player] <= 0f)
            {
                return -1f;
            }

            var u = (Time.unscaledTime - RampStart[player]) / RampSeconds[player];
            return u >= 0f && u < 1f ? u : -1f;
        }

        /// <summary>最後に伸ばし終わった（または終わる）時刻。まだ一度も伸ばしていなければ負。</summary>
        public static float RampEndTime(int player)
        {
            return Valid(player) && RampSeconds[player] > 0f ? RampStart[player] + RampSeconds[player] : -1f;
        }

        private static Vector2 _tipScreen;
        private static float _tipTime = -100f;

        /// <summary>HUD が毎フレーム書く、自分のスキルゲージの塗りの先端の画面上の位置（ピクセル、左下が 0,0）。光の玉の行き先。</summary>
        public static void SetGaugeTipScreen(Vector2 screen)
        {
            _tipScreen = screen;
            _tipTime = Time.unscaledTime;
        }

        /// <summary>ゲージの先端の画面上の位置。HUD が無い（最近書かれていない）ときは false。</summary>
        public static bool TryGaugeTipScreen(out Vector2 screen)
        {
            screen = _tipScreen;
            return Time.unscaledTime - _tipTime < 0.25f;
        }

        private static bool Valid(int player) => player >= 0 && player < Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _tipTime = -100f;
            for (var p = 0; p < Count; p++)
            {
                Held[p] = false;
                HeldValue[p] = 0f;
                HeldUntil[p] = 0f;
                RampStart[p] = 0f;
                RampFrom[p] = 0f;
                RampSeconds[p] = 0f;
            }
        }
    }
}
