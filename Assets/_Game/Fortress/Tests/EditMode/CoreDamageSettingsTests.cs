using MS2026.Fortress.Feedback;
using NUnit.Framework;

namespace MS2026.Fortress.Tests.EditMode
{
    public sealed class CoreDamageSettingsTests
    {
        [Test]
        public void BigDamageNeedsTheThreshold()
        {
            Assert.IsFalse(CoreDamageSettings.IsBig(0.03f, 0.06f));
            Assert.IsTrue(CoreDamageSettings.IsBig(0.18f, 0.06f));
            Assert.IsFalse(CoreDamageSettings.IsBig(0f, 0f));
        }

        [Test]
        public void SquashStartsAndEndsAtRest()
        {
            Assert.AreEqual(0f, CoreDamageSettings.SquashAt(0f, 0.3f), 1e-5f);
            Assert.AreEqual(0f, CoreDamageSettings.SquashAt(1f, 0.3f), 1e-5f);
            Assert.Greater(CoreDamageSettings.SquashAt(0.15f, 0.3f), 0.05f);
        }

        [Test]
        public void PainBlinksRedThenStops()
        {
            Assert.AreEqual(1f, CoreDamageSettings.PainAt(0.01f, 2, 0.075f));
            Assert.AreEqual(0f, CoreDamageSettings.PainAt(0.1f, 2, 0.075f));
            Assert.AreEqual(1f, CoreDamageSettings.PainAt(0.16f, 2, 0.075f));
            Assert.AreEqual(0f, CoreDamageSettings.PainAt(0.31f, 2, 0.075f));
        }
    }
}
