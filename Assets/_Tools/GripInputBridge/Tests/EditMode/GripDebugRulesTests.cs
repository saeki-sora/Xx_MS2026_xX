using System;
using System.Collections.Generic;
using System.Linq;
using MS2026.GripInputBridge.Diagnostics;
using MS2026.GripInputBridge.Relay;
using MS2026.GripInputBridge.Transports;
using NUnit.Framework;
using UnityEngine;

namespace MS2026.GripInputBridge.Tests.EditMode
{
    [TestFixture]
    public class GripDebugRulesTests
    {
        private const string Bluetooth = @"\Device\BthModem0";
        private const string Ch340 = @"\Device\CH341SER0";

        private static GripDebugSnapshot Healthy()
        {
            var s = new GripDebugSnapshot
            {
                HasDevice = true, DeviceHasData = true, PortName = "COM5", BaudRate = 9600, LinesPerSecond = 30f,
                NetworkChecked = true, HasNetwork = true, Fps = 60f, RelayMode = true, HasLobby = true, Online = true, IsHost = true, Players = 4,
                Relay = new GripRelayStatus { SensorNumber = 1, Source = GripRelayInputSource.LocalDevice, HasLocalDevice = true, IsSending = true }
            };
            for (var i = 0; i < s.Sensors.Length; i++)
            {
                s.Sensors[i] = new GripDebugSensor { Connected = true, Received = 0.5f };
            }

            return s;
        }

        // Arduino がほかのPCにあり、LAN の放送だけで動くPC。
        private static GripDebugSnapshot Remote(bool fresh, bool hasSender)
        {
            var s = Healthy();
            s.HasDevice = false;
            s.DeviceHasData = false;
            s.LastPorts = new List<GripPortReport> { new GripPortReport("COM5", GripPortState.NotPresent) };
            s.Relay = new GripRelayStatus
            {
                SensorNumber = 2, Source = fresh ? GripRelayInputSource.Relay : GripRelayInputSource.None,
                Receiver = new GripRelayReceiverSnapshot { HasSender = hasSender, SenderName = hasSender ? "PC-1" : null, IsFresh = fresh, SecondsSinceLastPacket = fresh ? 0.02 : 8.2 }
            };
            if (!fresh)
            {
                Array.Clear(s.Sensors, 0, s.Sensors.Length);
            }

            return s;
        }

        private static GripDebugSnapshot Alone(params GripPortReport[] ports)
        {
            return new GripDebugSnapshot { BaudRate = 9600, LastPorts = ports, Fps = 60f };
        }

        private static GripDebugIssue Top(GripDebugSnapshot s) => GripDebugRules.Evaluate(s).First();

        [Test]
        public void Healthy_HasNoIssues_AndWholeChainIsOk()
        {
            Assert.IsEmpty(GripDebugRules.Evaluate(Healthy()));
            Assert.IsTrue(GripDebugRules.BuildChain(Healthy()).All(stage => stage.Level == GripDebugLevel.Ok));
        }

        [Test]
        public void RemotePcWithRelay_DoesNotComplainAboutMissingArduino()
        {
            Assert.IsEmpty(GripDebugRules.Evaluate(Remote(true, true)));
        }

        [Test]
        public void OnlyBluetooth_MeansArduinoNotFound()
        {
            var issue = Top(Alone(new GripPortReport("COM5", GripPortState.NotPresent), new GripPortReport("COM3", GripPortState.Silent, Bluetooth)));
            StringAssert.Contains("見つけていません", issue.Cause);
            StringAssert.Contains("COM3", issue.Why);
            Assert.IsTrue(issue.Certain);
        }

        [Test]
        public void BusyPort_IsNamed()
        {
            var issue = Top(Alone(new GripPortReport("COM5", GripPortState.OpenFailed, Ch340, "denied", true)));
            StringAssert.Contains("COM5", issue.Cause);
            StringAssert.Contains("ほかのソフト", issue.Cause);
        }

        [Test]
        public void GarbledLines_AreAGuessAboutSpeed_WrongShapeIsCertain()
        {
            var garbled = Top(Alone(new GripPortReport("COM5", GripPortState.Unreadable, Ch340, linesReceived: 44, lastRejectedLine: "\u001c?x\0")));
            StringAssert.Contains("速さ", garbled.Cause);
            Assert.IsFalse(garbled.Certain);

            var shape = Top(Alone(new GripPortReport("COM5", GripPortState.Unreadable, Ch340, linesReceived: 44, lastRejectedLine: "value=512\r")));
            StringAssert.Contains("形", shape.Cause);
            Assert.IsTrue(shape.Certain);
        }

        [Test]
        public void SearchNotFinished_DoesNotJumpToConclusions()
        {
            Assert.IsEmpty(GripDebugRules.Evaluate(new GripDebugSnapshot { LastPorts = null }));
        }

        [Test]
        public void LostDevice_SaysWhichPortAndWhen()
        {
            var s = Alone(new GripPortReport("COM5", GripPortState.NotPresent));
            s.LostPort = "COM5";
            s.LostSecondsAgo = 12;
            var issue = Top(s);
            StringAssert.Contains("COM5", issue.Cause);
            StringAssert.Contains("12秒", issue.Why);
        }

        [Test]
        public void RelayStopped_AndNeverArrived_AreToldApart()
        {
            StringAssert.Contains("PC-1", Top(Remote(false, true)).Cause);
            StringAssert.Contains("どのPCからも", Top(Remote(false, false)).Cause);
        }

