using System;
using System.Linq;
using System.Numerics;
using Alkkagi.Core;
using Alkkagi.Core.Augments;
using NUnit.Framework;

namespace Alkkagi.Tests.EditMode
{
    /// <summary>나혼자만 레벨업: the holder's shot stone gains a level per opponent stone it knocks out, up to the top level.</summary>
    public class LevelUpTests
    {
        // 3 stones each: P0 owns 0, 1, 2; P1 owns 3, 4, 5.
        private static readonly MatchSettings Settings = new MatchSettings(3, 2, 2.5f, 1.2f, 0.3f, 4f);

        private static AugmentCatalog Catalog(int maxLevel) => new AugmentCatalog(new[]
        {
            new AugmentDef("heavy", AugmentKind.Passive),
            new AugmentDef("power_up", AugmentKind.Passive),
            new AugmentDef("knockback", AugmentKind.Passive),
            new AugmentDef("rope", AugmentKind.Passive),
            new AugmentDef("level_up", AugmentKind.Passive, rule: AugmentRule.LevelUp, maxLevel: maxLevel),
        });

        private static MatchState StartedWithLevelUp(int maxLevel = 5)
        {
            for (int seed = 0; seed < 1000; seed++)
            {
                var state = new MatchState(Settings, new AugmentSetup(Catalog(maxLevel), TestAugments.Rules, new Random(seed)));
                state.StartMatch();
                if (!state.GetOffer(0).Options.Contains("level_up")) continue;
                state.PickAugment(0, "level_up");
                state.PickAugment(1, state.GetOffer(1).Options.First(o => o != "level_up"));
                if (state.CurrentPlayer != 0) continue;
                return state;
            }
            Assert.Fail("No seed offered level_up to P0 with P0 first");
            return null;
        }

        private static TurnOutcome Shoot(MatchState state, int stoneId, params int[] outs)
        {
            int shooter = state.CurrentPlayer;
            Assert.AreEqual(CommandResult.Ok, state.Shoot(shooter, stoneId));
            Assert.AreEqual(CommandResult.Ok, state.CommitTurn(shooter, Array.Empty<StoneData>(), outs, out var outcome));
            return outcome;
        }

        private static int LevelOf(MatchState state, int id) => state.Stones.Single(s => s.Id == id).Level;

        [Test]
        public void ShotStone_GainsALevel_PerOpponentStoneKnockedOut()
        {
            var state = StartedWithLevelUp();
            Shoot(state, 1, 3, 4);

            Assert.AreEqual(2, LevelOf(state, 1));
            Assert.AreEqual(0, LevelOf(state, 0), "only the stone that was shot");
            Assert.AreEqual(0, LevelOf(state, 2));
            Assert.IsTrue(state.LastTriggers.Any(t => t.Player == 0 && t.AugmentId == "level_up"));
        }

        [Test]
        public void OwnStonesKnockedOut_DoNotCount()
        {
            var state = StartedWithLevelUp();
            Shoot(state, 1, 0, 3);

            Assert.AreEqual(1, LevelOf(state, 1));
        }

        [Test]
        public void NoKnockout_NoLevel_NoTrigger()
        {
            var state = StartedWithLevelUp();
            Shoot(state, 1);

            Assert.AreEqual(0, LevelOf(state, 1));
            Assert.IsFalse(state.LastTriggers.Any(t => t.AugmentId == "level_up"));
        }

        [Test]
        public void Levels_StopAtTheTopLevel()
        {
            var state = StartedWithLevelUp(maxLevel: 1);
            Shoot(state, 1, 3, 4);
            Assert.AreEqual(1, LevelOf(state, 1));

            Shoot(state, 5);   // P1 misses
            Shoot(state, 1);
            Assert.AreEqual(1, LevelOf(state, 1));
        }

        [Test]
        public void Levels_StayThroughLaterTurns_AndStack()
        {
            var state = StartedWithLevelUp();
            Shoot(state, 1, 3);
            // P1 moves stone 1 around: the level rides along with the stone, motion doesn't reset it.
            Assert.AreEqual(CommandResult.Ok, state.Shoot(1, 4));
            Assert.AreEqual(CommandResult.Ok, state.CommitTurn(1,
                new[] { new StoneData(1, 0, new Vector2(0.5f, 0.5f), Vector2.Zero, 0.3f) }, Array.Empty<int>(), out _));
            Assert.AreEqual(1, LevelOf(state, 1));

            Shoot(state, 1, 4);
            Assert.AreEqual(2, LevelOf(state, 1));
        }

        [Test]
        public void ShotStoneThatWentOut_GetsNothing()
        {
            var state = StartedWithLevelUp();
            Shoot(state, 1, 1, 3);

            Assert.IsFalse(state.Stones.Any(s => s.Id == 1));
            Assert.IsTrue(state.Stones.All(s => s.Level == 0));
        }

        [Test]
        public void OpponentWithoutTheAugment_DoesNotLevel()
        {
            var state = StartedWithLevelUp();
            Shoot(state, 1);
            Shoot(state, 4, 0);

            Assert.AreEqual(0, LevelOf(state, 4));
        }

        [Test]
        public void Levels_ResetNextRound()
        {
            var state = StartedWithLevelUp();
            Shoot(state, 1, 3);
            Shoot(state, 4);
            Assert.AreEqual(TurnOutcome.RoundWon, Shoot(state, 1, 4, 5));

            state.StartNextRound();
            // The board is laid out again once the round's picks are in.
            for (int player = 0; player < 2 && state.Phase == MatchPhase.AugmentSelect; player++)
            {
                var offer = state.GetOffer(player);
                if (offer != null) state.PickAugment(player, offer.Options[0]);
            }
            Assert.AreEqual(MatchPhase.Aim, state.Phase);
            Assert.IsTrue(state.Stones.All(s => s.Level == 0));
        }

        [Test]
        public void LevelUpRule_NeedsATopLevel()
        {
            Assert.Throws<ArgumentException>(() => new AugmentDef("level_up", AugmentKind.Passive, rule: AugmentRule.LevelUp));
        }
    }
}
