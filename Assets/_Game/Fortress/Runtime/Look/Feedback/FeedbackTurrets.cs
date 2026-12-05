using UnityEngine;

namespace MS2026.Fortress.Feedback
{
    /// <summary>プレイヤー番号 → 砲台（<see cref="LaserTurret"/>）を探す。1秒に1回だけ探し直す。</summary>
    public static class FeedbackTurrets
    {
        private static readonly LaserTurret[] Turrets = new LaserTurret[4];
        private static float _nextScan = -1f;

        public static LaserTurret Find(int player)
        {
            if (player < 0 || player >= Turrets.Length)
            {
                return null;
            }

            // 砲台が無い画面（タイトルなど）でも、探すのは1秒に1回だけ。
            if (Time.unscaledTime >= _nextScan)
            {
                _nextScan = Time.unscaledTime + 1f;
                System.Array.Clear(Turrets, 0, Turrets.Length);
                foreach (var turret in Object.FindObjectsByType<LaserTurret>(FindObjectsSortMode.None))
                {
                    if (turret != null && turret.playerIndex >= 0 && turret.playerIndex < Turrets.Length)
                    {
                        Turrets[turret.playerIndex] = turret;
                    }
                }
            }

            return Turrets[player];
        }
    }
}
