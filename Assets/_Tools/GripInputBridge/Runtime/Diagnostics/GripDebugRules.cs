using System.Collections.Generic;
using MS2026.GripInputBridge.Relay;
using MS2026.GripInputBridge.Transports;

namespace MS2026.GripInputBridge.Diagnostics
{
    /// <summary>
    /// 集めた様子（<see cref="GripDebugSnapshot"/>）から、問題の原因と直し方を見分ける（純粋・テストあり）。
    /// 直接確かめられたことは「確か」、様子からの推測は「たぶん」に分け、推測を言い切らない。
    /// </summary>
    public static class GripDebugRules
    {
        // Arduino の送信がこれより少ないと、握ってからの反応が目に見えて遅れる。
        private const float LowLinesPerSecond = 5f;
        private const float HighRejectRatio = 0.2f;
        private const int HighPingMs = 60;
        private const float LowFps = 40f;

        // つながらなかった・切れた知らせを、いちばん上に出しておく秒数。
        private const double RecentProblemSeconds = 60d;

        private const string LauncherHint = "4台をつなぐときは「センサーNで起動」のアイコンから起動する";

        /// <summary>見つかった問題（重い順。同じ重さなら、握力の通り道の手前から）。無ければ空。</summary>
        public static List<GripDebugIssue> Evaluate(GripDebugSnapshot s)
        {
            var issues = new List<GripDebugIssue>();
            AddSetup(s, issues);
            AddDevice(s, issues);
            AddSensors(s, issues);
            AddRelay(s, issues);
            AddRoom(s, issues);
            AddPerformance(s, issues);

            // 並びを保ったまま、重い物を前へ（List.Sort は同じ重さの順番を保たない）。
            var sorted = new List<GripDebugIssue>(issues.Count);
            sorted.AddRange(issues.FindAll(issue => issue.Level == GripDebugLevel.Bad));
            sorted.AddRange(issues.FindAll(issue => issue.Level != GripDebugLevel.Bad));
            return sorted;
        }

        /// <summary>握力の通り道の6か所の様子。</summary>
        public static GripDebugStage[] BuildChain(GripDebugSnapshot s)
        {
            var relayFresh = s.RelayMode && s.Relay.Receiver.IsFresh;
            var remote = !s.HasDevice && relayFresh;
            var remoteName = remote ? s.Relay.Receiver.SenderName + " にある" : null;
            return new[]
            {
                SensorStage(s),
                ArduinoStage(s, remoteName),
                UsbStage(s, remoteName),
                RelayStage(s, relayFresh),
                InputStage(s),
                RoomStage(s)
            };
        }

        // ───────── 起動のしかた・ネットワーク ─────────

        private static void AddSetup(GripDebugSnapshot s, List<GripDebugIssue> issues)
        {
            if (s.OptionsError != null)
            {
                issues.Add(new GripDebugIssue(GripDebugLevel.Bad, true, "起動オプションが間違っています", s.OptionsError,
                    "ゲームを閉じ、「センサーNで起動」のアイコンから起動し直す",
                    "アイコンが無ければ make_sensor_shortcuts.bat で作り直す"));
            }

            if (s.NetworkChecked && !s.HasNetwork && (s.RelayMode || s.HasLobby))
            {
                issues.Add(new GripDebugIssue(s.RelayMode ? GripDebugLevel.Bad : GripDebugLevel.Warn, true,
                    "このPCはネットワークにつながっていません", "使えるLANのアドレスが1つもありません。",
                    "LANケーブルを両側とも挿し直す", "ハブの電源と、差し込み口のランプを見る"));
            }

            if (s.RelayMode && s.Relay.ListenError != null)
            {
                issues.Add(new GripDebugIssue(GripDebugLevel.Bad, true, "握力の放送を受け取る準備に失敗しました", s.Relay.ListenError,
                    "このPCでゲームが2つ動いていないか見て、1つにする", "ほかのPCと同じセンサー番号になっていないか確かめる", "ゲームを起動し直す"));
            }
        }

