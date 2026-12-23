using System.Collections.Generic;
using System.Threading.Tasks;
using MS2026.Fortress.Net;
using MS2026.GripInputBridge;
using MS2026.GripInputBridge.Diagnostics;
using MS2026.GripInputBridge.Relay;
using MS2026.GripInputBridge.Transports;
using MS2026.UI.Game;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 診断画面（F8、<see cref="GripRawValueOverlay"/>）に出す様子を集める。1秒に数回 <see cref="Refresh"/> を呼ぶ。
/// 見つけた問題は <see cref="GripDebugRules"/> が決める。ここは今の値を読んで、表の行にするだけ。
/// </summary>
public sealed class GripDebugCollector
{
    /// <summary>表の1行。</summary>
    public struct Row
    {
        public string Key;
        public string Value;
        public GripDebugLevel Level;
    }

    private const float NetworkCheckInterval = 3f;
    private const float RateInterval = 1f;

    private readonly ArduinoSerialReader _reader;

    // 1秒あたりの回数を測る（前に測ったときの数）。
    private float _rateAt = -1f;
    private string _ratePort;
    private long _rateLines;
    private long _rateRejected;
    private long _rateSent;
    private long _rateAccepted;
    private int _rateFrame;
    private float _linesPerSecond = -1f;
    private float _rejectRatio;
    private float _sentPerSecond = -1f;
    private float _acceptedPerSecond = -1f;
    private float _fps = -1f;

    private Task<List<GripNetworkAdapter>> _networkTask;
    private List<GripNetworkAdapter> _adapters;
    private bool _networkChecked;
    private float _nextNetworkCheck;
    private readonly string _launchOptions;

    public GripDebugCollector(ArduinoSerialReader reader)
    {
        _reader = reader;
        var args = System.Environment.GetCommandLineArgs();
        _launchOptions = Application.isEditor ? "（エディタ）" : args.Length > 1 ? string.Join(" ", args, 1, args.Length - 1) : "なし";
    }

    public GripDebugSnapshot Snapshot { get; private set; } = new GripDebugSnapshot();
    public List<GripDebugIssue> Issues { get; private set; } = new List<GripDebugIssue>();
    public GripDebugStage[] Chain { get; private set; } = System.Array.Empty<GripDebugStage>();
    public List<Row> DeviceRows { get; } = new List<Row>();
    public List<Row> RelayRows { get; } = new List<Row>();
    public List<Row> RoomRows { get; } = new List<Row>();
    public List<Row> PcRows { get; } = new List<Row>();

    /// <summary>回数の測り直し（閉じていた間の分をまとめて数えないように、開いたときに呼ぶ）。</summary>
    public void ResetRates()
    {
        _rateAt = -1f;
        _linesPerSecond = _sentPerSecond = _acceptedPerSecond = _fps = -1f;
        _rejectRatio = 0f;
    }

    public void Refresh()
    {
        TickNetworkCheck();

        var s = new GripDebugSnapshot();
        FillDevice(s);
        FillRelay(s);
        MeasureRates(s);
        FillSensors(s);
        FillRoom(s);
        s.LinesPerSecond = _linesPerSecond;
        s.RejectRatio = _rejectRatio;
        s.Fps = _fps;
        s.NetworkChecked = _networkChecked;
        s.HasNetwork = _adapters != null && _adapters.Count > 0;

        Snapshot = s;
        Issues = GripDebugRules.Evaluate(s);
        Chain = GripDebugRules.BuildChain(s);
        BuildDeviceRows(s);
        BuildRelayRows(s);
        BuildRoomRows(s);
        BuildPcRows(s);
    }

    // ───────── 集める ─────────

    // ネットワークの一覧は、PCによっては取るのに時間がかかる。ゲームが止まらないよう別のスレッドで調べる。
    private void TickNetworkCheck()
    {
        if (_networkTask != null)
        {
            if (!_networkTask.IsCompleted)
            {
                return;
            }

            _adapters = _networkTask.Status == TaskStatus.RanToCompletion ? _networkTask.Result : null;
            _networkChecked = _adapters != null;
            _networkTask = null;
        }

        if (Time.unscaledTime >= _nextNetworkCheck)
        {
            _nextNetworkCheck = Time.unscaledTime + NetworkCheckInterval;
            _networkTask = Task.Run(GripNetworkAdapters.Read);
        }
    }

