using System.Collections.Generic;
using MS2026.GripInputBridge.Diagnostics;
using MS2026.GripInputBridge.Transports;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 診断画面（F8）。コントローラー・握力のLAN・対戦の部屋・このPCの様子を、全部1画面に出す（2026-12-23、ユーザー決定の「C」）。
/// <see cref="ArduinoSerialReader"/> が自分の GameObject に付ける（手で付けなくてよい）。この部品が有効な間だけ集めて描く。
/// 上から: いちばん重い問題の原因と直し方 → 握力の通り道（止まった所が赤）→ センサー4本とゲームに渡る握力 → 4つの表 → 起きたこと・ほかの問題。
/// 原因の見分け方は <see cref="GripDebugRules"/>、値の集め方は <see cref="GripDebugCollector"/>。
/// </summary>
[AddComponentMenu("")]
public sealed class GripRawValueOverlay : MonoBehaviour
{
    /// <summary>値を読む読み取り（付けた <see cref="ArduinoSerialReader"/>）。</summary>
    public ArduinoSerialReader reader;

    /// <summary>右上に出す、表示を出し入れするキー。</summary>
    public Key toggleKey = Key.F8;

    // 1920×1080 の大きさで組んで、画面に合わせて拡大・縮小する。
    private const float ReferenceWidth = 1920f;
    private const float ReferenceHeight = 1080f;
    private const float Margin = 20f;
    private const float Padding = 26f;
    private const float Gap = 14f;
    private const float RefreshInterval = 0.2f;

    private const float HeadHeight = 138f;
    private const float ChainHeight = 74f;
    private const float SensorRow = 38f;
    private const float TableRow = 31f;
    private const int TableRows = 9;
    private const int EventCount = 6;
    private const float DefaultOnThreshold = 0.132f;

    private static readonly Color Back = new Color32(0x11, 0x13, 0x30, 0xF2);
    private static readonly Color Cell = new Color32(0x2B, 0x2F, 0x63, 0xFF);
    private static readonly Color CellOff = new Color32(0x1D, 0x20, 0x47, 0xFF);
    private static readonly Color Track = new Color32(0x33, 0x37, 0x6F, 0xFF);
    private static readonly Color Line = new Color32(0x5A, 0x5F, 0xB0, 0xFF);
    private static readonly Color BadBack = new Color32(0x7A, 0x12, 0x30, 0xFF);
    private static readonly Color WarnBack = new Color32(0x6A, 0x47, 0x00, 0xFF);
    private static readonly Color OkBack = new Color32(0x0F, 0x4A, 0x3C, 0xFF);

    private static readonly Color White = Color.white;
    private static readonly Color Sub = new Color32(0xC9, 0xCB, 0xF2, 0xFF);
    private static readonly Color OkText = new Color32(0x6C, 0xF0, 0xB0, 0xFF);
    private static readonly Color WarnText = new Color32(0xFF, 0xD3, 0x5C, 0xFF);
    private static readonly Color BadText = new Color32(0xFF, 0x8F, 0xA3, 0xFF);
    private static readonly Color OffText = new Color32(0xA6, 0xA9, 0xD6, 0xFF);

    // 握力入力ブリッジのウィンドウと同じプレイヤー色（暗い背景で読めるよう少し明るくした物）。
    private static readonly Color[] SensorColors =
    {
        new Color32(0xFF, 0x6A, 0x6F, 0xFF),
        new Color32(0x5A, 0xA9, 0xFF, 0xFF),
        new Color32(0x5F, 0xD3, 0x94, 0xFF),
        new Color32(0xFF, 0xDB, 0x4D, 0xFF),
    };

    private readonly List<GripDebugEventLog.Entry> _events = new List<GripDebugEventLog.Entry>();
    private GripDebugCollector _collector;
    private float _nextRefresh;
    private float _onThreshold = DefaultOnThreshold;

    private GUIStyle _text;
    private GUIStyle _right;
    private GUIStyle _wrap;
    private GUIStyle _bold;
    private GUIStyle _big;
    private GUIStyle _number;

    private void Awake()
    {
        // 位置を自分で計算して描くので、OnGUI のレイアウトの準備は要らない。
        useGUILayout = false;
    }

    private void OnEnable()
    {
        _nextRefresh = 0f;
        _collector?.ResetRates();
        var settings = MS2026.GripInputBridge.GripInputBridge.LoadGameFilterSettings();
        _onThreshold = settings != null ? settings.onThreshold : DefaultOnThreshold;
    }

