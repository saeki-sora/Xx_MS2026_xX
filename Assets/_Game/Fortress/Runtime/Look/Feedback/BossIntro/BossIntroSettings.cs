using UnityEngine;
using UnityEngine.Serialization;

namespace MS2026.Fortress.Feedback
{
    /// <summary>
    /// 「ボスウェーブ突入」の演出の設定（2026-12-10 見本ページの B ＝ 紺色に閉じる → 顔アイコンが組み上がって目が開く →
    /// 警告テープが伸びる → 歯みがきの泡で画面が開く → 終わりは見本の A（アイコンが縮んで消え、テープと帯が抜ける）→ ボスが入ってくる）。Resources/Fortress/Feedback/BossIntro。
    /// 今までの「WARNING」の帯の代わりに出る。長さはボスの設定の「WARNING を見せる秒数」（<see cref="BossDefinition.warningSeconds"/>）に合わせて伸び縮みする。
    /// 素材（デザイナーさんの絵）と仮の音は、Unity を開くと自動で入る。
    /// </summary>
    [CreateAssetMenu(menuName = "MS2026/演出/ボスウェーブ突入", fileName = "BossIntro")]
    public sealed class BossIntroSettings : ScriptableObject
    {
        [Tooltip("使うか。切ると今までの「WARNING」の帯に戻る。")]
        public bool enabled = true;

        [Tooltip("画面を閉じる幕の色。")]
        public Color curtainColor = new Color(0.114f, 0.122f, 0.333f, 1f);

        [Tooltip("泡がはじけるときの、ふちの色。")]
        public Color bubbleRimColor = Color.white;

        [Header("素材（デザイナーさんの絵。空なら演出を出さず、今までの帯に戻る）")]
        [Tooltip("顔アイコンの頭（bar_icon_head）。")]
        public Sprite iconHead;

        [Tooltip("顔アイコンの目（bar_icon_eyes）。最初は閉じていて、パッと開く。")]
        public Sprite iconEyes;

        [Tooltip("顔アイコンの口（bar_icon_mouse）。")]
        public Sprite iconMouth;

        [Tooltip("顔アイコンの羽・足（bar_icon_leg）。頭の後ろから広がる。")]
        public Sprite iconLegs;

        [Tooltip("警告テープの下地（黄色。bar_1_base）。横にくり返す。")]
        public Sprite tapeBase;

        [Tooltip("警告テープの模様（黒と斜線。bar_1_design）。横にくり返して流れる。")]
        public Sprite tapeDesign;

        [Tooltip("下から滑り込む帯（bar_2_base）。")]
        public Sprite band;

        [Tooltip("帯に乗る文字「BOSS出現!!」（bar_3_txt）。")]
        public Sprite bandText;

        [Header("音（仮。あとで差し替え）")]
        [Tooltip("アイコンがポンと出たとき。")]
        public FortressEffect popSound = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("目が開いたとき。")]
        public FortressEffect eyesSound = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("警告テープが伸びたとき。")]
        public FortressEffect tapeSound = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("泡がはじけて画面が開くとき。")]
        public FortressEffect bubbleSound = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("終わりにアイコン・テープ・帯が抜けるとき。")]
        [FormerlySerializedAs("flySound")]
        public FortressEffect outroSound = new FortressEffect { tintWithPlayerColor = false };

        /// <summary>演出に要る絵がそろっているか（そろっていなければ今までの帯）。</summary>
        public bool HasArt => iconHead != null && iconEyes != null && iconMouth != null && iconLegs != null &&
                              tapeBase != null && tapeDesign != null && band != null && bandText != null;
    }
}