    private void FillDevice(GripDebugSnapshot s)
    {
        s.SerialEnabled = _reader.IsSerialEnabled;
        s.BaudRate = _reader.BaudRateInUse;
        s.DevicePlayerCount = _reader.devicePlayerCount;
        s.LastPorts = _reader.LastPortReports;
        s.LostPort = _reader.LostPortName;
        s.LostSecondsAgo = Time.unscaledTime - _reader.LostAt;
        s.HasDevice = _reader.TryGetSerialDiagnostics(out s.PortName, out s.Serial);
        for (var i = 0; i < s.Sensors.Length; i++)
        {
            s.DeviceHasData |= _reader.HasReceivedDataFor(i);
        }
    }

    private void FillRelay(GripDebugSnapshot s)
    {
        var relay = _reader.RelayStatus;
        s.RelayMode = relay != null;
        s.Relay = relay ?? default;
        s.OptionsError = _reader.RelayOptionsError ?? s.Relay.OptionsError;
    }

    private void FillSensors(GripDebugSnapshot s)
    {
        for (var i = 0; i < s.Sensors.Length; i++)
        {
            var sensor = new GripDebugSensor { Connected = _reader.TryGetSensor(i, out var received, out var raw), Received = received, Raw = raw };
            sensor.Verdict = _reader.SensorWatch.Get(i, out sensor.VerdictSeconds);

            // キーボードを放送しているテストでは、押しっぱなしの値が動かないのは当たり前。
            if (!s.HasDevice && s.Relay.Receiver.SenderIsTestSender)
            {
                sensor.Verdict = GripSensorVerdict.None;
            }

            s.Sensors[i] = sensor;
        }
    }

    private void FillRoom(GripDebugSnapshot s)
    {
        var session = GameSession.Active;
        var manager = NetworkManager.Singleton;
        s.OwnBuild = LanDiscovery.BuildId;
        s.Online = manager != null && manager.IsListening && (manager.IsServer || manager.IsConnectedClient);
        s.IsHost = s.Online && manager.IsServer;
        if (session == null)
        {
            var bootstrap = FortressNetworkBootstrap.Instance;
            s.Players = s.IsHost && bootstrap != null ? bootstrap.ClientIdToPlayerIndex.Count : s.Online ? 1 : 0;
            return;
        }

        s.HasLobby = true;
        s.Connecting = session.State == SessionState.Connecting;
        s.Players = s.Online ? session.Roster.PresentCount : 0;
        s.RoomProblem = session.LastProblem;
        s.RoomProblemSecondsAgo = Time.unscaledTime - session.LastProblemAt;
        if (s.IsHost)
        {
            foreach (var seat in session.Roster.seats)
            {
                s.WorstPingMs = Mathf.Max(s.WorstPingMs, seat.present && !seat.isHost ? seat.pingMs : 0);
            }
        }
        else if (s.Online)
        {
            s.WorstPingMs = ClientPing(manager);
        }

        var joinable = false;
        var busy = false;
        if (session.Discovery != null)
        {
            foreach (var host in session.Discovery.Hosts)
            {
                if (!host.sameBuild)
                {
                    s.OtherBuildAddress = host.address;
                    s.OtherBuild = host.reply.build;
                }
                else if (AutoMatchRules.IsJoinable(host))
                {
                    joinable = true;
                }
                else
                {
                    busy = true;
                }
            }
        }

        s.OnlyBusyRooms = busy && !joinable;
    }

    private static int ClientPing(NetworkManager manager)
    {
        var transport = manager.NetworkConfig != null ? manager.NetworkConfig.NetworkTransport : null;
        return transport != null && manager.IsConnectedClient ? (int)transport.GetCurrentRtt(NetworkManager.ServerClientId) : 0;
    }

