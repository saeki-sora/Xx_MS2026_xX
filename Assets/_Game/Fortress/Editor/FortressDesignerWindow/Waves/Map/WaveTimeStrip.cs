using System;
using System.Collections.Generic;
using System.Linq;
using MS2026.Fortress;
using UnityEditor;
using UnityEngine;

namespace MS2026.Fortress.EditorTools
{
    /// <summary>
    /// 地図の下の時間の帯。群れ1つ＝棒1本（色＝敵の種類、灰色＝シーンに無い湧き位置）。
    /// 棒をつかむ＝出始める時刻、右端＝かける秒数（どちらも 0.5 秒ごと）、ホイール＝数、右クリック＝便利メニュー。
    /// 空いた所をなぞる＝赤い線（見ている時刻）を動かす。Play 中で再生中なら赤い線は実際の時刻に付いていく。
    /// </summary>
    public sealed class WaveTimeStrip
    {
        public const float Height = 70f;
        private const float RulerHeight = 13f;
        private const float LaneHeight = 17f;
        private const float MinLaneHeight = 5f;
        private const float HandleWidth = 8f;
        private const float MinBarWidth = 14f;

        private static readonly Color Background = new Color(0f, 0f, 0f, 0.22f);
        private static readonly Color Tick = new Color(1f, 1f, 1f, 0.12f);
        private static readonly Color Playhead = new Color(1f, 0.32f, 0.32f, 0.95f);
        private static readonly Color Missing = new Color(0.5f, 0.5f, 0.5f);

        private readonly List<(Rect rect, int index)> _bars = new List<(Rect, int)>();
        private GUIStyle _barLabel;

        public void Draw(Rect area, WaveEntriesTarget target, WaveMapContext ctx, WaveMapState state, float? playhead, Action<int, Vector2> onContextMenu)
        {
            _barLabel ??= new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleLeft, normal = { textColor = Color.black }, fontSize = 9, clipping = TextClipping.Clip };
            var e = Event.current;
            var entries = target.List;
            var range = Mathf.Max(16f, EnemyWaveStats.LastSpawnTime(entries) + 3f, (playhead ?? 0f) + 1f);
            var left = area.x + 6f;
            var width = Mathf.Max(20f, area.width - 12f);
            float X(float t) => left + Mathf.Clamp(t, 0f, range) / range * width;
            float T(float x) => (x - left) / width * range;

            Layout(entries, ctx, area, X);

            if (e.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(area, Background);
                var step = EnemyWaveStats.TickStep(range, Mathf.Max(2, Mathf.FloorToInt(width / 50f)));
                for (var t = 0f; t <= range + 1e-3f; t += step)
                {
                    var x = X(t);
                    EditorGUI.DrawRect(new Rect(x, area.y + RulerHeight - 3f, 1f, area.height - RulerHeight + 3f), Tick);
                    GUI.Label(new Rect(x + 2f, area.y - 1f, 40f, RulerHeight), step < 1f ? $"{t:0.0}秒" : $"{t:0}秒", EditorStyles.miniLabel);
                }

                foreach (var (rect, index) in _bars)
                {
                    var entry = entries[index];
                    var color = !ctx.Has(entry.spawnPointId) ? Missing : entry.enemyType != null ? entry.enemyType.placeholderColor : Missing;
                    color.a = 0.9f;
                    EditorGUI.DrawRect(rect, color);
                    EditorGUI.DrawRect(new Rect(rect.xMax - 3f, rect.y + 2f, 2f, rect.height - 4f), new Color(0f, 0f, 0f, 0.35f));
                    if (index == state.SelectedIndex)
                    {
                        WaveMapView.DrawOutline(rect, Color.white);
                    }

                    var arrow = ctx.Has(entry.spawnPointId) ? WaveMapLayout.DirectionArrow(ctx.Spawns[entry.spawnPointId] - ctx.Core) : "?";
                    if (rect.height >= 11f)
                    {
                        GUI.Label(new Rect(rect.x + 2f, rect.y, rect.width - 4f, rect.height), $"{arrow}{entry.count}", _barLabel);
                    }
                }

                var head = X(playhead ?? state.ViewTime);
                EditorGUI.DrawRect(new Rect(head - 1f, area.y, 2f, area.height), Playhead);
            }

