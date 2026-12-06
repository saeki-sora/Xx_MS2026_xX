using System;
using UnityEngine;

namespace MS2026.Fortress.Feedback
{
    /// <summary>「スキルで大量撃破」の1段（倒した数がこれ以上なら、この言葉と演出）。</summary>
    [Serializable]
    public sealed class SkillComboGrade
    {
        [Tooltip("スキル1回でこの数以上倒したら、この段になる。")]
        [Min(1)]
        public int minKills = 10;

        [Tooltip("画面に出す言葉。")]
        public string word = "NICE!";

        [Tooltip("言葉の色。")]
        public Color color = Color.white;

        [Tooltip("言葉の大きさ。")]
        [Range(20, 220)]
        public int size = 110;

        [Tooltip("一瞬止める秒数（0 = 止めない）。")]
        [Range(0f, 0.2f)]
        public float hitStop;

        [Tooltip("画面を光らせる強さ（0 = 光らせない）。")]
        [Range(0f, 1f)]
        public float flash;

        [Tooltip("カメラの揺れ（ワールド単位。0 = 揺らさない）。")]
        [Range(0f, 0.6f)]
        public float shake;

        [Tooltip("決まりの音の高さ（1 = そのまま）。段が上がるほど高くする。")]
        [Range(0.5f, 2f)]
        public float pitch = 1f;
    }

    /// <summary>「スキルで大量撃破」の設定。Resources/Fortress/Feedback/SkillCombo。</summary>
    [CreateAssetMenu(menuName = "MS2026/演出/スキルで大量撃破", fileName = "SkillCombo")]
    public sealed class SkillComboSettings : ScriptableObject
    {
        [Tooltip("使うか。")]
        public bool enabled = true;

        [Header("撃っている間の数（自分のスキルだけ）")]
        [Tooltip("この数を倒したら、砲台の上に数を出し始める。")]
        [Min(1)]
        public int showFrom = 3;

        [Tooltip("数の書き方。{0} が倒した数。")]
        public string countFormat = "{0} COMBO!";

        [Tooltip("数の見た目（色はプレイヤー色になる）。")]
        public FeedbackPopupLook countText = new FeedbackPopupLook { size = 64, punch = 1.35f, holdSeconds = 0.5f, fadeSeconds = 0.35f, rise = 24f, tilt = -4f };

        [Tooltip("数を出す高さ（砲台から画面のピクセルで上へ）。")]
        public float countHeight = 150f;

        [Tooltip("1体倒すたびに鳴らす音（カチッ）。倒すほど高くなる。")]
        public FortressEffect countSound = new FortressEffect { tintWithPlayerColor = false };

        [Tooltip("カチッが1体ごとに上がる高さ（半音）。")]
        [Range(0f, 2f)]
        public float countSemitonesPerKill = 0.5f;

        [Tooltip("カチッの一番高い所（半音）。")]
        [Range(0f, 24f)]
        public float countMaxSemitones = 12f;

        [Tooltip("カチッを鳴らす間隔の最短（秒）。一度にたくさん倒しても鳴りすぎない。")]
        [Range(0.02f, 0.3f)]
        public float countSoundInterval = 0.06f;

        [Header("撃ち終わった時")]
        [Tooltip("撃ち終わってから、遅れて届く撃破を待つ秒数（ネット対戦で数が少し遅れて届くため）。")]
        [Range(0f, 1.5f)]
        public float settleSeconds = 0.4f;

        [Tooltip("1回の溜めで何回か撃てるスキル（青など）の、次を撃つまで待つ秒数。この間に撃てば1回分として数え続ける。")]
        [Range(0f, 10f)]
        public float followUpSeconds = 4f;

        [Tooltip("段（少ない順に並べる）。一番上の段にも届かなければ、言葉は出さずに数が消えるだけ。")]
        public SkillComboGrade[] grades =
        {
            new SkillComboGrade { minKills = 10, word = "NICE!", color = new Color(0.55f, 1f, 0.75f), size = 100, hitStop = 0f, flash = 0f, shake = 0f, pitch = 1f },
            new SkillComboGrade { minKills = 30, word = "GREAT!", color = new Color(1f, 0.85f, 0.3f), size = 130, hitStop = 0.05f, flash = 0f, shake = 0.12f, pitch = 1.12f },
            new SkillComboGrade { minKills = 60, word = "AWESOME!!", color = new Color(1f, 0.5f, 0.85f), size = 160, hitStop = 0.08f, flash = 0.45f, shake = 0.22f, pitch = 1.26f }
        };

        [Tooltip("言葉の下に添える数の書き方。{0} が倒した数。空なら添えない。")]
        public string resultFormat = "{0} KILLS";

        [Tooltip("言葉の見た目（大きさ・色は段の設定を使う）。")]
        public FeedbackPopupLook resultText = new FeedbackPopupLook { size = 110, punch = 1.7f, holdSeconds = 1.2f, fadeSeconds = 0.4f, rise = 30f, tilt = -6f };

        [Tooltip("言葉を出す画面の位置（左下 0,0 〜 右上 1,1）。")]
        public Vector2 resultPosition = new Vector2(0.5f, 0.66f);

        [Tooltip("言葉と一緒に鳴らす音。空なら鳴らさない（2026-12-06 ユーザー判断で空。仮の音も自動では入れない）。入れると段の「音の高さ」で高さが変わる。")]
        public FortressEffect resultSound = new FortressEffect { tintWithPlayerColor = false };

        [Header("ほかの人のスキル")]
        [Tooltip("ほかの人が一番下の段以上を倒したとき、その人の砲台の上に小さく数を出す。")]
        public bool showOthers = true;

        [Tooltip("ほかの人の数の見た目（色はその人の色になる）。")]
        public FeedbackPopupLook otherText = new FeedbackPopupLook { size = 40, punch = 1.3f, holdSeconds = 0.9f, fadeSeconds = 0.3f, rise = 24f, tilt = -4f };

        /// <summary>倒した数 → 何段目か（-1 = どの段にも届かない）。Unity を使わないのでテストできる。</summary>
        public static int GradeIndex(SkillComboGrade[] grades, int kills)
        {
            var found = -1;
            if (grades == null)
            {
                return found;
            }

            for (var i = 0; i < grades.Length; i++)
            {
                if (grades[i] != null && kills >= grades[i].minKills && (found < 0 || grades[i].minKills >= grades[found].minKills))
                {
                    found = i;
                }
            }

            return found;
        }

        /// <summary>カチッの音の高さ（倒した数が増えるほど高い）。</summary>
        public static float CountPitch(int kills, float semitonesPerKill, float maxSemitones)
        {
            var semis = Mathf.Clamp(Mathf.Max(0, kills - 1) * semitonesPerKill, 0f, maxSemitones);
            return Mathf.Pow(2f, semis / 12f);
        }
    }
}
