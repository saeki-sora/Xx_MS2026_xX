using NUnit.Framework;
using UnityEngine;

namespace MS2026.Stage.Tests.EditMode
{
    public sealed class StickerHitFilterTests
    {
        [Test]
        public void ShouldReceive_FalseWhileDestroyed()
        {
            Assert.IsFalse(StickerHitFilter.ShouldReceive(true, new Rect(0, 0, 2, 2), new Vector2(1, 1), 0.5f));
        }

        [Test]
        public void ShouldReceive_UsesBoundsGrownByRadius()
        {
            var b = new Rect(0, 0, 2, 2);
            Assert.IsTrue(StickerHitFilter.ShouldReceive(false, b, new Vector2(2.4f, 1f), 0.5f));
            Assert.IsFalse(StickerHitFilter.ShouldReceive(false, b, new Vector2(2.6f, 1f), 0.5f));
        }
    }
}
