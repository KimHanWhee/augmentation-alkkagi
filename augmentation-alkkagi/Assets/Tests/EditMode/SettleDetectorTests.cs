using System;
using Alkkagi.Core;
using NUnit.Framework;

namespace Alkkagi.Tests.EditMode
{
    public class SettleDetectorTests
    {
        private const float Dt = 0.02f;
        private static readonly SettleSettings Settings = new SettleSettings(0.05f, 0.2f, 5f);

        private static SettleState TickFor(SettleDetector detector, float seconds, float speed)
        {
            var state = detector.State;
            int steps = (int)Math.Round(seconds / Dt);
            for (int i = 0; i < steps; i++) state = detector.Tick(Dt, speed);
            return state;
        }

        [Test]
        public void BeforeBegin_IsIdle_AndIgnoresTicks()
        {
            var detector = new SettleDetector(Settings);
            Assert.AreEqual(SettleState.Idle, detector.Tick(1f, 0f));
        }

        [Test]
        public void StaysMoving_WhileFast()
        {
            var detector = new SettleDetector(Settings);
            detector.Begin();
            Assert.AreEqual(SettleState.Moving, TickFor(detector, 1f, 3f));
        }

        [Test]
        public void Settles_AfterCalmForHoldTime()
        {
            var detector = new SettleDetector(Settings);
            detector.Begin();
            TickFor(detector, 0.5f, 3f);
            Assert.AreEqual(SettleState.Moving, TickFor(detector, 0.1f, 0.01f));
            Assert.AreEqual(SettleState.Settled, TickFor(detector, 0.12f, 0.01f));
        }

        [Test]
        public void SpeedSpike_ResetsCalmTimer()
        {
            var detector = new SettleDetector(Settings);
            detector.Begin();
            TickFor(detector, 0.16f, 0.01f);
            detector.Tick(Dt, 1f);
            Assert.AreEqual(SettleState.Moving, TickFor(detector, 0.16f, 0.01f));
        }

        [Test]
        public void TimesOut_WhenNeverCalm()
        {
            var detector = new SettleDetector(Settings);
            detector.Begin();
            Assert.AreEqual(SettleState.TimedOut, TickFor(detector, 5.02f, 3f));
        }

        [Test]
        public void FinalState_IsSticky_UntilBeginAgain()
        {
            var detector = new SettleDetector(Settings);
            detector.Begin();
            TickFor(detector, 0.3f, 0f);
            Assert.AreEqual(SettleState.Settled, detector.Tick(Dt, 10f));
            detector.Begin();
            Assert.AreEqual(SettleState.Moving, detector.State);
        }

        [Test]
        public void InvalidSettings_Throw()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new SettleSettings(0f, 0.2f, 5f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SettleSettings(0.05f, 1f, 1f));
        }
    }
}