    private void MeasureRates(GripDebugSnapshot s)
    {
        var now = Time.realtimeSinceStartup;
        var elapsed = now - _rateAt;
        if (_rateAt >= 0f && elapsed < RateInterval)
        {
            return;
        }

        var first = _rateAt < 0f;
        var port = s.HasDevice ? s.PortName : null;
        if (!first)
        {
            _fps = (Time.frameCount - _rateFrame) / elapsed;
            _sentPerSecond = s.RelayMode ? Mathf.Max(0f, (s.Relay.PacketsSent - _rateSent) / elapsed) : -1f;
            _acceptedPerSecond = s.RelayMode ? Mathf.Max(0f, (s.Relay.Receiver.PacketsAccepted - _rateAccepted) / elapsed) : -1f;
        }

        if (!first && port != null && port == _ratePort && s.Serial.LinesReceived >= _rateLines)
        {
            var lines = s.Serial.LinesReceived - _rateLines;
            _linesPerSecond = lines / elapsed;
            _rejectRatio = lines > 0 ? (s.Serial.LinesRejected - _rateRejected) / (float)lines : 0f;
        }
        else
        {
            // ポートが変わったばかり。次に測るまでは「まだ分からない」。
            _linesPerSecond = -1f;
            _rejectRatio = 0f;
        }

        _rateAt = now;
        _rateFrame = Time.frameCount;
        _ratePort = port;
        _rateLines = s.Serial.LinesReceived;
        _rateRejected = s.Serial.LinesRejected;
        _rateSent = s.Relay.PacketsSent;
        _rateAccepted = s.Relay.Receiver.PacketsAccepted;
    }

    // ───────── 表にする ─────────

    private static void Add(List<Row> rows, string key, string value, GripDebugLevel level = GripDebugLevel.Ok)
    {
        rows.Add(new Row { Key = key, Value = string.IsNullOrEmpty(value) ? "—" : value, Level = level });
    }

    private void BuildDeviceRows(GripDebugSnapshot s)
    {
        var rows = DeviceRows;
        rows.Clear();
        if (s.HasDevice)
        {
            Add(rows, "ポート", $"{s.PortName}  {s.BaudRate}bps");
            Add(rows, "届く行", s.LinesPerSecond >= 0f ? $"{s.LinesPerSecond:0.0} 行/秒" : "測っています…", s.LinesPerSecond >= 0f && s.LinesPerSecond < 5f ? GripDebugLevel.Warn : GripDebugLevel.Ok);
            Add(rows, "最後の行", double.IsInfinity(s.Serial.SecondsSinceLastLine) ? "まだ" : $"{s.Serial.SecondsSinceLastLine:0.00}秒前",
                s.Serial.SecondsSinceLastLine > 1d ? GripDebugLevel.Bad : GripDebugLevel.Ok);
            Add(rows, "読めない行", $"{s.Serial.LinesRejected} / {s.Serial.LinesReceived}", s.RejectRatio > 0f ? GripDebugLevel.Warn : GripDebugLevel.Ok);
            Add(rows, "届いた1行", GripSerialDiagnostics.ToVisibleText(s.Serial.LastLine, 30));
            if (s.Serial.LastRejectedLine != null)
            {
                Add(rows, "読めなかった1行", GripSerialDiagnostics.ToVisibleText(s.Serial.LastRejectedLine, 24), GripDebugLevel.Warn);
            }
        }
        else
        {
            Add(rows, "状態", !s.SerialEnabled ? "実機を読めないビルド" : _reader.IsSearchingPort ? "ポートをさがしています" :
                _reader.RetryInSeconds >= 0f ? $"{_reader.RetryInSeconds:0.0}秒後にさがし直す" : "さがしていない", s.SerialEnabled ? GripDebugLevel.Off : GripDebugLevel.Bad);
            Add(rows, "速さ・さがした回数", $"{s.BaudRate}bps・{_reader.PortSearchCount}回");
            var ports = _reader.PortReports;
            if (ports != null)
            {
                foreach (var report in ports)
                {
                    Add(rows, report.Port, PortText(report), report.State == GripPortState.Readable ? GripDebugLevel.Ok :
                        report.State == GripPortState.OpenFailed || report.State == GripPortState.Unreadable ? GripDebugLevel.Bad : GripDebugLevel.Off);
                }
            }
        }

        if (_reader.LostCount > 0)
        {
            Add(rows, "途中で切れた", $"{_reader.LostCount}回（最後は {GripDebugRules.Seconds(Time.unscaledTime - _reader.LostAt)}前）", GripDebugLevel.Warn);
        }
    }

