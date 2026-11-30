using NUnit.Framework;
using UnityEngine;

namespace MS2026.Fortress.Tests.EditMode
{
    public sealed class SkillSurfaceHitsTests
    {
        [Test]
        public void Report_RaisesHitWithSameValues()
        {
            SkillSurfaceHit received = default;
            var count = 0;

            void OnHit(SkillSurfaceHit h)
            {
                received = h;
                count++;
            }

            SkillSurfaceHits.Hit += OnHit;
            try
            {
                SkillSurfaceHits.Report(new Vector2(1f, 2f), SkillSurfaceHitKind.Pulse, 3);
            }
            finally
            {
                SkillSurfaceHits.Hit -= OnHit;
            }

            Assert.AreEqual(1, count);
            Assert.AreEqual(new Vector2(1f, 2f), received.Point);
            Assert.AreEqual(SkillSurfaceHitKind.Pulse, received.Kind);
            Assert.AreEqual(3, received.PlayerIndex);
        }

        [Test]
        public void Report_WithoutListeners_DoesNotThrow()
        {
            Assert.DoesNotThrow(() => SkillSurfaceHits.Report(Vector2.zero, SkillSurfaceHitKind.Sustained, -1));
        }
    }
}
