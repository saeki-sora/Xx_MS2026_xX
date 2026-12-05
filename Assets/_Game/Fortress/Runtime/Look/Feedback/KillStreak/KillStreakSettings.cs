using UnityEngine;

namespace MS2026.Fortress.Feedback
{
    /// <summary>「菌を倒す」（続けて倒すほど撃破の音が高くなる）の設定。Resources/Fortress/Feedback/KillStreak。</summary>
    [CreateAssetMenu(menuName = "MS2026/演出/菌を倒す（連続で音が高くなる）", fileName = "KillStreak")]
    public sealed class KillStreakSettings : ScriptableObject
    {
        [Tooltip("使うか。")]
        public bool enabled = true;

        [Tooltip("この秒数のあいだ倒さなければ、連続が途切れて元の高さに戻る。")]
        [Min(0.1f)]
        public float streakWindowSeconds = 1.5f;

        [Tooltip("何体ごとに1段高くするか。")]
        [Min(1)]
        public int killsPerStep = 4;

        [Tooltip("1段で上げる高さ（半音。1 = ド→ド#）。")]
        [Range(0f, 4f)]
        public float semitonesPerStep = 1f;

        [Tooltip("一番高くて何半音まで上げるか（12 = 1オクターブ）。")]
        [Range(0f, 24f)]
        public float maxSemitones = 12f;

        [Tooltip("毎回少しだけ高さをばらす割合（同じ音の連続を機械っぽくしない）。")]
        [Range(0f, 0.1f)]
        public float randomPitch = 0.02f;
    }
}
