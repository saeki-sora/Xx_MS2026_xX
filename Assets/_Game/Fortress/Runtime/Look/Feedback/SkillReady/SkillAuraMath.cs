using UnityEngine;

namespace MS2026.Fortress.Feedback
{
    /// <summary>自機の炎・床の波紋の強さの計算（<see cref="SkillReadyAura"/> が使う。テストしやすいように分けてある）。</summary>
    public static class SkillAuraMath
    {
        private const float FlareHoldSeconds = 0.08f;
        private const float FlarePeak = 1.5f;
        private const float SettleRate = 7f;

        /// <summary>
        /// 炎の強さ（1 = ふだん）。溜まっている間は、溜まった瞬間に 0 → (1+overshoot) へ「ボッ」と伸びてから 1 へ落ち着く。
        /// 溜まっていない間は、使った直後だけぱっと燃え上がって（1.5）消える。
        /// </summary>
        public static float Flame(bool ready, float sinceReady, float sinceStop, float igniteSeconds, float overshoot, float flareSeconds)
        {
            if (ready)
            {
                var ignite = Mathf.Max(0.01f, igniteSeconds);
                if (sinceReady < ignite)
                {
                    return Mathf.Max(0f, sinceReady) / ignite * (1f + overshoot);
                }

                return 1f + overshoot * Mathf.Exp(-(sinceReady - ignite) * SettleRate);
            }

            if (sinceStop < 0f || sinceStop >= flareSeconds)
            {
                return 0f;
            }

            if (sinceStop < FlareHoldSeconds)
            {
                return FlarePeak;
            }

            var fade = Mathf.Max(0.01f, flareSeconds - FlareHoldSeconds);
            return FlarePeak * Mathf.Clamp01(1f - (sinceStop - FlareHoldSeconds) / fade);
        }

        /// <summary>止めたあとも、もう生まれている輪が広がりきるまでは描く。</summary>
        public static bool RippleVisible(bool ready, float sinceStop, float life)
        {
            return ready || (sinceStop >= 0f && sinceStop < life);
        }
    }
}
