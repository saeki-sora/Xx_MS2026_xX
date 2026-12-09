using UnityEngine;

namespace MS2026.Fortress.Feedback
{
    /// <summary>
    /// ボス戦の色つき菌を、ほかの色の人のレーザーが撃った（すり抜けた）ときの「×」の設定（2026-12-09 見本ページの B）。
    /// Resources/Fortress/Feedback/BossWrongColor。描くのは <see cref="BossColorGermMarkers"/>。
    /// </summary>
    [CreateAssetMenu(menuName = "MS2026/演出/ボスの色つき菌の×", fileName = "BossWrongColor")]
    public sealed class BossWrongColorSettings : ScriptableObject
    {
        [Tooltip("使うか（切ると前の細い×に戻る）。")]
        public bool enabled = true;

        [Header("×（撃った人の色）")]
        [Tooltip("×を出しておく秒数。")]
        [Range(0.2f, 1.5f)]
        public float crossSeconds = 0.6f;

        [Tooltip("×の大きさ（菌の半径の何倍か）。")]
        [Range(0.5f, 3f)]
        public float crossSize = 1.25f;

        [Tooltip("×の線の太さ（×の大きさに対する割合）。")]
        [Range(0.1f, 0.6f)]
        public float crossThickness = 0.36f;

        [Tooltip("×のまわりの白い縁の太さ（×の大きさに対する割合。0 = 縁なし）。")]
        [Range(0f, 0.3f)]
        public float outlineWidth = 0.12f;

        [Tooltip("出た瞬間に弾む大きさ（1 = 弾まない）。")]
        [Range(1f, 2f)]
        public float popOvershoot = 1.3f;

        [Tooltip("弾んで落ち着くまでの秒数。")]
        [Range(0.05f, 0.4f)]
        public float popSeconds = 0.16f;

        [Tooltip("落ち着いた後の震えの幅（菌の半径の何倍か。0 = 震えない）。")]
        [Range(0f, 0.3f)]
        public float jitter = 0.07f;

        [Header("持ち主の札（持ち主の色）")]
        [Tooltip("菌の下に出す文字。{0} が持ち主の番号（1〜4）。空なら出さない。")]
        public string label = "P{0} ONLY!";

        [Tooltip("文字の見た目（色は持ち主の色になる）。")]
        public FeedbackPopupLook text = new FeedbackPopupLook { size = 52, punch = 1.6f, holdSeconds = 0.55f, fadeSeconds = 0.25f, rise = 24f, tilt = -6f };

        [Tooltip("文字の位置（菌から画面のピクセルでどれだけずらすか。マイナスで下）。")]
        public Vector2 labelOffset = new Vector2(0f, -70f);

        [Header("足元の輪")]
        [Tooltip("×が出たとき、足元の輪を強く光らせる秒数。")]
        [Range(0f, 1.5f)]
        public float ringFlashSeconds = 0.6f;

        [Tooltip("光らせる強さ（足元の光の濃さに足す）。")]
        [Range(0f, 1f)]
        public float ringFlashBrightness = 0.6f;

        [Tooltip("光らせる間、輪をどれだけ大きくするか（0.4 = 1.4 倍）。")]
        [Range(0f, 1f)]
        public float ringFlashGrow = 0.4f;

        [Header("音")]
        [Tooltip("×の音（ブブッ）。")]
        public FortressEffect sound = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("音は撃った人のPCだけで鳴らす（ほかの人のミスで鳴らない）。")]
        public bool soundOnlyForShooter = true;

        [Tooltip("音を続けて鳴らさない間（秒）。たくさんの菌を一度にすり抜けても1回にする。")]
        [Range(0f, 1f)]
        public float soundCooldown = 0.2f;
    }
}
