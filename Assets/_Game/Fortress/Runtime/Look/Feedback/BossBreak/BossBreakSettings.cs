using UnityEngine;

namespace MS2026.Fortress.Feedback
{
    /// <summary>「ボスの部位破壊」の設定。Resources/Fortress/Feedback/BossBreak。</summary>
    [CreateAssetMenu(menuName = "MS2026/演出/ボスの部位破壊", fileName = "BossBreak")]
    public sealed class BossBreakSettings : ScriptableObject
    {
        [Tooltip("使うか。")]
        public bool enabled = true;

        [Header("全員の画面")]
        [Tooltip("壊れた所に出す文字。")]
        public string label = "BREAK!";

        [Tooltip("文字の見た目（色は壊した人の色になる）。")]
        public FeedbackPopupLook text = new FeedbackPopupLook { size = 96, punch = 1.7f, holdSeconds = 0.9f, fadeSeconds = 0.35f, rise = 50f, tilt = -8f };

        [Tooltip("壊れた所に広がる輪の大きさ（部位の大きさの何倍か）。")]
        [Range(0.5f, 6f)]
        public float ringScale = 2.6f;

        [Tooltip("輪が広がる秒数。")]
        [Min(0.05f)]
        public float ringSeconds = 0.5f;

        [Tooltip("輪の明るさ。")]
        [Range(0f, 3f)]
        public float ringBrightness = 1.8f;

        [Tooltip("一瞬止める秒数（全員の画面。0 = 止めない）。")]
        [Range(0f, 0.2f)]
        public float hitStop = 0.06f;

        [Tooltip("壊れた音（バキーン）。")]
        public FortressEffect sound = new FortressEffect { tintWithPlayerColor = false };

        [Header("自分が壊した時（自分の画面だけ上乗せ）")]
        [Tooltip("自分が壊した時の一瞬止める秒数（全員の分より長くする）。")]
        [Range(0f, 0.25f)]
        public float ownHitStop = 0.11f;

        [Tooltip("画面を白く光らせる強さ（0 = 光らせない）。")]
        [Range(0f, 1f)]
        public float ownFlash = 0.55f;

        [Tooltip("自分の文字の大きさの倍率。")]
        [Range(1f, 2f)]
        public float ownTextScale = 1.3f;

        [Tooltip("カメラの揺れ（ワールド単位）。")]
        [Range(0f, 0.6f)]
        public float ownShake = 0.2f;

        [Header("最後の部位")]
        [Tooltip("最後の部位を壊した時の文字（全員の画面）。空なら普段と同じ。")]
        public string lastLabel = "ALL BREAK!!";

        [Tooltip("最後の部位の時、止める秒数に足す秒数。")]
        [Range(0f, 0.2f)]
        public float lastExtraHitStop = 0.05f;
    }
}
