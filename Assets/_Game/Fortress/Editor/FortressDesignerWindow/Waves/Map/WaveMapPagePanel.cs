using System;
using System.Collections.Generic;
using System.Linq;
using MS2026.Fortress;
using UnityEditor;
using UnityEngine;

namespace MS2026.Fortress.EditorTools
{
    /// <summary>
    /// 「敵ウェーブ」タブの WAVE n のページ（地図に置く形・2026-11-30）。上から: 題名 → 見積もりの帯 →
    /// 左 敵の札／真ん中 地図＋時間の帯／右 ▶ 試しに流す＋選んだ群れのつまみ → 折りたたみ（このウェーブのきまり・行の表）→ 下の説明の帯。
    /// ボスのウェーブでは、群れの地図の代わりにボスの欄・障害物の置き場（<see cref="BossObstaclePanel"/>）・きまり。中身を描くのは各部品で、ここは並べるだけ。
    /// </summary>
    public sealed class WaveMapPagePanel
    {
        private const string PrefRulesFold = "MS2026.FortressDesigner.Wave.Map.RulesFold";
        private const string PrefTableFold = "MS2026.FortressDesigner.Wave.Map.TableFold";
        private const float PaletteWidth = 150f;
        private const float InspectorWidth = 240f;
        private const float Gap = 6f;
        private const float MaxMapSize = 520f;
        private const float MinMapSize = 200f;
        private const float MinSideMapWidth = 340f;

        /// <summary>▶ の最中に、これだけ描かれなければ止める（秒）。</summary>
        private const double PreviewOrphanSeconds = 2.0;

        private readonly WaveMapState _state = new WaveMapState();
        private readonly WaveMetricsStrip _metrics = new WaveMetricsStrip();
        private readonly WaveEnemyPalette _palette = new WaveEnemyPalette();
        private readonly WaveMapView _map = new WaveMapView();
        private readonly WaveTimeStrip _strip = new WaveTimeStrip();
        private readonly WaveGroupInspector _inspector = new WaveGroupInspector();
        private readonly WaveEntryListPanel _entryList = new WaveEntryListPanel();
        private readonly WaveEntryToolbar _toolbar = new WaveEntryToolbar();
        private readonly BossObstaclePanel _bossObstacles = new BossObstaclePanel();

        private WavePlan _lastPlan;
        private int _lastIndex = -1;
        private Action _repaint;
        private double _lastTick;
        private double _lastDraw;
        private float _previewLoop = 10f;
        private GUIStyle _footer;

