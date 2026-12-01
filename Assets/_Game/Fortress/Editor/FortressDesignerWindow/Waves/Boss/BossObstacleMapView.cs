using System;
using MS2026.Fortress;
using UnityEditor;
using UnityEngine;

namespace MS2026.Fortress.EditorTools
{
    /// <summary>
    /// ボスのページの地図。ボス戦の並び（遊べる範囲・コア・4人・ボスの止まる所）と、障害物の元の場所 → 行き先を上から見た図で描く。
    /// 残す物の丸（自動の置き場・指定の行き先）をドラッグで動かす。障害物を押すと選ぶ、右クリックで扱いのメニュー。
    /// </summary>
    public sealed class BossObstacleMapView
    {
        private const float HandleRadius = 8f;
        private const float Pad = 1.5f;

        public static readonly Color KeepColor = new Color(0.36f, 0.86f, 0.55f);
        public static readonly Color EscapeColor = new Color(0.58f, 0.63f, 0.68f);
        public static readonly Color IgnoreColor = new Color(0.5f, 0.66f, 0.98f);

        private static readonly Color Outside = new Color(0.11f, 0.13f, 0.16f);
        private static readonly Color Floor = new Color(0.17f, 0.21f, 0.25f);
        private static readonly Color BossColor = new Color(0.95f, 0.45f, 0.5f);
        private static readonly Color TurretColor = new Color(0.7f, 0.78f, 0.85f);

        private enum DragKind
        {
            None,
            Slot,
            Target
        }

        private DragKind _drag;
        private int _dragIndex = -1;
        private Rect _bounds;
        private Rect _rect;
        private GUIStyle _label;

        /// <summary>選んでいる障害物（地図で押した物）。</summary>
        public Transform Selected { get; set; }

        /// <summary>マウスの下の物の説明（画面下の帯に出す。無ければ null）。</summary>
        public string Hover { get; private set; }

        public bool Dragging => _drag != DragKind.None;

        /// <summary>地図の縦横比（横 1 に対する縦）。</summary>
        public static float Aspect(BossObstacleMapContext ctx)
        {
            var b = WorldBounds(ctx);
            return Mathf.Clamp(b.height / Mathf.Max(0.01f, b.width), 0.3f, 1.2f);
        }

        public void Draw(Rect rect, BossObstacleMapContext ctx, Action<int, Vector2> onContextMenu, Action changed)
        {
            _label ??= new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(0.88f, 0.92f, 0.95f) } };
            _rect = rect;
            if (_drag == DragKind.None)
            {
                // ドラッグ中は地図の範囲を止める（動かした物で範囲が変わり、マウスの下がずれ続けないように）。
                _bounds = WorldBounds(ctx);
            }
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
            EditorGUI.DrawRect(_rect, Outside);
            var area = MapRect(layout.area);
            EditorGUI.DrawRect(area, Floor);
            DrawOutline(area, new Color(1f, 1f, 1f, 0.25f));
            GUI.Label(new Rect(area.x + 4f, area.y + 2f, 160f, 14f), "遊べる範囲（ボス戦の画面）", EditorStyles.miniLabel);

            // 届いたら負けの線・ボスの止まる所。
            var reachX = ToMap(new Vector2(layout.reachCenterX, 0f)).x;
            EditorGUI.DrawRect(new Rect(reachX, area.y, 1f, area.height), new Color(BossColor.r, BossColor.g, BossColor.b, 0.35f));
            if (layout.bossRadius > 0f)
            {
                var stop = ToMap(layout.bossStop);
                Handles.color = new Color(BossColor.r, BossColor.g, BossColor.b, 0.7f);
                Handles.DrawWireDisc(stop, Vector3.forward, layout.bossRadius * Scale);
                GUI.Label(new Rect(stop.x - 30f, stop.y - 8f, 60f, 16f), "ボス", _label);
            }

            // コアと4人。
            var core = ToMap(layout.core);
            Handles.color = new Color(0.95f, 0.97f, 0.98f);
            Handles.DrawSolidDisc(core, Vector3.forward, 6f);
            GUI.Label(new Rect(core.x - 20f, core.y + 6f, 40f, 14f), "コア", _label);
            if (layout.turrets != null)
            {
                for (var i = 0; i < layout.turrets.Length; i++)
                {
                    var p = ToMap(layout.turrets[i]);
                    EditorGUI.DrawRect(new Rect(p.x - 4f, p.y - 4f, 8f, 8f), TurretColor);
                    GUI.Label(new Rect(p.x + 4f, p.y - 7f, 24f, 14f), $"P{i + 1}", EditorStyles.miniLabel);
                }
            }

