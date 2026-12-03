using MS2026.Fortress;
using UnityEditor;
using UnityEngine;

namespace MS2026.Fortress.EditorTools
{
    /// <summary>
    /// 地図ページの「選んだ群れ」のつまみ。湧き位置（小さな方位盤）・敵の種類・数・かける秒数・出始める時刻と、
    /// 向かいにも・十字に・消す のボタン。何も選んでいなければ案内だけ。
    /// 位置は自分で決めて描く（GUILayout.BeginArea はスクロールの中でずれるため使わない）。
    /// </summary>
    public sealed class WaveGroupInspector
    {
        private const float CompassSize = 96f;
        private const float Line = 18f;

        /// <summary>中身に要る高さ（敵の種類の数で変わる）。</summary>
        public static float NeededHeight(WaveMapContext ctx) =>
            Line * 2f + CompassSize + 6f + Line + Mathf.Ceil(ctx.AllTypes.Count / 2f) * Line + 4f + Line * 3f + Line + Line + 4f;

        public void Draw(Rect area, WaveEntriesTarget target, WaveMapContext ctx, WaveMapState state)
        {
            var entries = target.List;
            var index = state.SelectedIndex;
            if (index < 0 || index >= entries.Count || entries[index] == null)
            {
                GUI.Label(new Rect(area.x, area.y, area.width, 40f), "群れの札（地図）か棒（時間の帯）を押すと、ここで数や長さを直せます。", EditorStyles.wordWrappedMiniLabel);
                return;
            }

            var entry = entries[index];
            var y = area.y;
            Rect Next(float height)
            {
                var r = new Rect(area.x, y, area.width, height);
                y += height;
                return r;
            }

            GUI.Label(Next(Line), $"{ctx.LongLabel(entry.spawnPointId)}から", EditorStyles.boldLabel);
            GUI.Label(Next(Line), new GUIContent("湧き位置（点を押すと移す）", "コアを真ん中にした、湧き位置の向き。押した点の湧き位置へ、この群れを移します。"), EditorStyles.miniLabel);
            DrawCompass(Next(CompassSize + 6f), target, ctx, entry);

            GUI.Label(Next(Line), "敵の種類", EditorStyles.miniLabel);
            DrawTypes(Next(Mathf.Ceil(ctx.AllTypes.Count / 2f) * Line + 4f), target, ctx, entry);

            var old = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 74f;
            try
            {
                // スライダーの右端（200・30秒・60秒）は、ホイールや時間の帯でそれより大きくした値まで広げる（触っただけで縮めない）。
                EditorGUI.BeginChangeCheck();
                var count = EditorGUI.IntSlider(Next(Line), new GUIContent("数", "この群れで出す数。"), entry.count, 1, Mathf.Max(200, entry.count));
                if (EditorGUI.EndChangeCheck())
                {
                    target.Modify("数を変える", () => entry.count = count, keepFocus: true);
                }

                EditorGUI.BeginChangeCheck();
                var seconds = EditorGUI.Slider(Next(Line), new GUIContent("かける秒数", "1体目から最後の1体までの秒数。0 なら全部同時。"), EnemyWaveStats.Duration(entry), 0f, Mathf.Max(30f, Mathf.Ceil(EnemyWaveStats.Duration(entry))));
                if (EditorGUI.EndChangeCheck())
                {
                    var snapped = WaveMapState.Snap(seconds);
                    target.Modify("かける秒数を変える", () => WaveGroupOps.SetDuration(entry, snapped), keepFocus: true);
                }

                EditorGUI.BeginChangeCheck();
                var start = EditorGUI.Slider(Next(Line), new GUIContent("出始める時刻", "ウェーブが始まってから何秒後に、1体目を出すか。"), entry.triggerTime, 0f, Mathf.Max(60f, Mathf.Ceil(entry.triggerTime)));
                if (EditorGUI.EndChangeCheck())
                {
                    var snapped = WaveMapState.Snap(start);
                    target.Modify("群れの時刻を変える", () => WaveGroupOps.SetStart(entry, snapped), keepFocus: true);
                    state.ViewTime = snapped;
                }
            }
            finally
            {
                EditorGUIUtility.labelWidth = old;
            }

            GUI.Label(Next(Line), WaveEntryListPanel.IntervalNote(entry), EditorStyles.miniLabel);

            var buttons = Next(Line);
            var third = buttons.width / 3f;
            if (GUI.Button(new Rect(buttons.x, buttons.y, third, buttons.height), new GUIContent("向かいにも", "コアをはさんで反対の湧き位置にも、同じ群れを出します。"), EditorStyles.miniButtonLeft))
            {
                WaveGroupMenu.Apply(target, state, WaveGroupOps.Opposite(entry, entries, ctx.Spawns, ctx.Core), "向かいにも出す");
            }

            if (GUI.Button(new Rect(buttons.x + third, buttons.y, third, buttons.height), new GUIContent("十字に", "90°ずつ回した3か所にも、同じ群れを出します。"), EditorStyles.miniButtonMid))
            {
                WaveGroupMenu.Apply(target, state, WaveGroupOps.Cross(entry, entries, ctx.Spawns, ctx.Core), "十字にそろえる");
            }

            if (GUI.Button(new Rect(buttons.x + third * 2f, buttons.y, third, buttons.height), new GUIContent("消す", "この群れを消します（Ctrl+Z で戻せます）。"), EditorStyles.miniButtonRight))
            {
                target.Modify("群れを消す", () => entries.RemoveAt(index));
                state.SelectedIndex = -1;
            }
        }

