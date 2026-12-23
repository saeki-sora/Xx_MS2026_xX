using System.Collections.Generic;
using MS2026.GripInputBridge.Relay;
using MS2026.GripInputBridge.Transports;

namespace MS2026.GripInputBridge.Diagnostics
{
    /// <summary>F8 の画面での良し悪し（色と印を決める）。</summary>
    public enum GripDebugLevel
    {
        Ok,

        /// <summary>使っていない・分からない（灰色）。</summary>
        Off,

        /// <summary>動くが気になる（黄色）。</summary>
        Warn,

        /// <summary>動いていない（赤）。</summary>
        Bad
    }

    /// <summary>見つかった問題1つ（原因・そう考えた理由・直し方）。</summary>
    public sealed class GripDebugIssue
    {
        public readonly GripDebugLevel Level;

        /// <summary>ゲームが直接確かめたことか。false なら様子からの推測（画面では「たぶん」と出す）。</summary>
        public readonly bool Certain;

        public readonly string Cause;
        public readonly string Why;
        public readonly string[] Fixes;

        public GripDebugIssue(GripDebugLevel level, bool certain, string cause, string why, params string[] fixes)
        {
            Level = level;
            Certain = certain;
            Cause = cause;
            Why = why;
            Fixes = fixes;
        }
    }

    /// <summary>「センサー → … → 対戦の部屋」の通り道の1か所。</summary>
    public readonly struct GripDebugStage
    {
        public readonly string Name;
        public readonly string Text;
        public readonly GripDebugLevel Level;

        public GripDebugStage(string name, string text, GripDebugLevel level)
        {
            Name = name;
            Text = text;
            Level = level;
        }
    }

    /// <summary>センサー1本の今の様子（このPCの Arduino、無ければ LAN の放送から）。</summary>
    public struct GripDebugSensor
    {
        public bool Connected;

        /// <summary>届いた値(0-1、変換前)。</summary>
        public float Received;

        /// <summary>センサー特性の変換後(0-1)。</summary>
        public float Raw;

        public GripSensorVerdict Verdict;
        public double VerdictSeconds;
    }

    /// <summary>
    /// F8 の画面が一度に見る、全部の様子（Unity の物を持たない入れ物）。集めるのは画面側、
    /// 原因を見分けるのは <see cref="GripDebugRules"/>（純粋・テストあり）。
    /// </summary>
    public sealed class GripDebugSnapshot
    {
        // ── このPCの Arduino ──
        /// <summary>実機通信が入ったビルドか。</summary>
        public bool SerialEnabled = true;

        /// <summary>COM ポートを開いて使っているか。</summary>
        public bool HasDevice;

        public string PortName;
        public int BaudRate;
        public GripSerialDiagnostics Serial;

        /// <summary>読める値を一度でも受け取ったか。</summary>
        public bool DeviceHasData;

        /// <summary>1秒に届く行の数。まだ測れていなければ負。</summary>
        public float LinesPerSecond = -1f;

        /// <summary>この1〜2秒に届いた行のうち、読めなかった割合(0-1)。</summary>
        public float RejectRatio;

        /// <summary>最後にさがし終えたときのポートの様子（まだ一度も終わっていなければ null）。</summary>
        public IReadOnlyList<GripPortReport> LastPorts;

        /// <summary>使っていたポートが途中で切れたときの名前（つながり直したら null）と、切れてからの秒数。</summary>
        public string LostPort;
        public double LostSecondsAgo;

        /// <summary>LAN で配らないとき、実機の値を使うプレイヤー数。</summary>
        public int DevicePlayerCount = 1;

        public readonly GripDebugSensor[] Sensors = new GripDebugSensor[GripInputBridgeConstants.PlayerCount];

        // ── 握力を LAN で配る ──
        public bool RelayMode;
        public GripRelayStatus Relay;

        /// <summary>起動オプションの間違い（無ければ null）。</summary>
        public string OptionsError;

        // ── このPC ──
        /// <summary>ネットワークの一覧を調べ終わったか。</summary>
        public bool NetworkChecked;
        public bool HasNetwork;

        /// <summary>1秒の画面の回数。まだ測れていなければ負。</summary>
        public float Fps = -1f;

        // ── 対戦の部屋 ──
        /// <summary>対戦の流れ（ロビー）があるか。ゲームのシーンだけで遊んでいるときは false。</summary>
        public bool HasLobby;
        public bool Online;
        public bool IsHost;
        public bool Connecting;
        public int Players;
        public int WorstPingMs;

        /// <summary>最後につながらなかった・切れた理由（無ければ null）と、それからの秒数。</summary>
        public string RoomProblem;
        public double RoomProblemSecondsAgo;

        /// <summary>見つかった、ビルドの違う部屋（無ければ null）。</summary>
        public string OtherBuildAddress;
        public string OtherBuild;
        public string OwnBuild;

        /// <summary>同じビルドの部屋はあるが、満員か読み込み中で入れない。</summary>
        public bool OnlyBusyRooms;
    }
}
