using System;
using MS2026.Fortress;
using UnityEditor;
using UnityEngine;

namespace MS2026.Fortress.EditorTools
{
    /// <summary>
    /// 敵ウェーブ タブのボスのページの「障害物の置き場（ボス戦）」（2026-12-01）。左に地図（<see cref="BossObstacleMapView"/>）、右に少しの欄と選んだ障害物。
    /// 自動の置き場・残す数・逃がす距離・動く秒数はボスの設定ファイル（全ステージ共通）、障害物ごとの指定は開いているステージに入る。
    /// </summary>
    public sealed class BossObstaclePanel
    {
        private const float SideWidth = 230f;
        private const float MaxMapWidth = 560f;
        private const float MinMapWidth = 220f;
        private const float MaxMapHeight = 470f;
        private const double PlayRepaintSeconds = 0.2;

        private static readonly string[] ModeLabels = { "残す", "端へ逃がす", "動かさない" };
        private static readonly BossObstacleMode[] Modes = { BossObstacleMode.Keep, BossObstacleMode.Escape, BossObstacleMode.Ignore };

        private readonly BossObstacleMapView _map = new BossObstacleMapView();
        private SerializedObject _serialized;
        private string _notice;
        private Action _repaint;
        private double _lastDraw;
        private double _lastPlayRepaint;
        private GUIStyle _footer;

        public void Draw(BossDefinition boss, Action repaint)
        {
            if (boss == null)
            {
                return;
            }

            _repaint = repaint;
            _lastDraw = EditorApplication.timeSinceStartup;
            if (_serialized == null || _serialized.targetObject != boss)
            {
                _serialized = new SerializedObject(boss);
                _map.Selected = null;
                _notice = null;
            }

            _serialized.Update();
            _map.Notify = text => _notice = text;
            var ctx = BossObstacleMapContext.Build(boss);

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("ボス戦の配置（障害物・砲台の扇・ボスの場所）", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(StatusText(ctx), EditorStyles.wordWrappedMiniLabel);
            if (Application.isPlaying)
            {
                var when = ctx.Live ? "直すとすぐ並べ直します" : "ボス戦が始まると、直した値で並べます";
                EditorGUILayout.LabelField($"Play 中: {when}。置き場・数・距離・秒数はボスの設定ファイルに残ります。障害物ごとの指定は Play を止めると戻ります。", EditorStyles.wordWrappedMiniLabel);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                var width = Mathf.Clamp(EditorGUIUtility.currentViewWidth - SideWidth - 64f, MinMapWidth, MaxMapWidth);
                while (width > MinMapWidth && BossObstacleMapView.HeightFor(ctx, width) > MaxMapHeight)
                {
                    width -= 10f;
                }

                using (new EditorGUILayout.VerticalScope(GUILayout.Width(width)))
                {
                    var rect = GUILayoutUtility.GetRect(width, BossObstacleMapView.HeightFor(ctx, width), GUILayout.Width(width));
                    _map.Draw(rect, ctx, (index, mouse) => ShowMenu(ctx, index), () => _repaint?.Invoke());
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        _map.ShowOriginals = EditorGUILayout.ToggleLeft(new GUIContent("元の場所を点線で出す", "全部の障害物の、ボス戦の前の場所を点線で重ねます（乗せた物・選んだ物はいつも出ます）。"), _map.ShowOriginals, GUILayout.Width(160f));
                        GUILayout.FlexibleSpace();
                        DrawLegend();
                    }
                }

                GUILayout.Space(8f);
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(SideWidth)))
                {
                    DrawSettings(ctx);
                    EditorGUILayout.Space(6);
                    DrawSweep(ctx.Boss);
                    DrawBossStop(ctx);
                    EditorGUILayout.Space(6);
                    DrawSelected(ctx);
                }
            }

