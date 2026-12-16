using MS2026.UI.Game;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace MS2026.UI.EditorTools
{
    /// <summary>
    /// HUD の「OVERHEAT」の文字を、灼けた文字（<see cref="HudOverheatText"/>、2026-12-14 見本ページの B）にそろえる。
    /// 雛形（<see cref="UiTemplateFactory"/>）と、今ある Hud.prefab を直すときの両方で使う。
    /// </summary>
    public static class HudOverheatLook
    {
        /// <summary>ほかの掛け声と同じ英語のフォント（Luckiest Guy）。</summary>
        private const string FontGuid = "c38927e5e1ad42fb8135cb66a21f80c1";

        public const int FontSize = 84;
        public const float Tilt = -4f;

        public static void Apply(Text label)
        {
            if (label == null)
            {
                return;
            }

            var font = AssetDatabase.LoadAssetAtPath<Font>(AssetDatabase.GUIDToAssetPath(FontGuid));
            if (font != null)
            {
                label.font = font;
            }

            label.fontStyle = FontStyle.Normal;
            label.fontSize = FontSize;
            label.color = Color.white; // 色は HudOverheatText が付ける（透明度だけ使う）。
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.rectTransform.localEulerAngles = new Vector3(0f, 0f, Tilt);

            // 前の点滅（ずっと繰り返す動き）はやめる。出た瞬間の揺れ（外枠の OnShow）は残す。
            if (label.TryGetComponent<UiElementMotion>(out var motion))
            {
                motion.entries.RemoveAll(e => e != null && e.trigger == UiMotionTrigger.Loop);
                if (motion.entries.Count == 0)
                {
                    Object.DestroyImmediate(motion, true);
                }
            }

            if (!label.TryGetComponent<HudOverheatText>(out _))
            {
                label.gameObject.AddComponent<HudOverheatText>();
            }

            EditorUtility.SetDirty(label.gameObject);
        }
    }
}
