using MS2026.Fortress.Feedback;
using UnityEditor;

namespace MS2026.Fortress.EditorTools.Feedback
{
    /// <summary>「ボスの登場」の設定ファイルを無ければ作り、空いている音の欄に仮の音（FbBossStep / FbBossLand / FbBossRoar）を入れる。</summary>
    [InitializeOnLoad]
    internal static class BossEnterSetup
    {
        static BossEnterSetup()
        {
            FeedbackAssetSetup.Register(() =>
            {
                var s = FeedbackAssetSetup.Ensure<BossEnterSettings>("BossEnter");
                FeedbackAssetSetup.FillSe(s, s.stepSound, "FbBossStep");
                FeedbackAssetSetup.FillSe(s, s.landSound, "FbBossLand");
                FeedbackAssetSetup.FillSe(s, s.roarSound, "FbBossRoar");
            });
        }
    }
}
