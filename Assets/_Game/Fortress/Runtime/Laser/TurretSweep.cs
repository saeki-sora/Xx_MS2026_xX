using System;

namespace MS2026.Fortress
{
    /// <summary>
    /// 砲台を 360 度回さず、扇形の中で往復させる決まり（<see cref="LaserTurret.Sweep"/>。ボス戦で使う。2026-11-15）。
    /// 角度は <see cref="LaserTurret.AimAngleDegrees"/> と同じ（0 度で真上、反時計回りが正）。
    /// </summary>
    [Serializable]
    public struct TurretSweep
    {
        /// <summary>往復するか（false なら今までどおり 360 度回る）。</summary>
        public bool enabled;

        /// <summary>扇形の真ん中の向き（度）。</summary>
        public float centerDegrees;

        /// <summary>真ん中から端までの角度（度）。30 なら ±30 度。</summary>
        public float halfAngleDegrees;

        /// <summary>ふだんの回る速さに掛ける倍率。</summary>
        public float speedMultiplier;

        /// <summary>
        /// 0 より大きければ、ふだんの回る速さ（握るほど遅くなる）を使わず、この速さ（度/秒）で回る。
        /// ボス戦の綱引きで、握りながら舌のほうへ向き直るため（2026-11-30。握っていると向き直るのが間に合わなかった）。
        /// </summary>
        public float fixedDegreesPerSecond;

        /// <summary>決まった向きへ、決まった速さで向き直って止まる（扇の幅 0）。</summary>
        public static TurretSweep AimAt(float degrees, float degreesPerSecond) => new TurretSweep
        {
            enabled = true,
            centerDegrees = degrees,
            halfAngleDegrees = 0f,
            speedMultiplier = 1f,
            fixedDegreesPerSecond = degreesPerSecond
        };

        public static TurretSweep Create(float centerDegrees, float halfAngleDegrees, float speedMultiplier = 1f) => new TurretSweep
        {
            enabled = true,
            centerDegrees = centerDegrees,
            halfAngleDegrees = halfAngleDegrees,
            speedMultiplier = speedMultiplier
        };
    }
}