        // ───────── このPCの Arduino ─────────

        private static void AddDevice(GripDebugSnapshot s, List<GripDebugIssue> issues)
        {
            // LAN の放送で動けているPCには、Arduino が無くて当たり前。
            var relayFresh = s.RelayMode && s.Relay.Receiver.IsFresh;
            if (!s.SerialEnabled)
            {
                if (!relayFresh)
                {
                    issues.Add(new GripDebugIssue(GripDebugLevel.Bad, true, "このビルドはArduinoを読めません",
                        "実機通信（MS2026_GRIP_SERIAL_ENABLED）が無いまま作られています。", "実機通信を入れてビルドし直す"));
                }

                return;
            }

            if (s.HasDevice)
            {
                AddRunningDevice(s, issues);
                return;
            }

            if (relayFresh)
            {
                return;
            }

            if (s.LastPorts == null)
            {
                if (s.LostPort != null)
                {
                    issues.Add(LostIssue(s));
                }

                return; // 最初のさがしが終わるまでは決めつけない。
            }

            AddPortSearchResult(s, issues);
        }

        private static GripDebugIssue LostIssue(GripDebugSnapshot s)
        {
            return new GripDebugIssue(GripDebugLevel.Bad, true, $"{s.LostPort} のArduinoが途中で切れました",
                $"{Seconds(s.LostSecondsAgo)}前から値が届きません。自動でさがし直しています。",
                "USBを挿し直す（数秒で自動で戻る）", "Arduinoのランプが点いているか見る", "ケーブルが引っ張られていないか見る");
        }

        private static void AddPortSearchResult(GripDebugSnapshot s, List<GripDebugIssue> issues)
        {
            GripPortReport? busy = null, failed = null, unreadable = null, silent = null;
            var candidates = 0;
            var present = new List<string>();
            foreach (var report in s.LastPorts)
            {
                if (report.State == GripPortState.NotPresent)
                {
                    continue;
                }

                present.Add(report.Port);

                // Bluetooth のポートは Arduino ではない。種類が分からないポートは、Arduino かもしれないので見る。
                if (report.DevicePath != null && !GripPortKind.IsUsb(report.DevicePath))
                {
                    continue;
                }

                candidates++;
                switch (report.State)
                {
                    case GripPortState.OpenFailed when report.OpenAccessDenied:
                        busy ??= report;
                        break;
                    case GripPortState.OpenFailed:
                        failed ??= report;
                        break;
                    case GripPortState.Unreadable:
                        unreadable ??= report;
                        break;
                    case GripPortState.Silent:
                    case GripPortState.Opening:
                        silent ??= report;
                        break;
                }
            }

            if (candidates == 0)
            {
                if (s.LostPort != null)
                {
                    issues.Add(LostIssue(s));
                    return;
                }

                if (s.RelayMode)
                {
                    return; // Arduino はほかのPCにあるはず。放送が届かないことの方を知らせる（AddRelay）。
                }

                issues.Add(new GripDebugIssue(GripDebugLevel.Bad, true, "PCがArduinoを見つけていません",
                    present.Count == 0 ? "COMポートが1つもありません。" : $"あるのはBluetoothのポートだけです（{string.Join("・", present)}）。",
                    "Arduinoのランプを見て、USBを挿し直す（ハブは使わない）",
                    "データ用のUSBケーブルに替える。互換品ならCH340のドライバを入れる",
                    LauncherHint));
                return;
            }

            if (busy != null)
            {
                issues.Add(new GripDebugIssue(GripDebugLevel.Bad, true, $"ほかのソフトが {busy.Value.Port} を使っています",
                    "ポートはありますが、開こうとすると断られます（アクセス拒否）。",
                    "Arduino IDE のシリアルモニタとプロッタを閉じる", "ゲームが2つ動いていたら1つにする", "閉じたら、そのまま待つ（自動でさがし直す）"));
            }
            else if (unreadable != null)
            {
                issues.Add(UnreadableIssue(unreadable.Value.Port, unreadable.Value.LastRejectedLine, unreadable.Value.LinesReceived, s.BaudRate));
            }
            else if (failed != null)
            {
                issues.Add(new GripDebugIssue(GripDebugLevel.Bad, true, $"{failed.Value.Port} を開けません",
                    string.IsNullOrEmpty(failed.Value.OpenError) ? "理由は分かりませんでした。" : failed.Value.OpenError,
                    "USBを挿し直す", "別のUSBの差し込み口にする", "PCを再起動する"));
            }
            else if (silent != null)
            {
                // LAN で配る使い方では、Arduino の無いPCに元からあるポート（PC 本体のシリアルなど）かもしれないので、強く言わない。
                issues.Add(SilentIssue(silent.Value.Port, s.BaudRate, s.RelayMode ? GripDebugLevel.Warn : GripDebugLevel.Bad));
            }
        }

