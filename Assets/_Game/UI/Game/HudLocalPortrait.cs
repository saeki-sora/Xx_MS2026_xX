using System;
using UnityEngine;
using UnityEngine.UI;

namespace MS2026.UI.Game
{
    /// <summary>
    /// HUD の左下のパネルの札に、自分が選んだキャラの顔の絵（キャラ選択の「下の丸に出す顔の絵」= CharacterDefinition.icon）を出す。
    /// キャラ選択を通っていない（Game を直接 Play した）ときや、顔の絵が無いときは何も出さない（札の白黒の絵のまま）。
    /// 絵の出どころは <see cref="ChosenIcon"/>（キャラ選択の側が入れる。このアセンブリはキャラ選択を知らないので）。
    /// 2026-12-04: パネルの絵がキャラの絵入り（1P の赤いキャラ固定）から、白黒の枠＋プレイヤーの色に変わったので追加。
    /// </summary>
    [AddComponentMenu("UI Studio/自分のキャラの顔の絵 (HudLocalPortrait)")]
    public sealed class HudLocalPortrait : UiBinding
    {
        /// <summary>その席の人が選んだキャラの顔の絵（選んでいなければ null）。</summary>
        public static Func<int, Sprite> ChosenIcon;

        [Tooltip("顔の絵を出す画像（空なら同じ物の Image）。")]
        public Image target;

        protected override void OnEnable()
        {
            key = FortressUiKeys.LocalPlayer;
            if (target == null)
            {
                target = GetComponent<Image>();
            }

            base.OnEnable();
        }

        protected override void OnValidate()
        {
            key = FortressUiKeys.LocalPlayer;
            base.OnValidate();
        }

        protected override void Apply(UiValue value)
        {
            if (target == null)
            {
                return;
            }

            var player = Mathf.RoundToInt(value.AsNumber);
            var sprite = Application.isPlaying && player >= 0 ? ChosenIcon?.Invoke(player) : null;
            target.sprite = sprite;
            target.enabled = sprite != null;
        }
    }
}
