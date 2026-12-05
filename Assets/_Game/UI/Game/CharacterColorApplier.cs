using UnityEngine;

namespace MS2026.UI.Game
{
    /// <summary>
    /// プレイヤーの色（キャラ選択で選んだキャラの色。選んでいなければ席の色）を、同じ物の <see cref="UIOverlayTint"/> に渡す。
    /// 色の出どころはゲーム共通の <c>FortressColors.PlayerColor(番号)</c>（レーザー・HUD の番号・リザルトの札と同じ色）。
    /// HUD の値の掲示板（local.color / other.K.color / player.N.color）から受け取るので、Play しなくても UIスタジオのサンプル値で色を確かめられる。
    /// ・「誰の色か」を選ぶだけ。自分のパネルなら「自分」、ほかの人の欄なら「ほかの人 1〜3」。
    /// ・プログラムから番号で決めたいときは <see cref="SetCharacterIndex"/>（0〜3）。
    /// （チームの共有資料「キャラクターカラーのUI反映」の CharacterColorApplier と同じ名前。資料の CharacterColorManager の役は FortressColors がしている。2026-12-04）
    /// </summary>
    [AddComponentMenu("UI Studio/プレイヤーの色を乗せる (CharacterColorApplier)")]
    public sealed class CharacterColorApplier : UiBinding
    {
        /// <summary>誰の色を使うか。</summary>
        public enum Source
        {
            [InspectorName("自分（このPCのプレイヤー）")] Local,
            [InspectorName("ほかの人 1")] Other1,
            [InspectorName("ほかの人 2")] Other2,
            [InspectorName("ほかの人 3")] Other3,
            [InspectorName("番号で決める（下の番号）")] Index
        }

        [Tooltip("誰の色を使うか。上の「見る値の名前」はこれで自動で決まる（手で変えなくてよい）。")]
        public Source source = Source.Local;

        [Tooltip("「番号で決める」のときのプレイヤー番号（0 = 1P 〜 3 = 4P）。")]
        [Range(0, 3)]
        public int characterIndex;

        [Tooltip("色を乗せる部品（空なら同じ物の UIOverlayTint）。")]
        public UIOverlayTint tint;

        /// <summary>番号（0〜3）でプレイヤーを決めて、その人の色にする。</summary>
        public void SetCharacterIndex(int index)
        {
            source = Source.Index;
            characterIndex = Mathf.Clamp(index, 0, 3);
            SyncKey();
            OnValidate();
        }

        /// <summary>その「誰の色か」が載っている HUD の値の名前。</summary>
        public static string KeyFor(Source source, int index)
        {
            return source switch
            {
                Source.Other1 => FortressUiKeys.OtherColor(0),
                Source.Other2 => FortressUiKeys.OtherColor(1),
                Source.Other3 => FortressUiKeys.OtherColor(2),
                Source.Index => FortressUiKeys.PlayerColor(Mathf.Clamp(index, 0, 3)),
                _ => FortressUiKeys.LocalColor
            };
        }

        protected override void OnEnable()
        {
            if (tint == null)
            {
                tint = GetComponent<UIOverlayTint>();
            }

            SyncKey();
            base.OnEnable();
        }

        protected override void OnValidate()
        {
            SyncKey();
            base.OnValidate();
        }

        protected override void Apply(UiValue value)
        {
            if (tint == null || value.Kind != UiValueKind.Color)
            {
                return;
            }

            tint.SetOverlayColor(value.Color);
        }

        private void SyncKey()
        {
            key = KeyFor(source, characterIndex);
        }
    }
}