        public void Draw(WavePlan plan, SerializedObject serialized, int index, EnemySpawnDirector director, HashSet<string> knownIds, List<WavePlanIssue> issues, Action repaint)
        {
            var wave = plan.Get(index);
            if (wave == null)
            {
                return;
            }

            _repaint = repaint;
            _lastDraw = EditorApplication.timeSinceStartup;
            if (plan != _lastPlan || index != _lastIndex)
            {
                _lastPlan = plan;
                _lastIndex = index;
                _state.SelectedIndex = -1;
                _state.ViewTime = 0f;
                _state.EndDrag();
                _bossObstacles.Leave();
                StopPreview();
            }

            if (Application.isPlaying && _state.Previewing)
            {
                StopPreview();
            }

            var e = Event.current;
            _state.ControlId = GUIUtility.GetControlID(FocusType.Passive);
            if (_state.DragKind != WaveMapDragKind.None && e.rawType == EventType.MouseDown)
            {
                // 前のドラッグの「離した」が届かなかった（Alt+Tab・ダイアログなど）。新しく押したので、古いドラッグは終わりにする。
                WaveMapEdit.End();
                _state.EndDrag();
            }
            if (e.type == EventType.Repaint)
            {
                _state.Hover = null;
            }

            var final = index == plan.Count - 1;
            var element = serialized.FindProperty($"waves.Array.data[{index}]");
            EditorGUILayout.LabelField($"{wave.DisplayLabel(index + 1)}{(final ? "（最終ウェーブ：目標を倒したらクリア）" : "")}", EditorStyles.boldLabel);
            WaveRouteSceneOverlay.Target(plan, index, director);

            if (wave.IsBossWave)
            {
                DrawBossPage(plan, serialized, element, wave, index, final);
                return;
            }

            var ctx = WaveMapContext.FromScene(director);
            var target = new WaveEntriesTarget(plan, serialized, element.propertyPath + ".spawnEntries", wave.spawnEntries, wave.DisplayLabel(index + 1));
            _state.ClampSelection(target.List.Count);

            _metrics.Draw(target, wave, element.FindPropertyRelative("targetKills"), ctx, issues.Where(i => i.Wave == index).ToList(), _state);
            if (Application.isPlaying)
            {
                // くり返さないウェーブには「次の周」が無い。直した行は、このウェーブが次に始まるとき（次の Play）から出る。
                var when = wave.repeatUntilCleared ? "直すと次の周から出ます" : "くり返さないウェーブなので、直した行は次にこのウェーブが始まるとき（次の Play）から出ます";
                EditorGUILayout.LabelField($"Play 中: {when}。湧き位置を動かした変更は、Play を止めると戻ります。", EditorStyles.wordWrappedMiniLabel);
            }

            DrawBody(target, ctx, wave, director, index);

            EditorGUILayout.Space(4);
            DrawRulesFold(plan, serialized, element, wave, index, final);
            DrawTableFold(target);
            DrawFooter();

            WaveMapDrag.DrawGhost(_state, target);
            FinishEvent(e);
        }

        /// <summary>試しに流すのをやめる（ページを離れたとき・Play に入ったとき）。</summary>
        public void StopPreview()
        {
            if (_state.Previewing)
            {
                EditorApplication.update -= TickPreview;
            }

            _state.Previewing = false;
        }

        // ───────── 本体（札・地図・帯・つまみ） ─────────

        private void DrawBody(WaveEntriesTarget target, WaveMapContext ctx, WaveDefinition wave, EnemySpawnDirector director, int index)
        {
            // 広いときは つまみを右の列に、細いときは地図の下に置く（地図を小さくしすぎない）。
            var width = Mathf.Max(PaletteWidth + MinMapSize + Gap, EditorGUIUtility.currentViewWidth - 32f);
            var sideBySide = width - PaletteWidth - InspectorWidth - Gap * 2f >= MinSideMapWidth;
            var centerWidth = sideBySide ? width - PaletteWidth - InspectorWidth - Gap * 2f : width - PaletteWidth - Gap;
            var mapSize = Mathf.Clamp(Mathf.Min(centerWidth, MaxMapSize), MinMapSize, MaxMapSize);
            var height = mapSize + Gap + WaveTimeStrip.Height;
            var inspectorHeight = WaveGroupInspector.NeededHeight(ctx);
            var fullHeight = sideBySide ? Mathf.Max(height, 26f + inspectorHeight) : height + Gap + 26f + inspectorHeight;
            var body = GUILayoutUtility.GetRect(width, fullHeight, GUILayout.ExpandWidth(true));

            var paletteRect = new Rect(body.x, body.y, PaletteWidth, height);
            var centerX = body.x + PaletteWidth + Gap;
            var mapRect = new Rect(centerX + (centerWidth - mapSize) * 0.5f, body.y, mapSize, mapSize);
            var stripRect = new Rect(centerX, body.y + mapSize + Gap, centerWidth, WaveTimeStrip.Height);
            Rect playRect, inspectorRect;
            if (sideBySide)
            {
                var sideX = centerX + centerWidth + Gap;
                playRect = new Rect(sideX, body.y, InspectorWidth, 20f);
                inspectorRect = new Rect(sideX, body.y + 26f, InspectorWidth, inspectorHeight);
            }
            else
            {
                var stackWidth = Mathf.Min(centerWidth, 360f);
                playRect = new Rect(centerX, body.y + height + Gap, stackWidth, 20f);
                inspectorRect = new Rect(centerX, playRect.yMax + 6f, stackWidth, inspectorHeight);
            }

            // Play 中にこのウェーブを再生しているときは、見ている時刻＝実際の時刻（地図の点・札の濃さ・札を落とす時刻も同じ線に合わせる）。
            var playhead = Playhead(director, index);
            if (playhead.HasValue)
            {
                _state.ViewTime = playhead.Value;
            }

            _palette.Draw(paletteRect, wave, ctx, _state);
            _map.Draw(mapRect, target, ctx, _state, (i, _) => WaveGroupMenu.Show(i, target, ctx, _state));
            _strip.Draw(stripRect, target, ctx, _state, playhead, (i, _) => WaveGroupMenu.Show(i, target, ctx, _state));

            _previewLoop = Mathf.Max(1f, EnemyWaveStats.LastSpawnTime(target.List) + (wave.repeatUntilCleared ? wave.repeatGapSeconds : 1f));
            using (new EditorGUI.DisabledScope(Application.isPlaying))
            {
                var label = _state.Previewing
                    ? new GUIContent("■ 止める", "試しに流すのを止めます。")
                    : new GUIContent("▶ 試しに流す", "赤い線を進めて、敵がコアへ向かう様子を地図に点で出します（1周をくり返す。障害物は避けない試しの絵）。");
                if (GUI.Button(playRect, label))
                {
                    if (_state.Previewing)
                    {
                        StopPreview();
                    }
                    else
                    {
                        _state.Previewing = true;
                        _lastTick = EditorApplication.timeSinceStartup;
                        EditorApplication.update += TickPreview;
                    }
                }
            }

            _inspector.Draw(inspectorRect, target, ctx, _state);
        }