    // 表の幅に入る短い文（機器の種類・様子）。
    private static string PortText(GripPortReport report)
    {
        var kind = report.KindText;
        var bracket = kind != null ? kind.IndexOf('（') : -1;
        var shortKind = kind == null ? "種類不明" : bracket > 0 ? kind.Substring(0, bracket) : kind;
        switch (report.State)
        {
            case GripPortState.Opening:
                return shortKind + "・開いています";
            case GripPortState.NotPresent:
                return "このPCに無い";
            case GripPortState.OpenFailed:
                return shortKind + (report.OpenAccessDenied ? "・使用中" : "・開けない");
            case GripPortState.Silent:
                return shortKind + "・何も届かない";
            case GripPortState.Unreadable:
                return shortKind + $"・読めない（{report.LinesReceived}行）";
            default:
                return shortKind + "・届いた";
        }
    }

    private void BuildRelayRows(GripDebugSnapshot s)
    {
        var rows = RelayRows;
        rows.Clear();
        if (!s.RelayMode)
        {
            Add(rows, "状態", "使っていない", GripDebugLevel.Off);
            Add(rows, "理由", s.OptionsError != null ? "起動オプションの間違い" : "-grip-sensor なしで起動", s.OptionsError != null ? GripDebugLevel.Bad : GripDebugLevel.Off);
            return;
        }

        var relay = s.Relay;
        var receiver = relay.Receiver;
        Add(rows, "このPCのセンサー", $"{relay.SensorNumber}番");
        Add(rows, "握力の出どころ", relay.Source == GripRelayInputSource.LocalDevice ? "このPCのArduino" :
            relay.Source == GripRelayInputSource.Relay ? "LANの放送" : "なし（キーボードだけ）", relay.Source == GripRelayInputSource.None ? GripDebugLevel.Bad : GripDebugLevel.Ok);
        Add(rows, "送っている放送", !relay.IsSending ? "なし" : Rate(_sentPerSecond) + (relay.HasLocalDevice ? string.Empty : "（キーボード）"),
            relay.IsSending ? GripDebugLevel.Ok : GripDebugLevel.Off);
        Add(rows, "受け取り口", relay.ListenError == null ? $"UDP {relay.ListenPort}" : $"UDP {relay.ListenPort} 使えない", relay.ListenError == null ? GripDebugLevel.Ok : GripDebugLevel.Bad);

        var expected = relay.Source != GripRelayInputSource.LocalDevice;
        Add(rows, "受け取った放送", receiver.IsFresh ? $"{Rate(_acceptedPerSecond)}（{receiver.PacketsAccepted}回）" : receiver.HasSender ? "止まっている" : "まだ無い",
            receiver.IsFresh ? GripDebugLevel.Ok : expected ? GripDebugLevel.Bad : GripDebugLevel.Off);
        Add(rows, "放送の送り主", receiver.HasSender ? $"{receiver.SenderName}{(receiver.SenderIsTestSender ? "（テスト）" : string.Empty)}  {GripDebugRules.Seconds(receiver.SecondsSinceLastPacket)}前" : "—",
            receiver.HasSender ? GripDebugLevel.Ok : GripDebugLevel.Off);
        Add(rows, "別の放送", receiver.OtherSenderName ?? "なし", receiver.OtherSenderName != null ? GripDebugLevel.Warn : GripDebugLevel.Ok);
        Add(rows, "形違い・関係ない通信", $"{receiver.WrongVersionPackets}回・{relay.ForeignPackets}回", receiver.WrongVersionPackets > 0 ? GripDebugLevel.Warn : GripDebugLevel.Ok);
    }

    private static string Rate(float perSecond) => perSecond >= 0f ? $"{perSecond:0} 回/秒" : "測っています…";

