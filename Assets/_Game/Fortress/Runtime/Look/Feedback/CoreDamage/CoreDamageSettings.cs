using UnityEngine;

namespace MS2026.Fortress.Feedback
{
    /// <summary>「コアにダメージ」（見本ページの E = A 歯が痛がる ＋ B HPバーがやられる ＋ C 画面の縁が赤く脈打つ）の設定。Resources/Fortress/Feedback/CoreDamage。</summary>
    [CreateAssetMenu(menuName = "MS2026/演出/コアにダメージ", fileName = "CoreDamage")]
    public sealed class CoreDamageSettings : ScriptableObject
    {
        [Tooltip("使うか。")]
        public bool enabled = true;

        [Tooltip("ON なら、今までのダメージの演出（コアの「ダメージ」欄のガラス片とパリーン・カメラの「コア被弾」の揺れ）を止めて、この演出だけにする。" +
                 "コアが壊れた時・ピンチ・回復の演出、HP が減るほど画面が赤くなる見た目はそのまま。")]
        public bool replaceOldEffect = true;

        [Tooltip("一度にこれ以上（最大HPの割合）減ったら「大きいダメージ」（ボスの弾など）。一瞬止める・フラッシュ・低いドン・強い揺れになる。")]
        [Range(0.01f, 0.5f)]
        public float bigDamage01 = 0.06f;

        [Tooltip("小さいダメージの演出を出す最短の間隔（秒）。菌がかじり続けても、うるさくならないように。大きいダメージは間隔に関係なく出る。")]
        [Range(0.05f, 1f)]
        public float interval = 0.25f;

        [Header("A 歯が痛がる")]
        [Tooltip("歯がギュッと潰れる強さ（0 = 潰れない）。遠いカメラでも見えるように大げさに。")]
        [Range(0f, 0.6f)]
        public float squash = 0.28f;

        [Tooltip("大きいダメージの時の潰れる強さ。")]
        [Range(0f, 0.8f)]
        public float squashBig = 0.4f;

        [Tooltip("潰れて戻るまでの秒数。")]
        [Range(0.1f, 1f)]
        public float squashSeconds = 0.4f;

        [Tooltip("歯が赤く点滅する色。")]
        public Color painColor = new Color(1f, 0.25f, 0.2f, 1f);

        [Tooltip("赤く点滅する濃さ（0 = 点滅しない）。")]
        [Range(0f, 1f)]
        public float painStrength = 0.85f;

        [Tooltip("赤く点滅する回数。")]
        [Range(1, 4)]
        public int painBlinks = 2;

        [Tooltip("1回の赤（と次の白）の秒数。")]
        [Range(0.03f, 0.2f)]
        public float painBlinkSeconds = 0.075f;

        [Tooltip("歯の右上に出す痛みのマーク（ムカッの形）と、左に出す汗。")]
        public bool showMarks = true;

        [Tooltip("マークの大きさ（画面のピクセル。1920×1080 のとき）。")]
        [Range(20f, 200f)]
        public float markSize = 78f;

        [Tooltip("痛みのマークの位置（歯から画面のピクセルで）。")]
        public Vector2 markOffset = new Vector2(70f, 120f);

        [Tooltip("汗の位置（歯から画面のピクセルで）。")]
        public Vector2 sweatOffset = new Vector2(-80f, 100f);

        [Tooltip("マークが出ている秒数。")]
        [Range(0.2f, 2f)]
        public float markSeconds = 0.7f;

        [Header("B HPバーがやられる（上の HUD のコアのバー）")]
        [Tooltip("減った分が白く見えている秒数（そのあと赤に変わる）。")]
        [Range(0f, 0.5f)]
        public float barWhiteSeconds = 0.12f;

        [Tooltip("減った分（赤）が残っている秒数。最後のダメージからこの秒数たつと、遅れて減り始める。")]
        [Range(0f, 2f)]
        public float barLagSeconds = 0.45f;