    private void Update()
    {
        if (reader == null || Time.unscaledTime < _nextRefresh)
        {
            return;
        }

        _nextRefresh = Time.unscaledTime + RefreshInterval;
        _collector ??= new GripDebugCollector(reader);
        _collector.Refresh();
        GripDebugEventLog.CopyNewest(_events, EventCount);
    }

    private void OnGUI()
    {
        if (reader == null || _collector == null || Event.current.type != EventType.Repaint)
        {
            return;
        }

        EnsureStyles();
        var oldMatrix = GUI.matrix;
        var oldDepth = GUI.depth;
        GUI.depth = -1000; // ほかのデバッグ表示より手前。
        var scale = Mathf.Max(0.3f, Mathf.Min(Screen.width / ReferenceWidth, Screen.height / ReferenceHeight));
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

        // 16:9 より横長の画面では、パネルも横に伸ばす。
        var panel = new Rect(Margin, Margin, Screen.width / scale - Margin * 2f, ReferenceHeight - Margin * 2f);
        Fill(panel, Back, 16f);
        var x = panel.x + Padding;
        var width = panel.width - Padding * 2f;
        var y = panel.y + 18f;

        DrawHead(new Rect(x, y, width, HeadHeight));
        y += HeadHeight + Gap;
        DrawChain(new Rect(x, y, width, ChainHeight));
        y += ChainHeight + Gap;
        y = DrawSensors(x, y, width) + Gap;
        y = DrawTables(x, y, width) + Gap;
        DrawBottom(new Rect(x, y, width, panel.yMax - y - 6f));

        GUI.matrix = oldMatrix;
        GUI.depth = oldDepth;
    }

    // ───────── いちばん重い問題 ─────────

    private void DrawHead(Rect rect)
    {
        var issue = _collector.Issues.Count > 0 ? _collector.Issues[0] : null;
        var checking = issue == null && IsStillChecking();
        Fill(rect, issue == null ? (checking ? Cell : OkBack) : issue.Level == GripDebugLevel.Bad ? BadBack : WarnBack, 12f);
        Label(new Rect(rect.xMax - 260f, rect.y + 6f, 244f, 26f), $"{toggleKey} で閉じる", _right, White, 18);

        var inner = new Rect(rect.x + 20f, rect.y + 10f, rect.width - 40f, rect.height - 20f);
        if (issue == null)
        {
            Label(new Rect(inner.x, inner.y + 8f, inner.width, 52f), checking ? "Arduinoをさがしています…" : "○ 問題は見つかりません", _big, White, 38);
            Label(new Rect(inner.x, inner.y + 66f, inner.width, 32f), checking ? "数秒かかります。終わると、結果がここに出ます。" : "下の数字は、今の様子です。", _text, White, 22);
            return;
        }

        var leftWidth = inner.width * 0.58f;
        var title = (issue.Level == GripDebugLevel.Bad ? "× " : "！ ") + issue.Cause;
        Label(new Rect(inner.x, inner.y, leftWidth, 50f), title, _big, White, FitSize(title, _big, 34, leftWidth));
        var sure = issue.Certain ? "確か" : "たぶん";
        Outline(new Rect(inner.x, inner.y + 58f, 84f, 32f), White);
        Label(new Rect(inner.x, inner.y + 58f, 84f, 32f), sure, _number, White, 20);
        Label(new Rect(inner.x + 98f, inner.y + 52f, leftWidth - 98f, 64f), issue.Why, _wrap, White, 21);

        var fixX = inner.x + leftWidth + 24f;
        var fixWidth = inner.xMax - fixX;
        Label(new Rect(fixX, inner.y - 2f, 200f, 28f), "直し方", _bold, White, 21);
        for (var i = 0; i < issue.Fixes.Length && i < 3; i++)
        {
            var text = $"{i + 1}. {issue.Fixes[i]}";
            Label(new Rect(fixX, inner.y + 27f + i * 31f, fixWidth, 31f), text, _text, White, FitSize(text, _text, 22, fixWidth));
        }
    }

    // 問題は無いが、まだ Arduino をさがしている途中（「問題なし」とは言えない）。
    private bool IsStillChecking()
    {
        var s = _collector.Snapshot;
        return s.SerialEnabled && !s.HasDevice && s.LastPorts == null && !(s.RelayMode && s.Relay.Receiver.IsFresh);
    }

    // ───────── 握力の通り道 ─────────

