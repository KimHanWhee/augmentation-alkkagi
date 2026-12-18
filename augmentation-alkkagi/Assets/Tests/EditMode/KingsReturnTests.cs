using System;
using System.Linq;
using Alkkagi.Core;
using Alkkagi.Core.Augments;
using NUnit.Framework;

namespace Alkkagi.Tests.EditMode
{
    /// <summary>왕의 귀환: a holder's shot that touches no opponent stone adds a stack (up to the top), one that does resets.</summary>
    public class KingsReturnTests
    {
        // 3 stones each: P0 owns 0, 1, 2; P1 owns 3, 4, 5.
        private static readonly MatchSettings Settings = new MatchSettings(3, 2, 2.5f, 1.2f, 0.3f, 4f);

        private static AugmentCatalog Catalog(int maxStacks) => new AugmentCatalog(new[]
        {
            new AugmentDef("heavy", AugmentKind.Passive),
            new AugmentDef("power_up", AugmentKind.Passive),
            new AugmentDef("knockback", AugmentKind.Passive),
            new AugmentDef("rope", AugmentKind.Passive),
            new AugmentDef("kings_return", AugmentKind.Passive, rule: AugmentRule.KingsReturn, maxStacks: maxStacks),
        });

        private static MatchState StartedWithKingsReturn(int maxStacks = 5)
        {
            for (int seed = 0; seed < 1000; seed++)
            {
                var state = new MatchState(Settings, new AugmentSetup(Catalog(maxStacks), TestAugments.Rules, new Random(seed)));
                state.StartMatch();
                if (!state.GetOffer(0).Options.Contains("kings_return")) continue;
                state.PickAugment(0, "kings_return");
                state.PickAugment(1, state.GetOffer(1).Options.First(o => o != "kings_return"));
                if (state.CurrentPlayer != 0) continue;
                return state;
            }
            Assert.Fail("No seed offered kings_return to P0 with P0 first");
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

        private static readonly StoneContact[] None = Array.Empty<StoneContact>();

        private static int StacksOf(MatchState state, int player) => state.GetLoadout(player).Find("kings_return")?.Stacks ?? 0;

        [Test]
        public void CleanShot_AddsAStack()
        {
            var state = StartedWithKingsReturn();
            Shoot(state, 1, None);
            Assert.AreEqual(1, StacksOf(state, 0));
        }

        [Test]
        public void TouchingOwnStonesOnly_StillCountsAsClean()
        {
            var state = StartedWithKingsReturn();
            Shoot(state, 1, new[] { new StoneContact(1, 2) });
            Assert.AreEqual(1, StacksOf(state, 0));
        }

        [Test]
        public void TouchingAnOpponentStone_ResetsTheStacks()
        {
            var state = StartedWithKingsReturn();
            Shoot(state, 1, None);
            Shoot(state, 4, None);
            Shoot(state, 1, None);
            Assert.AreEqual(2, StacksOf(state, 0));

            Shoot(state, 4, None);
            Shoot(state, 2, new[] { new StoneContact(1, 2), new StoneContact(1, 3) });
            Assert.AreEqual(0, StacksOf(state, 0), "a stone the shot pushed into theirs counts too");
        }

        [Test]
        public void KnockingAnOpponentOut_ResetsTheStacks()
        {
            var state = StartedWithKingsReturn();
            Shoot(state, 1, None);
            Shoot(state, 4, None);
            // No contact reported (e.g. a beam): the stone that left the board still says it was hit.
            Shoot(state, 1, None, 3);
            Assert.AreEqual(0, StacksOf(state, 0));
        }

        [Test]
        public void Stacks_StopAtTheTop()
        {
            var state = StartedWithKingsReturn(maxStacks: 2);
            for (int i = 0; i < 3; i++)
            {
                Shoot(state, 1, None);
                Shoot(state, 4, None);
            }
            Assert.AreEqual(2, StacksOf(state, 0));
        }

        [Test]
        public void OpponentsShots_DoNotChangeTheHoldersStacks()
        {
            var state = StartedWithKingsReturn();
            Shoot(state, 1, None);
            Shoot(state, 4, new[] { new StoneContact(4, 1) });
            Assert.AreEqual(1, StacksOf(state, 0), "only the holder's own shots count");
        }

        [Test]
        public void Stacks_ResetNextRound()
        {
            var state = StartedWithKingsReturn();
            Shoot(state, 1, None);
            // P1 knocks all their own stones out: the round ends with P0's stack still up.
            Assert.AreEqual(TurnOutcome.RoundWon, Shoot(state, 4, None, 3, 4, 5));
            Assert.AreEqual(1, StacksOf(state, 0));

            state.StartNextRound();
            for (int player = 0; player < 2 && state.Phase == MatchPhase.AugmentSelect; player++)
            {
                var offer = state.GetOffer(player);
                if (offer != null) state.PickAugment(player, offer.Options[0]);
            }
            Assert.AreEqual(MatchPhase.Aim, state.Phase);
            Assert.AreEqual(0, StacksOf(state, 0));
        }

        [Test]
        public void KingsReturnRule_NeedsATopCount()
        {
            Assert.Throws<ArgumentException>(() => new AugmentDef("kings_return", AugmentKind.Passive, rule: AugmentRule.KingsReturn));
        }
    }
}
