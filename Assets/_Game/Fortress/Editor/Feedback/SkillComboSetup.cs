using MS2026.Fortress.Feedback;
using UnityEditor;

namespace MS2026.Fortress.EditorTools.Feedback
{
    /// <summary>「スキルで大量撃破」の設定ファイルを無ければ作り、空いている音の欄に仮の音（FbSkillCount。撃ち終わった時の音は 2026-12-06 から鳴らさないので入れない）を入れる。</summary>
    [InitializeOnLoad]
    internal static class SkillComboSetup
    {
        static SkillComboSetup()
        {
            FeedbackAssetSetup.Register(() =>
            {
                var s = FeedbackAssetSetup.Ensure<SkillComboSettings>("SkillCombo");
                FeedbackAssetSetup.FillSe(s, s.countSound, "FbSkillCount");
            });
        }
    }
}
