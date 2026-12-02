using System;
using System.Collections.Generic;
using System.Linq;
using MS2026.Fortress;
using UnityEditor;
using UnityEngine;

namespace MS2026.Fortress.EditorTools
{
    /// <summary>
    /// 地図ページの真ん中の地図。開いているシーンを上から見た図（コア・砲台の席・湧き位置）に、群れの札を並べる。
    /// 札を落とす＝群れを足す、札を別の丸へ＝移す、地図の外へ＝消す、ホイール＝数、右クリック＝便利メニュー。
    /// 見ている時刻（赤い線）の敵の位置を点で描く（試しの絵。障害物は避けずにコアへまっすぐ進む）。
    /// </summary>
    public sealed class WaveMapView
    {
        private const float NodeRadius = 13f;
        private const float DropRadius = 18f;
        private const float PillHeight = 14f;
        private const float PillWidth = 48f;
        private const int MaxPillsPerPoint = 3;
        private const int MaxDots = 800;

        private static readonly Color Floor = new Color(0.16f, 0.2f, 0.24f);
        private static readonly Color SeatTint = new Color(0.24f, 0.78f, 0.66f);
        private static readonly Color NodeColor = new Color(0.6f, 0.68f, 0.75f, 0.9f);
        private static readonly Color NodeHot = new Color(0.3f, 0.95f, 0.8f, 1f);

        private readonly List<(Rect rect, int index)> _pills = new List<(Rect, int)>();
        private GUIStyle _pill;
        private GUIStyle _label;