            HandleEvents(area, target, ctx, state, playhead, onContextMenu, range, width, T);
        }

        // 棒の並び（出始める順に、重ならない段へ。あふれたら一番下の段に重ねる）。
        // 棒の並び（出始める順に、重ならない段へ）。段が多いときは棒を細くして、全部の棒が見えるようにする。
        private void Layout(IReadOnlyList<EnemySpawnEntry> entries, WaveMapContext ctx, Rect area, Func<float, float> x)
        {
            _bars.Clear();
            var laneEnds = new List<float>();
            var placed = new List<(float x0, float x1, int lane, int index)>();
            var order = Enumerable.Range(0, entries.Count).Where(i => entries[i] != null).OrderBy(i => entries[i].triggerTime).ToList();
            foreach (var index in order)
            {
                var entry = entries[index];
                var x0 = x(EnemyWaveStats.StartTime(entry));
                var x1 = Mathf.Max(x0 + MinBarWidth, x(EnemyWaveStats.EndTime(entry)));
                var lane = laneEnds.FindIndex(end => end <= x0 + 0.5f);
                if (lane < 0)
                {
                    lane = laneEnds.Count;
                    laneEnds.Add(float.MinValue);
                }

                laneEnds[lane] = x1 + 2f;
                placed.Add((x0, x1, lane, index));
            }

            var available = area.height - RulerHeight - 4f;
            var laneHeight = Mathf.Max(MinLaneHeight, Mathf.Min(LaneHeight, available / Mathf.Max(1, laneEnds.Count)));
            foreach (var (x0, x1, lane, index) in placed)
            {
                _bars.Add((new Rect(x0, area.y + RulerHeight + 2f + lane * laneHeight, x1 - x0, Mathf.Max(3f, laneHeight - 2f)), index));
            }
        }

