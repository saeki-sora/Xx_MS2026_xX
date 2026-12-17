using UnityEngine;

namespace MS2026.Fortress.Feedback
{
    /// <summary>
    /// 「舌でコアを引っぱられている間（綱引き）」の競り合いの演出の設定（2026-12-17 見本ページで A〜D 全部入りにユーザー決定）。
    /// Resources/Fortress/Feedback/BossTugStruggle。大きさ・速さの「体の半径」はボスの半径を 1 とした値。
    /// </summary>
    [CreateAssetMenu(menuName = "MS2026/演出/ボスの綱引きの競り合い", fileName = "BossTugStruggle")]
    public sealed class BossTugStruggleSettings : ScriptableObject
    {
        [Tooltip("使うか。切ると今までの綱引きの見た目だけに戻る（HUD も隠さない）。")]
        public bool enabled = true;

        [Header("HUD を隠す")]
        [Tooltip("綱引きの間、コアの体力バー以外の HUD（WAVE の札・倒した数・1P の札・ほかの人の段など）を隠す。綱引きが終わるとすぐ戻る。")]
        public bool hideHud = true;

        [Tooltip("隠す・戻すときのフェードの秒数。")]
        [Range(0.05f, 1f)]
        public float hudFadeSeconds = 0.4f;

        [Header("A 舌の上でぶつかり合う")]
        [Tooltip("押し合いの境目の光の玉と火花を出すか。")]
        public bool clash = true;

        [Tooltip("光の玉の大きさ（体の半径）。")]
        [Range(0.1f, 1.5f)]
        public float clashSize = 0.55f;

        [Tooltip("火花を出す間隔（秒）。")]
        [Range(0.02f, 0.3f)]
        public float sparkInterval = 0.06f;

        [Tooltip("火花の速さ（体の半径/秒）。")]
        [Range(0.5f, 10f)]
        public float sparkSpeed = 3.2f;

        [Tooltip("舌のプレイヤー側を4色、ボス側を紫にうっすら染める濃さ（0 = 染めない）。")]
        [Range(0f, 1f)]
        public float tongueTint = 0.45f;

        [Tooltip("舌とコアの小きざみの揺れ（0 = 揺れない）。")]
        [Range(0f, 1f)]
        public float tongueShake = 0.8f;

        [Header("B カメラで競り合う")]
        [Tooltip("上下の黒い帯の高さ（1080 の画面での px。0 = 出さない）。")]
        [Range(0f, 160f)]
        public float letterbox = 92f;

        [Tooltip("カメラが寄る量（0.04 = 4%。0 = 寄らない）。")]
        [Range(0f, 0.15f)]
        public float zoomIn = 0.04f;

        [Tooltip("寄りきるまでの秒数。")]
        [Range(0.2f, 6f)]
        public float zoomSeconds = 3f;

        [Tooltip("勝っている側へカメラが横に寄る量（画面の高さの半分を 1 とした割合）。")]
        [Range(0f, 0.15f)]
        public float lean = 0.045f;

        [Tooltip("勝っている側へカメラが傾く角度（度）。")]
        [Range(0f, 3f)]
        public float roll = 0.7f;

        [Tooltip("押しているとき左の端が光る、押されているとき右の端から紫のもやが迫る濃さ。")]
        [Range(0f, 1f)]
        public float edgeGlow = 0.6f;

        [Header("C ゲージを主役に")]
        [Tooltip("綱引きの間、ゲージを大きくする倍率（1 = 今のまま）。")]
        [Range(1f, 1.8f)]
        public float gaugeScale = 1.3f;

        [Tooltip("押し合いの境目の火花・≫ の流れ・押し合いが動いたときのゲージの揺れを出すか。")]
        public bool gaugeFx = true;

        [Header("D ピンチでドキドキ")]
        [Tooltip("押されるほど画面のふちが赤く脈打つ濃さ（0 = 出さない）。")]
        [Range(0f, 1f)]
        public float heartbeat = 0.75f;

        [Tooltip("脈の間隔（秒）。押されていないとき → いちばん押されたとき。")]
        public Vector2 heartbeatPeriod = new Vector2(0.95f, 0.5f);

        [Tooltip("脈打つときの色。")]
        public Color heartbeatColor = new Color(0.92f, 0.1f, 0.12f, 1f);

        [Tooltip("どれだけ押されたら脈打ち始めるか（ゲージ −1〜0 のうち、0.15 = 少し押されたら）。")]
        [Range(0f, 0.8f)]
        public float heartbeatFrom = 0.15f;

        [Tooltip("押されている間、HUD のコアの体力バーが赤く光って震えるか。")]
        public bool coreBarPinch = true;

        [Tooltip("押されていたのを押し返したとき、画面のふちを4色で光らせる。")]
        public bool comebackFlash = true;

        [Tooltip("残りがこの秒数を切ったら、大きな黄色い秒数を出す（0 = 出さない）。")]
        [Range(0, 5)]
        public int bigCountdownFrom = 3;

        [Tooltip("脈打つときの音（空なら鳴らさない）。")]
        public FortressEffect heartbeatSound = new FortressEffect { tintWithPlayerColor = false };
    }
}
