using NUnit.Framework;
using UnityEngine;

namespace MS2026.Fortress.Tests.EditMode
{
    /// <summary>ボス戦の障害物の行き先（<see cref="BossObstaclePlan"/>）。2026-12-01。</summary>
    public sealed class BossObstaclePlanTests
    {
        // 遊べる範囲 x 0〜20、y 0〜10。自動の置き場は (9, 7.5)・(9, 2.5)。
        private static readonly Rect Area = new Rect(0f, 0f, 20f, 10f);

        private static BossObstacleInput At(float x, float y) => new BossObstacleInput { position = new Vector2(x, y), radius = 0.5f };

        private static BossObstacleInput Rule(float x, float y, BossObstacleMode mode, Vector2? target = null) => new BossObstacleInput
        {
            position = new Vector2(x, y),
            radius = 0.5f,
            hasRule = true,
            mode = mode,
            hasTarget = target.HasValue,
            target = target ?? new Vector2(x, y)
        };

        private static void Near(Vector2 expected, Vector2 actual) =>
            Assert.That(Vector2.Distance(expected, actual), Is.LessThan(1e-4f), $"expected {expected} but was {actual}");

        [Test]
        public void Auto_KeepsNearestToEachSlot_AndEscapesTheRest()
        {
            var shape = new BossFormationShape { autoKeepCount = 2, keepX01 = 0.45f, keepY01 = new Vector2(0.75f, 0.25f), escapeMargin = 1f };
            var plan = BossObstaclePlan.Plan(new[] { At(18f, 8f), At(10f, 7f), At(8f, 3f), At(3f, 4f) }, Area, shape);

            Assert.AreEqual(BossObstacleFate.KeepAuto, plan[1].fate);
            Assert.AreEqual(0, plan[1].autoSlot);
            Near(new Vector2(9f, 7.5f), plan[1].to);
            Assert.AreEqual(BossObstacleFate.KeepAuto, plan[2].fate);
            Assert.AreEqual(1, plan[2].autoSlot);
            Near(new Vector2(9f, 2.5f), plan[2].to);

            // 残さない物は近い方の上下の端の外へ（範囲の端 + 大きさ + 余白）。
            Assert.AreEqual(BossObstacleFate.Escape, plan[0].fate);
            Near(new Vector2(18f, 11.5f), plan[0].to);
            Assert.AreEqual(BossObstacleFate.Escape, plan[3].fate);
            Near(new Vector2(3f, -1.5f), plan[3].to);
        }

        [Test]
        public void Auto_KeepCountZero_EscapesAll()
        {
            var shape = new BossFormationShape { autoKeepCount = 0 };
            var plan = BossObstaclePlan.Plan(new[] { At(9f, 7.5f), At(9f, 2.5f) }, Area, shape);
            Assert.AreEqual(BossObstacleFate.Escape, plan[0].fate);
            Assert.AreEqual(BossObstacleFate.Escape, plan[1].fate);
        }

        [Test]
        public void Auto_MoreSlotsThanObstacles_KeepsEach()
        {
            var shape = new BossFormationShape { autoKeepCount = 4 };
            var plan = BossObstaclePlan.Plan(new[] { At(5f, 5f) }, Area, shape);
            Assert.AreEqual(BossObstacleFate.KeepAuto, plan[0].fate);
            Assert.AreEqual(0, plan[0].autoSlot);
        }

        [Test]
        public void AnyRule_TurnsAutoOff_UnmarkedEscape()
        {
            var shape = new BossFormationShape { autoKeepCount = 2 };
            var target = new Vector2(12f, 6f);
            var plan = BossObstaclePlan.Plan(new[]
            {
                At(9f, 7.5f), // 自動なら残る場所だが、指定があるので逃げる
                Rule(4f, 4f, BossObstacleMode.Keep, target),
                Rule(6f, 6f, BossObstacleMode.Keep),
                Rule(15f, 9f, BossObstacleMode.Ignore),
                Rule(15f, 1f, BossObstacleMode.Escape)
            }, Area, shape);

            Assert.AreEqual(BossObstacleFate.Escape, plan[0].fate);
            Assert.AreEqual(BossObstacleFate.KeepAtTarget, plan[1].fate);
            Near(target, plan[1].to);
            Assert.AreEqual(BossObstacleFate.Stay, plan[2].fate);
            Near(new Vector2(6f, 6f), plan[2].to);
            Assert.AreEqual(BossObstacleFate.Ignore, plan[3].fate);
            Near(new Vector2(15f, 9f), plan[3].to);
            Assert.AreEqual(BossObstacleFate.Escape, plan[4].fate);
            Assert.IsTrue(plan[1].Kept && plan[2].Kept && !plan[3].Kept);
        }

        [Test]
        public void MoveKeepPosition_IsInverseOfKeepPosition()
        {
            for (var slot = 0; slot < 4; slot++)
            {
                var shape = new BossFormationShape();
                var want = new Vector2(slot < 2 ? 11f : 13f, slot % 2 == 0 ? 8f : 1f);
                BossFormationMath.MoveKeepPosition(shape, slot, want, Area);
                Near(want, BossFormationMath.KeepPosition(slot, Area, shape));
            }
        }

        [Test]
        public void MoveKeepPosition_ClampsToRange_AndOnlyTouchesItsOwnHeight()
        {
            var shape = new BossFormationShape { keepY01 = new Vector2(0.75f, 0.25f) };
            BossFormationMath.MoveKeepPosition(shape, 1, new Vector2(-50f, -50f), Area);
            Assert.AreEqual(0.2f, shape.keepX01, 1e-5f);
            Assert.AreEqual(0f, shape.keepY01.y, 1e-5f);
            Assert.AreEqual(0.75f, shape.keepY01.x, 1e-5f);
        }

        [Test]
        public void AutoSlots_ThirdAndFourth_ShiftRight()
        {
            var shape = new BossFormationShape { keepX01 = 0.45f, keepY01 = new Vector2(0.75f, 0.25f) };
            Near(new Vector2(20f * 0.57f, 7.5f), BossFormationMath.KeepPosition(2, Area, shape));
            Near(new Vector2(20f * 0.57f, 2.5f), BossFormationMath.KeepPosition(3, Area, shape));
        }
    }
}
