using System;
using System.Linq;
using Alkkagi.Core;
using Alkkagi.Core.Augments;
using NUnit.Framework;

namespace Alkkagi.Tests.EditMode
{
    /// <summary>흡수: an own stone marked by the active swallows the owner's stones it touches during their shots, growing each time.</summary>
    public class AbsorbTests
    {
        // 3 stones each: P0 owns 0, 1, 2; P1 owns 3, 4, 5. Radius 0.3.
        private static readonly MatchSettings Settings = new MatchSettings(3, 2, 2.5f, 1.2f, 0.3f, 4f);
        private const float Growth = 1.3f;

        private static AugmentDef AbsorbDef(float growth = Growth) => new AugmentDef("absorb", AugmentKind.Active, AugmentWindow.Aim, 1,
            AugmentTarget.OwnStone, StoneEffects.Absorber, rule: AugmentRule.Absorb, absorbGrowth: growth, targetEffectForRound: true);

        private static AugmentCatalog Catalog() => new AugmentCatalog(new[]
        {
            new AugmentDef("heavy", AugmentKind.Passive),
            new AugmentDef("power_up", AugmentKind.Passive),
            new AugmentDef("knockback", AugmentKind.Passive),
            new AugmentDef("rope", AugmentKind.Passive),
            AbsorbDef(),
        });

        /// <summary>P0 holds absorb, is to move, and has marked <paramref name="marked"/>.</summary>
        private static MatchState Marked(int marked)
        {
            for (int seed = 0; seed < 1000; seed++)
            {
                var state = new MatchState(Settings, new AugmentSetup(Catalog(), TestAugments.Rules, new Random(seed)));
                state.StartMatch();
                if (!state.GetOffer(0).Options.Contains("absorb")) continue;
                state.PickAugment(0, "absorb");
                state.PickAugment(1, state.GetOffer(1).Options.First(o => o != "absorb"));
                if (state.CurrentPlayer != 0) continue;
                Assert.AreEqual(CommandResult.Ok, state.UseAugment(0, "absorb", marked));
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
        public void Marking_NeedsAnOwnStone_AndPutsTheMarkOnIt()
        {
            for (int seed = 0; seed < 1000; seed++)
            {
                var state = new MatchState(Settings, new AugmentSetup(Catalog(), TestAugments.Rules, new Random(seed)));
                state.StartMatch();
                if (!state.GetOffer(0).Options.Contains("absorb")) continue;
                state.PickAugment(0, "absorb");
                state.PickAugment(1, state.GetOffer(1).Options.First(o => o != "absorb"));
                if (state.CurrentPlayer != 0) continue;
                Assert.AreEqual(CommandResult.InvalidTarget, state.UseAugment(0, "absorb", 3));
                Assert.AreEqual(CommandResult.Ok, state.UseAugment(0, "absorb", 1));
                Assert.IsTrue(Find(state, 1).Value.HasEffect(StoneEffects.Absorber));
                return;
            }
            Assert.Fail("No seed offered absorb to P0 with P0 first");
        }

        [Test]
        public void MarkedStone_SwallowsEveryOwnStoneItTouches_WithoutLimit()
        {
            var state = Marked(1);
            Shoot(state, 1, Touches((0, 1), (1, 3), (2, 1)));

            Assert.IsNull(Find(state, 0));
            Assert.IsNull(Find(state, 2));
            Assert.IsNotNull(Find(state, 3), "opponent stones are never swallowed");
            var swallower = Find(state, 1).Value;
            Assert.AreEqual(2, swallower.Absorbs);
            Assert.AreEqual(0.3f * Growth * Growth, swallower.Radius, 1e-5f);
            Assert.IsTrue(state.LastTriggers.Any(t => t.Player == 0 && t.AugmentId == "absorb"));
        }

        [Test]
        public void MarkedStone_SwallowsEvenWhenAnotherStoneWasShot()
        {
            var state = Marked(0);
            Shoot(state, 1, Touches((1, 0), (0, 2)));
            Assert.IsNull(Find(state, 1));
            Assert.IsNull(Find(state, 2));
            Assert.AreEqual(2, Find(state, 0).Value.Absorbs);
        }

        [Test]
        public void UnmarkedStones_SwallowNothing()
        {
            var state = Marked(0);
            Shoot(state, 1, Touches((1, 2)));
            Assert.IsNotNull(Find(state, 2));
            Assert.AreEqual(0, Find(state, 1).Value.Absorbs);
            Assert.IsFalse(state.LastTriggers.Any(t => t.AugmentId == "absorb"));
        }

        [Test]
        public void OtherPlayersShots_SwallowNothing()
        {
            var state = Marked(0);
            Shoot(state, 0, Array.Empty<StoneContact>());
            // P1's shot pushes P0's marked stone into P0's own stone.
            Shoot(state, 3, Touches((3, 0), (0, 1)));
            Assert.IsNotNull(Find(state, 1));
            Assert.AreEqual(0, Find(state, 0).Value.Absorbs);
        }

        [Test]
        public void Mark_LastsTheRound_AndSwallowsKeepAddingUp()
        {
            var state = Marked(0);
            Shoot(state, 0, Touches((0, 1)));
            for (int i = 0; i < 4; i++)
            {
                Shoot(state, 3, Array.Empty<StoneContact>());
                if (i < 3) Shoot(state, 0, Array.Empty<StoneContact>());
            }
            Shoot(state, 0, Touches((0, 2)));
            var swallower = Find(state, 0).Value;
            Assert.IsTrue(swallower.HasEffect(StoneEffects.Absorber));
            Assert.AreEqual(2, swallower.Absorbs);
        }

        [Test]
        public void MarkedStoneThatLeftTheBoard_StillKeepsWhatItSwallowed()
        {
            var state = Marked(0);
            Shoot(state, 0, Touches((0, 1)), 0);
            Assert.IsNull(Find(state, 0));
            Assert.IsNull(Find(state, 1), "swallowed at the touch, before the marked stone fell off");
            Assert.AreEqual(1, state.Stones.Count(s => s.Owner == 0));
        }

        [Test]
        public void TouchedStoneThatLeftTheBoard_IsNotSwallowedAgain()
        {
            var state = Marked(0);
            Shoot(state, 0, Touches((0, 1)), 1);
            Assert.IsNull(Find(state, 1));
            Assert.AreEqual(0, Find(state, 0).Value.Absorbs);
        }

        [Test]
        public void MarkAndSwallows_AreGoneNextRound()
        {
            var state = Marked(1);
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
            Assert.IsTrue(state.Stones.All(s => s.Absorbs == 0 && Math.Abs(s.Radius - 0.3f) < 1e-5f && !s.HasEffect(StoneEffects.Absorber)));
        }

        [Test]
        public void AbsorbRule_IsAMarkingActive_ThatCantShrink()
        {
            Assert.Throws<ArgumentException>(() => new AugmentDef("absorb", AugmentKind.Passive, rule: AugmentRule.Absorb, absorbGrowth: Growth));
            Assert.Throws<ArgumentException>(() => new AugmentDef("absorb", AugmentKind.Active, AugmentWindow.Aim, 1,
                AugmentTarget.OwnStone, rule: AugmentRule.Absorb, absorbGrowth: Growth));
            Assert.Throws<ArgumentException>(() => new AugmentDef("absorb", AugmentKind.Active, AugmentWindow.Aim, 1,
                AugmentTarget.AnyStone, StoneEffects.Absorber, rule: AugmentRule.Absorb, absorbGrowth: Growth));
            Assert.Throws<ArgumentOutOfRangeException>(() => AbsorbDef(0.9f));
        }
    }
}
