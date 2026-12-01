using System;
using System.Collections.Generic;
using MS2026.Fortress;
using UnityEditor;
using UnityEngine;

namespace MS2026.Fortress.EditorTools
{
    /// <summary>
    /// ボスのページの地図（2026-12-01 見比べで A に決定「ボス戦の画面だけ ＋ 逃げる物は札」）。
    /// 地図はボス戦で見える画面（遊べる範囲）だけ。残る物は当たり判定の形と名前で置き、逃げる物は画面の上下のふちに札で並べる。矢印は描かない。
    /// 緑の物（残す物・自動の置き場）はドラッグで動かす。障害物や札を押すと選ぶ、右クリックで扱いのメニュー、ダブルクリックでヒエラルキーで選ぶ。
    /// </summary>
    public sealed class BossObstacleMapView
    {
        /// <summary>上下の札の帯の高さ（ピクセル）。</summary>
        public const float StripHeight = 28f;

        private const float ChipHeight = 20f;
        private const float ChipGap = 6f;
        private const float SlotRadius = 9f;

        public static readonly Color KeepColor = new Color(0.31f, 0.82f, 0.54f);
        public static readonly Color EscapeColor = new Color(0.6f, 0.64f, 0.68f);
        public static readonly Color IgnoreColor = new Color(0.47f, 0.64f, 0.97f);

        private static readonly Color Background = new Color(0.08f, 0.1f, 0.13f);
        private static readonly Color Floor = new Color(0.13f, 0.16f, 0.2f);
        private static readonly Color Edge = new Color(1f, 1f, 1f, 0.22f);
        private static readonly Color Dim = new Color(0.54f, 0.59f, 0.64f);
        private static readonly Color BossColor = new Color(0.94f, 0.45f, 0.5f);
        private static readonly Color TurretColor = new Color(0.79f, 0.83f, 0.86f);
        private static readonly Color ChipColor = new Color(0.16f, 0.2f, 0.23f);
        private static readonly Color ChipHot = new Color(0.23f, 0.27f, 0.32f);

        private enum DragKind
        {
            None,
            Slot,
            Target
        }

        private readonly List<(Rect rect, int index)> _chips = new List<(Rect, int)>();
        private DragKind _drag;
        private int _dragIndex = -1;
        private Rect _rect;
        private Rect _floor;
        private Rect _area;
        private GUIStyle _name;
        private GUIStyle _shadow;
        private GUIStyle _small;
        private GUIStyle _chip;

        /// <summary>選んでいる障害物（地図で押した物）。</summary>
        public Transform Selected { get; set; }

        /// <summary>全部の障害物の元の場所を点線で重ねるか。</summary>
        public bool ShowOriginals { get; set; }

        /// <summary>マウスの下の物の説明（画面下の帯に出す。無ければ null）。</summary>
        public string Hover { get; private set; }

        public bool Dragging => _drag != DragKind.None;

        /// <summary>地図の高さ（幅 width のとき。上下の札の帯を含む）。</summary>
        public static float HeightFor(BossObstacleMapContext ctx, float width)
        {
            var area = ctx.Layout.area;
            return width * Mathf.Clamp(area.height / Mathf.Max(0.01f, area.width), 0.3f, 1.2f) + StripHeight * 2f;
        }

        public void Draw(Rect rect, BossObstacleMapContext ctx, Action<int, Vector2> onContextMenu, Action changed)
        {
            _name ??= new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 11, normal = { textColor = new Color(0.9f, 0.94f, 0.96f) } };
            _shadow ??= new GUIStyle(_name) { normal = { textColor = new Color(0f, 0f, 0f, 0.75f) } };
            _small ??= new GUIStyle(EditorStyles.miniLabel) { normal = { textColor = Dim } };
            _chip ??= new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 11, normal = { textColor = new Color(0.88f, 0.92f, 0.95f) } };

            _rect = rect;
            _floor = new Rect(rect.x, rect.y + StripHeight, rect.width, rect.height - StripHeight * 2f);
            _area = ctx.Layout.area;
            LayoutChips(ctx);

            var e = Event.current;
            if (e.type == EventType.Repaint)
            {
                Hover = null;
                DrawScene(ctx);
            }

