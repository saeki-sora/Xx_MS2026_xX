using MS2026.Fortress.Feedback;
using NUnit.Framework;

namespace MS2026.Fortress.Tests.EditMode
{
    public sealed class WaveGuardSettingsTests
    {
        private static WaveGuardRank[] Ranks() => new[]
        {
            new WaveGuardRank { maxDamage01 = 0f },
            new WaveGuardRank { maxDamage01 = 0.1f },
            new WaveGuardRank { maxDamage01 = 1f }
        };

        [Test]
        public void NoDamageIsTheTopRank()
        {
            Assert.AreEqual(0, WaveGuardSettings.RankIndex(Ranks(), 0f));
        }

        [Test]
        public void SmallDamageIsTheMiddleRank()
        {
            Assert.AreEqual(1, WaveGuardSettings.RankIndex(Ranks(), 0.01f));
            Assert.AreEqual(1, WaveGuardSettings.RankIndex(Ranks(), 0.1f));
        }

        [Test]
        public void BigDamageIsTheLastRank()
        {
            Assert.AreEqual(2, WaveGuardSettings.RankIndex(Ranks(), 0.6f));
            Assert.AreEqual(-1, WaveGuardSettings.RankIndex(null, 0f));
        }
    }
}
