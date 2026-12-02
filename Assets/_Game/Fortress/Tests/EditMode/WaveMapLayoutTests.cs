using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace MS2026.Fortress.Tests.EditMode
{
    public sealed class WaveMapLayoutTests
    {
        [Test]
        public void DirectionName_EightWays()
        {
            Assert.AreEqual("上", WaveMapLayout.DirectionName(new Vector2(0f, 30f)));
            Assert.AreEqual("右上", WaveMapLayout.DirectionName(new Vector2(21f, 21f)));
            Assert.AreEqual("左", WaveMapLayout.DirectionName(new Vector2(-30f, 0.1f)));
            Assert.AreEqual("↘", WaveMapLayout.DirectionArrow(new Vector2(21f, -21f)));
        }

        [Test]
        public void DirectionName_ZeroVector_IsCenter()
        {
            Assert.AreEqual("中央", WaveMapLayout.DirectionName(Vector2.zero));
            Assert.AreEqual("・", WaveMapLayout.DirectionArrow(Vector2.zero));
        }

        [Test]
        public void AngleDeg_CountsCounterClockwiseFromRight()
        {
            Assert.AreEqual(90f, WaveMapLayout.AngleDeg(new Vector2(0f, 5f)), 1e-3f);
            Assert.AreEqual(270f, WaveMapLayout.AngleDeg(new Vector2(0f, -5f)), 1e-3f);
        }

        [Test]
        public void FitScale_FarthestPointFits()
        {
            var scale = WaveMapLayout.FitScale(Vector2.zero, new[] { new Vector2(0f, 30f), new Vector2(10f, 0f) }, 100f);
            Assert.AreEqual(100f / (30f * 1.12f), scale, 1e-4f);
        }

        [Test]
        public void FitScale_NoPoints_ReturnsFallback()
        {
            Assert.AreEqual(10f, WaveMapLayout.FitScale(Vector2.zero, new Vector2[0], 100f), 1e-4f);
            Assert.AreEqual(10f, WaveMapLayout.FitScale(Vector2.zero, new[] { Vector2.zero }, 100f), 1e-4f, "全部コアと同じ場所");
        }

        [Test]
        public void ToMap_FlipsY_AndRoundTrips()
        {
            var map = WaveMapLayout.ToMap(new Vector2(1f, 2f), Vector2.zero, 10f, new Vector2(100f, 100f));
            Assert.AreEqual(new Vector2(110f, 80f), map);
            Assert.AreEqual(new Vector2(1f, 2f), WaveMapLayout.ToWorld(map, Vector2.zero, 10f, new Vector2(100f, 100f)));
        }

        [Test]
        public void Seats_FourAxisTurrets_GetSideNames()
        {
            var seats = WaveMapLayout.Seats(Vector2.zero, new List<(int, Vector2)>
            {
                (1, new Vector2(6f, 0f)), (0, new Vector2(0f, 6f)), (2, new Vector2(0f, -6f)), (3, new Vector2(-6f, 0f))
            });
            CollectionAssert.AreEqual(new[] { "上の席", "右の席", "下の席", "左の席" }, seats.Select(s => s.Name).ToArray());
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, seats.Select(s => s.PlayerIndex).ToArray());
        }

        [Test]
        public void Seats_ThreeTurrets_UsePlayerNames()
        {
            var seats = WaveMapLayout.Seats(Vector2.zero, new List<(int, Vector2)>
            {
                (0, new Vector2(0f, 6f)), (1, new Vector2(5f, -3f)), (2, new Vector2(-5f, -3f))
            });
            Assert.AreEqual("P2の席", seats[1].Name);
        }
    }
}
