using MS2026.Fortress.Cameras;
using UnityEngine;

namespace MS2026.Fortress.Feedback
{
    /// <summary>
    /// 「ボスの目玉ブレイク」の設定（2026-12-11 見本ページの A＋E。ユーザー決定: A → E を毎回、4人とも同じ強さ、最後の目玉は少しだけ強く）。
    /// Resources/Fortress/Feedback/BossBreak。大きさ・速さの「体の半径」はボスの半径を 1 とした値。
    /// </summary>
    [CreateAssetMenu(menuName = "MS2026/演出/ボスの部位破壊", fileName = "BossBreak")]
    public sealed class BossBreakSettings : ScriptableObject
    {
        [Tooltip("使うか。")]
        public bool enabled = true;

        [Header("① 止めてひび（A）")]
        [Tooltip("一瞬止める秒数（見た目だけ。裏でゲームは進む）。この間、目玉にひびが入り、白と紫がチカチカする。")]
        [Range(0f, 0.4f)]
        public float stopSeconds = 0.15f;

        [Tooltip("白と紫のチカチカの濃さ（0 = 出さない）。")]
        [Range(0f, 1f)]
        public float flashStrength = 0.8f;

        [Header("② 弾ける（A）")]
        [Tooltip("壊れた所に出す文字。")]
        public string label = "BREAK!";

        [Tooltip("文字の見た目（色は壊した人の色を白に寄せた色になる）。")]
        public FeedbackPopupLook breakText = new FeedbackPopupLook { size = 150, punch = 2.3f, holdSeconds = 0.9f, fadeSeconds = 0.35f, rise = 40f, tilt = -8f };

        [Tooltip("破片の数（白・ピンク・紫・壊した人の色）。")]
        [Range(0, 40)]
        public int shardCount = 16;

        [Tooltip("しぶきの数（壊した人の色）。")]
        [Range(0, 30)]
        public int gooCount = 10;

        [Tooltip("破片・しぶきが飛ぶ速さ（体の半径/秒）。")]
        [Range(0.5f, 10f)]
        public float burstSpeed = 3.9f;

        [Tooltip("3つ目の輪の色（1つ目は壊した人の色、2つ目は白）。透明度の欄が明るさ（1 より大きいと光る）。")]
        public Color ringColor = new Color(0.7f, 0.42f, 1f, 1.8f);

        [Tooltip("カメラの揺れ（ワールド単位。ボス登場の着地は 0.75）。")]
        [Range(0f, 1.5f)]
        public float shake = 0.6f;

        [Tooltip("カメラの傾きの揺れ（度）。")]
        [Range(0f, 5f)]
        public float shakeRoll = 1.6f;

        [Tooltip("揺れの秒数。")]
        [Range(0.05f, 2f)]
        public float shakeSeconds = 0.7f;

        [Tooltip("カメラが目玉へ一瞬寄って戻る（寄る量 0 = 寄らない）。")]
        public ZoomPunchSettings zoom = new ZoomPunchSettings { zoomAmount = 0.14f, focusTowardSource = 0.35f, attackSeconds = 0.06f, holdSeconds = 0.12f, releaseSeconds = 0.5f };

        [Header("③ のけぞり（A）")]
        [Tooltip("ボスが右へ跳ねる距離（体の半径）。見た目だけ。")]
        [Range(0f, 1f)]
        public float flinchDistance = 0.23f;

        [Tooltip("跳ねてから戻るまでの秒数。")]
        [Range(0.2f, 3f)]
        public float flinchSeconds = 0.9f;

        [Tooltip("口を開けている秒数。")]
        [Range(0f, 3f)]
        public float mouthSeconds = 1.2f;

        [Tooltip("残りの目玉をぎゅっとつぶる秒数（0 = つぶらない）。")]
        [Range(0f, 2f)]
        public float winceSeconds = 0.6f;

