using System.Collections.Generic;
using System.Linq;
using MS2026.Fortress;
using UnityEditor;
using UnityEngine;

namespace MS2026.Fortress.EditorTools
{
    /// <summary>
    /// 地図ページの見積もりの帯（いつも見える）。目標撃破数・1周・忙しさ・目標が出そろうまで・一番混む2秒・席ごとの負担、
    /// 気になる所（⚠）の数、シーンに無い湧き位置の行の数。値はすべて「全部すぐ倒せたとき」の目安。
    /// </summary>
    public sealed class WaveMetricsStrip
    {
        public static readonly Color WarnColor = new Color(1f, 0.68f, 0.3f);
        private static readonly Color BarColor = new Color(0.24f, 0.78f, 0.66f);

        private bool _showIssues;
        private GUIStyle _value;
        private GUIStyle _caption;

        /// <param name="targetKills">このウェーブの目標撃破数のプロパティ（ラベルを左右ドラッグで変えられる）。</param>
        public void Draw(WaveEntriesTarget target, WaveDefinition wave, SerializedProperty targetKills, WaveMapContext ctx, List<WavePlanIssue> waveIssues, WaveMapState state)
        {
            _value ??= new GUIStyle(EditorStyles.boldLabel) { fontSize = 12 };
            _caption ??= new GUIStyle(EditorStyles.miniLabel) { fontSize = 9 };

            var entries = wave.spawnEntries;
            var total = WavePlanChecks.CycleEnemies(wave);
            var cycle = WavePlanChecks.CycleSeconds(wave) + (wave.repeatUntilCleared ? wave.repeatGapSeconds : 0f);
            var rate = WavePlanChecks.EnemiesPerSecond(wave);
            var until = WavePlanChecks.SecondsUntilTargetSpawned(wave);
            var peak = EnemyWaveStats.PeakSpawns(entries, 2f);
            var loads = WaveSeatLoad.Compute(entries, ctx.Spawns, ctx.Seats, ctx.Core);
            var summary = WaveSeatLoad.Summarize(loads, ctx.Seats);
            var missing = entries.Count(e => e != null && !ctx.Has(e.spawnPointId));

            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(120)))
                {
                    var old = EditorGUIUtility.labelWidth;
                    EditorGUIUtility.labelWidth = 56f;
                    EditorGUILayout.PropertyField(targetKills, new GUIContent("目標", "このウェーブで、この数だけ倒したら次へ進みます。「目標」の文字を左右にドラッグしても変えられます。"));
                    EditorGUIUtility.labelWidth = old;
                    var e = Event.current;
                    if (e.type == EventType.ScrollWheel && GUILayoutUtility.GetLastRect().Contains(e.mousePosition))
                    {
                        targetKills.intValue = Mathf.Max(1, targetKills.intValue + (e.delta.y < 0f ? 10 : -10));
                        e.Use();
                    }
                }

                Metric("1周", $"{total}体 / {cycle:0.#}秒", "1周に出る数と、くり返すまでの待ちを入れた長さ。", false);
                Metric("忙しさ", $"{rate:0.#}体/秒", "1秒に何体来るか（全部すぐ倒せたとき）。", false);
                Metric("目標まで", until < 0f ? "出ません" : $"約{until:0}秒", until < 0f ? "目標の数が出ません（くり返しが OFF で数が足りない）。" : "目標の数が出そろうまでの秒数（最短）。", until < 0f);
                Metric("一番混む2秒", $"{peak}体", "どこか2秒の間に出る数の最大。爆弾やボスをこの山に混ぜると盛り上がります。", false);
                DrawSeats(loads, ctx, summary);

                GUILayout.FlexibleSpace();
                var problems = waveIssues?.Count ?? 0;
                if (problems > 0 || missing > 0)
                {
                    using (new EditorGUILayout.VerticalScope())
                    {
                        if (problems > 0 && GUILayout.Button(new GUIContent($"⚠ {problems}件", "気になる所。押すと下に中身を出します。"), EditorStyles.miniButton, GUILayout.Width(64)))
                        {
                            _showIssues = !_showIssues;
                        }

                        if (missing > 0)
                        {
                            var old = GUI.contentColor;
                            GUI.contentColor = WarnColor;
                            GUILayout.Label(new GUIContent($"シーンに無い湧き位置の行 {missing}本", "この行の敵は湧きません。時間の帯の灰色の棒を押して、右のつまみで湧き位置を選び直してください。"), EditorStyles.miniLabel);
                            GUI.contentColor = old;
                        }
                    }
                }
            }

            if (_showIssues && waveIssues != null)
            {
                foreach (var issue in waveIssues)
                {
                    EditorGUILayout.HelpBox(issue.Message, WaveDefinitionPanel.ToMessageType(issue.Level));
                }
            }
        }

        private void Metric(string caption, string value, string tooltip, bool warn)
        {
            using (new EditorGUILayout.VerticalScope(GUILayout.MinWidth(64)))
            {
                GUILayout.Label(new GUIContent(caption, tooltip), _caption);
                var old = GUI.contentColor;
                if (warn)
                {
                    GUI.contentColor = WarnColor;
                }

                GUILayout.Label(new GUIContent(value, tooltip), _value);
                GUI.contentColor = old;
            }
        }

        private void DrawSeats(float[] loads, WaveMapContext ctx, SeatLoadSummary summary)
        {
            using (new EditorGUILayout.VerticalScope(GUILayout.MinWidth(150)))
            {
                GUILayout.Label(new GUIContent("席ごとの1周の数", "斜めの湧き位置の敵は、となりの2つの席で半分ずつ数えます。席替えで人は回るので、席で数えます。"), _caption);
                using (new EditorGUILayout.HorizontalScope())
                {
                    var rect = GUILayoutUtility.GetRect(Mathf.Max(1, loads.Length) * 30f, 26f, GUILayout.ExpandWidth(false));
                    if (Event.current.type == EventType.Repaint && loads.Length > 0)
                    {
                        var max = Mathf.Max(1f, loads.Max());
                        for (var i = 0; i < loads.Length; i++)
                        {
                            var h = Mathf.Max(2f, loads[i] / max * 16f);
                            var x = rect.x + i * 30f;
                            var hot = summary.Warn && Mathf.Approximately(loads[i], loads.Max());
                            EditorGUI.DrawRect(new Rect(x + 9f, rect.y + 16f - h, 12f, h), hot ? WarnColor : BarColor);
                            GUI.Label(new Rect(x, rect.y + 15f, 30f, 12f), ShortSeat(ctx.Seats[i].Name), EditorStyles.centeredGreyMiniLabel);
                        }
                    }

                    var old = GUI.contentColor;
                    if (summary.Warn)
                    {
                        GUI.contentColor = WarnColor;
                    }

                    GUILayout.Label(summary.Text, EditorStyles.wordWrappedMiniLabel, GUILayout.MinWidth(120), GUILayout.MaxWidth(170));
                    GUI.contentColor = old;
                }
            }
        }

        private static string ShortSeat(string name) => name.EndsWith("の席") ? name.Substring(0, name.Length - 2) : name;
    }
}
