using System;
using System.Linq;
using Alkkagi.Core;
using Alkkagi.Core.Augments;
using NUnit.Framework;

namespace Alkkagi.Tests.EditMode
{
    /// <summary>흡수: the holder's shot stone swallows the holder's own stones it touched, growing each time.</summary>
    public class AbsorbTests
    {
        // 3 stones each: P0 owns 0, 1, 2; P1 owns 3, 4, 5. Radius 0.3.
        private static readonly MatchSettings Settings = new MatchSettings(3, 2, 2.5f, 1.2f, 0.3f, 4f);
        private const float Growth = 1.3f;

        private static AugmentCatalog Catalog(int maxAbsorbs) => new AugmentCatalog(new[]
        {
            new AugmentDef("heavy", AugmentKind.Passive),
            new AugmentDef("power_up", AugmentKind.Passive),
            new AugmentDef("knockback", AugmentKind.Passive),
            new AugmentDef("rope", AugmentKind.Passive),
            new AugmentDef("absorb", AugmentKind.Passive, rule: AugmentRule.Absorb, maxAbsorbs: maxAbsorbs, absorbGrowth: Growth),
        });

        private static MatchState StartedWithAbsorb(int maxAbsorbs = 2)
        {
            for (int seed = 0; seed < 1000; seed++)
            {
                var state = new MatchState(Settings, new AugmentSetup(Catalog(maxAbsorbs), TestAugments.Rules, new Random(seed)));
                state.StartMatch();
                if (!state.GetOffer(0).Options.Contains("absorb")) continue;
                state.PickAugment(0, "absorb");
                state.PickAugment(1, state.GetOffer(1).Options.First(o => o != "absorb"));
                if (state.CurrentPlayer != 0) continue;
                return state;
            }
            Assert.Fail("No seed offered absorb to P0 with P0 first");
            return null;
        }

        private static TurnOutcome Shoot(MatchState state, int stoneId, StoneContact[] contacts, params int[] outs)
        {
            int shooter = state.CurrentPlayer;
            Assert.AreEqual(CommandResult.Ok, state.Shoot(shooter, stoneId));
            Assert.AreEqual(CommandResult.Ok, state.CommitTurn(shooter, Array.Empty<StoneData>(), outs,
                Array.Empty<ChargeUse>(), contacts, out var outcome));
            return outcome;
        }

        private static StoneData? Find(MatchState state, int id)
        {
            foreach (var stone in state.Stones)
            {
                if (stone.Id == id) return stone;
            }
            return null;
        }

        private static StoneContact[] Touches(params (int A, int B)[] pairs) => pairs.Select(p => new StoneContact(p.A, p.B)).ToArray();

        [Test]
        public void ShotStone_SwallowsTheOwnStoneItTouched()
        {
            var state = StartedWithAbsorb();
            Shoot(state, 1, Touches((2, 1)));

            Assert.IsNull(Find(state, 2), "the swallowed stone leaves the board");
            var swallower = Find(state, 1).Value;
            Assert.AreEqual(1, swallower.Absorbs);
            Assert.AreEqual(0.3f * Growth, swallower.Radius, 1e-5f);
            Assert.AreEqual(2, state.Stones.Count(s => s.Owner == 0));
            Assert.IsTrue(state.LastTriggers.Any(t => t.Player == 0 && t.AugmentId == "absorb"));
        }

        [Test]
        public void OpponentStones_AreNotSwallowed()
        {
            var state = StartedWithAbsorb();
            Shoot(state, 1, Touches((1, 3)));
            Assert.IsNotNull(Find(state, 3));
            Assert.AreEqual(0, Find(state, 1).Value.Absorbs);
            Assert.IsFalse(state.LastTriggers.Any(t => t.AugmentId == "absorb"));
        }

        [Test]
        public void OnlyTheShotStoneSwallows()
        {
            var state = StartedWithAbsorb();
            // The shot touches stone 0 and pushes it into stone 2: only the stone the shot itself touched is swallowed.
            Shoot(state, 1, Touches((1, 0), (0, 2)));
            Assert.IsNull(Find(state, 0));
            Assert.IsNotNull(Find(state, 2), "a stone only another stone touched stays");
            Assert.AreEqual(1, Find(state, 1).Value.Absorbs);
        }

        [Test]
        public void Swallows_StopAtTheTop_InTouchOrder()
        {
            var state = StartedWithAbsorb(maxAbsorbs: 1);
            Shoot(state, 1, Touches((1, 2), (1, 0)));
            Assert.IsNull(Find(state, 2));
            Assert.IsNotNull(Find(state, 0), "the top was reached with the first touch");
            Assert.AreEqual(1, Find(state, 1).Value.Absorbs);

            Shoot(state, 4, Array.Empty<StoneContact>());
            Shoot(state, 1, Touches((1, 0)));
            Assert.IsNotNull(Find(state, 0), "the cap is per stone for the whole round");
        }

        [Test]
        public void TwoSwallows_CompoundTheGrowth()
        {
            var state = StartedWithAbsorb();
            Assert.AreEqual(TurnOutcome.NextTurn, Shoot(state, 1, Touches((1, 0), (1, 2))));
            var swallower = Find(state, 1).Value;
            Assert.AreEqual(2, swallower.Absorbs);
            Assert.AreEqual(0.3f * Growth * Growth, swallower.Radius, 1e-5f);
            Assert.AreEqual(1, state.Stones.Count(s => s.Owner == 0), "the swallower is still in play: no round end");
        }

        [Test]
        public void ShotStoneThatLeftTheBoard_SwallowsNothing()
        {
            var state = StartedWithAbsorb();
            Shoot(state, 1, Touches((1, 2)), 1);
            Assert.IsNotNull(Find(state, 2));
        }

        [Test]
        public void TouchedStoneThatLeftTheBoard_IsNotSwallowed()
        {
            var state = StartedWithAbsorb();
            Shoot(state, 1, Touches((1, 2)), 2);
            Assert.AreEqual(0, Find(state, 1).Value.Absorbs);
        }

        [Test]
        public void OtherPlayersShots_SwallowNothing()
        {
            var state = StartedWithAbsorb();
            Shoot(state, 1, Array.Empty<StoneContact>());
            Shoot(state, 4, Touches((4, 3)));
            Assert.IsNotNull(Find(state, 3));
        }

        [Test]
        public void Swallows_AreGoneNextRound()
        {
            var state = StartedWithAbsorb();
            Shoot(state, 1, Touches((1, 2)));
            // P1 knocks all their own stones out: the round ends.
            Assert.AreEqual(TurnOutcome.RoundWon, Shoot(state, 4, Array.Empty<StoneContact>(), 3, 4, 5));

            state.StartNextRound();
            for (int player = 0; player < 2 && state.Phase == MatchPhase.AugmentSelect; player++)
            {
                var offer = state.GetOffer(player);
                if (offer != null) state.PickAugment(player, offer.Options[0]);
            }
            Assert.AreEqual(MatchPhase.Aim, state.Phase);
            Assert.AreEqual(3, state.Stones.Count(s => s.Owner == 0));
            Assert.IsTrue(state.Stones.All(s => s.Absorbs == 0 && Math.Abs(s.Radius - 0.3f) < 1e-5f));
        }

        [Test]
        public void AbsorbRule_NeedsATopCount_AndCantShrink()
        {
            Assert.Throws<ArgumentException>(() => new AugmentDef("absorb", AugmentKind.Passive, rule: AugmentRule.Absorb));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new AugmentDef("absorb", AugmentKind.Passive, rule: AugmentRule.Absorb, maxAbsorbs: 2, absorbGrowth: 0.9f));
        }
    }
}