    private void DrawChain(Rect rect)
    {
        var chain = _collector.Chain;
        const float arrow = 26f;
        var width = (rect.width - arrow * (chain.Length - 1)) / Mathf.Max(1, chain.Length);
        for (var i = 0; i < chain.Length; i++)
        {
            var stage = chain[i];
            var cell = new Rect(rect.x + i * (width + arrow), rect.y, width, rect.height);
            Fill(cell, stage.Level == GripDebugLevel.Bad ? BadBack : stage.Level == GripDebugLevel.Warn ? WarnBack : stage.Level == GripDebugLevel.Off ? CellOff : Cell, 10f);
            var color = stage.Level == GripDebugLevel.Ok ? OkText : stage.Level == GripDebugLevel.Off ? OffText : White;
            Label(new Rect(cell.x + 14f, cell.y + 6f, width - 20f, 32f), $"{Mark(stage.Level)} {stage.Name}", _bold, color, 24);
            Label(new Rect(cell.x + 14f, cell.y + 38f, width - 20f, 30f), stage.Text, _text, color, FitSize(stage.Text, _text, 20, width - 20f));
            if (i < chain.Length - 1)
            {
                Label(new Rect(cell.xMax, cell.y, arrow, cell.height), "›", _number, Sub, 28);
            }
        }
    }

    // ───────── センサー ─────────

    private float DrawSensors(float x, float y, float width)
    {
        const float nameWidth = 190f;
        const float numberWidth = 120f;
        const float noteWidth = 470f;
        var barX = x + nameWidth;
        var barWidth = width - nameWidth - numberWidth * 3f - noteWidth - 30f;
        var numberX = barX + barWidth;
        var noteX = numberX + numberWidth * 3f + 30f;

        Label(new Rect(barX, y, barWidth, 26f), "握った強さ（白い線を超えると撃つ）", _text, Sub, 18);
        Label(new Rect(numberX, y, numberWidth, 26f), "届いた値", _right, Sub, 18);
        Label(new Rect(numberX + numberWidth, y, numberWidth, 26f), "変換後", _right, Sub, 18);
        Label(new Rect(numberX + numberWidth * 2f, y, numberWidth, 26f), "ならした後", _right, Sub, 18);
        y += 27f;

        var s = _collector.Snapshot;
        var needed = s.RelayMode ? 1 : s.DevicePlayerCount;
        for (var i = 0; i < s.Sensors.Length; i++)
        {
            // 棒と数字は毎フレームの値で描く（0.2秒ごとだと、握った感じとずれて見えるため）。
            var connected = reader.TryGetSensor(i, out var received, out var raw);
            var row = new Rect(x, y, width, SensorRow);
            Label(new Rect(row.x, row.y, nameWidth, SensorRow), $"センサー{i + 1}", _bold, SensorColors[i], 23);
            Bar(new Rect(barX, row.y + 8f, barWidth, SensorRow - 16f), connected ? raw : 0f, SensorColors[i]);
            Label(new Rect(numberX, row.y, numberWidth, SensorRow), connected ? Mathf.RoundToInt(received * GripSerialProtocol.SimpleFormatRawValueMax).ToString() : "—", _number, White, 23, TextAnchor.MiddleRight);
            Label(new Rect(numberX + numberWidth, row.y, numberWidth, SensorRow), connected ? raw.ToString("0.000") : "—", _number, White, 23, TextAnchor.MiddleRight);

            var used = s.RelayMode ? i == s.Relay.SensorNumber - 1 : i < needed;
            var sensor = s.Sensors[i];
            string note;
            Color color;
            if (!connected)
            {
                note = "届いていない";
                color = used || s.RelayMode ? BadText : OffText;
            }
            else if (sensor.Verdict != GripSensorVerdict.None)
            {
                note = (sensor.Verdict == GripSensorVerdict.Pinned ? "端に張り付き " : "動かない ") + GripDebugRules.Seconds(sensor.VerdictSeconds);
                color = WarnText;
            }
            else
            {
                note = raw >= _onThreshold ? "握っている" : "離している";
                color = White;
            }

            note += used ? (s.RelayMode ? "　→ このPCの砲台" : $"　→ P{i + 1}の砲台") : s.RelayMode ? string.Empty : "　（このPCでは使わない）";
            Label(new Rect(noteX, row.y, noteWidth, SensorRow), note, _text, color, 21);
            y += SensorRow;
        }

        // ゲームが実際に使う握力（実機＋キーボードを、ならした後）。センサーが届いているのに撃たない、を見分ける。
        var provider = MS2026.GripInputBridge.GripInputBridge.Provider;
        Fill(new Rect(x, y + 2f, width, 1f), Line, 0f);
        y += 5f;
        Label(new Rect(x, y, nameWidth, SensorRow), "ゲームの P1", _bold, White, 23);
        Bar(new Rect(barX, y + 8f, barWidth, SensorRow - 16f), provider.GetGripValue(0), White);
        Label(new Rect(numberX + numberWidth, y, numberWidth, SensorRow), provider.GetRawValue(0).ToString("0.000"), _number, White, 23, TextAnchor.MiddleRight);
        Label(new Rect(numberX + numberWidth * 2f, y, numberWidth, SensorRow), provider.GetGripValue(0).ToString("0.000"), _number, White, 23, TextAnchor.MiddleRight);
        var keyboard = MS2026.GripInputBridge.GripInputBridge.Simulator.GetRawValue(0) > 0f ? "（キーボード）" : string.Empty;
        Label(new Rect(noteX, y, noteWidth, SensorRow),
            (provider.IsGripping(0) ? "撃つ" : "撃たない") + keyboard + $"　P2 {provider.GetGripValue(1):0.00}  P3 {provider.GetGripValue(2):0.00}  P4 {provider.GetGripValue(3):0.00}",
            _text, provider.IsGripping(0) ? OkText : White, 21);
        return y + SensorRow;
    }

