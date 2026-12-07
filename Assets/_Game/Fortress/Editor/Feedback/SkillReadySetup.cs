using MS2026.Fortress.Feedback;
using UnityEditor;

namespace MS2026.Fortress.EditorTools.Feedback
{
    /// <summary>「スキルが溜まった」の設定ファイルを無ければ作り、空いている音の欄に仮の音（FbSkillReady・FbBallWhoosh・FbBallArrive・FbGaugeFill）を入れる。</summary>
    [InitializeOnLoad]
    internal static class SkillReadySetup
    {
        static SkillReadySetup()
        {
            FeedbackAssetSetup.Register(() =>
            {
                var s = FeedbackAssetSetup.Ensure<SkillReadySettings>("SkillReady");
                FeedbackAssetSetup.FillSe(s, s.sound, "FbSkillReady");
                // 泡を割ったときの光の玉（2026-12-07 見本 ④ の B）: シュイーン・キラン・ゲージが満ちる音
                FeedbackAssetSetup.FillSe(s, s.orbFlySound, "FbBallWhoosh");
                FeedbackAssetSetup.FillSe(s, s.orbArriveSound, "FbBallArrive");
                FeedbackAssetSetup.FillSe(s, s.gaugeFillSound, "FbGaugeFill");
            });
        }
    }
}