        private void TickPreview()
        {
            var now = EditorApplication.timeSinceStartup;
            if (now - _lastDraw > PreviewOrphanSeconds)
            {
                // しばらく描かれていない＝ウィンドウを閉じた・別のタブにした。裏で回し続けない。
                StopPreview();
                return;
            }

            var dt = (float)Math.Min(0.1, now - _lastTick);
            _lastTick = now;
            _state.ViewTime += dt;
            if (_state.ViewTime > _previewLoop)
            {
                _state.ViewTime = 0f;
            }

            _repaint?.Invoke();
        }

        private static float? Playhead(EnemySpawnDirector director, int index)
        {
            if (!Application.isPlaying || director == null || !director.IsPlaying)
            {
                return null;
            }

            return FortressWaves.IsActive && FortressWaves.Phase == WavePhase.Combat && FortressWaves.WaveIndex == index
                ? director.ElapsedTime
                : (float?)null;
        }

        // ───────── 折りたたみ ─────────

        private static void DrawRulesFold(WavePlan plan, SerializedObject serialized, SerializedProperty element, WaveDefinition wave, int index, bool final)
        {
            var open = EditorGUILayout.Foldout(SessionState.GetBool(PrefRulesFold, false), "このウェーブのきまり（くり返し・名前・発表の一言・合間）", true);
            SessionState.SetBool(PrefRulesFold, open);
            if (!open)
            {
                return;
            }

            using (new EditorGUI.IndentLevelScope())
            {
                WaveDefinitionPanel.DrawRules(element, wave);
                var routes = EditorGUILayout.ToggleLeft(
                    new GUIContent("Scene ビューに、このウェーブの敵のルートを表示（赤い線）", "ゲームの発表で見せる赤い線と同じ計算です。オレンジの線はコアまで行けない道。"),
                    WaveRouteSceneOverlay.Enabled);
                if (routes != WaveRouteSceneOverlay.Enabled)
                {
                    WaveRouteSceneOverlay.Enabled = routes;
                }

                if (index > 0)
                {
                    WaveDefinitionPanel.DrawCopyFromPrevious(plan, serialized, index);
                }

                WaveDefinitionPanel.DrawAfter(element, wave, final);
            }
        }

