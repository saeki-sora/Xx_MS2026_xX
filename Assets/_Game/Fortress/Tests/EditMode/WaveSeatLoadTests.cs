using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace MS2026.Fortress.Tests.EditMode
{
    public sealed class WaveSeatLoadTests
    {
        // ステージ1と同じ: 8か所 半径30（Spawn_0 が上、時計回りに Spawn_1 右上…）、砲台は上下左右 半径6。
        internal static Dictionary<string, Vector2> Ring8()
        {
            var points = new Dictionary<string, Vector2>();
            for (var i = 0; i < 8; i++)
            {
                var angle = (90f - 45f * i) * Mathf.Deg2Rad;
                points[$"Spawn_{i}"] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 30f;
            }

            return points;
        }

        internal static List<WaveSeat> FourSeats() => WaveMapLayout.Seats(Vector2.zero, new List<(int, Vector2)>
        {
            (0, new Vector2(0f, 6f)), (1, new Vector2(6f, 0f)), (2, new Vector2(0f, -6f)), (3, new Vector2(-6f, 0f))
        });

        private static EnemySpawnEntry Row(string point, int count) =>
            new EnemySpawnEntry { triggerTime = 0f, spawnPointId = point, count = count, timing = EnemySpawnTiming.Duration, durationSeconds = 3f };

        [Test]
        public void SeatLoad_AxisPoint_GoesToOneSeat()
        {
            var loads = WaveSeatLoad.Compute(new List<EnemySpawnEntry> { Row("Spawn_0", 30) }, Ring8(), FourSeats(), Vector2.zero);
            CollectionAssert.AreEqual(new[] { 30f, 0f, 0f, 0f }, loads);
        }

        [Test]
        public void SeatLoad_DiagonalPoint_SplitsInHalf()
        {
            var loads = WaveSeatLoad.Compute(new List<EnemySpawnEntry> { Row("Spawn_1", 10) }, Ring8(), FourSeats(), Vector2.zero);
            Assert.AreEqual(5f, loads[0], 1e-4f, "上の席");
            Assert.AreEqual(5f, loads[1], 1e-4f, "右の席");
        }

        [Test]
        public void SeatLoad_UnknownSpawnId_IsIgnored()
        {
            var loads = WaveSeatLoad.Compute(new List<EnemySpawnEntry> { Row("Spawn_99", 50), null }, Ring8(), FourSeats(), Vector2.zero);
            CollectionAssert.AreEqual(new[] { 0f, 0f, 0f, 0f }, loads);
        }

        [Test]
        public void SeatLoad_NoSeats_ReturnsEmpty()
        {
            var seats = new List<WaveSeat>();
            var loads = WaveSeatLoad.Compute(new List<EnemySpawnEntry> { Row("Spawn_0", 30) }, Ring8(), seats, Vector2.zero);
            Assert.AreEqual(0, loads.Length);
            Assert.AreEqual("席が見つかりません", WaveSeatLoad.Summarize(loads, seats).Text);
        }

        [Test]
        public void Summarize_FlagsTheBusySeat()
        {
            var summary = WaveSeatLoad.Summarize(new[] { 60f, 30f, 30f, 30f }, FourSeats());
            Assert.IsTrue(summary.Warn);
            Assert.AreEqual("上の席が 2.0倍 忙しい", summary.Text);
        }

        [Test]
        public void Summarize_EvenSeats_IsCalm()
        {
            var summary = WaveSeatLoad.Summarize(new[] { 37f, 37f, 37f, 37f }, FourSeats());
            Assert.IsFalse(summary.Warn);
            Assert.AreEqual("どの席もほぼ同じ忙しさ", summary.Text);
        }

        [Test]
        public void Summarize_EmptySeat_Warns()
        {
            var summary = WaveSeatLoad.Summarize(new[] { 10f, 10f, 0f, 10f }, FourSeats());
            Assert.IsTrue(summary.Warn);
            Assert.AreEqual("下の席に敵が来ません", summary.Text);
        }

        [Test]
        public void Summarize_NoEnemies_SaysSo()
        {
            Assert.AreEqual("まだ敵がいません", WaveSeatLoad.Summarize(new[] { 0f, 0f, 0f, 0f }, FourSeats()).Text);
        }
    }
}