            // 障害物: 元の場所（輪）→ 行き先（塗り）。
            for (var i = 0; i < ctx.Obstacles.Count; i++)
            {
                var o = ctx.Obstacles[i];
                var outcome = ctx.Outcomes[i];
                var from = ToMap(o.input.position);
                var to = ToMap(outcome.to);
                var r = Mathf.Max(4f, o.input.radius * Scale);
                var color = FateColor(outcome.fate);
                var selected = o.root == Selected;
                Handles.color = new Color(color.r, color.g, color.b, 0.55f);
                Handles.DrawWireDisc(from, Vector3.forward, r);
                if ((to - from).sqrMagnitude > 4f)
                {
                    Handles.DrawAAPolyLine(2f, from, to);
                    DrawArrowHead(from, to, r);
                }

                Handles.color = new Color(color.r, color.g, color.b, outcome.Kept ? 0.85f : 0.4f);
                Handles.DrawSolidDisc(to, Vector3.forward, r);
                if (selected)
                {
                    Handles.color = Color.white;
                    Handles.DrawWireDisc(from, Vector3.forward, r + 3f);
                    Handles.DrawWireDisc(to, Vector3.forward, r + 3f);
                }

                if (IsDraggable(ctx, i))
                {
                    Handles.color = Color.white;
                    Handles.DrawWireDisc(to, Vector3.forward, Mathf.Max(r, HandleRadius));
                }
            }

            // 合う障害物が無い自動の置き場（空の丸）。
            for (var s = 0; s < ctx.AutoSlots.Length; s++)
            {
                if (ctx.ObstacleInSlot(s) < 0)
                {
                    var p = ToMap(ctx.AutoSlots[s]);
                    Handles.color = new Color(KeepColor.r, KeepColor.g, KeepColor.b, 0.8f);
                    Handles.DrawWireDisc(p, Vector3.forward, HandleRadius);
                }
            }

            foreach (var (slot, p) in SlotLabels(ctx))
            {
                GUI.Label(new Rect(p.x - 20f, p.y - HandleRadius - 15f, 40f, 14f), $"置き場{slot + 1}", _label);
            }