        private void HandleEvents(Rect area, WaveEntriesTarget target, WaveMapContext ctx, WaveMapState state, float? playhead, Action<int, Vector2> onContextMenu, float range, float width, Func<float, float> toTime)
        {
            var e = Event.current;
            var entries = target.List;
            var (barRect, bar) = BarAt(e.mousePosition);
            var onHandle = bar >= 0 && e.mousePosition.x >= barRect.xMax - HandleWidth;

            foreach (var (rect, _) in _bars)
            {
                EditorGUIUtility.AddCursorRect(new Rect(rect.x, rect.y, Mathf.Max(0f, rect.width - HandleWidth), rect.height), MouseCursor.Pan);
                EditorGUIUtility.AddCursorRect(new Rect(rect.xMax - HandleWidth, rect.y, HandleWidth, rect.height), MouseCursor.ResizeHorizontal);
            }

            if (e.type == EventType.Repaint && state.DragKind == WaveMapDragKind.None)
            {
                if (bar >= 0)
                {
                    state.Hover = ctx.Describe(entries[bar]) + (onHandle ? " ・ 右端をつかむと「何秒かけて出すか」" : " ・ つかんで左右で時刻、ホイールで数");
                }
                else if (area.Contains(e.mousePosition))
                {
                    state.Hover = playhead.HasValue ? "再生中: 赤い線は今の時刻です。" : "空いた所をなぞると、赤い線（見ている時刻）が動きます。札を落とした群れはこの時刻から出ます。";
                }
            }

            var secondsPerPixel = range / width;
            switch (e.type)
            {
                case EventType.MouseDown when e.button == 0 && bar >= 0:
                {
                    var entry = entries[bar];
                    state.SelectedIndex = bar;
                    state.ViewTime = EnemyWaveStats.StartTime(entry);
                    if (onHandle)
                    {
                        state.StartDrag(WaveMapDragKind.StripResize, bar, EnemyWaveStats.Duration(entry));
                        state.DragSecondsPerPixel = secondsPerPixel;
                        WaveMapEdit.Begin(target, "かける秒数を変える");
                    }
                    else
                    {
                        state.StartDrag(WaveMapDragKind.StripMove, bar, entry.triggerTime);
                        state.DragSecondsPerPixel = secondsPerPixel;
                        WaveMapEdit.Begin(target, "群れの時刻を変える");
                    }

                    e.Use();
                    break;
                }

                case EventType.MouseDown when e.button == 0 && area.Contains(e.mousePosition) && !playhead.HasValue:
                    state.StartDrag(WaveMapDragKind.StripScrub, -1, 0f);
                    state.ViewTime = Mathf.Clamp(toTime(e.mousePosition.x), 0f, range);
                    e.Use();
                    break;

                case EventType.MouseDown when bar >= 0 && e.button == 1:
                    // 右クリックは押したときに選ぶだけ。メニューは ContextClick で1回だけ開く（両方で開くと2回出る）。
                    state.SelectedIndex = bar;
                    break;

                case EventType.ContextClick when bar >= 0:
                    state.SelectedIndex = bar;
                    onContextMenu?.Invoke(bar, e.mousePosition);
                    e.Use();
                    break;

                case EventType.ScrollWheel when bar >= 0 && state.DragKind == WaveMapDragKind.None:
                    WaveMapView.ChangeCount(target, bar, e);
                    e.Use();
                    break;

                case EventType.MouseDrag when state.DragKind == WaveMapDragKind.StripMove || state.DragKind == WaveMapDragKind.StripResize:
                {
                    var index = state.DragIndex;
                    if (index < 0 || index >= entries.Count)
                    {
                        break;
                    }

                    // 目盛りはつかんだときのまま（ドラッグ中に帯が伸びても、棒がマウスから逃げない）。押しただけのぶれでは変えない。
                    var dx = e.mousePosition.x - state.DragStartMouse.x;
                    var entry = entries[index];
                    if (!state.DragMoved && !WaveTimeDrag.Moved(dx))
                    {
                        e.Use();
                        break;
                    }

                    var value = WaveTimeDrag.Value(state.DragStartValue, dx, state.DragSecondsPerPixel);
                    if (state.DragKind == WaveMapDragKind.StripMove)
                    {
                        if (!Mathf.Approximately(entry.triggerTime, value))
                        {
                            WaveMapEdit.Change(target, () => WaveGroupOps.SetStart(entry, value));
                        }

                        state.ViewTime = value;
                    }
                    else if (!Mathf.Approximately(EnemyWaveStats.Duration(entry), value))
                    {
                        WaveMapEdit.Change(target, () => WaveGroupOps.SetDuration(entry, value));
                    }

                    state.DragMoved = true;
                    state.Hover = ctx.Describe(entry);
                    e.Use();
                    break;
                }

                case EventType.MouseDrag when state.DragKind == WaveMapDragKind.StripScrub:
                    state.ViewTime = Mathf.Clamp(toTime(e.mousePosition.x), 0f, range);
                    e.Use();
                    break;

                case EventType.MouseUp when state.DragKind == WaveMapDragKind.StripMove || state.DragKind == WaveMapDragKind.StripResize:
                    WaveMapEdit.End();
                    state.EndDrag();
                    e.Use();
                    break;

                case EventType.MouseUp when state.DragKind == WaveMapDragKind.StripScrub:
                    state.EndDrag();
                    e.Use();
                    break;
            }
        }

        private (Rect rect, int index) BarAt(Vector2 mouse)
        {
            for (var i = _bars.Count - 1; i >= 0; i--)
            {
                if (_bars[i].rect.Contains(mouse))
                {
                    return _bars[i];
                }
            }

            return (default, -1);
        }
    }
}
