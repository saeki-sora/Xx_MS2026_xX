using MS2026.Fortress.Feedback;
using UnityEditor;

namespace MS2026.Fortress.EditorTools.Feedback
{
    /// <summary>「スキルで大量撃破」の設定ファイルを無ければ作り、空いている音の欄に仮の音（FbSkillCount / FbSkillComboBig）を入れる。</summary>
    [InitializeOnLoad]
    internal static class SkillComboSetup
    {
        static SkillComboSetup()
        {
            FeedbackAssetSetup.Register(() =>
            {
                var s = FeedbackAssetSetup.Ensure<SkillComboSettings>("SkillCombo");
                FeedbackAssetSetup.FillSe(s, s.countSound, "FbSkillCount");
                FeedbackAssetSetup.FillSe(s, s.resultSound, "FbSkillComboBig");
            });
        }
    }
}
