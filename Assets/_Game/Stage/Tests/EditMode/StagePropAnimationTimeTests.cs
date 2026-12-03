using NUnit.Framework;

namespace MS2026.Stage.Tests.EditMode
{
    public sealed class StagePropAnimationTimeTests
    {
        [TestCase(0d, 5d, 0d)]
        [TestCase(2.5d, 5d, 2.5d)]
        [TestCase(5d, 5d, 0d)]
        [TestCase(7d, 5d, 2d)]
        [TestCase(-1d, 5d, 4d)]
        public void Wrap_KeepsTimeInsideClip(double time, double length, double expected)
        {
            Assert.That(StagePropAnimationTime.Wrap(time, length), Is.EqualTo(expected).Within(1e-9));
        }

        [TestCase(3d, 0d)]
        [TestCase(3d, -1d)]
        [TestCase(double.NaN, 5d)]
        [TestCase(double.PositiveInfinity, 5d)]
        public void Wrap_BadInput_ReturnsZero(double time, double length)
        {
            Assert.That(StagePropAnimationTime.Wrap(time, length), Is.EqualTo(0d));
        }
    }
}
