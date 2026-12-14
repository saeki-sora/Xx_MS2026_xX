using MS2026.Fortress;
using MS2026.UI.Game;
using UnityEngine;

namespace MS2026.CharacterSelect
{
    /// <summary>
    /// キャラ選択で選んだキャラの色（<see cref="CharacterDefinition.themeColor"/>）を、ゲーム中のその人の色にする
    /// （レーザー・狙いの線・HUD の番号・リザルトの札など、<see cref="FortressColors.PlayerColor"/> を使う所すべて）。
    /// キャラ選択を通っていない（Game を直接 Play した）ときと、その席の人がいないときは席の色のまま。
    /// HUD に出すキャラの絵（ほかの3人の丸の顔の絵 <see cref="CharacterDefinition.icon"/>、左下の自分の札の立ち絵 <see cref="CharacterDefinition.sprite"/>）も、ここで HUD に渡す（2026-12-04、立ち絵は 2026-12-08）。
    /// </summary>
    internal static class CharacterPlayerColors
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Register()
        {
            FortressColors.ChosenColor = Chosen;
            HudPlayerPortrait.ChosenIcon = ChosenIcon;
            HudPlayerPortrait.ChosenStanding = ChosenStanding;
            MatchResultPresenter.ChosenCharacterIndex = CharacterSelectionResult.GetIndex;
        }

        private static HudPlayerPortrait.StandingArt? ChosenStanding(int playerIndex)
        {
            var character = CharacterSelectionResult.Get(playerIndex);
            if (character == null || character.sprite == null)
            {
                return null;
            }

            return new HudPlayerPortrait.StandingArt { sprite = character.sprite, face = character.hudFace, headHeight = character.hudHeadHeight };
        }

        private static Sprite ChosenIcon(int playerIndex)
        {
            var character = CharacterSelectionResult.Get(playerIndex);
            return character != null ? character.icon : null;
        }

        private static Color? Chosen(int playerIndex)
        {
            var character = CharacterSelectionResult.Get(playerIndex);
            if (character == null)
            {
                return null;
            }

            var color = character.themeColor;
            color.a = 1f;
            return color;
        }
    }
}
