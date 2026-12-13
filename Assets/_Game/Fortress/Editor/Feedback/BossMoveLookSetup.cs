using MS2026.Fortress.Feedback;
using UnityEditor;
using UnityEngine;

namespace MS2026.Fortress.EditorTools.Feedback
{
    /// <summary>
    /// 「ボスの大技の帯とゲージ」の設定ファイルを無ければ作り、空いている欄に素材（Art/Boss/Intro・Art/Boss/Moves・HUD の絵）とフォントを入れる。入力済みの欄は上書きしない。
    /// </summary>
    [InitializeOnLoad]
    internal static class BossMoveLookSetup
    {
        private const string Intro = "Assets/_Game/Fortress/Art/Boss/Intro/";
        private const string Moves = "Assets/_Game/Fortress/Art/Boss/Moves/";
        private const string Hud = "Assets/_Game/UI/Art/Hud/";
        private const string CharaUi = "Assets/CharacterSelect/Art/UI/R_player/";
        private const string FontPath = "Assets/_Game/Fortress/Runtime/Look/Feedback/Fonts/DelaGothicOne-Regular.ttf";

        static BossMoveLookSetup()
        {
            FeedbackAssetSetup.Register(() =>
            {
                var s = FeedbackAssetSetup.Ensure<BossMoveLookSettings>("BossMoveLook");
                if (s == null)
                {
                    return;
                }

                var changed = false;
                if (s.font == null)
                {
                    s.font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
                    changed |= s.font != null;
                }

                changed |= Fill(ref s.tapeBase, Intro + "bar_1_base");
                changed |= Fill(ref s.tapeDesign, Intro + "bar_1_design");
                changed |= Fill(ref s.band, Moves + "MoveBand_Gray");
                changed |= Fill(ref s.mirrorIcon, Moves + "MoveIcon_Mirror");
                changed |= Fill(ref s.tongueIcon, Moves + "MoveIcon_Tongue");
                changed |= Fill(ref s.newBadge, Moves + "MoveBadge_New");
                changed |= Fill(ref s.newBurst, Hud + "Brush_Burst");
                changed |= Fill(ref s.gripFrame, Moves + "Tug_GripFrame");
                changed |= Fill(ref s.sparkle, Hud + "Brush_Sparkle");
                changed |= Fill(ref s.bossHead, Intro + "bar_icon_head");
                changed |= Fill(ref s.bossEyes, Intro + "bar_icon_eyes");
                changed |= Fill(ref s.bossMouth, Intro + "bar_icon_mouse");
                changed |= Fill(ref s.bossLegs, Intro + "bar_icon_leg");
                changed |= Fill(ref s.finaleGaugeBase, CharaUi + "sub_gage_base");
                changed |= Fill(ref s.finaleGaugeFrame, CharaUi + "sub_gage_frame");
                if (changed)
                {
                    EditorUtility.SetDirty(s);
                }
            });
        }

        private static bool Fill(ref Sprite slot, string pathWithoutExtension)
        {
            if (slot != null)
            {
                return false;
            }

            slot = AssetDatabase.LoadAssetAtPath<Sprite>(pathWithoutExtension + ".png");
            return slot != null;
        }
    }
}