            Handles.color = Color.white;
        }

        private void DrawArrowHead(Vector2 from, Vector2 to, float r)
        {
            var dir = (to - from).normalized;
            var tip = to - dir * r;
            var side = new Vector2(-dir.y, dir.x);
            Handles.DrawAAPolyLine(2f, tip - dir * 6f + side * 4f, tip, tip - dir * 6f - side * 4f);
        }

        private static void DrawOutline(Rect r, Color c)
        {
            EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, 1f), c);
            EditorGUI.DrawRect(new Rect(r.x, r.yMax - 1f, r.width, 1f), c);
            EditorGUI.DrawRect(new Rect(r.x, r.y, 1f, r.height), c);
            EditorGUI.DrawRect(new Rect(r.xMax - 1f, r.y, 1f, r.height), c);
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

        // ───────── マウス ─────────

        private void HandleMouse(BossObstacleMapContext ctx, Event e, Action<int, Vector2> onContextMenu, Action changed)
        {
            var mouse = e.mousePosition;
            switch (e.type)
            {
                case EventType.Repaint:
                    UpdateHover(ctx, mouse);
                    break;

                case EventType.MouseDown when _rect.Contains(mouse):
                    if (e.button == 1)
                    {
                        var hit = ObstacleAt(ctx, mouse);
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

                    if (TryStartDrag(ctx, mouse))
                    {
                        e.Use();
                        break;
                    }

                    var picked = ObstacleAt(ctx, mouse);
                    Selected = picked >= 0 ? ctx.Obstacles[picked].root : null;
                    if (picked >= 0 && e.clickCount == 2)
                    {
                        Selection.activeTransform = Selected;
                        EditorGUIUtility.PingObject(Selected);
                    }

                    changed?.Invoke();
                    e.Use();
                    break;

                case EventType.MouseDrag when _drag != DragKind.None:
                    var world = ToWorld(mouse);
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
            // 自動の置き場（障害物が入っていても、入っていなくても）。
            for (var s = 0; s < ctx.AutoSlots.Length; s++)
            {
                if (Vector2.Distance(ToMap(ctx.AutoSlots[s]), mouse) <= HandleRadius + 4f)
                {
                    var inside = ctx.ObstacleInSlot(s);
                    Selected = inside >= 0 ? ctx.Obstacles[inside].root : Selected;
                    Begin(DragKind.Slot, s, "ボス戦の障害物の置き場を動かす");
                    return true;
                }
            }

            // 指定で残す物の行き先（その場に残す物は、ドラッグで行き先が決まる）。
            for (var i = 0; i < ctx.Obstacles.Count; i++)
            {
                var fate = ctx.Outcomes[i].fate;
                if ((fate == BossObstacleFate.KeepAtTarget || fate == BossObstacleFate.Stay) &&
                    Vector2.Distance(ToMap(ctx.Outcomes[i].to), mouse) <= Mathf.Max(HandleRadius, ctx.Obstacles[i].input.radius * Scale) + 2f)
                {
                    Selected = ctx.Obstacles[i].root;
                    Begin(DragKind.Target, i, "ボス戦の障害物の行き先を動かす");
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

            for (var s = 0; s < ctx.AutoSlots.Length; s++)
            {
                if (Vector2.Distance(ToMap(ctx.AutoSlots[s]), mouse) <= HandleRadius + 4f)
                {
                    var inside = ctx.ObstacleInSlot(s);
                    Hover = inside >= 0
                        ? $"自動の置き場{s + 1}（{ctx.Obstacles[inside].root.name}）・ドラッグで動かす（全ステージ共通）"
                        : $"自動の置き場{s + 1}（近くに合う障害物が無く、空いています）・ドラッグで動かす";
                    EditorGUIUtility.AddCursorRect(_rect, MouseCursor.MoveArrow);
                    return;
                }
            }

            var hit = ObstacleAt(ctx, mouse);
            if (hit >= 0)
            {
                var fate = ctx.Outcomes[hit].fate;
                var drag = fate == BossObstacleFate.KeepAtTarget || fate == BossObstacleFate.Stay ? "・丸をドラッグで行き先を動かす" : "";
                Hover = $"{ctx.Obstacles[hit].root.name}: {ctx.FateLabel(hit)}{drag}・右クリックで扱いを変える・ダブルクリックでヒエラルキーで選ぶ";
            }
        }

        private bool IsDraggable(BossObstacleMapContext ctx, int index)
        {
            var fate = ctx.Outcomes[index].fate;
            return fate == BossObstacleFate.KeepAuto || fate == BossObstacleFate.KeepAtTarget || fate == BossObstacleFate.Stay;
        }

        // 行き先の丸を先に（重なったら、動かした後の物を選ぶ）、次に元の場所の輪。
        private int ObstacleAt(BossObstacleMapContext ctx, Vector2 mouse)
        {
            for (var pass = 0; pass < 2; pass++)
            {
                for (var i = ctx.Obstacles.Count - 1; i >= 0; i--)
                {
                    var p = ToMap(pass == 0 ? ctx.Outcomes[i].to : ctx.Obstacles[i].input.position);
                    if (Vector2.Distance(p, mouse) <= Mathf.Max(7f, ctx.Obstacles[i].input.radius * Scale))
                    {
                        return i;
                    }
                }
            }

            return -1;
        }

        private System.Collections.Generic.IEnumerable<(int slot, Vector2 p)> SlotLabels(BossObstacleMapContext ctx)
        {
            for (var s = 0; s < ctx.AutoSlots.Length; s++)
            {
                yield return (s, ToMap(ctx.AutoSlots[s]));
            }
        }

        // ───────── 座標 ─────────

        // 縦横どちらも収まる倍率で、真ん中にそろえる（上が +Y）。
        private float Scale => Mathf.Max(0.01f, Mathf.Min(_rect.width / Mathf.Max(0.01f, _bounds.width), _rect.height / Mathf.Max(0.01f, _bounds.height)));

        private Vector2 ToMap(Vector2 world) =>
            new Vector2(_rect.center.x + (world.x - _bounds.center.x) * Scale, _rect.center.y - (world.y - _bounds.center.y) * Scale);

        private Vector2 ToWorld(Vector2 map) =>
            new Vector2(_bounds.center.x + (map.x - _rect.center.x) / Scale, _bounds.center.y - (map.y - _rect.center.y) / Scale);

        private Rect MapRect(Rect world)
        {
            var a = ToMap(new Vector2(world.xMin, world.yMax));
            var b = ToMap(new Vector2(world.xMax, world.yMin));
            return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
        }

        // 遊べる範囲に、逃げ先・元の場所・行き先が入るだけ広げる（縦横の比はそのまま）。
        private static Rect WorldBounds(BossObstacleMapContext ctx)
        {
            var area = ctx.Layout.area;
            var min = area.min;
            var max = area.max;
            for (var i = 0; i < ctx.Obstacles.Count; i++)
            {
                var r = ctx.Obstacles[i].input.radius;
                foreach (var p in new[] { ctx.Obstacles[i].input.position, ctx.Outcomes[i].to })
                {
                    min = Vector2.Min(min, p - Vector2.one * r);
                    max = Vector2.Max(max, p + Vector2.one * r);
                }
            }

            return Rect.MinMaxRect(min.x - Pad, min.y - Pad, max.x + Pad, max.y + Pad);
        }
    }
}
