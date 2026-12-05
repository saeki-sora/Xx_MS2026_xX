using MS2026.Fortress.Feedback;
using UnityEditor;

namespace MS2026.Fortress.EditorTools.Feedback
{
    /// <summary>「ボスがコアに届いた」の設定ファイルを無ければ作り、空いている音の欄に仮の音（FbBossReach）を入れる。</summary>
    [InitializeOnLoad]
    internal static class BossReachSetup
    {
        static BossReachSetup()
        {
            FeedbackAssetSetup.Register(() =>
            {
                var s = FeedbackAssetSetup.Ensure<BossReachSettings>("BossReach");
                FeedbackAssetSetup.FillSe(s, s.sound, "FbBossReach");
            });
        }
    }
}
