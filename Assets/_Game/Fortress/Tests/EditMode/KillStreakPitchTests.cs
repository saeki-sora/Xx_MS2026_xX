using MS2026.Fortress.Feedback;
using NUnit.Framework;

namespace MS2026.Fortress.Tests.EditMode
{
    public sealed class KillStreakPitchTests
    {
        [Test]
        public void NoStreakKeepsTheOriginalPitch()
        {
            Assert.AreEqual(1f, KillStreakPitch.PitchFor(0, 4, 1f, 12f), 1e-5f);
            Assert.AreEqual(1f, KillStreakPitch.PitchFor(3, 4, 1f, 12f), 1e-5f);
        }

        [Test]
        public void EachStepAddsASemitone()
        {
            Assert.AreEqual(UnityEngine.Mathf.Pow(2f, 1f / 12f), KillStreakPitch.PitchFor(4, 4, 1f, 12f), 1e-5f);
            Assert.AreEqual(UnityEngine.Mathf.Pow(2f, 2f / 12f), KillStreakPitch.PitchFor(9, 4, 1f, 12f), 1e-5f);
        }

        [Test]
        public void PitchStopsAtTheCap()
        {
            Assert.AreEqual(2f, KillStreakPitch.PitchFor(400, 4, 1f, 12f), 1e-4f);
        }
    }
}
