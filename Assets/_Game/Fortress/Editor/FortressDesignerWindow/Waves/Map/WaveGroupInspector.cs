using MS2026.Fortress;
using UnityEditor;
using UnityEngine;

namespace MS2026.Fortress.EditorTools
{
    /// <summary>
    /// 地図ページの右の「選んだ群れ」のつまみ。湧き位置（小さな方位盤）・敵の種類・数・かける秒数・出始める時刻と、
    /// 向かいにも・十字に・消す のボタン。何も選んでいなければ案内だけ。
    /// </summary>
    public sealed class WaveGroupInspector
    {
        private const float CompassSize = 96f;

        public void Draw(Rect area, WaveEntriesTarget target, WaveMapContext ctx, WaveMapState state)
        {
            GUILayout.BeginArea(area);
            try
            {
                DrawContents(target, ctx, state);
            }
            finally
            {
                GUILayout.EndArea();
            }
        }

        private static void DrawContents(WaveEntriesTarget target, WaveMapContext ctx, WaveMapState state)
        {
            var entries = target.List;
            var index = state.SelectedIndex;
            if (index < 0 || index >= entries.Count || entries[index] == null)
            {
                GUILayout.Label("群れの札（地図）か棒（時間の帯）を押すと、ここで数や長さを直せます。", EditorStyles.wordWrappedMiniLabel);
                return;
            }

            var entry = entries[index];
            GUILayout.Label($"{ctx.LongLabel(entry.spawnPointId)}から", EditorStyles.boldLabel);

            GUILayout.Label(new GUIContent("湧き位置（点を押すと移す）", "コアを真ん中にした、湧き位置の向き。押した点の湧き位置へ、この群れを移します。"), EditorStyles.miniLabel);
            DrawCompass(target, ctx, entry);

            GUILayout.Label("敵の種類", EditorStyles.miniLabel);
            DrawTypes(target, ctx, entry);

            var old = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 74f;
            try
            {
                EditorGUI.BeginChangeCheck();
                var count = EditorGUILayout.IntSlider(new GUIContent("数", "この群れで出す数。"), entry.count, 1, 200);
                if (EditorGUI.EndChangeCheck())
                {
                    target.Modify("数を変える", () => entry.count = count);
                }

                EditorGUI.BeginChangeCheck();
                var seconds = EditorGUILayout.Slider(new GUIContent("かける秒数", "1体目から最後の1体までの秒数。0 なら全部同時。"), EnemyWaveStats.Duration(entry), 0f, 30f);
                if (EditorGUI.EndChangeCheck())
                {
                    var snapped = WaveMapState.Snap(seconds);
                    target.Modify("かける秒数を変える", () => WaveGroupOps.SetDuration(entry, snapped));
                }

                EditorGUI.BeginChangeCheck();
                var start = EditorGUILayout.Slider(new GUIContent("出始める時刻", "ウェーブが始まってから何秒後に、1体目を出すか。"), entry.triggerTime, 0f, 60f);
                if (EditorGUI.EndChangeCheck())
                {
                    var snapped = WaveMapState.Snap(start);
                    target.Modify("群れの時刻を変える", () => WaveGroupOps.SetStart(entry, snapped));
                    state.ViewTime = snapped;
                }
            }
            finally
            {
                EditorGUIUtility.labelWidth = old;
            }

            GUILayout.Label(WaveEntryListPanel.IntervalNote(entry), EditorStyles.miniLabel);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent("向かいにも", "コアをはさんで反対の湧き位置にも、同じ群れを出します。"), EditorStyles.miniButtonLeft))
                {
                    WaveGroupMenu.Apply(target, state, WaveGroupOps.Opposite(entry, entries, ctx.Spawns, ctx.Core), "向かいにも出す");
                }

                if (GUILayout.Button(new GUIContent("十字に", "90°ずつ回した3か所にも、同じ群れを出します。"), EditorStyles.miniButtonMid))
                {
                    WaveGroupMenu.Apply(target, state, WaveGroupOps.Cross(entry, entries, ctx.Spawns, ctx.Core), "十字にそろえる");
                }

                if (GUILayout.Button(new GUIContent("消す", "この群れを消します（Ctrl+Z で戻せます）。"), EditorStyles.miniButtonRight))
                {
                    target.Modify("群れを消す", () => entries.RemoveAt(index));
                    state.SelectedIndex = -1;
                }
            }
        }

        private static void DrawCompass(WaveEntriesTarget target, WaveMapContext ctx, EnemySpawnEntry entry)
        {
            var rect = GUILayoutUtility.GetRect(CompassSize, CompassSize, GUILayout.ExpandWidth(false));
            var center = rect.center;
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

        private static void DrawTypes(WaveEntriesTarget target, WaveMapContext ctx, EnemySpawnEntry entry)
        {
            var types = ctx.AllTypes;
            for (var i = 0; i < types.Count; i += 2)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    for (var j = i; j < Mathf.Min(i + 2, types.Count); j++)
                    {
                        var type = types[j];
                        var on = entry.enemyType == type;
                        var old = GUI.backgroundColor;
                        if (on)
                        {
                            GUI.backgroundColor = type.placeholderColor;
                        }

                        if (GUILayout.Toggle(on, new GUIContent(WaveTimelinePanel.TypeName(type), $"体力 {type.maxHealth:0}・速さ {type.moveSpeed:0.#}"), EditorStyles.miniButton) && !on)
                        {
                            var t = type;
                            target.Modify("敵の種類を変える", () => entry.enemyType = t);
                        }

                        GUI.backgroundColor = old;
                    }
                }
            }
        }
    }
}
