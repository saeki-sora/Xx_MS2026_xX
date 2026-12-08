using System;
using UnityEngine;
using UnityEngine.UI;

namespace MS2026.UI.Game
{
    /// <summary>
    /// HUD に、そのプレイヤーが選んだキャラの絵を出す。
    /// ・<see cref="Art.Icon"/>: 顔の絵（キャラ選択の「下の丸に出す顔の絵」= CharacterDefinition.icon）。左のほかの3人の丸で使う。
    /// ・<see cref="Art.Standing"/>: 立ち絵（CharacterDefinition.sprite）の顔のあたりを大きく写す。左下の自分の札で使う。
    ///   顔の位置と大きさはキャラごとの CharacterDefinition.hudFace / hudHeadHeight。絵の下や横は、親のマスク（札の形）で切る。
    /// キャラ選択を通っていない（Game を直接 Play した）ときや、その人がキャラを選んでいないときは、
    /// 席ごとの絵（P1 赤・P2 青・P3 緑・P4 黄。席の色 FortressColors.SeatColor と同じ並び）を出す。
    /// 絵の出どころは <see cref="ChosenIcon"/> / <see cref="ChosenStanding"/>（キャラ選択の側が入れる。このアセンブリはキャラ選択を知らないので）。
    /// 2026-12-04: パネルの絵がキャラの絵入り（1P の赤いキャラ固定）から、白黒の枠＋プレイヤーの色に変わったので追加（そのときの名前は HudLocalPortrait）。
    /// 2026-12-08: 直接 Play すると顔が消えたので席ごとの絵を足し、ほかの3人にも使えるようにした。自分の札は立ち絵に（ユーザー依頼）。
    /// </summary>
    [AddComponentMenu("UI Studio/プレイヤーのキャラの絵 (HudPlayerPortrait)")]
    public sealed class HudPlayerPortrait : UiBinding
    {
        public enum Source
        {
            Local,
            Other1,
            Other2,
            Other3
        }

        public enum Art
        {
            [InspectorName("顔の絵")] Icon,
            [InspectorName("立ち絵（顔のあたりを写す）")] Standing
        }

        /// <summary>立ち絵と、その中の顔の位置。</summary>
        [Serializable]
        public struct StandingArt
        {
            public Sprite sprite;

            [Tooltip("顔の真ん中（絵の中の割合。x = 左から、y = 上から）。")]
            public Vector2 face;

            [Tooltip("頭の高さ（絵の高さに対する割合）。")]
            public float headHeight;
        }

        /// <summary>その席の人が選んだキャラの顔の絵（選んでいなければ null）。</summary>
        public static Func<int, Sprite> ChosenIcon;

        /// <summary>その席の人が選んだキャラの立ち絵（選んでいなければ null）。</summary>
        public static Func<int, StandingArt?> ChosenStanding;

        [Tooltip("誰の絵を出すか（自分／ほかの人の1〜3人目）。")]
        public Source source = Source.Local;

        [Tooltip("どの絵を出すか。")]
        public Art art = Art.Icon;

        [Tooltip("絵を出す画像（空なら同じ物の Image）。立ち絵のときは、マスクの子の画像にする。")]
        public Image target;

        [Tooltip("キャラを選んでいないときに出す、席ごとの顔の絵（P1〜P4 の順）。")]
        public Sprite[] seatIcons = new Sprite[4];

        [Tooltip("キャラを選んでいないときに出す、席ごとの立ち絵（P1〜P4 の順）。")]
        public StandingArt[] seatStanding = new StandingArt[4];

        [Tooltip("立ち絵のとき: 顔の真ん中を置く場所（この物の中央からのずれ、px）。")]
        public Vector2 faceAnchor;

        [Tooltip("立ち絵のとき: 頭の高さ（px）。")]
        [Min(1f)]
        public float headSize = 150f;

        protected override void OnEnable()
        {
            key = KeyFor(source);
            if (target == null)
            {
                target = GetComponent<Image>();
            }

            base.OnEnable();
        }

        protected override void OnValidate()
        {
            key = KeyFor(source);
            base.OnValidate();
        }

        public static string KeyFor(Source source)
        {
            return source == Source.Local ? FortressUiKeys.LocalPlayer : FortressUiKeys.OtherPlayer((int)source - 1);
        }

        protected override void Apply(UiValue value)
        {
            if (target == null)
            {
                return;
            }

            var player = Mathf.RoundToInt(value.AsNumber);
            if (art == Art.Standing)
            {
                ApplyStanding(player);
                return;
            }

            var sprite = Application.isPlaying && player >= 0 ? ChosenIcon?.Invoke(player) : null;
            if (sprite == null && seatIcons != null && player >= 0 && player < seatIcons.Length)
            {
                sprite = seatIcons[player];
            }

            target.sprite = sprite;
            target.enabled = sprite != null;
        }

        private void ApplyStanding(int player)
        {
            var chosen = Application.isPlaying && player >= 0 ? ChosenStanding?.Invoke(player) : null;
            var standing = chosen ?? (seatStanding != null && player >= 0 && player < seatStanding.Length ? seatStanding[player] : default);
            var sprite = standing.sprite;
            target.sprite = sprite;
            target.enabled = sprite != null;
            if (sprite == null)
            {
                return;
            }

            // 顔の真ん中を軸にして、頭の高さが headSize になる大きさで、faceAnchor に置く。
            var size = sprite.rect.size;
            var scale = headSize / (Mathf.Max(0.02f, standing.headHeight) * size.y);
            var rect = target.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(standing.face.x, 1f - standing.face.y);
            rect.sizeDelta = size * scale;
            rect.anchoredPosition = faceAnchor;
            target.preserveAspect = false;
        }
    }
}
