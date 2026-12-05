using MS2026.Fortress.Feedback;
using NUnit.Framework;

namespace MS2026.Fortress.Tests.EditMode
{
    public sealed class SkillComboSettingsTests
    {
        private static SkillComboGrade[] Grades() => new[]
        {
            new SkillComboGrade { minKills = 10 },
            new SkillComboGrade { minKills = 30 },
            new SkillComboGrade { minKills = 60 }
        };

        [Test]
        public void BelowTheFirstGradeIsNothing()
        {
            Assert.AreEqual(-1, SkillComboSettings.GradeIndex(Grades(), 9));
            Assert.AreEqual(-1, SkillComboSettings.GradeIndex(null, 100));
        }

        [Test]
        public void PicksTheHighestGradeReached()
        {
            Assert.AreEqual(0, SkillComboSettings.GradeIndex(Grades(), 10));
            Assert.AreEqual(1, SkillComboSettings.GradeIndex(Grades(), 59));
            Assert.AreEqual(2, SkillComboSettings.GradeIndex(Grades(), 500));
        }

        [Test]
        public void CountPitchRisesAndStopsAtTheCap()
        {
            Assert.AreEqual(1f, SkillComboSettings.CountPitch(1, 0.5f, 12f), 1e-5f);
            Assert.Greater(SkillComboSettings.CountPitch(5, 0.5f, 12f), SkillComboSettings.CountPitch(4, 0.5f, 12f));
            Assert.AreEqual(2f, SkillComboSettings.CountPitch(1000, 0.5f, 12f), 1e-4f);
        }
    }
}
