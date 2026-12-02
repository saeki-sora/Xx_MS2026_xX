using UnityEngine;

namespace MS2026.Fortress
{
    /// <summary>
    /// レーザーがどこまで届くか（障害物に当たる前の長さ）。
    /// 「射程を無限にする」（<see cref="LaserTuningConfig.infiniteRange"/>）のときは、本当に無限にはせず、
    /// 敵が動ける範囲（群衆の範囲＝ナビの範囲。全PCで同じ）の端の少し外までにする。その先には敵も障害物も無いので、見た目は無限と同じ。
    /// どちらの場合も <see cref="LaserTuningConfig.range"/> より短くはしない（今までより短くならないように）。
    /// </summary>
    public static class LaserReach
    {
        /// <summary>範囲の端からさらに伸ばす長さ(m)。端にいる大きい敵にも届くように。</summary>
        public const float EdgeMargin = 3f;

        /// <summary>群衆が無い場面（練習の場面など）で「無限」のときの長さ(m)。</summary>
        public const float FallbackInfiniteRange = 60f;

        public static float Length(LaserTurret turret)
        {
            return turret == null ? 0f : Length(turret.tuning, turret.MuzzlePosition, turret.AimDirection);
        }

        public static float Length(LaserTuningConfig tuning, Vector2 origin, Vector2 direction)
        {
            if (tuning == null)
            {
                return 0f;
            }

            if (!tuning.infiniteRange)
            {
                return tuning.range;
            }

            var swarm = SwarmSystem.Current;
            if (swarm != null && swarm.TryGetArea(out var min, out var max))
            {
                var margin = new Vector2(EdgeMargin, EdgeMargin);
                return Mathf.Max(tuning.range, DistanceToExit(origin, direction, min - margin, max + margin));
            }

            return Mathf.Max(tuning.range, FallbackInfiniteRange);
        }

        /// <summary>origin から direction へ進んだとき、箱（min〜max）から出るまでの距離。箱の外で外向きなら 0。</summary>
        public static float DistanceToExit(Vector2 origin, Vector2 direction, Vector2 min, Vector2 max)
        {
            var length = direction.magnitude;
            if (length < 1e-6f)
            {
                return 0f;
            }

            var d = direction / length;
            var t = float.PositiveInfinity;
            if (d.x > 1e-6f)
            {
                t = Mathf.Min(t, (max.x - origin.x) / d.x);
            }
            else if (d.x < -1e-6f)
            {
                t = Mathf.Min(t, (min.x - origin.x) / d.x);
            }

            if (d.y > 1e-6f)
            {
                t = Mathf.Min(t, (max.y - origin.y) / d.y);
            }
            else if (d.y < -1e-6f)
            {
                t = Mathf.Min(t, (min.y - origin.y) / d.y);
            }

            return float.IsPositiveInfinity(t) ? 0f : Mathf.Max(0f, t);
        }
    }
}
