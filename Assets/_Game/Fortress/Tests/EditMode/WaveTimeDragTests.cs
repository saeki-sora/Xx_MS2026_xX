using NUnit.Framework;

namespace MS2026.Fortress.Tests.EditMode
{
    public sealed class WaveTimeDragTests
    {
        [Test]
        public void SmallJitter_KeepsTheExactValue()
        {
            // 押しただけ（数 px のぶれ）なら、0.5 秒に丸めずにそのまま（1.3 → 1.3）。
            Assert.AreEqual(1.3f, WaveTimeDrag.Value(1.3f, 3f, 0.05f), 1e-5f);
            Assert.AreEqual(5.7f, WaveTimeDrag.Value(5.7f, -5f, 0.05f), 1e-5f);
        }

        [Test]
        public void Drag_SnapsTheDelta_NotTheValue()
        {
            // 12px × 0.05秒 = 0.6秒 → 0.5秒ずらす。元の 1.3 は 1.8 になる（1.5 に跳ばない）。
            Assert.AreEqual(1.8f, WaveTimeDrag.Value(1.3f, 12f, 0.05f), 1e-5f);
        }

        [Test]
        public void Drag_ClampsAtZero()
        {
            Assert.AreEqual(0f, WaveTimeDrag.Value(0.5f, -40f, 0.05f), 1e-5f);
        }

        [Test]
        public void Moved_IsFalseInsideTheDeadZone()
        {
            Assert.IsFalse(WaveTimeDrag.Moved(5f));
            Assert.IsTrue(WaveTimeDrag.Moved(-6f));
        }
    }
}
