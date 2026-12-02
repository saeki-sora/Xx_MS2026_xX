using MS2026.Fortress;
using UnityEditor;
using UnityEngine;

namespace MS2026.Fortress.EditorTools
{
    /// <summary>運んでいる札の絵と、札を落としたときに作る群れの既定値。</summary>
    public static class WaveMapDrag
    {
        /// <summary>この体力以上の種類（ボス級）は、落としたとき 1体・0秒にする。</summary>
        public const float BigEnemyHealth = 100f;

        private static GUIStyle _ghost;

        /// <summary>札を落として作る群れ（数 20・4秒かけて。ボス級は 1体）。</summary>
        public static EnemySpawnEntry NewEntry(EnemyTypeDefinition type, string spawnId, float time)
        {
            var big = type != null && type.maxHealth >= BigEnemyHealth;
            return new EnemySpawnEntry
            {
                triggerTime = Mathf.Max(0f, time),
                spawnPointId = spawnId,
                enemyType = type,
                count = big ? 1 : 20,
                timing = EnemySpawnTiming.Duration,
                durationSeconds = big ? 0f : 4f,
            };
        }

        /// <summary>運んでいる札をマウスの所に描く（ページの一番最後に呼ぶ）。</summary>
        public static void DrawGhost(WaveMapState state, WaveEntriesTarget target)
        {
            if (Event.current.type != EventType.Repaint || !state.DragMoved)
            {
                return;
            }

            EnemyTypeDefinition type;
            string text;
            if (state.DragKind == WaveMapDragKind.NewFromPalette)
            {
                type = state.DragType;
                text = WaveTimelinePanel.TypeName(type);
            }
            else if (state.DragKind == WaveMapDragKind.MoveGroupOnMap && state.DragIndex >= 0 && state.DragIndex < target.List.Count)
            {
                var entry = target.List[state.DragIndex];
                type = entry?.enemyType;
                text = $"{WaveTimelinePanel.TypeName(type)} ×{entry?.count}";
            }
            else
            {
                return;
            }

            _ghost ??= new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.black } };
            var size = _ghost.CalcSize(new GUIContent(text)) + new Vector2(12f, 2f);
            var mouse = Event.current.mousePosition;
            var rect = new Rect(mouse.x - size.x * 0.5f, mouse.y - size.y - 10f, size.x, size.y);
            var color = type != null ? type.placeholderColor : Color.gray;
            color.a = 0.95f;
            EditorGUI.DrawRect(rect, color);
            GUI.Label(rect, text, _ghost);
        }
    }
}
