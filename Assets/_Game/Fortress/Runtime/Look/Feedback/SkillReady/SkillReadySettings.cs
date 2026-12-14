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

        [Header("溜まっている間の自機の炎と床の波紋（2026-12-13 見本 A＋1・4人とも）")]
        [Tooltip("スキルが溜まっている間、自機（砲台）が左下の札と同じ虹色の炎をまとい、床にキャラの色の波紋が流れる。")]
        public SkillAuraSettings aura = new SkillAuraSettings();

        [Header("溜まっている間（自分だけ）")]
        [Tooltip("小さな輪で知らせ続ける間隔（秒）。0 で出さない。炎と波紋の「今の輪と入れ替える」が ON なら出さない。")]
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

        [Header("泡（スマッシュボール）を割ったとき（自分だけ・見本 ④ の B）")]
        [Tooltip("割れた所から光の玉が左下のゲージへ飛び、着いてからゲージを伸ばして「SKILL READY!」を出す。OFF で今まで通り（割った瞬間に出す）。")]
        public bool ballOrb = true;

        [Tooltip("ON: 光の玉は左下のスキルゲージの先端へ飛ぶ（2026-12-08 ユーザー決定）。OFF: 自分の砲台へ飛び、着くと砲台がふくらむ。")]
        public bool orbToGauge = true;

        [Tooltip("かけらが集まって光の玉になる秒数。")]
        [Range(0f, 0.5f)]
        public float orbGatherSeconds = 0.2f;

        [Tooltip("できた玉が、飛び立つ前にその場で光っている秒数（目で追い始められるように）。")]
        [Range(0f, 0.5f)]
        public float orbHoldSeconds = 0.15f;

        [Tooltip("かけらが集まってくる広さ（画面の高さ 1080 のときのピクセル）。")]
        [Min(0f)]
        public float orbGatherRadius = 90f;

        [Tooltip("光の玉が行き先（ゲージ・砲台）まで飛ぶ秒数。")]
        [Range(0.1f, 1.5f)]
        public float orbFlySeconds = 0.75f;

        [Tooltip("光の玉の大きさ（画面の高さ 1080 のときのピクセル）。")]
        [Min(4f)]
        public float orbSize = 60f;

        [Tooltip("弧のふくらみ（飛ぶ距離に対する割合）。")]
        [Range(0f, 1f)]
        public float orbArc = 0.3f;

        [Tooltip("光の尾の粒を1秒に出す数。")]
        [Range(0f, 120f)]
        public float orbTrailPerSecond = 60f;

        [Tooltip("光の尾の粒が消えるまでの秒数。")]
        [Range(0.05f, 1f)]
        public float orbTrailSeconds = 0.4f;

        [Tooltip("（砲台へ飛ぶときだけ）着いた瞬間に砲台がふくらむ量（0.3 で 1.3 倍）。0 でふくらまない。")]
        [Range(0f, 0.6f)]
        public float turretPop = 0.3f;

        [Tooltip("砲台のふくらみが戻るまでの秒数。")]
        [Range(0.05f, 0.8f)]
        public float turretPopSeconds = 0.25f;

        [Tooltip("（砲台へ飛ぶときだけ）着いた瞬間に砲台の床に出す輪の大きさ（半径）。")]
        [Min(0.2f)]
        public float arriveRingRadius = 1.4f;

        [Tooltip("左下のゲージが満タンまで伸びる秒数。")]
        [Range(0f, 1.5f)]
        public float gaugeFillSeconds = 0.35f;

        [Tooltip("光の玉が飛び立つ音（シュイーン）。")]
        public FortressEffect orbFlySound = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("光の玉が行き先に着いた音（キラン）。")]
        public FortressEffect orbArriveSound = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("左下のゲージが満ちる音。")]
        public FortressEffect gaugeFillSound = new FortressEffect { tintWithPlayerColor = false };

        [Header("ほかの人のスキルが溜まった瞬間")]
        [Tooltip("ほかの人の砲台の上に出す文字。")]
        public string otherLabel = "READY!";

        [Tooltip("ほかの人の文字の見た目（小さめ）。")]
        public FeedbackPopupLook otherText = new FeedbackPopupLook { size = 38, punch = 1.25f, holdSeconds = 0.8f, fadeSeconds = 0.3f, rise = 20f, tilt = -5f };
    }
}
