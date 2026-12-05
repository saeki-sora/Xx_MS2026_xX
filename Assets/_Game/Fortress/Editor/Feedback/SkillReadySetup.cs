using MS2026.Fortress.Feedback;
using UnityEditor;

namespace MS2026.Fortress.EditorTools.Feedback
{
    /// <summary>「スキルが溜まった」の設定ファイルを無ければ作り、空いている音の欄に仮の音（FbSkillReady）を入れる。</summary>
    [InitializeOnLoad]
    internal static class SkillReadySetup
    {
        static SkillReadySetup()
        {
            FeedbackAssetSetup.Register(() =>
            {
                var s = FeedbackAssetSetup.Ensure<SkillReadySettings>("SkillReady");
                FeedbackAssetSetup.FillSe(s, s.sound, "FbSkillReady");
            });
        }
    }
}
