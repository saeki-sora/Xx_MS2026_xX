using System;
using UnityEngine;

namespace MS2026.Fortress.Feedback
{
    /// <summary>「ウェーブを守り切った」の1段（コアの減りがこれ以下なら、この言葉と演出）。</summary>
    [Serializable]
    public sealed class WaveGuardRank
    {
        [Tooltip("このウェーブで減ったコアの HP（最大の何割か）がこれ以下なら、この段。0 = 1も減っていない。")]
        [Range(0f, 1f)]
        public float maxDamage01;

        [Tooltip("画面に出す言葉。")]
        public string word = "ノーダメージ！";

        [Tooltip("言葉の色。")]
        public Color color = Color.white;

        [Tooltip("言葉の大きさ。")]
        [Range(20, 220)]
        public int size = 110;

        [Tooltip("画面の縁を光らせる強さ（0 = 光らせない）。")]
        [Range(0f, 1f)]
        public float edgeGlow;

        [Tooltip("鳴らす音。")]
        public FortressEffect sound = new FortressEffect { tintWithPlayerColor = false };
    }

    /// <summary>「ウェーブを守り切った」の設定。Resources/Fortress/Feedback/WaveGuard。</summary>
    [CreateAssetMenu(menuName = "MS2026/演出/ウェーブを守り切った", fileName = "WaveGuard")]
    public sealed class WaveGuardSettings : ScriptableObject
    {
        [Tooltip("使うか。")]
        public bool enabled = true;

        [Tooltip("WAVE CLEAR! が出てから言葉を出すまでの秒数（帯を読んでから出す）。")]
        [Range(0f, 2f)]
        public float delay = 0.55f;

        [Tooltip("言葉を出す画面の位置（左下 0,0 〜 右上 1,1）。WAVE CLEAR! の帯の下。")]
        public Vector2 position = new Vector2(0.5f, 0.42f);

        [Tooltip("言葉の見た目（大きさ・色は段の設定を使う）。")]
        public FeedbackPopupLook text = new FeedbackPopupLook { size = 110, punch = 1.6f, holdSeconds = 1.6f, fadeSeconds = 0.4f, rise = 20f, tilt = -5f };

        [Tooltip("言葉の下に添える減った量の書き方。{0} が減った割合（%）。空なら添えない。ノーダメージの段には添えない。")]
        public string damageFormat = "コア −{0}%";

        [Tooltip("段（コアの減りが少ない順に並べる）。最後の段は「守りきった」全部を受ける。")]
        public WaveGuardRank[] ranks =
        {
            new WaveGuardRank { maxDamage01 = 0f, word = "ノーダメージ！", color = new Color(1f, 0.86f, 0.3f), size = 130, edgeGlow = 0.55f },
            new WaveGuardRank { maxDamage01 = 0.1f, word = "ナイス防衛！", color = new Color(0.55f, 1f, 0.8f), size = 110, edgeGlow = 0f },
            new WaveGuardRank { maxDamage01 = 1f, word = "守りきった！", color = new Color(0.8f, 0.9f, 1f), size = 90, edgeGlow = 0f }
        };

        /// <summary>減ったコアの割合 → 何段目か（-1 = 段が無い）。Unity を使わないのでテストできる。</summary>
        public static int RankIndex(WaveGuardRank[] ranks, float damage01)
        {
            if (ranks == null)
            {
                return -1;
            }

            var found = -1;
            for (var i = 0; i < ranks.Length; i++)
            {
                if (ranks[i] == null || damage01 > ranks[i].maxDamage01 + 1e-4f)
                {
                    continue;
                }

                if (found < 0 || ranks[i].maxDamage01 < ranks[found].maxDamage01)
                {
                    found = i;
                }
            }

            return found;
        }
    }
}
