using MS2026.Fortress.Cameras;
using UnityEngine;

namespace MS2026.Fortress.Feedback
{
    /// <summary>
    /// 「ボスの登場」の演出の設定（2026-12-09 見本ページの D）。Resources/Fortress/Feedback/BossEnter。
    /// 歩く回数・咆哮の秒数・戦いが始まるまでの間は、ボスの設定（<see cref="BossDefinition"/> の「WARNING・登場」）。
    /// </summary>
    [CreateAssetMenu(menuName = "MS2026/演出/ボスの登場", fileName = "BossEnter")]
    public sealed class BossEnterSettings : ScriptableObject
    {
        [Tooltip("使うか。")]
        public bool enabled = true;

        [Header("ズシン（入ってくる間の足音）")]
        [Tooltip("1歩ごとのカメラの揺れ（ワールド単位）。")]
        [Range(0f, 1f)]
        public float stepShake = 0.22f;

        [Tooltip("1歩ごとの揺れの秒数。")]
        [Range(0.05f, 1f)]
        public float stepShakeSeconds = 0.35f;

        [Tooltip("1歩ごとに足元から左右へ出る煙の数（片側）。0 = 出さない。")]
        [Range(0, 8)]
        public int stepDust = 3;

        [Tooltip("足音（ズシン）。")]
        public FortressEffect stepSound = new FortressEffect { tintWithPlayerColor = false };

        [Header("ドン（着地）")]
        [Tooltip("一瞬止める秒数（見た目だけ。0 = 止めない）。")]
        [Range(0f, 0.3f)]
        public float landHitStop = 0.13f;

        [Tooltip("画面を白く光らせる強さ（0 = 光らせない）。")]
        [Range(0f, 1f)]
        public float landFlash = 0.7f;

        [Tooltip("光の色（明るい側）。暗い側は紫。")]
        public Color landFlashColor = Color.white;

        [Tooltip("カメラの揺れ（ワールド単位）。")]
        [Range(0f, 2f)]
        public float landShake = 0.75f;

        [Tooltip("カメラの傾きの揺れ（度）。")]
        [Range(0f, 5f)]
        public float landShakeRoll = 1.6f;

        [Tooltip("揺れの秒数。")]
        [Range(0.1f, 2f)]
        public float landShakeSeconds = 0.75f;

        [Tooltip("ボスから広がる衝撃波の数。")]
        [Range(0, 4)]
        public int landRings = 2;

        [Tooltip("衝撃波の大きさ（ボスの半径の何倍まで広がるか）。")]
        [Range(1f, 8f)]
        public float ringScale = 4f;

        [Tooltip("衝撃波が広がる秒数。")]
        [Range(0.1f, 2f)]
        public float ringSeconds = 0.6f;

        [Tooltip("衝撃波の色（透明度の欄が明るさ。1 より大きいと光る。部位破壊の輪と同じ）。")]
        public Color ringColor = new Color(0.85f, 0.6f, 1f, 1.8f);

        [Tooltip("着地で足元から左右へ出る煙の数（片側）。0 = 出さない。")]
        [Range(0, 12)]
        public int landDust = 6;

        [Tooltip("カメラがボスへ一瞬寄って戻る（寄る量 0 = 寄らない）。")]
        public ZoomPunchSettings landZoom = new ZoomPunchSettings { zoomAmount = 0.15f, focusTowardSource = 0.3f, attackSeconds = 0.08f, holdSeconds = 0.15f, releaseSeconds = 0.5f };

        [Tooltip("着地の音（ドーン）。")]
        public FortressEffect landSound = new FortressEffect { tintWithPlayerColor = false };

        [Header("咆哮（着地のあと）")]
        [Tooltip("画面の縁を脈打たせる色。")]
        public Color roarEdgeColor = new Color(0.62f, 0.18f, 0.85f, 1f);

        [Tooltip("縁の濃さ（0 = 出さない）。")]
        [Range(0f, 1f)]
        public float roarEdge = 0.8f;

        [Tooltip("縁が脈打つ回数（咆哮の間に等間隔で）。")]
        [Range(1, 6)]
        public int roarPulses = 3;

        [Tooltip("咆哮で追加で広がる衝撃波の数。")]
        [Range(0, 4)]
        public int roarRings = 2;

        [Tooltip("咆哮の間の小さな揺れ（ワールド単位）。")]
        [Range(0f, 1f)]
        public float roarShake = 0.2f;

        [Tooltip("叩きつけで出す文字（空なら出さない）。")]
        public string roarLabel = "FINAL BOSS!!";

        [Tooltip("文字の見た目。")]
        public FeedbackPopupLook roarText = new FeedbackPopupLook { size = 140, color = new Color(1f, 0.81f, 0.35f, 1f), punch = 2.2f, holdSeconds = 1.0f, fadeSeconds = 0.3f, rise = 0f, tilt = -5f };

        [Tooltip("文字の位置（画面の割合。左下が 0,0）。")]
        public Vector2 roarLabelAt = new Vector2(0.5f, 0.76f);

        [Tooltip("吠えてから文字が出るまでの秒数。")]
        [Range(0f, 1f)]
        public float roarLabelDelay = 0.2f;

        [Tooltip("咆哮の音。")]
        public FortressEffect roarSound = new FortressEffect { tintWithPlayerColor = false };
    }
}
