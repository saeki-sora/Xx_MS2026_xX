using System.Collections.Generic;
using MS2026.Stage.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace MS2026.Stage.Tests.EditMode
{
    public sealed class StickerPickTests
    {
        [Test]
        public void Nearest_PicksClosestWithinRange()
        {
            var pts = new List<Vector2> { new Vector2(0, 0), new Vector2(10, 0), new Vector2(30, 0) };
            Assert.AreEqual(1, StickerPick.Nearest(pts, new Vector2(12, 1), 20f));
        }

        [Test]
        public void Nearest_ReturnsMinusOneWhenTooFar()
        {
            Assert.AreEqual(-1, StickerPick.Nearest(new List<Vector2> { new Vector2(0, 0) }, new Vector2(50, 0), 20f));
        }

        [Test]
        public void Nearest_EmptyList_ReturnsMinusOne()
        {
            Assert.AreEqual(-1, StickerPick.Nearest(new List<Vector2>(), Vector2.zero, 20f));
        }
    }
}
