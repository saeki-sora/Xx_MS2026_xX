using MS2026.Fortress.Feedback;
using UnityEditor;

namespace MS2026.Fortress.EditorTools.Feedback
{
    /// <summary>「コアにダメージ」の設定ファイルを無ければ作り、空いている音の欄に仮の音（FbCoreHurt / FbCoreHurtBig）を入れる。</summary>
    [InitializeOnLoad]
    internal static class CoreDamageSetup
    {
        static CoreDamageSetup()
        {
            FeedbackAssetSetup.Register(() =>
            {
                var s = FeedbackAssetSetup.Ensure<CoreDamageSettings>("CoreDamage");
                FeedbackAssetSetup.FillSe(s, s.sound, "FbCoreHurt");
                FeedbackAssetSetup.FillSe(s, s.bigSound, "FbCoreHurtBig");
            });
        }
    }
}
