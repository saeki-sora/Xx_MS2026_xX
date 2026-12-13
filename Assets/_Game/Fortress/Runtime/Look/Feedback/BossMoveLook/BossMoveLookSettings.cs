using UnityEngine;

namespace MS2026.Fortress.Feedback
{
    /// <summary>
    /// ボスの大技の画面表示の見た目（2026-12-11 見本ページで、帯は A「警告テープ」、綱引きのゲージは 2「握りゲージ」にユーザー決定）。
    /// Resources/Fortress/Feedback/BossMoveLook。素材（デザイナーさんの絵と、それを使い回した絵）と仮のフォントは、Unity を開くと自動で入る。
    /// 絵が空のところは、色だけの四角で代わりに出す。
    /// </summary>
    [CreateAssetMenu(menuName = "MS2026/演出/ボスの大技の帯とゲージ", fileName = "BossMoveLook")]
    public sealed class BossMoveLookSettings : ScriptableObject
    {
        [Tooltip("帯の題とゲージの数字のフォント（Dela Gothic One）。空なら Unity の標準のフォント。")]
        public Font font;

        [Header("帯 A「警告テープ」")]
        [Tooltip("警告テープの下地（ボス出現と同じ bar_1_base）。横にくり返す。")]
        public Sprite tapeBase;

        [Tooltip("警告テープの模様（bar_1_design）。横にくり返して流れる。")]
        public Sprite tapeDesign;

        [Tooltip("滑り込む帯（ボス出現の bar_3_base を灰色にした MoveBand_Gray）。下の色で染める。")]
        public Sprite band;

        [Tooltip("「鏡のすきま」の帯の色。")]
        public Color mirrorColor = new Color(0.48f, 0.27f, 1f, 1f);

        [Tooltip("「舌で綱引き」の帯の色。")]
        public Color tugColor = new Color(1f, 0.17f, 0.32f, 1f);

        [Tooltip("鏡のアイコン（白い丸付き。MoveIcon_Mirror）。")]
        public Sprite mirrorIcon;

        [Tooltip("舌のアイコン（白い丸付き。MoveIcon_Tongue）。")]
        public Sprite tongueIcon;

        [Tooltip("その大技の1回目に付く「NEW」のシール（MoveBadge_New）。")]
        public Sprite newBadge;

        [Tooltip("「NEW」の後ろの光の筋（HUD の Brush_Burst）。空なら出さない。")]
        public Sprite newBurst;

        [Header("ゲージ 2「握りゲージ」")]
        [Tooltip("握りゲージの枠（キャラ選択の R_pushgage_frame から中の文字を消した Tug_GripFrame）。")]
        public Sprite gripFrame;

        [Tooltip("ゲージの中に出す文字（空なら出さない）。")]
        public string gripText = "にぎって ちぎれ!!";

        [Tooltip("勝った時に左の丸に出すキラキラ（HUD の Brush_Sparkle）。")]
        public Sprite sparkle;

        [Tooltip("右の端のボスの顔: 頭（ボス出現の bar_icon_head）。")]
        public Sprite bossHead;

        [Tooltip("ボスの顔: 目（bar_icon_eyes）。")]
        public Sprite bossEyes;

        [Tooltip("ボスの顔: 口（bar_icon_mouse）。")]
        public Sprite bossMouth;

        [Tooltip("ボスの顔: 羽（bar_icon_leg）。")]
        public Sprite bossLegs;

        [Header("とどめ（2026-12-13 見本ページの ① A・④ C）")]
        [Tooltip("（2026-12-13 から使っていない。ゲージは砲台から伸びる光の線になった）砲台の横の小さい握りゲージの下地。")]
        public Sprite finaleGaugeBase;

        [Tooltip("（2026-12-13 から使っていない）小さい握りゲージの枠。")]
        public Sprite finaleGaugeFrame;

        [Tooltip("「全員で にぎれ!!」の帯の色。")]
        public Color finaleCallColor = new Color(1f, 0.25f, 0.6f, 1f);

        [Tooltip("（2026-12-13 から使っていない。「いくぞ!!」は出さない）全員そろった時の帯の色。")]
        public Color finaleGoColor = new Color(0.1f, 0.78f, 0.95f, 1f);

        [Tooltip("「撃破!」のロゴの文字のふちの色。")]
        public Color finaleLogoOutline = new Color(0.45f, 0.3f, 0.85f, 1f);

        [Header("困ったときの吹き出し（2026-12-13 見本ページの ③ C+B）")]
        [Tooltip("吹き出しが出るときの音（キャラの声など）。空なら鳴らさない。")]
        public FortressEffect hintSound;

        [Tooltip("吹き出しを見せる秒数。")]
        [Min(0.5f)]
        public float hintSeconds = 2.6f;
    }
}