        private static void DrawCompass(Rect area, WaveEntriesTarget target, WaveMapContext ctx, EnemySpawnEntry entry)
        {
            var center = new Vector2(area.x + CompassSize * 0.5f, area.y + CompassSize * 0.5f);
            var radius = CompassSize * 0.5f - 8f;
            var e = Event.current;
            if (e.type == EventType.Repaint)
            {
                Handles.color = new Color(1f, 1f, 1f, 0.15f);
                Handles.DrawWireDisc(center, Vector3.forward, radius);
                Handles.color = new Color(0.95f, 0.97f, 0.98f);
                Handles.DrawSolidDisc(center, Vector3.forward, 3f);
                Handles.color = Color.white;
            }

            foreach (var pair in ctx.Spawns)
            {
                var fromCore = pair.Value - ctx.Core;
                if (fromCore.sqrMagnitude < 1e-6f)
                {
                    continue;
                }

                var dir = fromCore.normalized;
                var p = center + new Vector2(dir.x, -dir.y) * radius;
                var dot = new Rect(p.x - 6f, p.y - 6f, 12f, 12f);
                var on = pair.Key == entry.spawnPointId;
                if (e.type == EventType.Repaint)
                {
                    EditorGUI.DrawRect(dot, on ? new Color(0.24f, 0.78f, 0.66f) : new Color(0.6f, 0.68f, 0.75f, 0.8f));
                }

                EditorGUIUtility.AddCursorRect(dot, MouseCursor.Link);
                if (dot.Contains(e.mousePosition) && e.type == EventType.MouseDown && e.button == 0 && !on)
                {
                    var id = pair.Key;
                    target.Modify("群れを移す", () => entry.spawnPointId = id);
                    e.Use();
                }
            }
        }

        private static void DrawTypes(Rect area, WaveEntriesTarget target, WaveMapContext ctx, EnemySpawnEntry entry)
        {
            var types = ctx.AllTypes;
            var half = area.width * 0.5f;
            for (var i = 0; i < types.Count; i++)
            {
                var type = types[i];
                var rect = new Rect(area.x + (i % 2) * half, area.y + (i / 2) * Line, half - 2f, Line - 2f);
                var on = entry.enemyType == type;
                var old = GUI.backgroundColor;
                if (on)
                {
                    GUI.backgroundColor = type.placeholderColor;
                }

                if (GUI.Toggle(rect, on, new GUIContent(WaveTimelinePanel.TypeName(type), $"体力 {type.maxHealth:0.##}・速さ {type.moveSpeed:0.#}"), EditorStyles.miniButton) && !on)
                {
                    var t = type;
                    target.Modify("敵の種類を変える", () => entry.enemyType = t);
                }

                GUI.backgroundColor = old;
            }
        }
    }
}
