using MS2026.Fortress.Feedback;
using UnityEditor;

namespace MS2026.Fortress.EditorTools.Feedback
{
    /// <summary>「菌を倒す」の設定ファイルを無ければ作る（撃破の音は今の光る泡の音をそのまま使う）。</summary>
    [InitializeOnLoad]
    internal static class KillStreakSetup
    {
        static KillStreakSetup()
        {
            FeedbackAssetSetup.Register(() => FeedbackAssetSetup.Ensure<KillStreakSettings>("KillStreak"));
        }
    }
}
