using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace MS2026.Fortress.Tests.EditMode
{
    public sealed class WaveGroupOpsTests
    {
        private static EnemySpawnEntry Row(string point, float time = 0f, float seconds = 6f) =>
            new EnemySpawnEntry { triggerTime = time, spawnPointId = point, count = 20, timing = EnemySpawnTiming.Duration, durationSeconds = seconds };

        private static string[] Ids(GroupOpResult result) => result.Added.Select(e => e.spawnPointId).OrderBy(x => x).ToArray();

        [Test]
        public void Opposite_PicksThePointAcross()
        {
            var source = Row("Spawn_1");
            var result = WaveGroupOps.Opposite(source, new List<EnemySpawnEntry> { source }, WaveSeatLoadTests.Ring8(), Vector2.zero);
            CollectionAssert.AreEqual(new[] { "Spawn_5" }, Ids(result));
            Assert.AreEqual(0, result.Skipped);
            Assert.AreEqual(20, result.Added[0].count, "数・種類などはそのまま写す");
        }

        [Test]
        public void Cross_AddsThreeRotatedCopies()
        {
            var source = Row("Spawn_0");
            var result = WaveGroupOps.Cross(source, new List<EnemySpawnEntry> { source }, WaveSeatLoadTests.Ring8(), Vector2.zero);
            CollectionAssert.AreEqual(new[] { "Spawn_2", "Spawn_4", "Spawn_6" }, Ids(result));
        }

        [Test]
        public void Cross_SkipsExistingDuplicate()
        {
            var source = Row("Spawn_0");
            var entries = new List<EnemySpawnEntry> { source, Row("Spawn_4") };
            var result = WaveGroupOps.Cross(source, entries, WaveSeatLoadTests.Ring8(), Vector2.zero);
            Assert.AreEqual(2, result.Added.Count);
            Assert.AreEqual(1, result.Skipped);
        }

        [Test]
        public void AllPoints_AddsEveryOtherPoint()
        {
            var source = Row("Spawn_3");
            var result = WaveGroupOps.AllPoints(source, new List<EnemySpawnEntry> { source }, WaveSeatLoadTests.Ring8(), Vector2.zero);
            Assert.AreEqual(7, result.Added.Count);
            Assert.IsFalse(result.Added.Any(e => e.spawnPointId == "Spawn_3"));
        }

        [Test]
        public void Spin_StaggersClockwise()
        {
            var source = Row("Spawn_0", 2f, 6f);
            var result = WaveGroupOps.Spin(source, new List<EnemySpawnEntry> { source }, WaveSeatLoadTests.Ring8(), Vector2.zero);
            Assert.AreEqual(7, result.Added.Count);
            Assert.AreEqual("Spawn_1", result.Added[0].spawnPointId, "上の次は右上（時計回り）");
            Assert.AreEqual(2.75f, result.Added[0].triggerTime, 1e-4f);
            Assert.AreEqual("Spawn_2", result.Added[1].spawnPointId);
            Assert.AreEqual(3.5f, result.Added[1].triggerTime, 1e-4f);
            Assert.AreEqual("Spawn_7", result.Added[6].spawnPointId);
        }

        [Test]
        public void Opposite_TwoPointsSameAngle_PicksClosestDistance()
        {
            var spawns = WaveSeatLoadTests.Ring8();
            spawns["Inner"] = new Vector2(0f, -12f);
            var source = Row("Spawn_0");
            var result = WaveGroupOps.Opposite(source, new List<EnemySpawnEntry> { source }, spawns, Vector2.zero);
            CollectionAssert.AreEqual(new[] { "Spawn_4" }, Ids(result));
        }

        [Test]
        public void NearestByAngle_SameAnswerWhateverTheOrder()
        {
            // A は角度ぴったり・距離ずれ大、B は 0.9° ずれ・距離ずれ中、C は 1.8° ずれ・距離ぴったり。
            // 一番近い角度（A）から 1° 以内は A と B だけ → 距離が近い B。並び順で答えが変わってはいけない。
            Vector2 At(float deg, float r) => new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad)) * r;
            var a = ("A", At(0f, 15f));
            var b = ("B", At(0.9f, 13f));
            var c = ("C", At(1.8f, 10f));
            foreach (var order in new[] { new[] { a, b, c }, new[] { c, b, a }, new[] { b, a, c }, new[] { c, a, b } })
            {
                var spawns = new Dictionary<string, Vector2>();
                foreach (var (id, p) in order)
                {
                    spawns[id] = p;
                }

                Assert.AreEqual("B", WaveGroupOps.NearestByAngle(spawns, Vector2.zero, 0f, 10f), string.Join(",", order.Select(o => o.Item1)));
            }
        }

        [Test]
        public void Opposite_NoOtherPoint_AddsNothing()
        {
            var spawns = new Dictionary<string, Vector2> { ["Only"] = new Vector2(0f, 30f) };
            var source = Row("Only");
            var result = WaveGroupOps.Opposite(source, new List<EnemySpawnEntry> { source }, spawns, Vector2.zero);
            Assert.AreEqual(0, result.Added.Count);
        }

        [Test]
        public void SetDuration_FromIntervalTiming_SwitchesToDuration()
        {
            var entry = new EnemySpawnEntry { triggerTime = 1f, spawnPointId = "A", count = 5, timing = EnemySpawnTiming.Interval, intervalBetweenSpawns = 0.5f };
            WaveGroupOps.SetDuration(entry, 3f);
            Assert.AreEqual(EnemySpawnTiming.Duration, entry.timing);
            Assert.AreEqual(3f, entry.durationSeconds, 1e-4f);
            Assert.AreEqual(4f, EnemyWaveStats.EndTime(entry), 1e-4f);
        }

        [Test]
        public void SetStart_ClampsToZero()
        {
            var entry = Row("A", 3f);
            WaveGroupOps.SetStart(entry, -2f);
            Assert.AreEqual(0f, entry.triggerTime);
        }
    }
}
