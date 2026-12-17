using MS2026.Fortress.Cameras;
using UnityEngine;

namespace MS2026.Fortress.Feedback
{
    /// <summary>
    /// 「綱引きに勝ったとき」の演出の設定（2026-12-17 見本ページの A 改にユーザー決定: A をもとに「ブチッ!!」の文字なし・もっと派手に・紙吹雪なし）。
    /// Resources/Fortress/Feedback/BossTugWin。大きさ・速さの「体の半径」はボスの半径を 1 とした値。
    /// </summary>
    [CreateAssetMenu(menuName = "MS2026/演出/ボスの綱引きの勝ち", fileName = "BossTugWin")]
    public sealed class BossTugWinSettings : ScriptableObject
    {
        [Tooltip("使うか。切ると前の「舌が粒になって消える」だけに戻る。")]
        public bool enabled = true;

        [Header("① 勝った瞬間（止めて集中線）")]
        [Tooltip("一瞬止める秒数（見た目だけ。裏でゲームは進む）。この間、ちぎれる所へ白と4色の集中線が刺さる。")]
        [Range(0f, 0.4f)]
        public float stopSeconds = 0.12f;

        [Tooltip("白く光る濃さ（0 = 光らない）。")]
        [Range(0f, 1f)]
        public float flashStrength = 0.45f;

        [Tooltip("集中線の本数（0 = 出さない）。")]
        [Range(0, 60)]
        public int focusLines = 28;

        [Tooltip("カメラがちぎれる所へ少し寄る（寄る量 0 = 寄らない）。")]
        public ZoomPunchSettings snapZoom = new ZoomPunchSettings { zoomAmount = 0.06f, focusTowardSource = 0.3f, attackSeconds = 0.04f, holdSeconds = 0.1f, releaseSeconds = 0.35f };

        [Header("② ちぎれる")]
        [Tooltip("4色の火花の数（1色あたり）。")]
        [Range(0, 20)]
        public int sparksPerColor = 8;

        [Tooltip("火花の速さ（体の半径/秒）。")]
        [Range(0.5f, 12f)]
        public float sparkSpeed = 5.5f;

        [Tooltip("ちぎれたときのカメラの揺れ（ワールド単位）。")]
        [Range(0f, 1.5f)]
        public float snapShake = 0.4f;

        [Tooltip("コア側の半分が落ちて消えるまでの秒数。")]
        [Range(0.1f, 1.5f)]
        public float dropSeconds = 0.45f;

        [Header("③ バチン（ボス側の半分が口へ戻って当たる）")]
        [Tooltip("ボス側の半分が口へ戻るまでの秒数（ゴムのように、だんだん速く）。")]
        [Range(0.05f, 0.6f)]
        public float whipSeconds = 0.16f;

        [Tooltip("当たった瞬間にもう一度止める秒数（見た目だけ）。")]
        [Range(0f, 0.3f)]
        public float whipStopSeconds = 0.06f;

        [Tooltip("当たった瞬間に白く光る濃さ。")]
        [Range(0f, 1f)]
        public float whipFlash = 0.35f;

        [Tooltip("ボスがのけぞる距離（体の半径）。見た目だけ。")]
        [Range(0f, 1.5f)]
        public float flinchDistance = 0.45f;

        [Tooltip("のけぞってから戻るまでの秒数。")]
        [Range(0.2f, 3f)]
        public float flinchSeconds = 1.2f;

        [Tooltip("当たったときのカメラの揺れ（ワールド単位）。")]
        [Range(0f, 1.5f)]
        public float whipShake = 0.55f;

        [Tooltip("カメラがボスへ一瞬寄る（寄る量 0 = 寄らない）。")]
        public ZoomPunchSettings whipZoom = new ZoomPunchSettings { zoomAmount = 0.08f, focusTowardSource = 0.35f, attackSeconds = 0.05f, holdSeconds = 0.08f, releaseSeconds = 0.4f };

        [Tooltip("目玉が白く光る秒数（削れた合図。0 = 光らない）。")]
        [Range(0f, 1.5f)]
        public float eyeFlashSeconds = 0.45f;

        [Tooltip("頭の上で星が回る秒数（0 = 出さない）。")]
        [Range(0f, 4f)]
        public float dizzySeconds = 1.7f;

        [Tooltip("当たった音（空なら鳴らさない。ちぎれた音はボスの設定の「綱引きに勝った」で鳴る）。")]
        public FortressEffect whipSound = new FortressEffect { tintWithPlayerColor = false };
    }
}
