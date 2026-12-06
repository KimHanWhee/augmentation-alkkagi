using System;
using System.Numerics;
using Alkkagi.Core;
using NUnit.Framework;

namespace Alkkagi.Tests.EditMode
{
    public class ShotCalculatorTests
    {
        private const float Eps = 1e-4f;
        private static readonly ShotSettings Settings = new ShotSettings(0.5f, 2.5f, 10f, 1f);

        [Test]
        public void PullInsideDeadZone_IsInvalid()
        {
            Assert.IsFalse(ShotCalculator.FromPull(new Vector2(0.3f, 0f), Settings).IsValid);
        }

        [Test]
        public void ZeroPull_IsInvalid()
        {
            Assert.IsFalse(ShotCalculator.FromPull(Vector2.Zero, new ShotSettings(0f, 1f, 1f, 1f)).IsValid);
        }

        [Test]
        public void Direction_IsOppositeToPull_AndNormalized()
        {
            var shot = ShotCalculator.FromPull(new Vector2(0f, -2f), Settings);
            Assert.IsTrue(shot.IsValid);
            Assert.AreEqual(0f, shot.Direction.X, Eps);
            Assert.AreEqual(1f, shot.Direction.Y, Eps);
        }

        [Test]
        public void PullBeyondMax_IsClampedToMaxImpulse()
        {
            var shot = ShotCalculator.FromPull(new Vector2(10f, 0f), Settings);
            Assert.AreEqual(1f, shot.Power01, Eps);
            Assert.AreEqual(10f, shot.Impulse, Eps);
        }

        [Test]
        public void LinearCurve_HalfwayPull_GivesHalfPower()
        {
            var shot = ShotCalculator.FromPull(new Vector2(1.5f, 0f), Settings);
            Assert.AreEqual(0.5f, shot.Power01, Eps);
            Assert.AreEqual(5f, shot.Impulse, Eps);
        }

        [Test]
        public void CurveExponent_ShapesPower()
        {
            var squared = new ShotSettings(0.5f, 2.5f, 10f, 2f);
            var shot = ShotCalculator.FromPull(new Vector2(1.5f, 0f), squared);
            Assert.AreEqual(0.25f, shot.Power01, Eps);
        }

        [Test]
        public void ShortReach_MovesFullPowerToTheReachLimit()
        {
            var atReach = ShotCalculator.FromPull(new Vector2(0f, -1.5f), Settings, 1.5f);
            Assert.AreEqual(1f, atReach.Power01, Eps);

            var halfway = ShotCalculator.FromPull(new Vector2(0f, -1f), Settings, 1.5f);
            Assert.AreEqual(0.5f, halfway.Power01, Eps);
        }

        [Test]
        public void LongReach_KeepsConfiguredMaxDrag()
        {
            var shot = ShotCalculator.FromPull(new Vector2(1.5f, 0f), Settings, 100f);
            Assert.AreEqual(0.5f, shot.Power01, Eps);
        }

        [Test]
        public void ReachInsideDeadZone_AnyValidPullIsFullPower()
        {
            var shot = ShotCalculator.FromPull(new Vector2(0.6f, 0f), Settings, 0.4f);
            Assert.AreEqual(1f, shot.Power01, Eps);
        }

        [Test]
        public void ReachableDrag_StraightDown_IsDistanceToBottomLessMargin()
        {
            float reach = ShotCalculator.ReachableDrag(new Vector2(0f, -4.5f), new Vector2(0f, -1f),
                new Vector2(-10f, -6f), new Vector2(10f, 6f), 0.25f);
            Assert.AreEqual(1.25f, reach, Eps);
        }

        [Test]
        public void ReachableDrag_Diagonal_HitsTheNearerEdge()
        {
            // 45 degrees toward the bottom-right: bottom is 1 away vertically, right is 5 away.
            float reach = ShotCalculator.ReachableDrag(new Vector2(0f, -5f), new Vector2(1f, -1f),
                new Vector2(-5f, -6f), new Vector2(5f, 6f), 0f);
            Assert.AreEqual(MathF.Sqrt(2f), reach, Eps);
        }

        [Test]
        public void ReachableDrag_ZeroDirection_IsInfinite()
        {
            Assert.IsTrue(float.IsPositiveInfinity(ShotCalculator.ReachableDrag(Vector2.Zero, Vector2.Zero,
                new Vector2(-1f, -1f), new Vector2(1f, 1f), 0f)));
        }

        [Test]
        public void InvalidSettings_Throw()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new ShotSettings(1f, 1f, 10f, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ShotSettings(0f, 1f, 0f, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ShotSettings(0f, 1f, 1f, 0f));
        }
    }
}