    private void BuildRoomRows(GripDebugSnapshot s)
    {
        var rows = RoomRows;
        rows.Clear();
        var session = GameSession.Active;
        if (session == null)
        {
            Add(rows, "状態", s.Online ? (s.IsHost ? "ホスト（ロビーなし）" : "参加中（ロビーなし）") : "ロビーなしで起動", GripDebugLevel.Off);
            var bootstrap = FortressNetworkBootstrap.Instance;
            Add(rows, "前の切断", bootstrap != null ? bootstrap.LastDisconnectReason ?? "なし" : "—");
            return;
        }

        var roster = session.Roster;
        Add(rows, "このPC", s.Online ? $"P{session.LocalSeat + 1}・{(s.IsHost ? "ホスト" : "参加")}" : StateText(session.State), s.Online ? GripDebugLevel.Ok : GripDebugLevel.Warn);
        Add(rows, "部屋", s.Online ? $"{GameSession.PhaseLabel(roster.phase)}・{s.Players} / {LobbyRoster.SeatCount}人" : "入っていない", s.Online ? GripDebugLevel.Ok : GripDebugLevel.Warn);
        Add(rows, "ホストのアドレス", s.Online || s.Connecting ? session.RoomAddress : "—");
        if (s.Online)
        {
            for (var i = 0; i < LobbyRoster.SeatCount; i++)
            {
                var seat = roster.seats[i];
                var own = i == session.LocalSeat;
                var text = !seat.present ? "いない" : seat.isHost ? "ホスト" : $"遅れ {(own && !s.IsHost ? s.WorstPingMs : seat.pingMs)}ms";
                Add(rows, $"P{i + 1}" + (own ? "（このPC）" : string.Empty), text, seat.present ? GripDebugLevel.Ok : GripDebugLevel.Off);
            }
        }
        else if (session.Discovery != null)
        {
            Add(rows, "見つけた部屋", $"{session.Discovery.Hosts.Count}個", session.Discovery.Hosts.Count > 0 ? GripDebugLevel.Ok : GripDebugLevel.Off);
            for (var i = 0; i < session.Discovery.Hosts.Count && i < 3; i++)
            {
                var host = session.Discovery.Hosts[i];
                Add(rows, host.address, host.sameBuild ? $"{host.reply.players}人・{GameSession.PhaseLabel(host.reply.phase)}" : $"ビルド違い（{host.reply.build}）",
                    host.sameBuild ? GripDebugLevel.Ok : GripDebugLevel.Bad);
            }
        }

        Add(rows, "前に切れた理由", s.RoomProblem != null ? $"{GripDebugRules.Seconds(s.RoomProblemSecondsAgo)}前  {s.RoomProblem}" : "なし", s.RoomProblem != null ? GripDebugLevel.Warn : GripDebugLevel.Ok);
    }

    private static string StateText(SessionState state) => state switch
    {
        SessionState.Browsing => "部屋をさがしています",
        SessionState.Connecting => "接続しています",
        SessionState.Leaving => "部屋を出ています",
        _ => "まだ入っていない"
    };

    private void BuildPcRows(GripDebugSnapshot s)
    {
        var rows = PcRows;
        rows.Clear();
        Add(rows, "PCの名前", System.Environment.MachineName);
        if (!_networkChecked)
        {
            Add(rows, "アドレス", "調べています…", GripDebugLevel.Off);
        }
        else if (_adapters.Count == 0)
        {
            Add(rows, "アドレス", "LANにつながっていない", GripDebugLevel.Bad);
        }
        else
        {
            for (var i = 0; i < _adapters.Count && i < 2; i++)
            {
                var adapter = _adapters[i];
                Add(rows, adapter.IsWireless ? "Wi-Fi" : "有線など", adapter.Address + (adapter.IsSelfAssigned ? "（仮）" : string.Empty), adapter.IsSelfAssigned ? GripDebugLevel.Warn : GripDebugLevel.Ok);
            }
        }

        // 版の番号を上げ忘れると、違うビルドでも同じ番号になる。後ろの英数字はビルドごとに変わるので、4台で見くらべられる。
        var guid = Application.buildGUID;
        Add(rows, "ビルド", Application.version + (string.IsNullOrEmpty(guid) ? string.Empty : $"  {guid.Substring(0, Mathf.Min(6, guid.Length))}"));
        Add(rows, "起動オプション", _launchOptions);
        Add(rows, "シーン", SceneNames());
        Add(rows, "FPS", s.Fps >= 0f ? $"{s.Fps:0}" : "測っています…", s.Fps >= 0f && s.Fps < 40f ? GripDebugLevel.Warn : GripDebugLevel.Ok);
        Add(rows, "画面・起動から", $"{Screen.width}×{Screen.height}・{GripDebugRules.Seconds(Time.realtimeSinceStartup)}");
    }

    private static string SceneNames()
    {
        // 重ねて読み込んだシーンは後ろに足されるので、いちばん後ろが今の画面。
        return SceneManager.sceneCount > 1
            ? $"{SceneManager.GetSceneAt(SceneManager.sceneCount - 1).name}（ほか{SceneManager.sceneCount - 1}）"
            : SceneManager.GetActiveScene().name;
    }
}
