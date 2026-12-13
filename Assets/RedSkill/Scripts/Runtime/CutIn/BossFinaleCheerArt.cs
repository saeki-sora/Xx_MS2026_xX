using MS2026.Fortress;
using UnityEngine;

namespace MS2026.Skills
{
    /// <summary>
    /// ボスのとどめの「4人の勝ちポーズ」（2026-12-13 見本ページの ④ C）に、その席の人のキャラの絵を渡す。
    /// 絵はカットインの設定（<see cref="SkillCutInSettings"/>）の、そのキャラの行の「途中から切り替える絵」（叫ぶ顔）。無ければ最初の絵。
    /// どのキャラかは、その席のスキル欄（<see cref="PlayerSkillSlot"/>）のスキルで決める。
    /// </summary>
    internal static class BossFinaleCheerArt
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            BossFinaleArt.ForPlayer = Find;
        }

        private static BossFinaleArt.Picture? Find(int player)
        {
            var settings = SkillCutIn.Settings;
            var slot = PlayerSkillSlot.Find(player);
            if (settings == null || slot == null || slot.Skill == null)
            {
                return null;
            }

            var entry = settings.Find(slot.Skill);
            if (entry == null)
            {
                return null;
            }

            var sprite = entry.laterPicture != null ? entry.laterPicture : entry.picture;
            if (sprite == null)
            {
                return null;
            }

            return new BossFinaleArt.Picture { sprite = sprite, face = entry.face, faceScale = entry.faceScale };
        }
    }
}
