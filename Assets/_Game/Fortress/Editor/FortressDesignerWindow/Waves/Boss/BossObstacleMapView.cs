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
    /// 緑の物（残す物）はドラッグでその物だけ動かす（自動のステージなら、まず障害物ごとの指定に切り替えて今の場所で止める）。障害物や札を押すと選ぶ、右クリックで扱いのメニュー、ダブルクリックでヒエラルキーで選ぶ。
    /// 4台の砲台が首を振る扇（レーザーの届く長さまで）も薄く描き、扇の端の丸をドラッグするとその砲台の扇のその端だけが動く（2026-12-02 から1台ずつ）。
    /// ボスの丸をドラッグすると、止まる場所（上下にゆれる真ん中。横と高さ）が変わる（2026-12-02。Play 中は動かせない）。
    /// </summary>
    public sealed class BossObstacleMapView
    {
        /// <summary>上下の札の帯の高さ（ピクセル）。</summary>
        public const float StripHeight = 28f;

        private const float ChipHeight = 20f;
        private const float ChipGap = 6f;
        private const float SlotRadius = 9f;
        private const float KnobRadius = 5f;
        private const int ArcSteps = 24;

        public static readonly Color KeepColor = new Color(0.31f, 0.82f, 0.54f);
        public static readonly Color EscapeColor = new Color(0.6f, 0.64f, 0.68f);
        public static readonly Color IgnoreColor = new Color(0.47f, 0.64f, 0.97f);
        public static readonly Color FanColor = new Color(1f, 0.8f, 0.38f);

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
            Target,
            Sweep,
            Boss
        }

        private readonly List<(Rect rect, int index)> _chips = new List<(Rect, int)>();
        private readonly List<(Vector2 map, int seat, bool upper)> _knobs = new List<(Vector2, int, bool)>();
        private bool _dragUpper;
        private int _hoverKnob = -1;
        private int _hoverFan = -1;
        private bool _hoverBoss;
        private DragKind _drag;
        private int _dragIndex = -1;
        private Rect _rect;
        private Rect _floor;
        private Rect _area;
        private GUIStyle _name;
        private GUIStyle _shadow;
        private GUIStyle _small;
        private GUIStyle _chip;

        /// <summary>お知らせを出す（画面下の帯。パネルが入れる）。</summary>
        public Action<string> Notify { get; set; }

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
            LayoutKnobs(ctx);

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
            DrawFans(ctx);

            // 届いたら負けの線・ボスの止まる所。
            var reachX = ToMap(new Vector2(layout.reachCenterX, 0f)).x;
            DrawDashed(new Vector2(reachX, _floor.y), new Vector2(reachX, _floor.yMax), new Color(BossColor.r, BossColor.g, BossColor.b, 0.5f));
            GUI.Label(new Rect(reachX + 4f, _floor.yMax - 16f, 140f, 14f), "ここまで来たら負け", new GUIStyle(_small) { normal = { textColor = new Color(BossColor.r, BossColor.g, BossColor.b, 0.85f) } });
            if (layout.bossRadius > 0f)
            {
                var stop = ToMap(layout.bossStop);
                var r = layout.bossRadius * Scale;
                var hot = _drag == DragKind.Boss || _hoverBoss;

                // 上下にゆれる幅（点線）。
                if (layout.bobAmplitude > 0.01f)
                {
                    var bob = layout.bobAmplitude * Scale;
                    var faint = new Color(BossColor.r, BossColor.g, BossColor.b, hot ? 0.7f : 0.4f);
                    DrawDashed(new Vector2(stop.x, stop.y - bob), new Vector2(stop.x, stop.y + bob), faint);
                    EditorGUI.DrawRect(new Rect(stop.x - 4f, stop.y - bob, 8f, 1f), faint);
                    EditorGUI.DrawRect(new Rect(stop.x - 4f, stop.y + bob, 8f, 1f), faint);
                }

                Handles.color = new Color(BossColor.r, BossColor.g, BossColor.b, hot ? 0.22f : 0.12f);
                Handles.DrawSolidDisc(stop, Vector3.forward, r);
                Handles.color = hot ? Color.white : new Color(BossColor.r, BossColor.g, BossColor.b, 0.75f);
                Handles.DrawWireDisc(stop, Vector3.forward, r);
                GUI.Label(new Rect(stop.x - 30f, stop.y - 8f, 60f, 16f), "ボス", new GUIStyle(_name) { normal = { textColor = BossColor } });
                if (!BossInRange(ctx))
                {
                    GUI.Label(new Rect(stop.x - 70f, stop.y + 8f, 140f, 14f), "レーザーが届かない", new GUIStyle(_small) { alignment = TextAnchor.MiddleCenter, normal = { textColor = BossColor } });
                }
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

            DrawKnobs(ctx);
            Handles.color = Color.white;
        }

        // 4台の扇（レーザーの届く長さまで）。Play 中は今の向きも線で出す。ボス戦の画面の外は描かない。
        private void DrawFans(BossObstacleMapContext ctx)
        {
            var layout = ctx.Layout;
            if (layout.turrets == null || ctx.Boss == null)
            {
                return;
            }

            var radius = ctx.LaserRange * Scale;
            var offset = _floor.position;
            var points = new Vector3[ArcSteps + 2];
            GUI.BeginClip(_floor);
            for (var i = 0; i < layout.turrets.Length; i++)
            {
                // 乗せている扇・動かしている扇だけ濃く。
                var hot = i == VisibleKnobSeat;
                ctx.Boss.GetTurretFan(i, out var up, out var down);
                var fill = new Color(FanColor.r, FanColor.g, FanColor.b, hot ? 0.12f : 0.05f);
                var edge = new Color(FanColor.r, FanColor.g, FanColor.b, hot ? 0.8f : 0.35f);
                var origin = ToMap(layout.turrets[i]) - offset;
                points[0] = origin;
                for (var k = 0; k <= ArcSteps; k++)
                {
                    var a = layout.turretAngle - down + (up + down) * k / ArcSteps;
                    points[k + 1] = origin + MapDir(a) * radius;
                }

                Handles.color = fill;
                Handles.DrawAAConvexPolygon(points);
                Handles.color = edge;
                Handles.DrawAAPolyLine(1.5f, points[0], points[1]);
                Handles.DrawAAPolyLine(1.5f, points[0], points[ArcSteps + 1]);
            }

            foreach (var (seat, direction) in ctx.LiveAims)
            {
                if (seat < layout.turrets.Length)
                {
                    var from = ToMap(layout.turrets[seat]) - offset;
                    Handles.color = new Color(1f, 1f, 1f, 0.8f);
                    Handles.DrawAAPolyLine(2f, from, from + new Vector2(direction.x, -direction.y) * radius);
                }
            }

            GUI.EndClip();
        }

        // 扇の端の丸（ドラッグで幅を変える）。乗せた・動かしているときは今の幅も出す。
        private void DrawKnobs(BossObstacleMapContext ctx)
        {
            var seat = VisibleKnobSeat;
            for (var k = 0; k < _knobs.Count; k++)
            {
                if (_knobs[k].seat != seat)
                {
                    continue;
                }

                var hot = k == _hoverKnob || IsDraggedKnob(k);
                Handles.color = new Color(0.08f, 0.1f, 0.13f, 0.9f);
                Handles.DrawSolidDisc(_knobs[k].map, Vector3.forward, KnobRadius + 1.5f);
                Handles.color = hot ? Color.white : new Color(FanColor.r, FanColor.g, FanColor.b, 0.95f);
                Handles.DrawSolidDisc(_knobs[k].map, Vector3.forward, hot ? KnobRadius + 1f : KnobRadius);
            }

            var label = _drag == DragKind.Sweep ? _knobs.FindIndex(n => n.seat == _dragIndex && n.upper == _dragUpper) : _hoverKnob;
            if (label >= 0 && label < _knobs.Count && ctx.Boss != null)
            {
                var p = _knobs[label].map;
                var r = new Rect(p.x + 8f, p.y - 9f, 56f, 18f);
                GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, new Color(0.08f, 0.1f, 0.13f, 0.9f), 0f, 4f);
                GUI.Label(r, EdgeText(ctx, _knobs[label].seat, _knobs[label].upper), _chip);
            }
        }

        private bool IsDraggedKnob(int k) => _drag == DragKind.Sweep && _knobs[k].seat == _dragIndex && _knobs[k].upper == _dragUpper;

        // 「上 30°」「下 20°」（真右からの角度）。
        private static string EdgeText(BossObstacleMapContext ctx, int seat, bool upper)
        {
            ctx.Boss.GetTurretFan(seat, out var up, out var down);
            return upper ? $"上 {up:0}°" : $"下 {down:0}°";
        }

        // 砲台の向き（0 度で真上、反時計回りが正）→ 地図の上の向き（下が +y）。
        private static Vector2 MapDir(float aimDegrees)
        {
            var r = aimDegrees * Mathf.Deg2Rad;
            return new Vector2(-Mathf.Sin(r), -Mathf.Cos(r));
        }

        // 扇の両端に丸を1つずつ（届く長さと画面の広さの短いほう。画面からはみ出すなら手前へ寄せる）。
        private void LayoutKnobs(BossObstacleMapContext ctx)
        {
            _knobs.Clear();
            var layout = ctx.Layout;
            if (layout.turrets == null || ctx.Boss == null)
            {
                return;
            }

            // 場所は4台分とも作る（つかむ判定に使う）。描くのは乗せている扇の2つだけ（<see cref="VisibleKnobSeat"/>。8つ並ぶと障害物と重なって見づらい）。
            var inner = new Rect(_floor.x + 8f, _floor.y + 8f, _floor.width - 16f, _floor.height - 16f);
            var distance = Mathf.Min(ctx.LaserRange, _area.width * 0.3f) * Scale;
            for (var i = 0; i < layout.turrets.Length; i++)
            {
                var origin = ToMap(layout.turrets[i]);
                ctx.Boss.GetTurretFan(i, out var up, out var down);
                foreach (var upper in new[] { true, false })
                {
                    var dir = MapDir(upper ? layout.turretAngle + up : layout.turretAngle - down);
                    var d = distance;
                    while (d > 14f && !inner.Contains(origin + dir * d))
                    {
                        d -= 4f;
                    }

                    _knobs.Add((origin + dir * Mathf.Max(d, 14f), i, upper));
                }
            }
        }

        // 丸を描いている扇（動かしている間はその扇、ふだんは乗せている扇。無ければ −1）。
        private int VisibleKnobSeat => _drag == DragKind.Sweep ? _dragIndex : _hoverFan;

        // つかめる丸: 見えている丸 → 障害物・札 → 隠れている丸（ほかの扇の丸）。
        // 2026-12-02「丸に近づくと、ほかの扇に判定を吸われて永遠につかめない」: 扇の重なりで乗せている扇が隣へ移っても、丸の上ならその丸をつかむ。
        private int PickKnob(BossObstacleMapContext ctx, Vector2 mouse)
        {
            if (!_rect.Contains(mouse))
            {
                return -1;
            }

            var visible = KnobAt(mouse, VisibleKnobSeat);
            if (visible >= 0)
            {
                return visible;
            }

            return HitAt(ctx, mouse) >= 0 ? -1 : KnobAt(mouse, -1);
        }

        // マウスの下の物（扇の丸 → 障害物・札 → 扇）を覚え直す。変わったら true。
        private bool TrackHover(BossObstacleMapContext ctx, Vector2 mouse)
        {
            var inside = _rect.Contains(mouse);
            var knob = PickKnob(ctx, mouse);
            var index = inside && knob < 0 ? HitAt(ctx, mouse) : -1;
            var boss = inside && knob < 0 && index < 0 && BossAt(ctx, mouse);
            var fan = knob >= 0 ? _knobs[knob].seat : inside && index < 0 && !boss ? StickyFanAt(ctx, mouse) : -1;
            if (knob == _hoverKnob && index == _hoverIndex && fan == _hoverFan && boss == _hoverBoss)
            {
                return false;
            }

            _hoverKnob = knob;
            _hoverIndex = index;
            _hoverFan = fan;
            _hoverBoss = boss;
            return true;
        }

        // 今乗せている扇の中にまだいるなら、その扇のまま（重なっている所で隣の扇へ移らない）。出たら入っている扇を探し直す。
        private int StickyFanAt(BossObstacleMapContext ctx, Vector2 mouse)
        {
            if (_hoverFan >= 0 && InFan(ctx, _hoverFan, mouse, 8f))
            {
                return _hoverFan;
            }

            return FanAt(ctx, mouse);
        }

        private bool InFan(BossObstacleMapContext ctx, int seat, Vector2 mouse, float marginDegrees)
        {
            var layout = ctx.Layout;
            if (layout.turrets == null || ctx.Boss == null || seat < 0 || seat >= layout.turrets.Length || !_floor.Contains(mouse))
            {
                return false;
            }

            var v = ToWorld(mouse) - layout.turrets[seat];
            return v.magnitude <= ctx.LaserRange + 0.5f && InFanAngle(ctx, seat, v, marginDegrees);
        }

        // 砲台から v の向きが、その砲台の扇（真右から上 up・下 down）の中か。
        private static bool InFanAngle(BossObstacleMapContext ctx, int seat, Vector2 v, float marginDegrees)
        {
            ctx.Boss.GetTurretFan(seat, out var up, out var down);
            var aim = Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg - 90f;
            var offset = Mathf.DeltaAngle(ctx.Layout.turretAngle, aim);
            return offset <= up + marginDegrees && offset >= -down - marginDegrees;
        }

        // マウスが入っている扇（重なっていれば近い砲台。端の丸に届くよう少し広めに見る）。
        private int FanAt(BossObstacleMapContext ctx, Vector2 mouse)
        {
            var layout = ctx.Layout;
            if (layout.turrets == null || ctx.Boss == null || !_floor.Contains(mouse))
            {
                return -1;
            }

            var world = ToWorld(mouse);
            var best = -1;
            var bestDistance = float.MaxValue;
            for (var i = 0; i < layout.turrets.Length; i++)
            {
                var v = world - layout.turrets[i];
                var distance = v.magnitude;
                if (distance <= ctx.LaserRange + 0.5f && distance < bestDistance && InFanAngle(ctx, i, v, 4f))
                {
                    best = i;
                    bestDistance = distance;
                }
            }

            return best;
        }

        // 丸の上か（seat が 0 以上ならその扇の丸だけ見る）。いちばん近い丸を返す。
        private int KnobAt(Vector2 mouse, int seat)
        {
            var best = -1;
            var bestDistance = KnobRadius + 4f;
            for (var k = 0; k < _knobs.Count; k++)
            {
                if (seat >= 0 && _knobs[k].seat != seat)
                {
                    continue;
                }

                var d = Vector2.Distance(_knobs[k].map, mouse);
                if (d <= bestDistance)
                {
                    best = k;
                    bestDistance = d;
                }
            }

            return best;
        }

        // ボスの丸の上か（小さくても押せるよう 14 ピクセルまでは広げる）。
        private bool BossAt(BossObstacleMapContext ctx, Vector2 mouse)
        {
            var layout = ctx.Layout;
            return layout.bossRadius > 0f && _floor.Contains(mouse) &&
                   Vector2.Distance(ToMap(layout.bossStop), mouse) <= Mathf.Max(14f, layout.bossRadius * Scale);
        }

        // 止まった所で、体の前の端にいちばん近い砲台のレーザーが届くか（ゲームの「届く距離まで寄せる」と同じ見方）。
        private static bool BossInRange(BossObstacleMapContext ctx)
        {
            var layout = ctx.Layout;
            if (layout.turrets == null || ctx.Boss == null || ctx.LaserRange <= 0f)
            {
                return true;
            }

            var front = layout.bossStop - new Vector2(layout.bossRadius * 0.9f * ctx.Boss.FrontExtent, 0f);
            var nearest = float.MaxValue;
            foreach (var turret in layout.turrets)
            {
                nearest = Mathf.Min(nearest, Vector2.Distance(turret, front));
            }

            return nearest <= ctx.LaserRange + 1e-3f;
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
                    if (_drag == DragKind.None && TrackHover(ctx, mouse))
                    {
                        // マウスの動きの知らせが来ない窓でも、次の描き直しで点線・扇の丸が付いてくるように。
                        changed?.Invoke();
                    }

                    break;

                case EventType.MouseMove when _rect.Contains(mouse):
                    // 乗せた物の元の場所・乗せた扇の丸を出すので、動かすたびに描き直す。
                    if (TrackHover(ctx, mouse))
                    {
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

                    var knob = PickKnob(ctx, mouse);
                    if (knob >= 0)
                    {
                        _dragUpper = _knobs[knob].upper;
                        Begin(DragKind.Sweep, _knobs[knob].seat, "ボス戦の砲台の扇の端を動かす");
                    }
                    else if (!TryStartDrag(ctx, mouse) && !TryStartBossDrag(ctx, mouse))
                    {
                        var picked = HitAt(ctx, mouse);
                        Selected = picked >= 0 ? ctx.Obstacles[picked].root : null;
                    }

                    changed?.Invoke();
                    e.Use();
                    break;

                case EventType.MouseDrag when _drag == DragKind.Sweep:
                    if (ctx.Layout.turrets != null && _dragIndex >= 0 && _dragIndex < ctx.Layout.turrets.Length)
                    {
                        var from = ToWorld(mouse) - ctx.Layout.turrets[_dragIndex];
                        var aim = Mathf.Atan2(from.y, from.x) * Mathf.Rad2Deg - 90f; // 砲台の向きは 0 度で真上
                        var offset = Mathf.DeltaAngle(ctx.Layout.turretAngle, aim); // 真右から上が +
                        BossObstacleEdits.SetFanEdge(ctx.Boss, _dragIndex, _dragUpper, _dragUpper ? offset : -offset);
                    }

                    changed?.Invoke();
                    e.Use();
                    break;

                case EventType.MouseDrag when _drag == DragKind.Boss:
                    var spot = ToWorld(mouse);
                    BossObstacleEdits.MoveBossStop(ctx, new Vector2(Mathf.Clamp(spot.x, _area.xMin, _area.xMax), Mathf.Clamp(spot.y, _area.yMin, _area.yMax)));
                    changed?.Invoke();
                    e.Use();
                    break;

                case EventType.MouseDrag when _drag != DragKind.None:
                    var world = ToWorld(mouse);
                    world = new Vector2(Mathf.Clamp(world.x, _area.xMin, _area.xMax), Mathf.Clamp(world.y, _area.yMin, _area.yMax));
                    if (_dragIndex < ctx.Obstacles.Count)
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
                EditorGUIUtility.AddCursorRect(_rect, _drag == DragKind.Sweep ? MouseCursor.RotateArrow : MouseCursor.MoveArrow);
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
                Begin(DragKind.Target, i, "ボス戦の障害物の行き先を動かす");
                if (outcome.fate == BossObstacleFate.KeepAuto)
                {
                    // 自動の置き場を動かすと、ほかの置き場や残る物まで変わってしまう。この物だけ動くよう、今の場所で止めてから動かす。
                    var notice = BossObstacleEdits.PinForDrag(ctx);
                    if (notice != null)
                    {
                        Notify?.Invoke(notice);
                    }
                }

                return true;
            }

            // 空いている自動の置き場は動かさない（動かすと近くの別の障害物を拾い、勝手に入れ替わるため）。
            return false;
        }

        // ボスの丸をつかむ（Play 中は、ゲームが決めた配置を写しているので動かさない）。
        private bool TryStartBossDrag(BossObstacleMapContext ctx, Vector2 mouse)
        {
            if (ctx.Live || !BossAt(ctx, mouse))
            {
                return false;
            }

            Selected = null;
            Begin(DragKind.Boss, -1, "ボスの止まる場所を動かす");
            return true;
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

            var knob = PickKnob(ctx, mouse);
            if (knob >= 0 && ctx.Boss != null)
            {
                ctx.Boss.GetTurretFan(_knobs[knob].seat, out var up, out var down);
                Hover = $"P{_knobs[knob].seat + 1} の扇の{(_knobs[knob].upper ? "上" : "下")}の端: ドラッグでこの端だけ動かす（今 上 {up:0}°・下 {down:0}°。真右からの角度）";
                EditorGUIUtility.AddCursorRect(_rect, MouseCursor.RotateArrow);
                return;
            }

            var hit = HitAt(ctx, mouse);
            if (hit >= 0)
            {
                var outcome = ctx.Outcomes[hit];
                var how = outcome.fate == BossObstacleFate.KeepAuto
                    ? "・ドラッグでこの物だけ動かす（このステージを障害物ごとの指定に切り替えます）"
                    : outcome.Kept ? "・ドラッグで動かす（このステージ）" : "";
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
                    Hover = $"自動の置き場{s + 1}（近くに合う障害物が無く、空いています）";
                    return;
                }
            }

            if (BossAt(ctx, mouse))
            {
                if (ctx.Live)
                {
                    Hover = "ボスの止まる場所: Play 中は動かせません（止めてから地図でドラッグしてください。次のボス戦から使われます）";
                    return;
                }

                var where = BossObstacleEdits.BossStopMarker() != null
                    ? "このステージの目印を動かします"
                    : "全ステージ共通の割合。手で置くと、レーザーの届く距離で寄せません";
                Hover = $"ボスの止まる場所（点線は上下にゆれる幅）: ドラッグで横・高さを動かす（{where}）";
                EditorGUIUtility.AddCursorRect(_rect, MouseCursor.MoveArrow);
                return;
            }

            var fan = StickyFanAt(ctx, mouse);
            if (fan >= 0 && ctx.Boss != null)
            {
                ctx.Boss.GetTurretFan(fan, out var fanUp, out var fanDown);
                Hover = $"P{fan + 1} の扇（ボス戦で首を振る範囲。レーザーの届く長さまで）: 端の丸をドラッグでその端だけ動かす（今 上 {fanUp:0}°・下 {fanDown:0}°）";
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