        public void Draw(Rect area, WaveEntriesTarget target, WaveMapContext ctx, WaveMapState state, Action<int, Vector2> onContextMenu)
        {
            _pill ??= new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.black }, fontSize = 9 };
            _label ??= new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(0.85f, 0.9f, 0.93f) } };

            var e = Event.current;
            var entries = target.List;
            var center = area.center;
            var scale = WaveMapLayout.FitScale(ctx.Core, ctx.Spawns.Values, area.width * 0.5f - 26f);
            Vector2 ToMap(Vector2 world) => WaveMapLayout.ToMap(world, ctx.Core, scale, center);

            var hotNode = state.DragKind == WaveMapDragKind.NewFromPalette || (state.DragKind == WaveMapDragKind.MoveGroupOnMap && state.DragMoved)
                ? NodeAt(ctx, e.mousePosition, ToMap)
                : null;

            if (e.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(area, Floor);
                DrawSeats(area, center, entries, ctx);
                DrawNodes(ctx, ToMap, hotNode);
                DrawTurretsAndCore(ctx, ToMap, scale);
                DrawDots(entries, ctx, state.ViewTime, ToMap);
                GUI.Label(new Rect(area.x + 6f, area.y + 4f, 200f, 14f), $"{state.ViewTime:0.0}秒の様子", EditorStyles.miniLabel);
                if (ctx.Spawns.Count == 0)
                {
                    GUI.Label(area, "湧き位置がありません。\n「湧き位置」ページで作ってください。", _label);
                }
            }

            LayoutPills(entries, ctx, ToMap);
            if (e.type == EventType.Repaint)
            {
                DrawPills(entries, state);
            }

            HandleEvents(area, target, ctx, state, onContextMenu, ToMap);
        }

        // ───────── 描く ─────────

        private static void DrawSeats(Rect area, Vector2 center, IReadOnlyList<EnemySpawnEntry> entries, WaveMapContext ctx)
        {
            if (ctx.Seats.Count == 0)
            {
                return;
            }

            var loads = WaveSeatLoad.Compute(entries, ctx.Spawns, ctx.Seats, ctx.Core);
            var max = Mathf.Max(1f, loads.Max());
            var half = 180f / ctx.Seats.Count;
            var radius = area.width * 0.5f - 4f;
            for (var i = 0; i < ctx.Seats.Count; i++)
            {
                var angle = WaveMapLayout.AngleDeg(ctx.Seats[i].Position - ctx.Core);
                var from = GuiDirection(angle + half);
                var tint = SeatTint;
                tint.a = 0.02f + 0.1f * loads[i] / max;
                Handles.color = tint;
                Handles.DrawSolidArc(center, Vector3.forward, from, half * 2f, radius);
            }

            Handles.color = Color.white;
        }

        private void DrawNodes(WaveMapContext ctx, Func<Vector2, Vector2> toMap, string hotNode)
        {
            foreach (var pair in ctx.Spawns)
            {
                var p = toMap(pair.Value);
                var hot = pair.Key == hotNode;
                Handles.color = hot ? NodeHot : NodeColor;
                Handles.DrawWireDisc(p, Vector3.forward, hot ? NodeRadius + 3f : NodeRadius);
                Handles.color = new Color(0f, 0f, 0f, 0.3f);
                Handles.DrawSolidDisc(p, Vector3.forward, NodeRadius - 1f);
                GUI.Label(new Rect(p.x - 14f, p.y - 8f, 28f, 16f), WaveMapLayout.DirectionArrow(pair.Value - ctx.Core), _label);
            }

            Handles.color = Color.white;
        }

        private void DrawTurretsAndCore(WaveMapContext ctx, Func<Vector2, Vector2> toMap, float scale)
        {
            foreach (var seat in ctx.Seats)
            {
                var p = toMap(seat.Position);
                EditorGUI.DrawRect(new Rect(p.x - 4f, p.y - 4f, 8f, 8f), new Color(0.65f, 0.73f, 0.8f));
                var outward = (seat.Position - ctx.Core).normalized;
                var lp = p + new Vector2(outward.x, -outward.y) * 18f;
                GUI.Label(new Rect(lp.x - 30f, lp.y - 7f, 60f, 14f), seat.Name, _label);
            }

            var core = toMap(ctx.Core);
            Handles.color = new Color(0.95f, 0.97f, 0.98f);
            Handles.DrawSolidDisc(core, Vector3.forward, Mathf.Clamp(2.5f * scale, 5f, 14f));
            Handles.color = Color.white;
        }

        private static void DrawDots(IReadOnlyList<EnemySpawnEntry> entries, WaveMapContext ctx, float time, Func<Vector2, Vector2> toMap)
        {
            var drawn = 0;
            for (var r = 0; r < entries.Count && drawn < MaxDots; r++)
            {
                var entry = entries[r];
                if (entry == null || entry.spawnPointId == null || !ctx.Spawns.TryGetValue(entry.spawnPointId, out var spawn))
                {
                    continue;
                }

                var toCore = ctx.Core - spawn;
                var distance = toCore.magnitude;
                if (distance < 0.01f)
                {
                    continue;
                }

                var dir = toCore / distance;
                var side = new Vector2(-dir.y, dir.x);
                var speed = entry.enemyType != null ? Mathf.Max(0.1f, entry.enemyType.moveSpeed) : 2f;
                var interval = EnemyWaveStats.Interval(entry);
                var color = entry.enemyType != null ? entry.enemyType.placeholderColor : Color.gray;
                for (var k = 0; k < entry.count && drawn < MaxDots; k++)
                {
                    var spawnedAt = EnemyWaveStats.StartTime(entry) + interval * k;
                    if (spawnedAt > time)
                    {
                        break;
                    }

                    var travelled = (time - spawnedAt) * speed;
                    if (distance - travelled < 1.5f)
                    {
                        continue;
                    }

                    // 少し横にばらす（同じ行の何体目かで決まる、毎回同じ位置）。
                    var jitter = (Mathf.Repeat(Mathf.Sin(k * 12.9898f + r * 78.233f) * 43758.55f, 1f) - 0.5f) * 3f;
                    var world = spawn + dir * travelled + side * jitter * (1f - travelled / distance);
                    var p = toMap(world);
                    EditorGUI.DrawRect(new Rect(p.x - 1.5f, p.y - 1.5f, 3f, 3f), color);
                    drawn++;
                }
            }
        }

        // 群れの札の並び（丸からコアの側へ、縦に積む）。描く前とマウスの判定の前に作る。
        private void LayoutPills(IReadOnlyList<EnemySpawnEntry> entries, WaveMapContext ctx, Func<Vector2, Vector2> toMap)
        {
            _pills.Clear();
            var byPoint = new Dictionary<string, List<int>>();
            for (var i = 0; i < entries.Count; i++)
            {
                var id = entries[i]?.spawnPointId;
                if (id == null || !ctx.Spawns.ContainsKey(id))
                {
                    continue;
                }

                if (!byPoint.TryGetValue(id, out var list))
                {
                    byPoint[id] = list = new List<int>();
                }

                list.Add(i);
            }

            foreach (var pair in byPoint)
            {
                var node = toMap(ctx.Spawns[pair.Key]);
                var inward = (toMap(ctx.Core) - node).normalized;
                var down = inward.y >= -0.2f ? 1f : -1f;
                // 札の近い側のふちが丸のすぐ内側に来るように置く（真ん中に寄りすぎて、向かいの札と重ならないように）。
                var start = node + new Vector2(inward.x * (NodeRadius + 4f + PillWidth * 0.5f), inward.y * (NodeRadius + 4f + PillHeight * 0.5f));
                var sorted = pair.Value.OrderBy(i => entries[i].triggerTime).ToList();
                for (var k = 0; k < Mathf.Min(sorted.Count, MaxPillsPerPoint); k++)
                {
                    var c = start + new Vector2(0f, down * k * (PillHeight + 2f));
                    _pills.Add((new Rect(c.x - PillWidth * 0.5f, c.y - PillHeight * 0.5f, PillWidth, PillHeight), sorted[k]));
                }

                if (sorted.Count > MaxPillsPerPoint)
                {
                    var c = start + new Vector2(0f, down * MaxPillsPerPoint * (PillHeight + 2f));
                    _pills.Add((new Rect(c.x - 14f, c.y - PillHeight * 0.5f, 28f, PillHeight), -(sorted.Count - MaxPillsPerPoint)));
                }
            }
        }

        private void DrawPills(IReadOnlyList<EnemySpawnEntry> entries, WaveMapState state)
        {
            foreach (var (rect, index) in _pills)
            {
                if (index < 0)
                {
                    EditorGUI.DrawRect(rect, new Color(0.62f, 0.7f, 0.77f));
                    GUI.Label(rect, $"+{-index}", _pill);
                    continue;
                }

                var entry = entries[index];
                var start = EnemyWaveStats.StartTime(entry);
                var active = state.ViewTime >= start - 0.25f && state.ViewTime <= EnemyWaveStats.EndTime(entry) + 0.25f;
                var color = entry.enemyType != null ? entry.enemyType.placeholderColor : Color.gray;
                color.a = active ? 1f : 0.4f;
                EditorGUI.DrawRect(rect, color);
                if (index == state.SelectedIndex)
                {
                    DrawOutline(rect, Color.white);
                }

                GUI.Label(rect, $"{start:0.#}s ×{entry.count}", _pill);
            }
        }

        // ───────── マウス ─────────

        private void HandleEvents(Rect area, WaveEntriesTarget target, WaveMapContext ctx, WaveMapState state, Action<int, Vector2> onContextMenu, Func<Vector2, Vector2> toMap)
        {
            var e = Event.current;
            var entries = target.List;
            var pill = PillAt(e.mousePosition);

            if (pill >= 0)
            {
                EditorGUIUtility.AddCursorRect(_pills.First(p => p.index == pill).rect, MouseCursor.Pan);
                if (e.type == EventType.Repaint && state.DragKind == WaveMapDragKind.None)
                {
                    state.Hover = ctx.Describe(entries[pill]) + " ・ ホイールで数、右クリックで便利メニュー";
                }
            }
            else if (e.type == EventType.Repaint && state.DragKind == WaveMapDragKind.None && area.Contains(e.mousePosition))
            {
                var node = NodeAt(ctx, e.mousePosition, toMap);
                if (node != null)
                {
                    var count = entries.Where(x => x != null && x.spawnPointId == node).Sum(x => x.count);
                    state.Hover = $"{ctx.LongLabel(node)}: 1周に {count}体";
                }
            }

            switch (e.type)
            {
                case EventType.MouseDown when pill >= 0 && e.button == 0:
                    state.SelectedIndex = pill;
                    state.ViewTime = EnemyWaveStats.StartTime(entries[pill]);
                    state.StartDrag(WaveMapDragKind.MoveGroupOnMap, pill, 0f);
                    e.Use();
                    break;

                case EventType.MouseDown when pill >= 0 && e.button == 1:
                    // 右クリックは押したときに選ぶだけ。メニューは ContextClick で1回だけ開く。
                    state.SelectedIndex = pill;
                    break;

                case EventType.ContextClick when pill >= 0:
                    state.SelectedIndex = pill;
                    onContextMenu?.Invoke(pill, e.mousePosition);
                    e.Use();
                    break;

                case EventType.ScrollWheel when pill >= 0 && state.DragKind == WaveMapDragKind.None:
                    ChangeCount(target, pill, e);
                    e.Use();
                    break;

                case EventType.MouseDrag when state.DragKind == WaveMapDragKind.NewFromPalette || state.DragKind == WaveMapDragKind.MoveGroupOnMap:
                    if ((e.mousePosition - state.DragStartMouse).sqrMagnitude > 36f)
                    {
                        state.DragMoved = true;
                    }

                    e.Use();
                    break;

                case EventType.MouseUp when state.DragKind == WaveMapDragKind.NewFromPalette:
                {
                    var node = NodeAt(ctx, e.mousePosition, toMap);
                    if (node != null)
                    {
                        var type = state.DragType;
                        var time = WaveMapState.Snap(state.ViewTime);
                        target.Modify("群れを足す", () => entries.Add(WaveMapDrag.NewEntry(type, node, time)));
                        state.SelectedIndex = entries.Count - 1;
                        state.Notify($"{time:0.0}秒に {ctx.Label(node)}から {WaveTimelinePanel.TypeName(type)} を足しました");
                    }

                    state.EndDrag();
                    e.Use();
                    break;
                }

                case EventType.MouseUp when state.DragKind == WaveMapDragKind.MoveGroupOnMap:
                {
                    var index = state.DragIndex;
                    if (state.DragMoved && index >= 0 && index < entries.Count)
                    {
                        var node = NodeAt(ctx, e.mousePosition, toMap);
                        if (node != null && node != entries[index].spawnPointId)
                        {
                            target.Modify("群れを移す", () => entries[index].spawnPointId = node);
                            state.Notify($"{ctx.Label(node)}へ移しました");
                        }
                        else if (node == null && !area.Contains(e.mousePosition))
                        {
                            target.Modify("群れを消す", () => entries.RemoveAt(index));
                            state.SelectedIndex = -1;
                            state.Notify("地図の外に出したので消しました（Ctrl+Z で戻せます）");
                        }
                    }

                    state.EndDrag();
                    e.Use();
                    break;
                }
            }
        }

        // 続けて回したホイールを Ctrl+Z 1回にまとめるための覚え（同じ群れを、間を空けずに回している間）。
        private static UnityEngine.Object _wheelOwner;
        private static EnemySpawnEntry _wheelEntry;
        private static int _wheelGroup = -1;
        private static double _wheelAt;

        /// <summary>これより間を空けずに同じ群れを回したら、前の回しと同じ Ctrl+Z にまとめる（秒）。</summary>
        private const double WheelMergeSeconds = 0.6;

        /// <summary>ホイールで数を ±1（Shift で ±5）。地図と時間の帯で使う。続けて回した分は Ctrl+Z 1回で戻る。</summary>
        public static void ChangeCount(WaveEntriesTarget target, int index, Event e)
        {
            var step = (e.delta.y < 0f ? 1 : -1) * (e.shift ? 5 : 1);
            var entry = target.List[index];
            var now = EditorApplication.timeSinceStartup;
            var continuing = _wheelGroup >= 0 && _wheelOwner == target.Owner && ReferenceEquals(_wheelEntry, entry) && now - _wheelAt < WheelMergeSeconds;
            if (!continuing)
            {
                Undo.IncrementCurrentGroup();
                _wheelGroup = Undo.GetCurrentGroup();
                _wheelOwner = target.Owner;
                _wheelEntry = entry;
            }

            target.Modify("数を変える", () => entry.count = Mathf.Clamp(entry.count + step, 1, 999));
            Undo.CollapseUndoOperations(_wheelGroup);
            _wheelAt = now;
        }

        private int PillAt(Vector2 mouse)
        {
            for (var i = _pills.Count - 1; i >= 0; i--)
            {
                if (_pills[i].index >= 0 && _pills[i].rect.Contains(mouse))
                {
                    return _pills[i].index;
                }
            }

            return -1;
        }

        private static string NodeAt(WaveMapContext ctx, Vector2 mouse, Func<Vector2, Vector2> toMap)
        {
            string best = null;
            var bestDistance = DropRadius * DropRadius;
            foreach (var pair in ctx.Spawns)
            {
                var d = (toMap(pair.Value) - mouse).sqrMagnitude;
                if (d <= bestDistance)
                {
                    best = pair.Key;
                    bestDistance = d;
                }
            }

            return best;
        }

        // ワールドの角度 → 画面（下向きが +y）の向き。
        private static Vector3 GuiDirection(float angleDeg)
        {
            var rad = angleDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(rad), -Mathf.Sin(rad), 0f);
        }

        public static void DrawOutline(Rect r, Color color)
        {
            EditorGUI.DrawRect(new Rect(r.x - 1f, r.y - 1f, r.width + 2f, 1.5f), color);
            EditorGUI.DrawRect(new Rect(r.x - 1f, r.yMax - 0.5f, r.width + 2f, 1.5f), color);
            EditorGUI.DrawRect(new Rect(r.x - 1f, r.y - 1f, 1.5f, r.height + 2f), color);
            EditorGUI.DrawRect(new Rect(r.xMax - 0.5f, r.y - 1f, 1.5f, r.height + 2f), color);
        }
    }
}