        private static GripDebugIssue SilentIssue(string port, int baudRate, GripDebugLevel level = GripDebugLevel.Bad)
        {
            return new GripDebugIssue(level, true, $"{port} は開けましたが、何も届きません",
                "Arduinoのスケッチが動いていないか、改行（println）を送っていません。",
                "Arduinoのリセットボタンを押す", "スケッチを書き込み直す", $"スケッチが Serial.begin({baudRate}) か確かめる");
        }

        private static GripDebugIssue UnreadableIssue(string port, string line, long lines, int baudRate)
        {
            var sample = $"{lines}行届きましたが、1つも読めません。例: {GripSerialDiagnostics.ToVisibleText(line, 24)}";
            return LooksGarbled(line)
                ? new GripDebugIssue(GripDebugLevel.Bad, false, $"{port} の通信の速さが、Arduinoと違うようです", sample,
                    $"スケッチを Serial.begin({baudRate}) にして書き込み直す", "USBを挿し直す")
                : new GripDebugIssue(GripDebugLevel.Bad, true, $"{port} から届く行の形が違います", sample,
                    "1行を「512,300,100,50」の形にする（0〜1023、4つまで）", "最後にカンマを付けない・文字を混ぜない");
        }

        /// <summary>文字化けした行か（通信の速さが違うと、数字の行がふつう使わない文字になる）。</summary>
        public static bool LooksGarbled(string line)
        {
            if (string.IsNullOrEmpty(line))
            {
                return false;
            }

            foreach (var c in line)
            {
                // '?' は、SerialPort が読めない文字の代わりに入れる文字。
                if (c == '?' || c > '~' || (c < ' ' && c != '\r' && c != '\t'))
                {
                    return true;
                }
            }

            return false;
        }

