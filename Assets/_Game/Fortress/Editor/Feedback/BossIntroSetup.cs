using MS2026.Fortress.Feedback;
using UnityEditor;
using UnityEngine;

namespace MS2026.Fortress.EditorTools.Feedback
{
    /// <summary>
    /// 「ボスウェーブ突入」の設定ファイルを無ければ作り、空いている絵の欄にデザイナーさんの素材（Art/Boss/Intro）を、
    /// 空いている音の欄に今ある音を仮に入れる（アイコン FbSkillReady・目 FbSkillCount・テープと終わり FbBallWhoosh・泡 FoamPopMany）。
    /// </summary>
    [InitializeOnLoad]
    internal static class BossIntroSetup
    {
        private const string ArtFolder = "Assets/_Game/Fortress/Art/Boss/Intro/";

        static BossIntroSetup()
        {
            // 前の版で再生を止めても残ってしまった演出の画面を、読み込み直したときと再生を止めたときに片付ける（2026-12-10）。
            EditorApplication.delayCall += CleanLeftovers;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode)
                {
                    CleanLeftovers();
                }
            };

            FeedbackAssetSetup.Register(() =>
            {
                var s = FeedbackAssetSetup.Ensure<BossIntroSettings>("BossIntro");
                var changed = false;
                changed |= Fill(ref s.iconHead, "bar_icon_head");
                changed |= Fill(ref s.iconEyes, "bar_icon_eyes");
                changed |= Fill(ref s.iconMouth, "bar_icon_mouse");
                changed |= Fill(ref s.iconLegs, "bar_icon_leg");
                changed |= Fill(ref s.tapeBase, "bar_1_base");
                changed |= Fill(ref s.tapeDesign, "bar_1_design");
                changed |= Fill(ref s.band, "bar_2_base");
                changed |= Fill(ref s.bandText, "bar_3_txt");
                if (changed)
                {
                    EditorUtility.SetDirty(s);
                }

                FeedbackAssetSetup.FillSe(s, s.popSound, "FbSkillReady");
                FeedbackAssetSetup.FillSe(s, s.eyesSound, "FbSkillCount");
                FeedbackAssetSetup.FillSe(s, s.tapeSound, "FbBallWhoosh");
                FeedbackAssetSetup.FillSe(s, s.bubbleSound, "FoamPopMany");
                FeedbackAssetSetup.FillSe(s, s.outroSound, "FbBallWhoosh");
            });
        }

        private static void CleanLeftovers()
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode)
            {
                BossIntroView.DestroyLeftovers();
            }
        }

        private static bool Fill(ref Sprite slot, string file)
        {
            if (slot != null)
            {
                return false;
            }

            slot = AssetDatabase.LoadAssetAtPath<Sprite>(ArtFolder + file + ".png");
            return slot != null;
        }
    }
}
