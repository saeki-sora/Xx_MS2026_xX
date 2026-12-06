using UnityEngine;

namespace MS2026.Fortress.Feedback
{
    /// <summary>「スキルが溜まった」の設定。Resources/Fortress/Feedback/SkillReady。</summary>
    [CreateAssetMenu(menuName = "MS2026/演出/スキルが溜まった", fileName = "SkillReady")]
    public sealed class SkillReadySettings : ScriptableObject
    {
        [Tooltip("使うか。")]
        public bool enabled = true;

        [Header("自分のスキルが溜まった瞬間")]
        [Tooltip("砲台の上に出す文字。")]
        public string ownLabel = "SKILL READY!";

        [Tooltip("自分の文字の見た目（色はプレイヤー色になる）。")]
        public FeedbackPopupLook ownText = new FeedbackPopupLook { size = 72, punch = 1.5f, holdSeconds = 1.1f, fadeSeconds = 0.35f, rise = 30f, tilt = -5f };

        [Tooltip("床に広がる輪の数。")]
        [Range(0, 5)]
        public int ringCount = 3;

        [Tooltip("輪の大きさ（ワールド単位の半径）。")]
        [Min(0.2f)]
        public float ringRadius = 2.4f;

        [Tooltip("輪の太さ（ワールド単位）。")]
        [Min(0.01f)]
        public float ringWidth = 0.22f;

        [Tooltip("輪が広がる秒数。")]
        [Min(0.05f)]
        public float ringSeconds = 0.55f;

        [Tooltip("輪と輪の間の秒数。")]
        [Min(0f)]
        public float ringGap = 0.12f;

        [Tooltip("輪の明るさ（1 より大きいと光って見える）。")]
        [Range(0f, 3f)]
        public float ringBrightness = 1.6f;

        [Tooltip("鳴らす音（自分のPCだけで鳴る）。")]
        public FortressEffect sound = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("文字を砲台からどれだけ上に出すか（画面のピクセル）。")]
        public float textHeight = 120f;

        [Header("溜まっている間（自分だけ）")]
        [Tooltip("小さな輪で知らせ続ける間隔（秒）。0 で出さない。")]
        [Min(0f)]
        public float pulseInterval = 1.6f;

        [Tooltip("小さな輪の大きさ（半径）。")]
        [Min(0.2f)]
        public float pulseRadius = 1.6f;

        [Tooltip("小さな輪の秒数。")]
        [Min(0.05f)]
        public float pulseSeconds = 0.7f;

        [Tooltip("小さな輪の明るさ。")]
        [Range(0f, 3f)]
        public float pulseBrightness = 0.7f;

        [Header("ほかの人のスキルが溜まった瞬間")]
        [Tooltip("ほかの人の砲台の上に出す文字。")]
        public string otherLabel = "READY!";

        [Tooltip("ほかの人の文字の見た目（小さめ）。")]
        public FeedbackPopupLook otherText = new FeedbackPopupLook { size = 38, punch = 1.25f, holdSeconds = 0.8f, fadeSeconds = 0.3f, rise = 20f, tilt = -5f };
    }
}
