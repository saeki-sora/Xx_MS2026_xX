using System;

namespace MS2026.CharacterSelect
{
    /// <summary>
    /// キャラを選ばなかった席（参加していない・決めていない）に、だれも選んでいないキャラを配る（2026-12-16 ユーザー依頼）。
    /// 1人で遊ぶときや、ほかの人がキャラを選ばなかったときも、ステージの砲台がキャラの絵（新しい見た目）になり、色・HUD の顔もそろうように。
    /// （CPU のキャラは「残りのキャラを自動で」というユーザー決定 2026-11-15 と同じ考え方。）
    /// ・選んだ席はそのまま。空いた席には、まだだれも使っていないキャラのうち、その席にいちばん近い（distance が小さい）キャラ。
    ///   近さはふつう「席の色とキャラの色の近さ」（P3 が空いていて緑のキャラが残っていれば緑）。
    /// ・キャラが足りなければ、同じキャラをもう一度使う（席は空けない）。
    /// どのPCでも同じ結果になる（乱数を使わない）ので、ネット対戦でも通信は要らない。
    /// </summary>
    public static class LeftoverCharacters
    {
        /// <param name="chosen">各席のキャラの番号（選んでいない席は -1）。書き換えない。</param>
        /// <param name="characterCount">キャラの数。</param>
        /// <param name="distance">(席, キャラ) の遠さ。小さいほどその席に合う。</param>
        /// <returns>空いた席を埋めた、各席のキャラの番号（キャラが1人もいなければ -1 のまま）。</returns>
        public static int[] Fill(int[] chosen, int characterCount, Func<int, int, float> distance)
        {
            var result = chosen != null ? (int[])chosen.Clone() : Array.Empty<int>();
            if (characterCount <= 0)
            {
                return result;
            }

            var used = new int[characterCount];
            foreach (var character in result)
            {
                if (character >= 0 && character < characterCount)
                {
                    used[character]++;
                }
            }

            for (var seat = 0; seat < result.Length; seat++)
            {
                if (result[seat] >= 0 && result[seat] < characterCount)
                {
                    continue;
                }

                // いちばん使われていないキャラの中から、いちばん近いキャラ（同じなら番号の小さい方）。
                var best = -1;
                var bestUsed = int.MaxValue;
                var bestDistance = float.MaxValue;
                for (var character = 0; character < characterCount; character++)
                {
                    var d = distance != null ? distance(seat, character) : 0f;
                    if (used[character] < bestUsed || (used[character] == bestUsed && d < bestDistance))
                    {
                        best = character;
                        bestUsed = used[character];
                        bestDistance = d;
                    }
                }

                result[seat] = best;
                used[best]++;
            }

            return result;
        }
    }
}
