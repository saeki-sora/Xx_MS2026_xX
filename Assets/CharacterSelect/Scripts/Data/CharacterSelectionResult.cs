using UnityEngine;

namespace MS2026.CharacterSelect
{
    /// <summary>
    /// キャラクター選択の結果（P1〜P4 がどのキャラを選んだか）。選択画面が終わるときに入り、ゲームのシーンから読める。
    /// 例: <c>var chara = CharacterSelectionResult.Get(playerIndex);</c>（選んでいなければ null）。
    /// ネット対戦では各PCが、ホストから届いた結果を自分で入れる。
    /// </summary>
    public static class CharacterSelectionResult
    {
        private static readonly CharacterDefinition[] Chosen = new CharacterDefinition[CharacterSelectBoard.SeatCount];
        private static readonly int[] ChosenIndex = { -1, -1, -1, -1 };

        /// <summary>選択画面を通ってきたか（このシーンだけで遊んでいるときは false）。</summary>
        public static bool HasResult { get; private set; }

        /// <summary>その席（P1〜P4 = 0〜3）が選んだキャラ（選んでいない・参加していない・結果が無いときは null）。</summary>
        public static CharacterDefinition Get(int playerIndex)
        {
            return playerIndex >= 0 && playerIndex < Chosen.Length ? Chosen[playerIndex] : null;
        }

        /// <summary>その席が選んだキャラの、キャラの並び（キャラ選択の画面の左から。0 = 1番目）での番号。分からなければ -1。</summary>
        public static int GetIndex(int playerIndex)
        {
            return playerIndex >= 0 && playerIndex < ChosenIndex.Length ? ChosenIndex[playerIndex] : -1;
        }

        /// <param name="indices">各席が選んだキャラの並びでの番号（無ければ -1 のまま）。</param>
        public static void Store(CharacterDefinition[] chosen, int[] indices = null)
        {
            for (var i = 0; i < Chosen.Length; i++)
            {
                Chosen[i] = chosen != null && i < chosen.Length ? chosen[i] : null;
                ChosenIndex[i] = Chosen[i] != null && indices != null && i < indices.Length ? indices[i] : -1;
            }

            HasResult = true;
        }

        public static void Clear()
        {
            for (var i = 0; i < Chosen.Length; i++)
            {
                Chosen[i] = null;
                ChosenIndex[i] = -1;
            }

            HasResult = false;
        }

        // 「ドメインの再読み込みなしで再生」の設定でも、再生のたびに前回の結果が残らないようにする。
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay() => Clear();
    }
}
