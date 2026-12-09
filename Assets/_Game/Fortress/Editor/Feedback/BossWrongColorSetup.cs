using MS2026.Fortress.Feedback;
using UnityEditor;

namespace MS2026.Fortress.EditorTools.Feedback
{
    /// <summary>「ボスの色つき菌の×」の設定ファイルを無ければ作り、空いている音の欄に仮の音（FbBossWrongColor）を入れる。</summary>
    [InitializeOnLoad]
    internal static class BossWrongColorSetup
    {
        static BossWrongColorSetup()
        {
            FeedbackAssetSetup.Register(() =>
            {
                var s = FeedbackAssetSetup.Ensure<BossWrongColorSettings>("BossWrongColor");
                FeedbackAssetSetup.FillSe(s, s.sound, "FbBossWrongColor");
            });
        }
    }
}
