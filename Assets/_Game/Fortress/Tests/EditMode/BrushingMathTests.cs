using NUnit.Framework;

namespace MS2026.Fortress.Tests.EditMode
{
    public sealed class BrushingMathTests
    {
        [Test]
        public void PulseNeedsAFallFromThePeakBeforeTheNextOne()
        {
            var counter = new GripPulseCounter();
            Assert.IsTrue(counter.Feed(0.8f, 0f));
            Assert.IsFalse(counter.Feed(0.9f, 0.1f), "握ったまま（山が 0.9 になる）");
            Assert.IsFalse(counter.Feed(0.85f, 0.2f), "山から 0.05 しか下がっていない");
            Assert.IsFalse(counter.Feed(0.95f, 0.3f), "下がりきる前にまた上がっても数えない");
            Assert.IsFalse(counter.Feed(0.8f, 0.4f), "山 0.95 から 0.15 下がった（次を数えられる）");
            Assert.IsTrue(counter.Feed(1f, 0.5f), "谷 0.8 から 0.2 上がった");
            Assert.AreEqual(2, counter.Count);
        }

        [Test]
        public void StrongGripKeepsCountingSmallSqueezesWithoutLettingGo()
        {
            // 強く握ったまま 0.7〜0.9 を行き来する。前の数え方（0.35 まで緩める）では 1 回しか数えなかった。
            var counter = new GripPulseCounter();
            var t = 0f;
            for (var i = 0; i < 5; i++)
            {
                counter.Feed(0.9f, t);
                counter.Feed(0.7f, t + 0.1f);
                t += 0.2f;
            }

            Assert.AreEqual(5, counter.Count);
        }

        [Test]
        public void LightGripIsCountedToo()
        {
            // 軽い握り（0.05〜0.25）。前の数え方（0.55 を越える）では 1 回も数えなかった。
            var counter = new GripPulseCounter();
            var t = 0f;
            for (var i = 0; i < 4; i++)
            {
                counter.Feed(0.05f, t);
                counter.Feed(0.25f, t + 0.1f);
                t += 0.2f;
            }

            Assert.AreEqual(4, counter.Count);
        }

        [Test]
        public void SmallWobbleIsNotCounted()
        {
            // 握ったままの小さなゆれ（0.1 未満の上下）は数えない。
            var counter = new GripPulseCounter();
            Assert.IsTrue(counter.Feed(0.6f, 0f));
            for (var i = 1; i <= 20; i++)
            {
                Assert.IsFalse(counter.Feed(i % 2 == 0 ? 0.6f : 0.53f, i * 0.05f));
            }

            Assert.AreEqual(1, counter.Count);
        }

        [Test]
        public void ResetStartsFromAReleasedHand()
        {
            var counter = new GripPulseCounter();
            counter.Feed(0.9f, 0f);
            counter.Reset();
            Assert.AreEqual(0, counter.Count);
            Assert.IsFalse(counter.Feed(0.1f, 1f), "谷 0 から 0.1 では足りない");
            Assert.IsTrue(counter.Feed(0.2f, 1.1f));
        }

        [Test]
        public void BouncesAreIgnored()
        {
            var counter = new GripPulseCounter();
            counter.Feed(0.8f, 0f);
            counter.Feed(0.1f, 0.01f);
            Assert.IsFalse(counter.Feed(0.8f, 0.03f), "0.06秒より短い");
            Assert.AreEqual(1, counter.Count);
        }

        [Test]
        public void RewardHealsFirstThenCoats()
        {
            BrushingMath.Reward(1f, 100f, 90f, 0.25f, 0.2f, out var heal, out var coating);
            Assert.AreEqual(10f, heal, 1e-4f);
            Assert.AreEqual(15f, coating, 1e-4f);
            BrushingMath.Reward(1f, 100f, 100f, 0.5f, 0.2f, out heal, out coating);
            Assert.AreEqual(0f, heal, 1e-4f);
            Assert.AreEqual(20f, coating, 1e-4f, "コーティングは上限まで");
            BrushingMath.Reward(0.5f, 100f, 40f, 0.25f, 0.2f, out heal, out coating);
            Assert.AreEqual(12.5f, heal, 1e-4f);
            Assert.AreEqual(0f, coating, 1e-4f);
        }

        [Test]
        public void SyncNeedsEveryoneInTheMaskAndAtLeastTwo()
        {
            var last = new[] { 9.9f, 9.8f, float.NegativeInfinity, float.NegativeInfinity };
            Assert.IsTrue(BrushingMath.IsSync(last, 0b0011, 10f, 0.3f));
            Assert.IsFalse(BrushingMath.IsSync(last, 0b0111, 10f, 0.3f), "P3 がまだ");
            Assert.IsFalse(BrushingMath.IsSync(last, 0b0001, 10f, 0.3f), "1人ではシンクロにならない");
            Assert.AreEqual(0.5f, BrushingMath.Clean01(10, 20), 1e-4f);
            Assert.AreEqual(1f, BrushingMath.Clean01(30, 20), 1e-4f);
        }
    }
}
