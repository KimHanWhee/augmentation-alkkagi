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
        public void InvalidSettings_Throw()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new ShotSettings(1f, 1f, 10f, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ShotSettings(0f, 1f, 0f, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ShotSettings(0f, 1f, 1f, 0f));
        }
    }
}