    private void Bar(Rect rect, float value, Color color)
    {
        Fill(rect, Track, rect.height * 0.5f);
        var filled = rect.width * Mathf.Clamp01(value);
        if (filled >= 1f)
        {
            Fill(new Rect(rect.x, rect.y, filled, rect.height), color, Mathf.Min(rect.height, filled) * 0.5f);
        }

        Fill(new Rect(rect.x + rect.width * _onThreshold - 1.5f, rect.y - 4f, 3f, rect.height + 8f), White, 0f);
    }

    // ───────── 4つの表 ─────────

    private float DrawTables(float x, float y, float width)
    {
        const float gap = 34f;
        var column = (width - gap * 3f) / 4f;
        DrawTable(new Rect(x, y, column, 0f), "コントローラー（このPC）", _collector.DeviceRows);
        DrawTable(new Rect(x + (column + gap), y, column, 0f), "握力のLAN", _collector.RelayRows);
        DrawTable(new Rect(x + (column + gap) * 2f, y, column, 0f), "対戦の部屋", _collector.RoomRows);
        DrawTable(new Rect(x + (column + gap) * 3f, y, column, 0f), "このPC", _collector.PcRows);
        return y + 38f + TableRow * TableRows;
    }

    private void DrawTable(Rect rect, string title, List<GripDebugCollector.Row> rows)
    {
        Label(new Rect(rect.x, rect.y, rect.width, 30f), title, _bold, White, 23);
        Fill(new Rect(rect.x, rect.y + 32f, rect.width, 2f), Line, 0f);
        for (var i = 0; i < rows.Count && i < TableRows; i++)
        {
            var row = rows[i];
            var y = rect.y + 38f + i * TableRow;

            // 入りきらない行があるときは、最後の行でそれを知らせる（黙って消さない）。
            if (i == TableRows - 1 && rows.Count > TableRows)
            {
                Label(new Rect(rect.x, y, rect.width, TableRow), $"ほか {rows.Count - TableRows + 1} 行", _text, OffText, 19);
                break;
            }

            var keyWidth = Mathf.Min(TextWidth(row.Key, _text, 19) + 4f, rect.width * 0.55f);
            Label(new Rect(rect.x, y, keyWidth, TableRow), row.Key, _text, Sub, 19);
            var valueWidth = rect.width - keyWidth - 12f;
            var color = row.Level == GripDebugLevel.Bad ? BadText : row.Level == GripDebugLevel.Warn ? WarnText : row.Level == GripDebugLevel.Off ? OffText : White;
            var size = FitSize(row.Value, _right, 20, valueWidth);
            var fits = TextWidth(row.Value, _right, size) <= valueWidth;

            // 縮めても入らない長い文は、始まりが見えるように左にそろえて、終わりを「…」にする。
            Label(new Rect(rect.xMax - valueWidth, y, valueWidth, TableRow), row.Value, fits ? _right : _text, color, size);
        }
    }

    // ───────── 起きたこと・ほかの問題 ─────────

