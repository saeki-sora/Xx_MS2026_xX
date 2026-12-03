using System.Collections.Generic;
using System.Linq;
using MS2026.Fortress;
using UnityEditor;
using UnityEngine;

namespace MS2026.Fortress.EditorTools
{
    /// <summary>
    /// 地図ページの左の「敵の札」。このウェーブで使っている種類を先に、残りを下に薄く並べる。
    /// 札を押して地図の湧き位置の丸へ運ぶと、群れが増える（落とすのは <see cref="WaveMapView"/>）。
    /// </summary>
    public sealed class WaveEnemyPalette
    {
        private const float ChipHeight = 20f;

        private GUIStyle _chip;

        public void Draw(Rect area, WaveDefinition wave, WaveMapContext ctx, WaveMapState state)
        {
            _chip ??= new GUIStyle(EditorStyles.label) { fontSize = 11, clipping = TextClipping.Clip };
            var used = new HashSet<EnemyTypeDefinition>(wave.spawnEntries.Where(e => e?.enemyType != null).Select(e => e.enemyType));
            var types = ctx.AllTypes.Where(used.Contains).Concat(ctx.AllTypes.Where(t => !used.Contains(t))).ToList();

            var e = Event.current;
            GUI.Label(new Rect(area.x + 4f, area.y, area.width - 4f, 16f), new GUIContent("敵の札（地図の丸へ運ぶ）", "札を押したまま、地図の湧き位置の丸まで運んで離すと、赤い線の時刻から出る群れが増えます。"), EditorStyles.miniLabel);
            var y = area.y + 18f;
            foreach (var type in types)
            {
                if (y + ChipHeight > area.yMax)
                {
                    break;
                }

                var rect = new Rect(area.x + 2f, y, area.width - 6f, ChipHeight - 2f);
                y += ChipHeight;
                var inUse = used.Contains(type);
                if (e.type == EventType.Repaint)
                {
                    EditorGUI.DrawRect(rect, new Color(1f, 1f, 1f, inUse ? 0.07f : 0.03f));
                    var dot = type.placeholderColor;
                    dot.a = inUse ? 1f : 0.45f;
                    EditorGUI.DrawRect(new Rect(rect.x + 4f, rect.y + 4f, 10f, 10f), dot);
                    var old = GUI.contentColor;
                    GUI.contentColor = inUse ? Color.white : new Color(1f, 1f, 1f, 0.55f);
                    GUI.Label(new Rect(rect.x + 18f, rect.y, rect.width - 18f, rect.height), WaveTimelinePanel.TypeName(type), _chip);
                    GUI.contentColor = old;
                }

                EditorGUIUtility.AddCursorRect(rect, MouseCursor.Pan);
                if (rect.Contains(e.mousePosition))
                {
                    if (e.type == EventType.Repaint)
                    {
                        state.Hover = $"{WaveTimelinePanel.TypeName(type)}（体力 {type.maxHealth:0.##}・速さ {type.moveSpeed:0.#}）。地図の丸へ運ぶと群れが増えます。";
                    }

                    if (e.type == EventType.MouseDown && e.button == 0)
                    {
                        state.DragType = type;
                        state.StartDrag(WaveMapDragKind.NewFromPalette, -1, 0f);
                        e.Use();
                    }
                }
            }
        }
    }
}