        [Tooltip("遅れて減る速さ（1秒に、残りの何倍ぶん近づくか）。")]
        [Range(1f, 20f)]
        public float barLagSpeed = 6f;

        [Tooltip("減った分の赤。")]
        public Color barLostColor = new Color(1f, 0.23f, 0.19f, 1f);

        [Tooltip("バーが揺れる幅（ピクセル）。大きいダメージはこの倍。")]
        [Range(0f, 30f)]
        public float barShakePixels = 6f;

        [Tooltip("減った量の数字の書き方。{0} が減った割合（%）。空なら出さない。")]
        public string barNumberFormat = "-{0}%";

        [Tooltip("数字の大きさ（小さいダメージ / 大きいダメージ）。")]
        public Vector2 barNumberSize = new Vector2(30f, 46f);

        [Header("C 画面の縁が赤く脈打つ")]
        [Tooltip("縁の色。")]
        public Color edgeColor = new Color(0.9f, 0.12f, 0.08f, 1f);

        [Tooltip("小さいダメージの縁の強さ（続くと目が疲れるので弱め）。")]
        [Range(0f, 1f)]
        public float edgeSmall = 0.35f;

        [Tooltip("大きいダメージの縁の強さ。")]
        [Range(0f, 1f)]
        public float edgeBig = 1f;

        [Tooltip("縁が引くまでの秒数。")]
        [Range(0.1f, 2f)]
        public float edgeSeconds = 0.5f;

        [Tooltip("小さいダメージの揺れ（ワールド単位）。")]
        [Range(0f, 0.3f)]
        public float shakeSmall = 0.05f;

        [Tooltip("大きいダメージの揺れ（ワールド単位）。")]
        [Range(0f, 0.8f)]
        public float shakeBig = 0.3f;

        [Header("大きいダメージだけ")]
        [Tooltip("一瞬止める秒数（見た目だけ）。")]
        [Range(0f, 0.25f)]
        public float hitStop = 0.1f;

        [Tooltip("フラッシュの強さ（白と赤黒を交互）。")]
        [Range(0f, 1f)]
        public float flash = 0.5f;

        [Tooltip("フラッシュの暗い方の色。")]
        public Color flashDark = new Color(0.35f, 0f, 0.02f, 1f);

        [Header("音")]
        [Tooltip("ズキッ＋ビシッ（ダメージのたび。間隔は上の「間隔」）。")]
        public FortressEffect sound = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("大きいダメージの時の低いドン（ズキッの代わりに鳴る）。")]
        public FortressEffect bigSound = new FortressEffect { tintWithPlayerColor = false };

        /// <summary>一度に減った割合が「大きいダメージ」か。</summary>
        public static bool IsBig(float drop01, float bigDamage01) => drop01 >= bigDamage01 && drop01 > 0f;

        /// <summary>
        /// 潰れて戻る形（0〜1 の時間 → 横に広がる量）。最初にギュッと潰れ、ぷるんと2回ほど揺れて戻る。
        /// 横 = 1 + 値、縦 = 1 − 値 にして使う。Unity を使わないのでテストできる。
        /// </summary>
        public static float SquashAt(float t01, float amount)
        {
            if (t01 <= 0f || t01 >= 1f || amount <= 0f)
            {
                return 0f;
            }

            return Mathf.Sin(t01 * Mathf.PI * 2.2f) * Mathf.Exp(-t01 * 4f) * amount;
        }

        /// <summary>赤い点滅の今の濃さ（0〜1）。赤・白（元の色）を交互に <paramref name="blinks"/> 回。</summary>
        public static float PainAt(float seconds, int blinks, float blinkSeconds)
        {
            if (seconds < 0f || blinkSeconds <= 0f || seconds >= blinks * 2 * blinkSeconds)
            {
                return 0f;
            }

            return Mathf.FloorToInt(seconds / blinkSeconds) % 2 == 0 ? 1f : 0f;
        }
    }
}