    private void DrawBottom(Rect rect)
    {
        var issues = _collector.Issues;
        var others = issues.Count - 1;
        var logWidth = others > 0 ? rect.width * 0.6f : rect.width;
        Label(new Rect(rect.x, rect.y, logWidth, 30f), "起きたこと（新しい順）", _bold, White, 23);
        Fill(new Rect(rect.x, rect.y + 32f, logWidth, 2f), Line, 0f);
        var lines = Mathf.Max(0, Mathf.FloorToInt((rect.height - 36f) / 28f));
        for (var i = 0; i < _events.Count && i < lines; i++)
        {
            var entry = _events[i];
            var y = rect.y + 36f + i * 28f;
            Label(new Rect(rect.x, y, 100f, 28f), entry.Time.ToString("HH:mm:ss"), _text, Sub, 19);
            var color = entry.Level == GripDebugLevel.Bad ? BadText : entry.Level == GripDebugLevel.Warn ? WarnText : White;
            Label(new Rect(rect.x + 100f, y, logWidth - 100f, 28f), entry.Count > 1 ? $"（{entry.Count}回）{entry.Text}" : entry.Text, _text, color, 19);
        }

        if (others <= 0)
        {
            return;
        }

        var x = rect.x + logWidth + 34f;
        var width = rect.xMax - x;
        Label(new Rect(x, rect.y, width, 30f), $"ほかの問題（{others}）", _bold, White, 23);
        Fill(new Rect(x, rect.y + 32f, width, 2f), Line, 0f);
        for (var i = 1; i < issues.Count && i <= lines; i++)
        {
            var issue = issues[i];
            var more = i == lines && issues.Count - 1 > lines;
            var text = more ? $"ほか {issues.Count - i} 件" : $"{Mark(issue.Level)} {issue.Cause}{(issue.Certain ? string.Empty : "（たぶん）")}";
            var y = rect.y + 36f + (i - 1) * 28f;
            var size = FitSize(text, _text, 20, width);
            Label(new Rect(x, y, width, 28f), text, _text, issue.Level == GripDebugLevel.Bad ? BadText : WarnText, size);

            // 右が空いていれば、理由も続けて出す。
            var used = TextWidth(text, _text, size) + 14f;
            if (!more && !string.IsNullOrEmpty(issue.Why) && width - used > 120f)
            {
                Label(new Rect(x + used, y, width - used, 28f), issue.Why, _text, Sub, 17);
            }
        }
    }

    // ───────── 描く部品 ─────────

    private static string Mark(GripDebugLevel level) => level switch
    {
        GripDebugLevel.Ok => "○",
        GripDebugLevel.Warn => "！",
        GripDebugLevel.Bad => "×",
        _ => "－"
    };

    private static void Label(Rect rect, string text, GUIStyle style, Color color, int size)
    {
        style.fontSize = size;
        style.normal.textColor = color;
        style.Draw(rect, text, false, false, false, false);
    }

    private static void Label(Rect rect, string text, GUIStyle style, Color color, int size, TextAnchor anchor)
    {
        var old = style.alignment;
        style.alignment = anchor;
        Label(rect, text, style, color, size);
        style.alignment = old;
    }

    private static readonly GUIContent Measured = new GUIContent();

    private static float TextWidth(string text, GUIStyle style, int size)
    {
        // 「はみ出したら…にする」スタイルで測ると、幅がほぼ 0 になる。切らない設定にして測る。
        var clipping = style.clipping;
        style.clipping = TextClipping.Overflow;
        style.fontSize = size;
        Measured.text = text;
        var width = style.CalcSize(Measured).x;
        style.clipping = clipping;
        return width;
    }

    // 1行に入るように字を少しだけ小さくする（元の8割まで。それでも長ければ終わりが「…」になる）。
    private static int FitSize(string text, GUIStyle style, int size, float width)
    {
        var needed = TextWidth(text, style, size);
        return needed <= width ? size : Mathf.Max(Mathf.CeilToInt(size * 0.8f), Mathf.FloorToInt(size * width / needed));
    }

    private static void Fill(Rect rect, Color color, float radius)
    {
        GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, 0f, radius);
    }

    private static void Outline(Rect rect, Color color)
    {
        GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, 2f, rect.height * 0.5f);
    }

    private void EnsureStyles()
    {
        if (_text != null)
        {
            return;
        }

        // 余白・見た目の付かない空のスタイルから作る（行の位置を自分で決めるため）。
        _text = new GUIStyle { alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Ellipsis, wordWrap = false, font = GUI.skin.font };
        _right = new GUIStyle(_text) { alignment = TextAnchor.MiddleRight };
        _wrap = new GUIStyle(_text) { alignment = TextAnchor.UpperLeft, wordWrap = true };
        _bold = new GUIStyle(_text) { fontStyle = FontStyle.Bold };
        _big = new GUIStyle(_bold);
        _number = new GUIStyle(_text) { alignment = TextAnchor.MiddleCenter };
    }
}
