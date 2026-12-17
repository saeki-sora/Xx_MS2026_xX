using MS2026.Fortress.Feedback;
using UnityEditor;

namespace MS2026.Fortress.EditorTools.Feedback
{
    /// <summary>「ボスの綱引きの勝ち」の設定ファイルを無ければ作り、空いている音の欄に仮の音（FbBossLand = バチン）を入れる。</summary>
    [InitializeOnLoad]
    internal static class BossTugWinSetup
    {
        static BossTugWinSetup()
        {
            FeedbackAssetSetup.Register(() =>
            {
                var s = FeedbackAssetSetup.Ensure<BossTugWinSettings>("BossTugWin");
                FeedbackAssetSetup.FillSe(s, s.whipSound, "FbBossLand");
            });
        }
    }
}