        private static void AddRunningDevice(GripDebugSnapshot s, List<GripDebugIssue> issues)
        {
            if (!s.DeviceHasData)
            {
                issues.Add(s.Serial.LinesReceived > 0
                    ? UnreadableIssue(s.PortName, s.Serial.LastRejectedLine ?? s.Serial.LastLine, s.Serial.LinesReceived, s.BaudRate)
                    : SilentIssue(s.PortName, s.BaudRate));
                return;
            }

            if (s.LinesPerSecond >= 0f && s.LinesPerSecond < LowLinesPerSecond)
            {
                issues.Add(new GripDebugIssue(GripDebugLevel.Warn, true, "Arduinoから届く回数が少なすぎます",
                    $"1秒に {s.LinesPerSecond:0.0} 行です。握ってからの反応が遅れます。",
                    "スケッチの delay を短くする（1秒に20回以上が目安）", "USBを挿し直す"));
            }

            if (s.RejectRatio > HighRejectRatio)
            {
                issues.Add(new GripDebugIssue(GripDebugLevel.Warn, true, "Arduinoの行に、読めない物が混ざっています",
                    $"届く行の {s.RejectRatio * 100f:0}% が読めません。例: {GripSerialDiagnostics.ToVisibleText(s.Serial.LastRejectedLine, 24)}",
                    "USBケーブルを短い物・別の物に替える", "スケッチが数字以外の文を送っていないか見る"));
            }

            if (!s.RelayMode && s.DevicePlayerCount <= 0)
            {
                issues.Add(new GripDebugIssue(GripDebugLevel.Warn, true, "実機の値を使わない設定です",
                    "「実機の値を使うプレイヤー数」が 0 です。", "ArduinoSerialReader の Device Player Count を 1 以上にする"));
            }

            if (!s.RelayMode && s.Online && s.Players > 1)
            {
                issues.Add(new GripDebugIssue(GripDebugLevel.Warn, true, "握力をほかのPCへ配っていません",
                    "-grip-sensor なしで起動しています。センサー1だけが、このPCで使われます。", LauncherHint));
            }
        }

        // ───────── センサー ─────────

        private static void AddSensors(GripDebugSnapshot s, List<GripDebugIssue> issues)
        {
            var anyConnected = false;
            foreach (var sensor in s.Sensors)
            {
                anyConnected |= sensor.Connected;
            }

            if (!anyConnected)
            {
                return; // 1本も届いていないときは、もっと手前の原因を知らせている。
            }

            var needed = s.RelayMode ? s.Sensors.Length : s.DevicePlayerCount;
            var missing = new List<string>();
            var ownMissing = false;
            for (var i = 0; i < s.Sensors.Length; i++)
            {
                var sensor = s.Sensors[i];
                var own = !s.RelayMode || i == s.Relay.SensorNumber - 1;
                if (!sensor.Connected)
                {
                    if (i < needed)
                    {
                        missing.Add((i + 1).ToString());
                        ownMissing |= own;
                    }

                    continue;
                }

                // このPCで使わない値がおかしくても、ゲームには関係ない。
                if (i >= needed)
                {
                    continue;
                }

                var value = (int)System.Math.Round(sensor.Received * 1023f);
                if (sensor.Verdict == GripSensorVerdict.Pinned)
                {
                    issues.Add(new GripDebugIssue(own ? GripDebugLevel.Bad : GripDebugLevel.Warn, false, $"センサー{i + 1} の線が抜けているようです",
                        $"値が {value} に張り付いて、{Seconds(sensor.VerdictSeconds)}動いていません。",
                        $"センサー{i + 1} の線（電源・GND・信号）を挿し直す", "ほかのセンサーと差し込み口を入れ替えて比べる"));
                }
                else if (sensor.Verdict == GripSensorVerdict.Frozen)
                {
                    issues.Add(new GripDebugIssue(own ? GripDebugLevel.Bad : GripDebugLevel.Warn, false, $"センサー{i + 1} が握ったままの値で止まっています",
                        $"値が {value} のまま、{Seconds(sensor.VerdictSeconds)}動いていません。離しても撃ち続けます。",
                        "手を離しても値が 512 くらいに戻らないか見る", "磁石の位置のずれ・外れを直す", $"センサー{i + 1} の線を挿し直す"));
                }
            }

            if (missing.Count > 0)
            {
                issues.Add(new GripDebugIssue(ownMissing ? GripDebugLevel.Bad : GripDebugLevel.Warn, true,
                    $"センサー{string.Join("・", missing)} の値が届いていません",
                    $"Arduinoの1行に入っている値が {s.Sensors.Length - missing.Count} 人分だけです。",
                    "スケッチが4人分をカンマ区切りで送っているか見る", "1台で遊ぶだけなら、このままでよい"));
            }
        }

        // ───────── 握力を LAN で配る ─────────