        [Test]
        public void NoNetwork_IsReportedInsteadOfMissingRelay()
        {
            var s = Remote(false, false);
            s.HasNetwork = false;
            var issues = GripDebugRules.Evaluate(s);
            StringAssert.Contains("ネットワーク", issues[0].Cause);
            Assert.IsFalse(issues.Any(issue => issue.Cause.Contains("どのPCからも")));
        }

        [Test]
        public void PinnedSensor_IsBadForOwnSensor_WarnForOthers()
        {
            var s = Healthy();
            s.Sensors[2].Verdict = GripSensorVerdict.Pinned;
            Assert.AreEqual(GripDebugLevel.Warn, Top(s).Level);
            StringAssert.Contains("センサー3", Top(s).Cause);

            s.Relay.SensorNumber = 3;
            Assert.AreEqual(GripDebugLevel.Bad, Top(s).Level);
        }

        [Test]
        public void SensorStage_AgreesWithTheIssues()
        {
            var s = Healthy();
            s.Sensors[1].Verdict = GripSensorVerdict.Pinned;
            s.Sensors[2].Verdict = GripSensorVerdict.Pinned;
            s.Relay.SensorNumber = 1;
            Assert.AreEqual(GripDebugLevel.Warn, GripDebugRules.BuildChain(s)[0].Level);

            // このPCのセンサーの問題を、先に・赤で出す。
            s.Relay.SensorNumber = 3;
            Assert.AreEqual(GripDebugLevel.Bad, GripDebugRules.BuildChain(s)[0].Level);
            StringAssert.Contains("3番", GripDebugRules.BuildChain(s)[0].Text);

            // 1人用で使わないセンサーは、通り道にも出さない。
            s.RelayMode = false;
            s.DevicePlayerCount = 1;
            Assert.AreEqual(GripDebugLevel.Ok, GripDebugRules.BuildChain(s)[0].Level);
        }

        [Test]
        public void SinglePlayer_IgnoresSensorsItDoesNotUse()
        {
            var s = Healthy();
            s.RelayMode = false;
            s.Players = 1;
            s.Sensors[1] = default;
            s.Sensors[2].Verdict = GripSensorVerdict.Pinned;
            Assert.IsEmpty(GripDebugRules.Evaluate(s));
        }

        [Test]
        public void DifferentBuildRoom_IsReportedOnlyWhileAlone()
        {
            var s = Healthy();
            s.OtherBuildAddress = "192.168.1.11";
            s.OtherBuild = "1.0.2";
            s.OwnBuild = "1.0.3";
            Assert.IsEmpty(GripDebugRules.Evaluate(s));

            s.Players = 1;
            StringAssert.Contains("ビルド", Top(s).Cause);
        }

        [Test]
        public void BadIssuesComeBeforeWarnings()
        {
            var s = Healthy();
            s.LinesPerSecond = 2f;
            s.Online = false;
            s.RoomProblem = "10秒待ってもつながりませんでした";
            s.RoomProblemSecondsAgo = 5;
            var levels = GripDebugRules.Evaluate(s).Select(issue => issue.Level).ToList();
            CollectionAssert.AreEqual(new[] { GripDebugLevel.Bad, GripDebugLevel.Warn }, levels);
        }

        [Test]
        public void Watch_FindsPinnedAndFrozen_ButNotAHeldGrip()
        {
            var watch = new GripSensorWatch();
            var random = new System.Random(1);
            for (var t = 0d; t <= 25d; t += 0.1d)
            {
                watch.Push(0, true, 1f, 1f, t);
                watch.Push(1, true, 700f / 1023f, 0.37f, t);
                watch.Push(2, true, (850f + random.Next(-8, 9)) / 1023f, 0.66f, t); // 握り続けている人
                watch.Push(3, true, 0.5f, 0f, t); // 離している
            }

            Assert.AreEqual(GripSensorVerdict.Pinned, watch.Get(0, out _));
            Assert.AreEqual(GripSensorVerdict.Frozen, watch.Get(1, out _));
            Assert.AreEqual(GripSensorVerdict.None, watch.Get(2, out _));
            Assert.AreEqual(GripSensorVerdict.None, watch.Get(3, out _));

            watch.Push(0, true, 0.5f, 0f, 26d);
            Assert.AreEqual(GripSensorVerdict.None, watch.Get(0, out _));
        }

        [Test]
        public void EventLog_KeepsNetworkNewsAndProblems_AndFoldsRepeats()
        {
            Assert.IsTrue(GripDebugEventLog.TryDescribe("[Lobby] 部屋に入りました", LogType.Log, out var text, out _));
            Assert.AreEqual("部屋に入りました", text);
            Assert.IsFalse(GripDebugEventLog.TryDescribe("[Stage] 読み込み", LogType.Log, out _, out _));
            Assert.IsFalse(GripDebugEventLog.TryDescribe("[ArduinoSerialReader]  P1: arduino=512", LogType.Log, out _, out _));
            Assert.IsTrue(GripDebugEventLog.TryDescribe("NullReferenceException", LogType.Exception, out _, out var level));
            Assert.AreEqual(GripDebugLevel.Bad, level);

            GripDebugEventLog.Clear();
            GripDebugEventLog.Add("[Lobby] A", LogType.Log, DateTime.Now);
            GripDebugEventLog.Add("[Lobby] B", LogType.Log, DateTime.Now);
            GripDebugEventLog.Add("[Lobby] B", LogType.Log, DateTime.Now);
            var entries = new List<GripDebugEventLog.Entry>();
            GripDebugEventLog.CopyNewest(entries, 10);
            GripDebugEventLog.Clear();
            Assert.AreEqual(2, entries.Count);
            Assert.AreEqual("B", entries[0].Text);
            Assert.AreEqual(2, entries[0].Count);
        }
    }
}