            HandleMouse(ctx, e, onContextMenu, changed);
        }

        // ───────── 描く ─────────

        private void DrawScene(BossObstacleMapContext ctx)
        {
            var layout = ctx.Layout;
            EditorGUI.DrawRect(_rect, Background);
            EditorGUI.DrawRect(_floor, Floor);
            DrawOutline(_floor, Edge);
            GUI.Label(new Rect(_floor.x + 6f, _floor.y + 3f, 200f, 14f), "ボス戦の画面", _small);

            // 届いたら負けの線・ボスの止まる所。
            var reachX = ToMap(new Vector2(layout.reachCenterX, 0f)).x;
            DrawDashed(new Vector2(reachX, _floor.y), new Vector2(reachX, _floor.yMax), new Color(BossColor.r, BossColor.g, BossColor.b, 0.5f));
            GUI.Label(new Rect(reachX + 4f, _floor.yMax - 16f, 140f, 14f), "ここまで来たら負け", new GUIStyle(_small) { normal = { textColor = new Color(BossColor.r, BossColor.g, BossColor.b, 0.85f) } });
            if (layout.bossRadius > 0f)
            {
                var stop = ToMap(layout.bossStop);
                var r = layout.bossRadius * Scale;
                Handles.color = new Color(BossColor.r, BossColor.g, BossColor.b, 0.12f);
                Handles.DrawSolidDisc(stop, Vector3.forward, r);
                Handles.color = new Color(BossColor.r, BossColor.g, BossColor.b, 0.75f);
                Handles.DrawWireDisc(stop, Vector3.forward, r);
                GUI.Label(new Rect(stop.x - 30f, stop.y - 8f, 60f, 16f), "ボス", new GUIStyle(_name) { normal = { textColor = BossColor } });
            }

            // コアと4人。
            var core = ToMap(layout.core);
            Handles.color = Color.white;
            Handles.DrawSolidDisc(core, Vector3.forward, 6f);
            GUI.Label(new Rect(core.x - 20f, core.y + 7f, 40f, 14f), "コア", new GUIStyle(_small) { alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(0.88f, 0.92f, 0.95f) } });
            if (layout.turrets != null)
            {
                for (var i = 0; i < layout.turrets.Length; i++)
                {
                    var p = ToMap(layout.turrets[i]);
                    EditorGUI.DrawRect(new Rect(p.x - 4f, p.y - 4f, 8f, 8f), TurretColor);
                    GUI.Label(new Rect(p.x - 30f, p.y - 7f, 24f, 14f), $"P{i + 1}", new GUIStyle(_small) { alignment = TextAnchor.MiddleRight });
                }
            }

            // 元の場所（点線）。乗せた物・選んだ物、または「元の場所を薄く出す」のとき。
            for (var i = 0; i < ctx.Obstacles.Count; i++)
            {
                var root = ctx.Obstacles[i].root;
                if (ShowOriginals || root == Selected || i == _hoverIndex)
                {
                    // 札の帯にはみ出さないよう、ボス戦の画面の中だけ描く。
                    var box = BoxAt(ctx, i, ctx.Obstacles[i].input.position);
                    var clipped = Rect.MinMaxRect(Mathf.Max(box.xMin, _floor.xMin), Mathf.Max(box.yMin, _floor.yMin), Mathf.Min(box.xMax, _floor.xMax), Mathf.Min(box.yMax, _floor.yMax));
                    if (clipped.width > 1f && clipped.height > 1f)
                    {
                        DrawDashedBox(clipped, Dim);
                    }
                }
            }

            // 残る物・動かさない物（形と名前）。
            for (var i = 0; i < ctx.Obstacles.Count; i++)
            {
                var outcome = ctx.Outcomes[i];
                if (outcome.fate == BossObstacleFate.Escape)
                {
                    continue;
                }

                var box = BoxAt(ctx, i, outcome.to);
                var color = FateColor(outcome.fate);
                var selected = ctx.Obstacles[i].root == Selected;
                var radius = Mathf.Min(6f, box.width * 0.25f, box.height * 0.25f);
                GUI.DrawTexture(box, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, new Color(color.r, color.g, color.b, 0.3f), 0f, radius);
                GUI.DrawTexture(box, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, selected ? Color.white : color, selected ? 2f : 1.3f, radius);
                DrawName(box.center, ctx.Obstacles[i].root.name);
            }

            // 合う障害物が無い自動の置き場（空き）。
            for (var s = 0; s < ctx.AutoSlots.Length; s++)
            {
                if (ctx.ObstacleInSlot(s) < 0)
                {
                    var p = ToMap(ctx.AutoSlots[s]);
                    Handles.color = new Color(KeepColor.r, KeepColor.g, KeepColor.b, 0.85f);
                    Handles.DrawWireDisc(p, Vector3.forward, SlotRadius);
                    GUI.Label(new Rect(p.x - 40f, p.y + SlotRadius + 1f, 80f, 14f), $"置き場{s + 1}（空き）", new GUIStyle(_small) { alignment = TextAnchor.MiddleCenter });
                }
            }

            // 逃げる物の札（上のふち・下のふち）。
            foreach (var (rect, index) in _chips)
            {
                var hot = ctx.Obstacles[index].root == Selected || index == _hoverIndex;
                GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, hot ? ChipHot : ChipColor, 0f, ChipHeight * 0.5f);
                GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, hot ? Color.white : new Color(EscapeColor.r, EscapeColor.g, EscapeColor.b, 0.6f), 1f, ChipHeight * 0.5f);
                GUI.Label(rect, ChipText(ctx, index), _chip);
            }

            Handles.color = Color.white;
        }

        private void DrawName(Vector2 center, string text)
        {
            var r = new Rect(center.x - 70f, center.y - 8f, 140f, 16f);
            GUI.Label(new Rect(r.x + 1f, r.y + 1f, r.width, r.height), text, _shadow);
            GUI.Label(r, text, _name);
        }

        private static void DrawOutline(Rect r, Color c)
        {
            EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, 1f), c);
            EditorGUI.DrawRect(new Rect(r.x, r.yMax - 1f, r.width, 1f), c);
            EditorGUI.DrawRect(new Rect(r.x, r.y, 1f, r.height), c);
            EditorGUI.DrawRect(new Rect(r.xMax - 1f, r.y, 1f, r.height), c);
        }

        private static void DrawDashed(Vector2 a, Vector2 b, Color c)
        {
            Handles.color = c;
            Handles.DrawDottedLine(a, b, 4f);
        }

        private static void DrawDashedBox(Rect r, Color c)
        {
            DrawDashed(new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), c);
            DrawDashed(new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax), c);
            DrawDashed(new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax), c);
            DrawDashed(new Vector2(r.xMin, r.yMax), new Vector2(r.xMin, r.yMin), c);
        }

        public static Color FateColor(BossObstacleFate fate)
        {
            switch (fate)
            {
                case BossObstacleFate.KeepAuto:
                case BossObstacleFate.KeepAtTarget:
                case BossObstacleFate.Stay:
                    return KeepColor;
                case BossObstacleFate.Ignore:
                    return IgnoreColor;
                default:
                    return EscapeColor;
            }
        }

        // ───────── 札の並び ─────────

        private bool EscapesUp(BossObstacleMapContext ctx, int index) => ctx.Obstacles[index].input.position.y >= _area.center.y;

        private string ChipText(BossObstacleMapContext ctx, int index) => (EscapesUp(ctx, index) ? "↑ " : "↓ ") + ctx.Obstacles[index].root.name;

        // 上へ逃げる物は上の帯、下へ逃げる物は下の帯に、元の横の場所の近くへ左から詰めて並べる（はみ出したら右から寄せる）。
        private void LayoutChips(BossObstacleMapContext ctx)
        {
            _chips.Clear();
            for (var band = 0; band < 2; band++)
            {
                var up = band == 0;
                var list = new List<int>();
                for (var i = 0; i < ctx.Obstacles.Count; i++)
                {
                    if (ctx.Outcomes[i].fate == BossObstacleFate.Escape && EscapesUp(ctx, i) == up)
                    {
                        list.Add(i);
                    }
                }

                list.Sort((a, b) => ctx.Obstacles[a].input.position.x.CompareTo(ctx.Obstacles[b].input.position.x));
                var y = up ? _rect.y + (StripHeight - ChipHeight) * 0.5f : _rect.yMax - StripHeight + (StripHeight - ChipHeight) * 0.5f;
                var rects = new Rect[list.Count];
                var cursor = _rect.x + 4f;
                for (var k = 0; k < list.Count; k++)
                {
                    var w = _chip.CalcSize(new GUIContent(ChipText(ctx, list[k]))).x + 18f;
                    var x = Mathf.Max(cursor, ToMap(ctx.Obstacles[list[k]].input.position).x - w * 0.5f);
                    rects[k] = new Rect(x, y, w, ChipHeight);
                    cursor = x + w + ChipGap;
                }

                var limit = _rect.xMax - 4f;
                for (var k = list.Count - 1; k >= 0; k--)
                {
                    rects[k].x = Mathf.Max(_rect.x + 4f, Mathf.Min(rects[k].x, limit - rects[k].width));
                    limit = rects[k].x - ChipGap;
                }

                for (var k = 0; k < list.Count; k++)
                {
                    _chips.Add((rects[k], list[k]));
                }
            }
        }

        // ───────── マウス ─────────

        private int _hoverIndex = -1;

        private void HandleMouse(BossObstacleMapContext ctx, Event e, Action<int, Vector2> onContextMenu, Action changed)
        {
            var mouse = e.mousePosition;
            switch (e.type)
            {
                case EventType.Repaint:
                    UpdateHover(ctx, mouse);
                    var now = _rect.Contains(mouse) ? HitAt(ctx, mouse) : -1;
                    if (now != _hoverIndex)
                    {
                        // マウスの動きの知らせが来ない窓でも、次の描き直しで点線が付いてくるように。
                        _hoverIndex = now;
                        changed?.Invoke();
                    }

                    break;

                case EventType.MouseMove when _rect.Contains(mouse):
                    // 乗せた物の元の場所を点線で出すので、動かすたびに描き直す。
                    var hover = HitAt(ctx, mouse);
                    if (hover != _hoverIndex)
                    {
                        _hoverIndex = hover;
                        changed?.Invoke();
                    }

                    break;

                case EventType.MouseDown when _rect.Contains(mouse):
                    if (e.button == 1)
                    {
                        var hit = HitAt(ctx, mouse);
                        if (hit >= 0)
                        {
                            Selected = ctx.Obstacles[hit].root;
                        }

                        onContextMenu?.Invoke(hit, mouse);
                        e.Use();
                        break;
                    }

                    if (e.button != 0)
                    {
                        break;
                    }

                    if (e.clickCount == 2)
                    {
                        var twice = HitAt(ctx, mouse);
                        if (twice >= 0)
                        {
                            Selection.activeTransform = ctx.Obstacles[twice].root;
                            EditorGUIUtility.PingObject(ctx.Obstacles[twice].root);
                        }

                        e.Use();
                        break;
                    }

                    if (!TryStartDrag(ctx, mouse))
                    {
                        var picked = HitAt(ctx, mouse);
                        Selected = picked >= 0 ? ctx.Obstacles[picked].root : null;
                    }

                    changed?.Invoke();
                    e.Use();
                    break;

                case EventType.MouseDrag when _drag != DragKind.None:
                    var world = ToWorld(mouse);
                    world = new Vector2(Mathf.Clamp(world.x, _area.xMin, _area.xMax), Mathf.Clamp(world.y, _area.yMin, _area.yMax));
                    if (_drag == DragKind.Slot)
                    {
                        BossObstacleEdits.MoveSlot(ctx, _dragIndex, world);
                    }
                    else if (_dragIndex < ctx.Obstacles.Count)
                    {
                        BossObstacleEdits.MoveTarget(ctx, _dragIndex, world);
                    }

                    changed?.Invoke();
                    e.Use();
                    break;

                case EventType.MouseUp when _drag != DragKind.None:
                case EventType.Ignore when _drag != DragKind.None:
                    EndDrag();
                    changed?.Invoke();
                    if (e.type == EventType.MouseUp)
                    {
                        e.Use();
                    }

                    break;
            }

            if (_drag != DragKind.None)
            {
                EditorGUIUtility.AddCursorRect(_rect, MouseCursor.MoveArrow);
            }
        }

        /// <summary>ドラッグをやめる（離したのが届かなかったときにも呼ぶ）。</summary>
        public void EndDrag()
        {
            if (_drag != DragKind.None)
            {
                BossObstacleEdits.EndDrag();
            }

            _drag = DragKind.None;
            _dragIndex = -1;
        }

        private bool TryStartDrag(BossObstacleMapContext ctx, Vector2 mouse)
        {
            // 残す物（地図の中の緑の形）。自動で残す物は置き場ごと動く。
            for (var i = ctx.Obstacles.Count - 1; i >= 0; i--)
            {
                var outcome = ctx.Outcomes[i];
                if (!outcome.Kept || !BoxAt(ctx, i, outcome.to).Contains(mouse) || ChipAt(mouse) >= 0)
                {
                    continue;
                }

                Selected = ctx.Obstacles[i].root;
                if (outcome.fate == BossObstacleFate.KeepAuto)
                {
                    Begin(DragKind.Slot, outcome.autoSlot, "ボス戦の障害物の置き場を動かす");
                }
                else
                {
                    Begin(DragKind.Target, i, "ボス戦の障害物の行き先を動かす");
                }

                return true;
            }

            // 空いている自動の置き場。
            for (var s = 0; s < ctx.AutoSlots.Length; s++)
            {
                if (ctx.ObstacleInSlot(s) < 0 && Vector2.Distance(ToMap(ctx.AutoSlots[s]), mouse) <= SlotRadius + 4f)
                {
                    Begin(DragKind.Slot, s, "ボス戦の障害物の置き場を動かす");
                    return true;
                }
            }

            return false;
        }

        private void Begin(DragKind kind, int index, string undoName)
        {
            _drag = kind;
            _dragIndex = index;
            BossObstacleEdits.BeginDrag(undoName);
        }

        private void UpdateHover(BossObstacleMapContext ctx, Vector2 mouse)
        {
            if (!_rect.Contains(mouse) || _drag != DragKind.None)
            {
                return;
            }

            var hit = HitAt(ctx, mouse);
            if (hit >= 0)
            {
                var outcome = ctx.Outcomes[hit];
                var how = outcome.fate == BossObstacleFate.KeepAuto
                    ? "・ドラッグで置き場を動かす（全ステージ共通）"
                    : outcome.Kept ? "・ドラッグで行き先を動かす（このステージ）" : "";
                Hover = $"{ctx.Obstacles[hit].root.name}: {ctx.FateLabel(hit)}{how}・押すと右で扱いを変える・右クリックでメニュー";
                if (outcome.Kept && ChipAt(mouse) < 0)
                {
                    EditorGUIUtility.AddCursorRect(_rect, MouseCursor.MoveArrow);
                }

                return;
            }

            for (var s = 0; s < ctx.AutoSlots.Length; s++)
            {
                if (ctx.ObstacleInSlot(s) < 0 && Vector2.Distance(ToMap(ctx.AutoSlots[s]), mouse) <= SlotRadius + 4f)
                {
                    Hover = $"自動の置き場{s + 1}（近くに合う障害物が無く、空いています）・ドラッグで動かす";
                    return;
                }
            }
        }

        // 札 → 地図の中の形（上に描いた物から）。
        private int HitAt(BossObstacleMapContext ctx, Vector2 mouse)
        {
            var chip = ChipAt(mouse);
            if (chip >= 0)
            {
                return chip;
            }

            for (var i = ctx.Obstacles.Count - 1; i >= 0; i--)
            {
                if (ctx.Outcomes[i].fate != BossObstacleFate.Escape && BoxAt(ctx, i, ctx.Outcomes[i].to).Contains(mouse))
                {
                    return i;
                }
            }

            return -1;
        }

        private int ChipAt(Vector2 mouse)
        {
            foreach (var (rect, index) in _chips)
            {
                if (rect.Contains(mouse))
                {
                    return index;
                }
            }

            return -1;
        }

        // ───────── 座標 ─────────

        // 遊べる範囲を札の帯の間いっぱいに（縦横どちらも収まる倍率で、真ん中にそろえる。上が +Y）。
        private float Scale => Mathf.Max(0.01f, Mathf.Min(_floor.width / Mathf.Max(0.01f, _area.width), _floor.height / Mathf.Max(0.01f, _area.height)));

        private Vector2 ToMap(Vector2 world) =>
            new Vector2(_floor.center.x + (world.x - _area.center.x) * Scale, _floor.center.y - (world.y - _area.center.y) * Scale);

        private Vector2 ToWorld(Vector2 map) =>
            new Vector2(_area.center.x + (map.x - _floor.center.x) / Scale, _area.center.y - (map.y - _floor.center.y) / Scale);

        // 障害物の当たり判定の箱（地図の上。小さすぎる物は押せる大きさまで広げる）。
        private Rect BoxAt(BossObstacleMapContext ctx, int index, Vector2 world)
        {
            var size = ctx.Obstacles[index].size * Scale;
            size = new Vector2(Mathf.Max(12f, size.x), Mathf.Max(12f, size.y));
            var c = ToMap(world);
            return new Rect(c.x - size.x * 0.5f, c.y - size.y * 0.5f, size.x, size.y);
        }
    }
}