        private static void AddRelay(GripDebugSnapshot s, List<GripDebugIssue> issues)
        {
            if (!s.RelayMode)
            {
                return;
            }

            var receiver = s.Relay.Receiver;
            if (!s.HasDevice && !receiver.IsFresh && s.Relay.ListenError == null && !(s.NetworkChecked && !s.HasNetwork))
            {
                if (receiver.HasSender)
                {
                    issues.Add(new GripDebugIssue(GripDebugLevel.Bad, false, $"{receiver.SenderName} から握力が届かなくなりました",
                        $"最後に届いたのは {Seconds(receiver.SecondsSinceLastPacket)}前です。",
                        $"{receiver.SenderName} のゲームが動いているか見る",
                        $"{receiver.SenderName} でF8を押し、「握力のLAN」が放送中か見る",
                        "LANケーブルを確かめる"));
                }
                else if (receiver.WrongVersionPackets == 0)
                {
                    issues.Add(new GripDebugIssue(GripDebugLevel.Bad, false, "握力がどのPCからも届いていません",
                        "起動してから1回も、LANの放送を受け取っていません。",
                        "Arduinoを挿したPCのゲームも「センサーNで起動」で起動する",
                        "4台が同じLANにつながっているか見る",
                        "WindowsのファイアウォールでMS2026を許可する"));
                }
            }

            if (receiver.WrongVersionPackets > 0)
            {
                issues.Add(new GripDebugIssue(s.HasDevice || receiver.IsFresh ? GripDebugLevel.Warn : GripDebugLevel.Bad, true,
                    "ほかのPCのゲームのビルドが違います", $"形の違う握力の放送が {receiver.WrongVersionPackets} 回届いています。",
                    "4台とも同じビルドをコピーし直す"));
            }

            if (receiver.OtherSenderName != null)
            {
                issues.Add(new GripDebugIssue(GripDebugLevel.Warn, true, "握力の放送が2か所から来ています",
                    $"使っている方: {receiver.SenderName}　使っていない方: {receiver.OtherSenderName}",
                    "Arduinoを挿すPCを1台だけにする", "-grip-relay-send を付けたPCがないか見る"));
            }
        }

        // ───────── 対戦の部屋 ─────────

        private static void AddRoom(GripDebugSnapshot s, List<GripDebugIssue> issues)
        {
            if (!s.HasLobby)
            {
                return;
            }

            var alone = !s.Online || s.Players <= 1;
            if (alone && s.OtherBuildAddress != null)
            {
                issues.Add(new GripDebugIssue(GripDebugLevel.Bad, true, "見つけた部屋と、ゲームのビルドが違います",
                    $"{s.OtherBuildAddress} の部屋は {s.OtherBuild}、このPCは {s.OwnBuild} なので入りません。",
                    "4台とも同じビルドをコピーし直す", "全部のゲームを起動し直す"));
            }

            var recentProblem = s.RoomProblem != null && s.RoomProblemSecondsAgo <= RecentProblemSeconds;
            if (recentProblem)
            {
                issues.Add(new GripDebugIssue(s.Online ? GripDebugLevel.Warn : GripDebugLevel.Bad, true,
                    s.Online ? "さっき、対戦の接続が切れました" : "対戦の部屋につながりません",
                    $"{Seconds(s.RoomProblemSecondsAgo)}前: {s.RoomProblem}",
                    "ホストのPCのゲームが動いているか見る", "LANケーブルと、ファイアウォールの許可を確かめる"));
            }

            if (!s.Online && s.OnlyBusyRooms)
            {
                issues.Add(new GripDebugIssue(GripDebugLevel.Warn, true, "部屋はありますが、今は入れません",
                    "満員か、読み込みの途中です。空くまで自動で待ちます。", "そのまま待つ", "席が余っているはずなら、全部のゲームを起動し直す"));
            }

            // 1人だけの部屋は、4台で使う起動のしかたのときだけ知らせる（1台で遊ぶなら普通のこと）。
            if (s.RelayMode && s.Online && s.IsHost && s.Players <= 1 && s.OtherBuildAddress == null && !recentProblem)
            {
                issues.Add(new GripDebugIssue(GripDebugLevel.Warn, true, "部屋にいるのは、このPCだけです",
                    "ほかのPCがまだ起動していないか、この部屋を見つけられていません。",
                    "ほかのPCのゲームを起動する", "起動しているなら、同じLANか・ファイアウォールの許可を確かめる"));
            }

            if (s.Online && s.WorstPingMs >= HighPingMs)
            {
                issues.Add(new GripDebugIssue(GripDebugLevel.Warn, true, "対戦の通信が遅れています",
                    $"いちばん遅いところで {s.WorstPingMs}ms かかっています（有線なら数msが普通）。",
                    "Wi-FiをやめてLANケーブルにする", "ホストのPCで重いソフトを閉じる"));
            }
        }

