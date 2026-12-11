using MS2026.Fortress.Feedback;
using UnityEditor;

namespace MS2026.Fortress.EditorTools.Feedback
{
    /// <summary>「ボスの部位破壊」の設定ファイルを無ければ作り、空いている音の欄に仮の音（FbBossBreak / DestructBreak / FbBossRoar）を入れる。</summary>
    [InitializeOnLoad]
    internal static class BossBreakSetup
    {
        static BossBreakSetup()
        {
            FeedbackAssetSetup.Register(() =>
            {
                var s = FeedbackAssetSetup.Ensure<BossBreakSettings>("BossBreak");
                FeedbackAssetSetup.FillSe(s, s.sound, "FbBossBreak");
                FeedbackAssetSetup.FillSe(s, s.chainSound, "DestructBreak");
                FeedbackAssetSetup.FillSe(s, s.roarSound, "FbBossRoar");
            });
        }
    }
}
