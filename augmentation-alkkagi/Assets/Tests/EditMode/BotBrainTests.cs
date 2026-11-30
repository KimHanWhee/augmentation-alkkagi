using System;
using System.Collections.Generic;
using System.Numerics;
using Alkkagi.Core;
using Alkkagi.Core.Bot;
using NUnit.Framework;

namespace Alkkagi.Tests.EditMode
{
    public class BotBrainTests
    {
        private const float Eps = 1e-4f;
        private const int Bot = 1;
        private const int Human = 0;
        private const float Radius = 0.3f;

        private static readonly ShotSettings ShotSettings = new ShotSettings(0.2f, 2f, 18f, 1.2f);
        private static readonly BoardRules Board = new BoardRules(4f);
        private static readonly BotProfile Perfect = new BotProfile(0f, 0f, 1f, 0.6f, 0.06f);

        private static StoneData Stone(int id, int owner, float x, float y) =>
            new StoneData(id, owner, new Vector2(x, y), Vector2.Zero, Radius);

        private static BotBrain Brain(BotProfile profile, int seed = 1) =>
            new BotBrain(profile, ShotSettings, Board, new Random(seed));

        [Test]
        public void PerfectBot_TargetsStoneClosestToEdgeAlongShot()
        {
            var stones = new List<StoneData>
            {
                Stone(0, Bot, 0f, 0f),
                Stone(1, Human, 0f, -3f),   // 1 unit from the bottom edge when pushed straight down
                Stone(2, Human, 1.5f, 0f),  // 2.5 units from the right edge
            };
            var decision = Brain(Perfect).Decide(stones, Bot);
            Assert.AreEqual(0, decision.StoneId);
            Assert.AreEqual(1, decision.TargetStoneId);
            Assert.AreEqual(0f, decision.Shot.Direction.X, Eps);
            Assert.AreEqual(-1f, decision.Shot.Direction.Y, Eps);
        }

        [Test]
        public void BlockedTarget_IsAvoided_WhenAnOpenShotExists()
        {
            var stones = new List<StoneData>
            {
                Stone(0, Bot, 0f, 0f),
                Stone(1, Bot, 0f, -1.5f),   // own stone sits between shooter and the best target
                Stone(2, Human, 0f, -3f),
                Stone(3, Human, 2f, 0f),
            };
            // 0->2 is blocked by stone 1; the best open pairing is 1->2 (short approach, 1 unit to the edge).
            var decision = Brain(Perfect).Decide(stones, Bot);
            Assert.AreEqual(1, decision.StoneId);
            Assert.AreEqual(2, decision.TargetStoneId);
        }

        [Test]
        public void NearerOpenTarget_BeatsFartherBlockedOne()
        {
            var stones = new List<StoneData>
            {
                Stone(0, Bot, 0f, 0f),
                Stone(1, Human, 0f, 1f),
                Stone(2, Human, 0f, 2f), // behind stone 1, so blocked
            };
            Assert.AreEqual(1, Brain(Perfect).Decide(stones, Bot).TargetStoneId);
        }

        [Test]
        public void EveryPairingBlocked_FallsBackToBestBlockedShot()
        {
            // Stone 2 sits close to both lines: 0->1 and 0->2 are each obstructed by the other target.
            var stones = new List<StoneData>
            {
                Stone(0, Bot, 0f, 0f),
                Stone(1, Human, 0f, 1f),
                Stone(2, Human, 0.35f, 0.6f),
            };
            var decision = Brain(Perfect).Decide(stones, Bot);
            Assert.AreEqual(0, decision.StoneId);
            Assert.AreEqual(1, decision.TargetStoneId);
            Assert.IsTrue(decision.Shot.IsValid);
        }

        [Test]
        public void Shot_IsNormalized_AndImpulseMatchesPower()
        {
            var noisy = new BotProfile(20f, 0.3f, 0.5f, 0.6f, 0.06f);
            var stones = new List<StoneData> { Stone(0, Bot, -1f, 1f), Stone(1, Human, 1f, -1f) };
            for (int seed = 0; seed < 50; seed++)
            {
                var shot = Brain(noisy, seed).Decide(stones, Bot).Shot;
                Assert.AreEqual(1f, shot.Direction.Length(), Eps);
                Assert.That(shot.Power01, Is.InRange(0f, 1f));
                Assert.AreEqual(shot.Power01 * ShotSettings.MaxImpulse, shot.Impulse, Eps);
            }
        }

        [Test]
        public void AimError_StaysWithinProfileBound()
        {
            var noisy = new BotProfile(10f, 0f, 1f, 0.6f, 0.06f);
            var stones = new List<StoneData> { Stone(0, Bot, 0f, 0f), Stone(1, Human, 0f, 2f) };
            for (int seed = 0; seed < 100; seed++)
            {
                var dir = Brain(noisy, seed).Decide(stones, Bot).Shot.Direction;
                float degrees = MathF.Atan2(dir.X, dir.Y) * 180f / MathF.PI;
                Assert.That(MathF.Abs(degrees), Is.LessThanOrEqualTo(10f + Eps));
            }
        }

        [Test]
        public void SameSeed_GivesSameDecision()
        {
            var noisy = new BotProfile(15f, 0.2f, 0.4f, 0.6f, 0.06f);
            var stones = StoneLayout.CreateRows(new MatchSettings(5, 3, 2.5f, 1.2f, Radius));
            var a = Brain(noisy, 42).Decide(stones, Bot);
            var b = Brain(noisy, 42).Decide(stones, Bot);
            Assert.AreEqual(a.StoneId, b.StoneId);
            Assert.AreEqual(a.Shot.Direction, b.Shot.Direction);
            Assert.AreEqual(a.Shot.Power01, b.Shot.Power01);
        }

        [Test]
        public void NoOpponentStones_Throws()
        {
            var stones = new List<StoneData> { Stone(0, Bot, 0f, 0f) };
            Assert.Throws<InvalidOperationException>(() => Brain(Perfect).Decide(stones, Bot));
        }

        [Test]
        public void InvalidProfile_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new BotProfile(-1f, 0f, 1f, 0.6f, 0.06f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new BotProfile(0f, 0f, 1.5f, 0.6f, 0.06f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new BotProfile(0f, 0f, 1f, 0f, 0.06f));
        }
    }
}