        private static void AddPerformance(GripDebugSnapshot s, List<GripDebugIssue> issues)
        {
            if (s.Fps >= 0f && s.Fps < LowFps)
            {
                issues.Add(new GripDebugIssue(GripDebugLevel.Warn, true, "ゲームの動きが重くなっています",
                    $"1秒に {s.Fps:0} 回しか描けていません（60が目標）。",
                    "ほかのソフトを閉じる", "ノートPCなら電源につなぐ"));
            }
        }

        // ───────── 通り道 ─────────

        private static GripDebugStage SensorStage(GripDebugSnapshot s)
        {
            const string name = "センサー";
            var connected = 0;
            var needed = s.RelayMode ? s.Sensors.Length : s.DevicePlayerCount;
            var bad = 0;
            var badIsOwn = false;
            var ownMissing = false;
            for (var i = 0; i < s.Sensors.Length; i++)
            {
                connected += s.Sensors[i].Connected ? 1 : 0;

                // 使わないセンサーは見ない。このPCが使うセンサーの問題を先に出す（AddSensors と同じ見方）。
                if (i >= needed)
                {
                    continue;
                }

                var own = !s.RelayMode || i == s.Relay.SensorNumber - 1;
                ownMissing |= own && !s.Sensors[i].Connected;
                if (s.Sensors[i].Connected && s.Sensors[i].Verdict != GripSensorVerdict.None && (bad == 0 || own && !badIsOwn))
                {
                    bad = i + 1;
                    badIsOwn = own;
                }
            }

            if (connected == 0)
            {
                return new GripDebugStage(name, "分からない", GripDebugLevel.Off);
            }

            if (bad > 0)
            {
                return new GripDebugStage(name, $"{bad}番の値が動かない", badIsOwn ? GripDebugLevel.Bad : GripDebugLevel.Warn);
            }

            return new GripDebugStage(name, $"{connected}本 届いている",
                ownMissing ? GripDebugLevel.Bad : connected >= needed ? GripDebugLevel.Ok : GripDebugLevel.Warn);
        }

        private static GripDebugStage ArduinoStage(GripDebugSnapshot s, string remoteName)
        {
            const string name = "Arduino";
            if (s.HasDevice)
            {
                if (s.DeviceHasData)
                {
                    return new GripDebugStage(name, s.LinesPerSecond >= 0f ? $"{s.LinesPerSecond:0} 行/秒" : "届いている",
                        s.LinesPerSecond >= 0f && s.LinesPerSecond < LowLinesPerSecond ? GripDebugLevel.Warn : GripDebugLevel.Ok);
                }

                return new GripDebugStage(name, s.Serial.LinesReceived > 0 ? "読めない行だけ" : "何も届かない", GripDebugLevel.Bad);
            }

            return new GripDebugStage(name, remoteName ?? "分からない", GripDebugLevel.Off);
        }

