using MS2026.Stage.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace MS2026.Stage.Tests.EditMode
{
    public sealed class StickerPackTests
    {
        [Test]
        public void FitRect_WideImage()
        {
            Assert.AreEqual(new RectInt(28, 78, 200, 100), StickerPackMath.FitRect(512, 256, 256, 28));
        }

        [Test]
        public void FitRect_TallImage()
        {
            Assert.AreEqual(new RectInt(103, 28, 50, 200), StickerPackMath.FitRect(100, 400, 256, 28));
        }

        [Test]
        public void FitRect_EmptyImage()
        {
            Assert.AreEqual(new RectInt(0, 0, 0, 0), StickerPackMath.FitRect(0, 10, 256, 28));
        }

        [Test]
        public void Sdf_SinglePixel()
        {
            var inside = new bool[81];
            inside[4 * 9 + 4] = true;
            var d = StickerSdf.Compute(inside, 9, 9, 10f);
            Assert.AreEqual(0.5f, d[4 * 9 + 4], 1e-4f);
            Assert.AreEqual(-0.5f, d[4 * 9 + 5], 1e-4f);
            Assert.AreEqual(-(Mathf.Sqrt(2f) - 0.5f), d[5 * 9 + 5], 1e-3f);
        }

        [Test]
        public void Sdf_HalfPlaneAndClamp()
        {
            var inside = new bool[10]; // 10×1、左半分が内側
            for (var x = 0; x < 5; x++)
            {
                inside[x] = true;
            }

            var d = StickerSdf.Compute(inside, 10, 1, 2f);
            Assert.AreEqual(0.5f, d[4], 1e-4f);
            Assert.AreEqual(-0.5f, d[5], 1e-4f);
            Assert.AreEqual(2f, d[0], 1e-4f);
            Assert.AreEqual(-2f, d[9], 1e-4f);
        }

        [Test]
        public void Sdf_NoInside_AllNegativeMax()
        {
            var d = StickerSdf.Compute(new bool[4], 2, 2, 3f);
            foreach (var v in d)
            {
                Assert.AreEqual(-3f, v, 1e-6f);
            }
        }
    }
}
