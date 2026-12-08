using System;
using System.Linq;
using Alkkagi.Core;
using Alkkagi.Core.Augments;
using NUnit.Framework;

namespace Alkkagi.Tests.EditMode
{
    /// <summary>존: the chosen stone breaks (leaves the board) when the last of its 3 turn ends ends.</summary>
    public class InTheZoneTests
    {
        // 2 stones each: P0 owns 0 and 1, P1 owns 2 and 3.
        private static readonly MatchSettings Settings = new MatchSettings(2, 2, 2.5f, 1.2f, 0.3f);
        private static readonly StoneData[] NoMoves = Array.Empty<StoneData>();

        private static AugmentCatalog Catalog() => new AugmentCatalog(new[]
        {
            new AugmentDef("in_the_zone", AugmentKind.Active, AugmentWindow.Aim, 1, AugmentTarget.OwnStone, StoneEffects.InTheZone, 2),
            new AugmentDef("heavy", AugmentKind.Passive),
            new AugmentDef("power_up", AugmentKind.Passive),
            new AugmentDef("knockback", AugmentKind.Passive),
            new AugmentDef("cushion", AugmentKind.Passive, chargesPerRound: 1),
        });

        private static MatchState StartedWithZone()
        {
            for (int seed = 0; seed < 500; seed++)
            {
                var state = new MatchState(Settings, new AugmentSetup(Catalog(), TestAugments.Rules, new Random(seed)));
                state.StartMatch();
                if (!state.GetOffer(0).Options.Contains("in_the_zone")) continue;
                state.PickAugment(0, "in_the_zone");
                state.PickAugment(1, state.GetOffer(1).Options.First(o => o != "in_the_zone"));
                if (state.CurrentPlayer != 0) continue;
                return state;
            }
            Assert.Fail("No seed offered in_the_zone to P0 with P0 first");
            return null;
        }

        private static void Commit(MatchState state, params int[] outIds) =>
            Assert.AreEqual(CommandResult.Ok, state.CommitTurn(state.CurrentPlayer, NoMoves, outIds, out _));

        private static bool OnBoard(MatchState state, int id) => state.Stones.Any(s => s.Id == id);

        [Test]
        public void ZoneStone_BreaksWhenItsThirdTurnEnds()
        {
            var state = StartedWithZone();
            Assert.AreEqual(CommandResult.Ok, state.UseAugment(0, "in_the_zone", 0));

            state.Shoot(0, 0); Commit(state);   // turn end 1 (P0, the turn it was used)
            Assert.IsTrue(OnBoard(state, 0));
            state.Shoot(1, 2); Commit(state);   // turn end 2 (P1)
            Assert.IsTrue(OnBoard(state, 0));
            state.Shoot(0, 1); Commit(state);   // turn end 3 (P0)
            Assert.IsFalse(OnBoard(state, 0), "breaks at the end of its last turn");
            Assert.IsTrue(OnBoard(state, 1));
            Assert.AreEqual(MatchPhase.Aim, state.Phase, "P0 still has a stone, so the round goes on");
        }

        [Test]
        public void BreakingYourLastStone_LosesTheRound()
        {
            var state = StartedWithZone();
            state.UseAugment(0, "in_the_zone", 0);

            state.Shoot(0, 0); Commit(state, 1);   // P0's other stone goes out: the zone stone is the last one
            state.Shoot(1, 2); Commit(state);
            state.Shoot(0, 0); Commit(state);      // it breaks: P0 has nothing left

            Assert.AreEqual(1, state.RoundWinner);
        }

        [Test]
        public void TimedOutTurn_StillBreaksIt()
        {
            var state = StartedWithZone();
            state.UseAugment(0, "in_the_zone", 0);

            Assert.AreEqual(CommandResult.Ok, state.SkipTurn());   // turn end 1
            state.Shoot(1, 2); Commit(state);                       // turn end 2
            Assert.IsTrue(OnBoard(state, 0));
            Assert.AreEqual(CommandResult.Ok, state.SkipTurn());   // turn end 3
            Assert.IsFalse(OnBoard(state, 0));
        }
    }
}