        [Tooltip("画面の縁を脈打たせる色。")]
        public Color edgeColor = new Color(0.61f, 0.21f, 0.88f, 1f);

        [Tooltip("縁が脈打つ回数（0 = 出さない）。")]
        [Range(0, 5)]
        public int edgePulses = 2;

        [Header("④ 連鎖爆発（E）")]
        [Tooltip("ボスの体で起きる小さな爆発の数（0 = 起きない）。")]
        [Range(0, 12)]
        public int chainCount = 6;

        [Tooltip("弾けてから最初の爆発までの秒数。")]
        [Range(0f, 1f)]
        public float chainDelay = 0.15f;

        [Tooltip("爆発と爆発の間の秒数。")]
        [Range(0.03f, 0.4f)]
        public float chainInterval = 0.1f;

        [Tooltip("爆発のたびにボスが白く光る強さ（0 = 光らない）。")]
        [Range(0f, 1f)]
        public float chainBlink = 0.8f;

        [Tooltip("爆発のたびの小さな揺れ（ワールド単位）。")]
        [Range(0f, 0.6f)]
        public float chainShake = 0.15f;

        [Header("⑤ 怒り（E）")]
        [Tooltip("弾けてから怒り出すまでの秒数。")]
        [Range(0f, 2f)]
        public float rageDelay = 0.8f;

        [Tooltip("怒っている秒数（0 = 怒らない）。")]
        [Range(0f, 3f)]
        public float rageSeconds = 1.3f;

        [Tooltip("怒って染まる色（a = 濃さ）。")]
        public Color rageColor = new Color(1f, 0.13f, 0.25f, 0.45f);

        [Tooltip("怒っている間、画面の縁が脈打つ色。")]
        public Color rageEdgeColor = new Color(1f, 0.19f, 0.38f, 1f);

        [Tooltip("吠える文字（空なら出さない。2026-12-11 ユーザー決定で出さない）。")]
        public string rageLabel = "";

        [Tooltip("吠える文字の見た目。")]
        public FeedbackPopupLook rageText = new FeedbackPopupLook { size = 90, color = new Color(1f, 0.23f, 0.36f, 1f), punch = 1.8f, holdSeconds = 0.9f, fadeSeconds = 0.3f, rise = 18f, tilt = 6f };

        [Tooltip("頭から湯気を吹くか。")]
        public bool steam = true;

        [Header("⑥ 最後の目玉（ALL BREAK。このあとフィナーレ）")]
        [Tooltip("最後の目玉の文字。空なら普段と同じ。")]
        public string lastLabel = "ALL BREAK!!";

        [Tooltip("最後の目玉のとき、止める秒数に足す秒数。")]
        [Range(0f, 0.3f)]
        public float lastExtraStop = 0.08f;

        [Tooltip("最後の目玉のとき、揺れ・寄り・輪の大きさに掛ける倍率。")]
        [Range(1f, 2f)]
        public float lastScale = 1.3f;

        [Header("⑦ ボスへ寄る（最後以外の目玉。次の大技の前）")]
        [Tooltip("弾けた時に、カメラがボスへ少し寄ってから戻る（寄る量 0 = 寄らない）。最後の目玉はフィールドのフィナーレに任せるので寄らない。" +
                 "この瞬間にフィールドの敵は全部消える（ボスの設定の「部位」の clearEnemiesOnPartBreak）。")]
        public ZoomPunchSettings bossFocus = new ZoomPunchSettings { zoomAmount = 0.12f, focusTowardSource = 0.45f, attackSeconds = 0.35f, holdSeconds = 0.9f, releaseSeconds = 0.8f };

        [Header("音")]
        [Tooltip("弾ける音（バキーン）。")]
        public FortressEffect sound = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("連鎖爆発の音（爆発のたびに、少しずつ高さを変えて鳴らす）。")]
        public FortressEffect chainSound = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("吠える音。")]
        public FortressEffect roarSound = new FortressEffect { tintWithPlayerColor = false };
    }
}