        private static GripDebugStage UsbStage(GripDebugSnapshot s, string remoteName)
        {
            const string name = "USB";
            if (s.HasDevice)
            {
                return new GripDebugStage(name, s.PortName, GripDebugLevel.Ok);
            }

            if (remoteName != null)
            {
                return new GripDebugStage(name, remoteName, GripDebugLevel.Off);
            }

            if (!s.SerialEnabled)
            {
                return new GripDebugStage(name, "読めないビルド", GripDebugLevel.Bad);
            }

            if (s.LostPort != null)
            {
                return new GripDebugStage(name, $"{s.LostPort} が切れた", GripDebugLevel.Bad);
            }

            return s.LastPorts == null
                ? new GripDebugStage(name, "さがしている", GripDebugLevel.Off)
                : new GripDebugStage(name, "使えるポート無し", s.RelayMode ? GripDebugLevel.Off : GripDebugLevel.Bad);
        }

        private static GripDebugStage RelayStage(GripDebugSnapshot s, bool relayFresh)
        {
            const string name = "握力のLAN";
            if (!s.RelayMode)
            {
                return new GripDebugStage(name, "使っていない", GripDebugLevel.Off);
            }

            if (s.Relay.ListenError != null)
            {
                return new GripDebugStage(name, "受け取れない", GripDebugLevel.Bad);
            }

            if (s.Relay.IsSending)
            {
                return new GripDebugStage(name, "放送中", s.Relay.Receiver.OtherSenderName != null ? GripDebugLevel.Warn : GripDebugLevel.Ok);
            }

            return relayFresh
                ? new GripDebugStage(name, "受信中", s.Relay.Receiver.OtherSenderName != null ? GripDebugLevel.Warn : GripDebugLevel.Ok)
                : new GripDebugStage(name, s.Relay.Receiver.HasSender ? $"{Seconds(s.Relay.Receiver.SecondsSinceLastPacket)} 届かない" : "1回も届かない", GripDebugLevel.Bad);
        }

        private static GripDebugStage InputStage(GripDebugSnapshot s)
        {
            const string name = "このPC";
            if (s.RelayMode)
            {
                return s.Relay.Source == GripRelayInputSource.None
                    ? new GripDebugStage(name, "キーボードだけ", GripDebugLevel.Warn)
                    : new GripDebugStage(name, $"センサー{s.Relay.SensorNumber} で動く", GripDebugLevel.Ok);
            }

            return s.HasDevice && s.DevicePlayerCount > 0 && s.Sensors[0].Connected
                ? new GripDebugStage(name, "センサー1 で動く", GripDebugLevel.Ok)
                : new GripDebugStage(name, "キーボードだけ", GripDebugLevel.Warn);
        }

        private static GripDebugStage RoomStage(GripDebugSnapshot s)
        {
            const string name = "対戦の部屋";
            if (s.Online)
            {
                return new GripDebugStage(name, $"{s.Players}人" + (s.IsHost ? "（ホスト）" : string.Empty),
                    s.Players <= 1 && s.OtherBuildAddress != null ? GripDebugLevel.Bad : GripDebugLevel.Ok);
            }

            if (!s.HasLobby)
            {
                return new GripDebugStage(name, "使っていない", GripDebugLevel.Off);
            }

            if (s.OtherBuildAddress != null)
            {
                return new GripDebugStage(name, "ビルド違い", GripDebugLevel.Bad);
            }

            return new GripDebugStage(name, s.Connecting ? "接続しています" : "入っていない", GripDebugLevel.Warn);
        }

        /// <summary>秒数を読みやすくする（「0.4秒」「12秒」「3分」）。</summary>
        public static string Seconds(double seconds)
        {
            if (double.IsInfinity(seconds) || double.IsNaN(seconds))
            {
                return "—";
            }

            return seconds < 10d ? $"{seconds:0.0}秒" : seconds < 120d ? $"{seconds:0}秒" : $"{seconds / 60d:0}分";
        }
    }
}
