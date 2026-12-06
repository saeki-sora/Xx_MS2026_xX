using UnityEngine;

namespace MS2026.Fortress.Feedback
{
    /// <summary>「ボスがコアに届いた」の設定。Resources/Fortress/Feedback/BossReach。</summary>
    [CreateAssetMenu(menuName = "MS2026/演出/ボスがコアに届いた", fileName = "BossReach")]
    public sealed class BossReachSettings : ScriptableObject
    {
        [Tooltip("使うか。")]
        public bool enabled = true;

        [Header("止める・光る・揺れる")]
        [Tooltip("一瞬止める秒数。")]
        [Range(0f, 0.3f)]
        public float hitStop = 0.14f;

        [Tooltip("画面の明暗フラッシュの秒数（白→赤黒を交互）。")]
        [Range(0f, 1f)]
        public float flashSeconds = 0.35f;

        [Tooltip("フラッシュの強さ。")]
        [Range(0f, 1f)]
        public float flashAlpha = 0.75f;

        [Tooltip("フラッシュの暗い方の色。")]
        public Color flashDark = new Color(0.45f, 0f, 0.05f, 1f);

        [Tooltip("カメラの揺れ（ワールド単位）。ボスの揺れに上乗せ。")]
        [Range(0f, 1f)]
        public float shake = 0.35f;

        [Tooltip("揺れの秒数。")]
        [Range(0f, 2f)]
        public float shakeSeconds = 0.6f;

        [Header("画面の縁")]
        [Tooltip("画面の縁を赤く脈打たせる色。")]
        public Color edgeColor = new Color(1f, 0.08f, 0.1f, 1f);

        [Tooltip("縁の強さ。")]
        [Range(0f, 1f)]
        public float edgeStrength = 0.9f;

        [Tooltip("縁が消えるまでの秒数。")]
        [Range(0f, 4f)]
        public float edgeSeconds = 1.8f;

        [Header("文字")]
        [Tooltip("コアの所に出す言葉。")]
        public string label = "CHOMP!!";

        [Tooltip("言葉の下に添える減った量の書き方。{0} が減る割合（%）。空なら添えない。")]
        public string damageFormat = "CORE -{0}%";

        [Tooltip("文字の見た目。")]
        public FeedbackPopupLook text = new FeedbackPopupLook { size = 130, color = new Color(1f, 0.25f, 0.25f), outline = new Color(0.15f, 0f, 0.02f, 1f), punch = 1.8f, holdSeconds = 1.4f, fadeSeconds = 0.4f, rise = 0f, tilt = 6f };

        [Tooltip("文字の位置（コアから画面のピクセルで上へ）。")]
        public float textHeight = 160f;

        [Header("音")]
        [Tooltip("ドーン（低い衝撃音）。")]
        public FortressEffect sound = new FortressEffect { tintWithPlayerColor = false };
    }
}
