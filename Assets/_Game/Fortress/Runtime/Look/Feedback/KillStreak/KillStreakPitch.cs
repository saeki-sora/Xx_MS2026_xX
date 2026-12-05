using UnityEngine;

namespace MS2026.Fortress.Feedback
{
    /// <summary>
    /// 「菌を倒す」の褒める演出（2026-12-04）: 自分が続けて倒すほど、撃破の音（光る泡のシュワッ）が少しずつ高くなる。
    /// 間が空くと元の高さに戻る（スーパーマリオの連続踏みつけの考え方）。設定は Resources/Fortress/Feedback/KillStreak。
    /// 数えるのはこのPCの人の撃破数（<see cref="EnemyKillCounter.ByPlayer"/>）だけ。
    /// </summary>
    public static class KillStreakPitch
    {
        private static KillStreakSettings _settings;
        private static int _lastKills = -1;
        private static int _lastPlayer = -1;
        private static float _lastKillTime = -100f;
        private static int _streak;

        public static KillStreakSettings Settings => _settings != null ? _settings : _settings = FeedbackSettingsLoader.Load<KillStreakSettings>("KillStreak");

        /// <summary>今の連続の数（テスト・表示用）。</summary>
        public static int Streak => _streak;

        /// <summary>撃破の音を鳴らす直前に呼ぶ。今の連続の数に合わせた音の高さ（1 = そのまま）を返す。</summary>
        public static float CurrentPitch()
        {
            var s = Settings;
            if (s == null || !s.enabled)
            {
                return 1f;
            }

            var player = FeedbackOverlay.LocalPlayer;
            var kills = EnemyKillCounter.ByPlayer(player);
            var now = Time.unscaledTime;
            if (player != _lastPlayer || _lastKills < 0 || kills < _lastKills)
            {
                _lastPlayer = player;
                _lastKills = kills;
                _streak = 0;
            }

            if (kills > _lastKills)
            {
                _streak = now - _lastKillTime <= s.streakWindowSeconds ? _streak + (kills - _lastKills) : kills - _lastKills;
                _lastKills = kills;
                _lastKillTime = now;
            }
            else if (now - _lastKillTime > s.streakWindowSeconds)
            {
                _streak = 0;
            }

            return PitchFor(_streak, s.killsPerStep, s.semitonesPerStep, s.maxSemitones) * Random.Range(1f - s.randomPitch, 1f + s.randomPitch);
        }

        /// <summary>連続の数 → 音の高さ（半音を重ねる）。Unity を使わないのでテストできる。</summary>
        public static float PitchFor(int streak, int killsPerStep, float semitonesPerStep, float maxSemitones)
        {
            if (streak <= 0 || killsPerStep <= 0)
            {
                return 1f;
            }

            var semis = Mathf.Min(maxSemitones, streak / killsPerStep * semitonesPerStep);
            return Mathf.Pow(2f, semis / 12f);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _settings = null;
            _lastKills = -1;
            _lastPlayer = -1;
            _lastKillTime = -100f;
            _streak = 0;
        }
    }
}