            DrawFooter();
            KeepRepaintingInPlay();
        }

        /// <summary>ページを離れた（ドラッグの途中なら終える）。</summary>
        public void Leave() => _map.EndDrag();

        private static string StatusText(BossObstacleMapContext ctx)
        {
            if (ctx.Obstacles.Count == 0)
            {
                return "開いているシーンに、ボス戦で動かす障害物がありません（遊べる範囲の中の、道をふさぐ障害物が対象）。";
            }

            if (ctx.AnyRule)
            {
                var count = ctx.Obstacles.FindAll(o => o.rule != null).Count;
                return $"このステージ: 障害物ごとの指定（{count} 個に付いています。指定の無い物は端へ逃げます）。";
            }

            return $"このステージ: 自動（置き場に近い物から {Mathf.Min(ctx.AutoSlots.Length, ctx.Obstacles.Count)} 個を残し、残りは端へ。置き場は全ステージ共通）。";
        }

        // ───────── 右の欄 ─────────

        private void DrawSettings(BossObstacleMapContext ctx)
        {
            var formation = _serialized.FindProperty("formation");
            var labelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 80f;
            EditorGUI.BeginChangeCheck();
            using (new EditorGUI.DisabledScope(ctx.AnyRule))
            {
                EditorGUILayout.PropertyField(formation.FindPropertyRelative("autoKeepCount"), new GUIContent("残す数", "自動で残す障害物の数（このステージに指定が無いとき。全ステージ共通）。"));
            }

            EditorGUILayout.PropertyField(formation.FindPropertyRelative("escapeMargin"), new GUIContent("逃がす距離", "残さない障害物を、遊べる範囲の上下の端からさらに外へ出す距離（メートル）。"));
            EditorGUILayout.PropertyField(_serialized.FindProperty("obstacleSlideSeconds"), new GUIContent("動く秒数", "並び替えのとき、障害物が動く秒数。"));
            if (EditorGUI.EndChangeCheck())
            {
                _serialized.ApplyModifiedProperties();
                BossObstacleEdits.Replan();
            }

            EditorGUIUtility.labelWidth = labelWidth;

            if (ctx.AnyRule)
            {
                if (GUILayout.Button(new GUIContent("自動に戻す", "このステージの障害物の指定を全部外し、自動の置き場で残すやり方に戻します（Ctrl+Z で戻せます）。")))
                {
                    BossObstacleEdits.ClearAllRules(ctx);
                    _notice = "このステージを自動に戻しました。";
                }
            }
            else if (!SameAsDefault(ctx.Boss.formation))
            {
                if (GUILayout.Button(new GUIContent("置き場を初期値に戻す", "自動の置き場の場所（横・高さ）を最初の値に戻します（全ステージ共通）。")))
                {
                    var defaults = new BossFormationShape();
                    _serialized.FindProperty("formation.keepX01").floatValue = defaults.keepX01;
                    _serialized.FindProperty("formation.keepY01").vector2Value = defaults.keepY01;
                    _serialized.ApplyModifiedProperties();
                    BossObstacleEdits.Replan();
                }
            }
        }

        // 砲台の扇（ボスの設定ファイル）。1台ずつは地図の扇の端の丸で動かす。ここは4台まとめてそろえるのと、往復の速さ（4台共通）。
        private void DrawSweep(BossDefinition boss)
        {
            var uniform = BossObstacleEdits.FansUniform(boss, out var same);
            EditorGUILayout.LabelField(uniform ? "砲台の扇（地図の端の丸で1台ずつ）" : "砲台の扇（今は1台ずつ違います）", EditorStyles.miniBoldLabel);
            var labelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 80f;
            EditorGUI.BeginChangeCheck();
            var all = Mathf.Round(EditorGUILayout.Slider(new GUIContent("4台まとめて ±°", "4台の扇を全部、ボスの方を真ん中に上下この角度にそろえます（1台ずつ動かした分は消えます。Ctrl+Z で戻せます）。1台ずつは地図の扇の端の丸をドラッグします。"), uniform ? same : boss.sweepHalfAngle, 5f, 90f));
            if (EditorGUI.EndChangeCheck())
            {
                BossObstacleEdits.SetAllFans(boss, all);
                _serialized.Update();
            }

            EditorGUI.BeginChangeCheck();
            var speed = _serialized.FindProperty("sweepSpeedMultiplier");
            speed.floatValue = EditorGUILayout.Slider(new GUIContent("首振りの速さ", "扇を往復する速さ（ふだんの回る速さに掛ける倍率。1 でふだんと同じ。握るほど遅くなるのは同じ）。"), speed.floatValue, 0.05f, 3f);
            if (EditorGUI.EndChangeCheck())
            {
                _serialized.ApplyModifiedProperties();
                BossObstacleEdits.RefreshSweep();
            }

            EditorGUIUtility.labelWidth = labelWidth;
        }

        // ボスの止まる場所。地図でボスを動かした（手で置いた）ときだけ、今の割合と「自動に戻す」を出す。
        private void DrawBossStop(BossObstacleMapContext ctx)
        {
            var shape = ctx.Boss.formation;
            if (BossObstacleEdits.BossStopMarker() != null)
            {
                EditorGUILayout.Space(6);
                EditorGUILayout.LabelField("ボスの止まる場所: このステージの目印（地図でボスをドラッグすると目印が動きます）", EditorStyles.wordWrappedMiniLabel);
                return;
            }

            if (shape == null || !shape.bossStopManual)
            {
                return;
            }

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField($"ボスの止まる場所: 手で置いた（横 {shape.bossStopX01:0.00}・高さ {shape.bossStopY01:0.00}。全ステージ共通の割合）", EditorStyles.wordWrappedMiniLabel);
            if (GUILayout.Button(new GUIContent("ボスの場所を自動に戻す", "右端寄り・高さは真ん中・レーザーが届く所まで寄せる、最初のやり方に戻します（全ステージ共通。Ctrl+Z で戻せます）。")))
            {
                BossObstacleEdits.ResetBossStop(ctx.Boss);
                _notice = "ボスの止まる場所を自動に戻しました。";
            }
        }

        private static bool SameAsDefault(BossFormationShape shape)
        {
            if (shape == null)
            {
                return true;
            }

            var d = new BossFormationShape();
            return Mathf.Approximately(shape.keepX01, d.keepX01) && Vector2.Distance(shape.keepY01, d.keepY01) < 1e-4f;
        }

        private void DrawSelected(BossObstacleMapContext ctx)
        {
            var index = ctx.IndexOf(_map.Selected);
            if (index < 0)
            {
                EditorGUILayout.LabelField("障害物（地図の形・上下の札）を押すと、ここで扱いを変えられます。", EditorStyles.wordWrappedMiniLabel);
                return;
            }

            var obstacle = ctx.Obstacles[index];
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(obstacle.root.name, EditorStyles.boldLabel);
                    if (GUILayout.Button(new GUIContent("選ぶ", "ヒエラルキーで選びます。"), EditorStyles.miniButton, GUILayout.Width(40f)))
                    {
                        Selection.activeTransform = obstacle.root;
                        EditorGUIUtility.PingObject(obstacle.root);
                    }
                }

                EditorGUILayout.LabelField(ctx.FateLabel(index), EditorStyles.miniLabel);
                var current = obstacle.rule != null ? Array.IndexOf(Modes, obstacle.rule.mode) : -1;
                var picked = GUILayout.Toolbar(current, ModeLabels, EditorStyles.miniButton);
                if (picked != current && picked >= 0)
                {
                    // 残す: 今の行き先（自動の置き場など）で残す。そこから丸をドラッグで動かせる。
                    _notice = BossObstacleEdits.SetMode(ctx, index, Modes[picked], keepAtCurrentDestination: true);
                }

                if (obstacle.rule == null)
                {
                    EditorGUILayout.LabelField(ctx.AnyRule ? "指定なし（端へ逃げます）" : "指定なし（自動で決まります）", EditorStyles.wordWrappedMiniLabel);
                }
                else if (GUILayout.Button(new GUIContent("指定を外す", ctx.AnyRule ? "この障害物の指定を外します（指定の無い物は端へ逃げます）。" : "この障害物の指定を外します。"), EditorStyles.miniButton))
                {
                    BossObstacleEdits.ClearRule(ctx, index);
                }
            }
        }

        private static void DrawLegend()
        {
            Swatch(BossObstacleMapView.KeepColor, "残す");
            Swatch(BossObstacleMapView.EscapeColor, "端へ逃がす（上下の札）");
            Swatch(BossObstacleMapView.IgnoreColor, "動かさない");
            Swatch(BossObstacleMapView.FanColor, "砲台の扇");
        }

        private static void Swatch(Color color, string label)
        {
            var r = GUILayoutUtility.GetRect(10f, 10f, GUILayout.Width(10f));
            r.y += 4f;
            EditorGUI.DrawRect(r, color);
            GUILayout.Label(label, EditorStyles.miniLabel, GUILayout.ExpandWidth(false));
        }

        // ───────── 右クリック ─────────

        private void ShowMenu(BossObstacleMapContext ctx, int index)
        {
            var menu = new GenericMenu();
            if (index >= 0)
            {
                var rule = ctx.Obstacles[index].rule;
                var mode = rule != null ? rule.mode : (BossObstacleMode)(-1);
                var hasTarget = rule != null && rule.keepTarget != null;
                menu.AddDisabledItem(new GUIContent($"{ctx.Obstacles[index].root.name}（{ctx.FateLabel(index)}）"));
                menu.AddSeparator("");
                menu.AddItem(new GUIContent("残す（今の行き先で。丸をドラッグで動かせる）"), mode == BossObstacleMode.Keep && hasTarget,
                    () => _notice = BossObstacleEdits.SetMode(ctx, index, BossObstacleMode.Keep, keepAtCurrentDestination: true));
                menu.AddItem(new GUIContent("残す（元の場所のまま）"), mode == BossObstacleMode.Keep && !hasTarget,
                    () => _notice = BossObstacleEdits.SetMode(ctx, index, BossObstacleMode.Keep, keepAtCurrentDestination: false));
                menu.AddItem(new GUIContent("画面の端へ逃がす"), mode == BossObstacleMode.Escape,
                    () => _notice = BossObstacleEdits.SetMode(ctx, index, BossObstacleMode.Escape, false));
                menu.AddItem(new GUIContent("動かさない"), mode == BossObstacleMode.Ignore,
                    () => _notice = BossObstacleEdits.SetMode(ctx, index, BossObstacleMode.Ignore, false));
                if (rule != null)
                {
                    menu.AddSeparator("");
                    menu.AddItem(new GUIContent("指定を外す"), false, () => BossObstacleEdits.ClearRule(ctx, index));
                }

                menu.AddSeparator("");
                var root = ctx.Obstacles[index].root;
                menu.AddItem(new GUIContent("ヒエラルキーで選ぶ"), false, () =>
                {
                    Selection.activeTransform = root;
                    EditorGUIUtility.PingObject(root);
                });
            }

            if (ctx.AnyRule)
            {
                if (index >= 0)
                {
                    menu.AddSeparator("");
                }

                menu.AddItem(new GUIContent("自動に戻す（このステージの指定を全部外す）"), false, () =>
                {
                    BossObstacleEdits.ClearAllRules(ctx);
                    _notice = "このステージを自動に戻しました。";
                });
            }

            if (menu.GetItemCount() > 0)
            {
                menu.ShowAsContext();
            }
        }

        // ───────── 下の帯・Play 中の描き直し ─────────

        private void DrawFooter()
        {
            _footer ??= new GUIStyle(EditorStyles.wordWrappedMiniLabel) { richText = false };
            var text = _notice ?? _map.Hover ?? "緑の物・ボスはドラッグで動かす・扇の端の丸をドラッグでその砲台の扇のその端だけ・障害物や上下の札を押すと右で扱いを変える・右クリックでメニュー・Ctrl+Z で戻す";
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                GUILayout.Label(text, _footer);
            }

            if (_notice != null && Event.current.type == EventType.MouseDown)
            {
                _notice = null;
            }
        }

        // Play 中は障害物が動くので、ページが見えている間は時々描き直す。
        private void KeepRepaintingInPlay()
        {
            EditorApplication.update -= PlayTick;
            if (Application.isPlaying)
            {
                EditorApplication.update += PlayTick;
            }
        }

        private void PlayTick()
        {
            var now = EditorApplication.timeSinceStartup;
            if (!Application.isPlaying || now - _lastDraw > 1.0)
            {
                EditorApplication.update -= PlayTick;
                return;
            }

            if (now - _lastPlayRepaint >= PlayRepaintSeconds)
            {
                _lastPlayRepaint = now;
                _repaint?.Invoke();
            }
        }
    }
}