        private void DrawTableFold(WaveEntriesTarget target)
        {
            var open = EditorGUILayout.Foldout(SessionState.GetBool(PrefTableFold, false), "行の表（数字で直す）", true);
            SessionState.SetBool(PrefTableFold, open);
            if (!open)
            {
                return;
            }

            // 選んでいる行は地図・帯と同じ1つ。
            _entryList.SelectedIndex = _state.SelectedIndex;
            _entryList.Draw(target);
            _toolbar.Draw(target, _entryList);
            _state.SelectedIndex = _entryList.SelectedIndex;
            _state.ClampSelection(target.List.Count);
        }

        private void DrawBossPage(WavePlan plan, SerializedObject serialized, SerializedProperty element, WaveDefinition wave, int index, bool final)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField($"ボス戦（{wave.boss.name}）: 湧きの行と目標撃破数は使いません。ボスを倒す（またはボスがコアに届いてもコアが残る）と終わります。", EditorStyles.wordWrappedLabel);
                EditorGUILayout.PropertyField(element.FindPropertyRelative("boss"), new GUIContent("ボス", "このウェーブのボス。空にすると、ふつうのウェーブ（地図で組む）に戻ります。"));
            }

            if (Application.isPlaying)
            {
                DrawBossJump(index);
            }

            _bossObstacles.Draw(wave.boss, _repaint);
            EditorGUILayout.Space(4);
            DrawRulesFold(plan, serialized, element, wave, index, final);
        }

        // Play 中のテスト用: 今いる菌を消して、このボスウェーブの並び替え（FINAL WAVE の帯）から始める（2026-12-02）。Host／オフラインだけ。
        private static void DrawBossJump(int index)
        {
            var active = FortressWaves.IsActive;
            var authority = Net.FortressNet.HasSimulationAuthority;
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                using (new EditorGUI.DisabledScope(!active || !authority))
                {
                    if (GUILayout.Button(new GUIContent("▶ ボス戦へ飛ぶ（並び替えから）", "今いる菌を消して、このボスウェーブの並び替え（FINAL WAVE の帯）→ WARNING → 登場から始めます。ボス戦の途中で押すと、並び替えからやり直します。残り時間は戻りません。"), GUILayout.Height(24f), GUILayout.Width(240f)))
                    {
                        SwarmSystem.Current?.ClearAll();
                        FortressWaves.DebugJumpTo(index);
                    }
                }

                var note = !active ? "試合が始まってウェーブが動いてから押せます。"
                    : !authority ? "ネット対戦の Client では押せません（Host で押してください）。"
                    : $"今: {WavePlayControls.PhaseName(FortressWaves.Phase)}";
                GUILayout.Label(note, EditorStyles.wordWrappedMiniLabel);
            }
        }

        // ───────── 下の帯・後始末 ─────────

        private void DrawFooter()
        {
            _footer ??= new GUIStyle(EditorStyles.wordWrappedMiniLabel) { richText = false };
            var text = _state.CurrentNotice ?? _state.Hover ?? "札を地図の丸へ運ぶ ・ 群れの札や棒を押すと右で直す ・ ホイールで数 ・ 右クリックで便利メニュー ・ Ctrl+Z で戻す";
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                GUILayout.Label(text, _footer);
            }
        }

        private void FinishEvent(Event e)
        {
            if (_state.DragKind == WaveMapDragKind.None)
            {
                return;
            }

            if (e.rawType == EventType.MouseDrag)
            {
                _repaint?.Invoke();
            }
            else if (e.rawType == EventType.MouseUp)
            {
                // どの部品も受け取らなかった（帯の上に札を落とした、など）→ 何もせずに運ぶのをやめる。
                WaveMapEdit.End();
                _state.EndDrag();
                _repaint?.Invoke();
            }
        }
    }
}
