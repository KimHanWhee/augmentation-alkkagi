using System;
using System.Linq;
using System.Numerics;
using Alkkagi.Core;
using Alkkagi.Core.Augments;
using NUnit.Framework;

namespace Alkkagi.Tests.EditMode
{
    /// <summary>철심: the holder's first lost stone of the round comes back after 3 rotations
    /// (1v1: 6 turn ends, the turn it was lost included), at its start spot.</summary>
    public class IronHeartTests
    {
        // 3 stones each: P0 owns 0, 1, 2; P1 owns 3, 4, 5.
        private static readonly MatchSettings Settings = new MatchSettings(3, 2, 2.5f, 1.2f, 0.3f, 4f);

        private static AugmentCatalog Catalog() => new AugmentCatalog(new[]
        {
            new AugmentDef("heavy", AugmentKind.Passive),
            new AugmentDef("power_up", AugmentKind.Passive),
            new AugmentDef("knockback", AugmentKind.Passive),
            new AugmentDef("iron_heart", AugmentKind.Passive, chargesPerRound: 1, rule: AugmentRule.IronHeart, ruleTurns: 3),
            // Never rolls a return, so only its stacks show.
            new AugmentDef("dolbao", AugmentKind.Passive, rule: AugmentRule.ReturnChance, ruleChance: 1e-9f),
        });

        private static MatchState NewState(int seed) =>
            new MatchState(Settings, new AugmentSetup(Catalog(), TestAugments.Rules, new Random(seed)));

        private static MatchState StartedWithIronHeart()
        {
            for (int seed = 0; seed < 1000; seed++)
            {
                var state = NewState(seed);
                state.StartMatch();
                if (!state.GetOffer(0).Options.Contains("iron_heart")) continue;
                state.PickAugment(0, "iron_heart");
                state.PickAugment(1, state.GetOffer(1).Options.First(o => o != "iron_heart"));
                if (state.CurrentPlayer != 0) continue;
                return state;
            }
            Assert.Fail("No seed offered iron_heart to P0 with P0 first");
            return null;
        }

        private static void Commit(MatchState state, params int[] outs) => Commit(state, Array.Empty<StoneData>(), outs);

        private static void Commit(MatchState state, StoneData[] moves, params int[] outs)
        {
            int shooter = state.CurrentPlayer;
            Assert.AreEqual(CommandResult.Ok, state.Shoot(shooter, state.Stones.First(s => s.Owner == shooter).Id));
            Assert.AreEqual(CommandResult.Ok, state.CommitTurn(shooter, moves, outs, out _));
        }

        private static StoneData? Find(MatchState state, int id)
        {
            foreach (var stone in state.Stones)
            {
                if (stone.Id == id) return stone;
            }
            return null;
        }

        private static AugmentInstance Instance(MatchState state, string id) =>
            state.GetLoadout(0).Items.Single(i => i.Def.Id == id);

        [Test]
        public void FirstLostStone_ComesBackAtItsStartSpot_AfterThreeRotations()
        {
            var state = StartedWithIronHeart();
            Vector2 home = Find(state, 1).Value.Position;

            Commit(state, 1);   // turn end 1 (P0 loses stone 1)
            for (int end = 2; end <= 5; end++)
            {
                Assert.IsNull(Find(state, 1), $"before turn end {end}");
                Commit(state);
            }
            Assert.IsNull(Find(state, 1));
            Assert.AreEqual(1, Instance(state, "iron_heart").ChargesLeft, "spent only when it comes back");
            Commit(state);      // turn end 6 (P1): back for the next turn

            var back = Find(state, 1);
            Assert.IsNotNull(back);
            Assert.AreEqual(0, back.Value.Owner);
            Assert.AreEqual(home, back.Value.Position);
            Assert.AreEqual(0, Instance(state, "iron_heart").ChargesLeft);
            Assert.IsTrue(state.LastTriggers.Any(t => t.Player == 0 && t.AugmentId == "iron_heart"));
        }

        [Test]
        public void OnlyTheFirstLoss_ComesBack()
        {
            var state = StartedWithIronHeart();
            Commit(state, 0, 1);   // both lost in one turn: only the first one waits
            for (int end = 2; end <= 6; end++) Commit(state);
            Assert.IsNotNull(Find(state, 0));
            Assert.IsNull(Find(state, 1));

            Commit(state, 2);      // the round's charge is spent: no second return
            for (int end = 0; end < 8; end++) Commit(state);
            Assert.IsNull(Find(state, 2));
        }

        [Test]
        public void TakenStartSpot_ReturnsToTheNearestFreeSpot()
        {
            var state = StartedWithIronHeart();
            Vector2 home = Find(state, 1).Value.Position;

            Commit(state, 1);
            // P1's stone 3 ends its shot right on stone 1's start spot.
            Commit(state, new[] { new StoneData(3, 1, home, Vector2.Zero, 0.3f) });
            for (int end = 3; end <= 6; end++) Commit(state);

            var back = Find(state, 1);
            Assert.IsNotNull(back);
            Assert.AreNotEqual(home, back.Value.Position);
            Assert.GreaterOrEqual(Vector2.Distance(back.Value.Position, home), 0.6f - 1e-4f, "doesn't overlap the stone on its spot");
        }

        [Test]
        public void NoStonesLeftWhileWaiting_LosesTheRound()
        {
            var state = StartedWithIronHeart();
            Commit(state, 0, 1, 2);
            Assert.AreEqual(1, state.RoundWinner);
        }

        [Test]
        public void WithDolbao_TheStoneComingBackIsNotCountedAsLost()
        {
            for (int seed = 0; seed < 2000; seed++)
            {
                var state = NewState(seed);
                state.StartMatch();
                if (!state.GetOffer(0).Options.Contains("iron_heart")) continue;
                state.PickAugment(0, "iron_heart");
                state.PickAugment(1, state.GetOffer(1).Options[0]);
                // P0 takes round 1 at once, whoever opens.
                if (state.CurrentPlayer == 0) Commit(state, 3, 4, 5);
                else
                {
                    Commit(state);
                    Commit(state, 3, 4, 5);
                }
                state.StartNextRound();
                if (state.GetOffer(0) == null || !state.GetOffer(0).Options.Contains("dolbao")) continue;
                state.PickAugment(0, "dolbao");
                if (state.Phase == MatchPhase.AugmentSelect) state.PickAugment(1, state.GetOffer(1).Options[0]);
                if (state.Phase != MatchPhase.Aim) continue;
                if (state.CurrentPlayer != 0) Commit(state);

                int Stacks() => Instance(state, "dolbao").Stacks;
                Commit(state, 0);      // first loss: 철심 waits for it
                for (int end = 2; end <= 6; end++)
                {
                    Commit(state);     // P0's turn starts while it waits: not counted as lost
                    Assert.AreEqual(0, Stacks());
                }
                Assert.IsNotNull(Find(state, 0), "back at the start of P0's turn 7");
                Commit(state, 1);      // second loss, which stays lost
                Commit(state);         // P0's next turn start: the stacks start
                Assert.AreEqual(1, Stacks());
                return;
            }
            Assert.Fail("No seed offered iron_heart then dolbao to P0");
        }
    }
}
