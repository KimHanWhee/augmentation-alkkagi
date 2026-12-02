using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Alkkagi.Core;
using NUnit.Framework;

namespace Alkkagi.Tests.EditMode
{
    public class MatchStateTests
    {
        // 2 stones each: P0 owns ids 0,1; P1 owns ids 2,3.
        private static readonly MatchSettings Settings = new MatchSettings(2, 2, 2.5f, 1.2f, 0.3f);
        private static readonly StoneData[] NoMoves = Array.Empty<StoneData>();

        private static MatchState Started()
        {
            var state = new MatchState(Settings);
            state.StartMatch();
            return state;
        }

        private static TurnOutcome PlayTurn(MatchState state, int stoneId, params int[] outIds)
        {
            Assert.AreEqual(CommandResult.Ok, state.Shoot(state.CurrentPlayer, stoneId));
            Assert.AreEqual(CommandResult.Ok, state.CommitTurn(state.CurrentPlayer, NoMoves, outIds, out var outcome));
            return outcome;
        }

        [Test]
        public void NewState_IsLobby()
        {
            var state = new MatchState(Settings);
            Assert.AreEqual(MatchPhase.Lobby, state.Phase);
            Assert.AreEqual(MatchState.NoPlayer, state.CurrentPlayer);
        }

        [Test]
        public void StartMatch_BeginsRoundOne_WithP0ToAim_AndFullLayout()
        {
            var state = Started();
            Assert.AreEqual(MatchPhase.Aim, state.Phase);
            Assert.AreEqual(1, state.Round);
            Assert.AreEqual(1, state.Turn);
            Assert.AreEqual(0, state.CurrentPlayer);
            Assert.AreEqual(2, state.AliveCount(0));
            Assert.AreEqual(2, state.AliveCount(1));
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, state.Stones.Select(s => s.Id));
        }

        [Test]
        public void StartMatch_DuringRound_Throws()
        {
            var state = Started();
            Assert.Throws<InvalidOperationException>(() => state.StartMatch());
        }

        [Test]
        public void Shoot_Rejects_WrongPlayer_OpponentStone_AndWrongPhase()
        {
            var state = Started();
            Assert.AreEqual(CommandResult.NotYourTurn, state.Shoot(1, 2));
            Assert.AreEqual(CommandResult.InvalidStone, state.Shoot(0, 2));
            Assert.AreEqual(CommandResult.InvalidStone, state.Shoot(0, 99));
            Assert.AreEqual(MatchPhase.Aim, state.Phase);

            Assert.AreEqual(CommandResult.Ok, state.Shoot(0, 0));
            Assert.AreEqual(MatchPhase.Simulating, state.Phase);
            Assert.AreEqual(CommandResult.WrongPhase, state.Shoot(0, 1));
        }

        [Test]
        public void Commit_Rejects_WithoutShot_WrongPlayer_AndUnknownStones_WithoutChangingState()
        {
            var state = Started();
            Assert.AreEqual(CommandResult.WrongPhase, state.CommitTurn(0, NoMoves, new int[0], out _));

            state.Shoot(0, 0);
            Assert.AreEqual(CommandResult.NotYourTurn, state.CommitTurn(1, NoMoves, new int[0], out _));
            Assert.AreEqual(CommandResult.InvalidStone, state.CommitTurn(0, NoMoves, new[] { 2, 99 }, out _));
            var bogusMove = new[] { new StoneData(42, 0, Vector2.One, Vector2.Zero, 0.3f) };
            Assert.AreEqual(CommandResult.InvalidStone, state.CommitTurn(0, bogusMove, new int[0], out _));

            Assert.AreEqual(MatchPhase.Simulating, state.Phase);
            Assert.AreEqual(2, state.AliveCount(1));
        }

        [Test]
        public void Commit_UpdatesMotionOnly_KeepingOwnerAndRadius()
        {
            var state = Started();
            state.Shoot(0, 0);
            var moved = new[] { new StoneData(0, 1, new Vector2(1f, 2f), Vector2.Zero, 9f) };
            state.CommitTurn(0, moved, new int[0], out _);

            var stone = state.Stones.First(s => s.Id == 0);
            Assert.AreEqual(new Vector2(1f, 2f), stone.Position);
            Assert.AreEqual(0, stone.Owner);
            Assert.AreEqual(0.3f, stone.Radius);
        }

        [Test]
        public void Turns_Alternate_EvenAfterKnockingOutAnOpponentStone()
        {
            var state = Started();
            Assert.AreEqual(TurnOutcome.NextTurn, PlayTurn(state, 0, 2));
            Assert.AreEqual(1, state.CurrentPlayer);
            Assert.AreEqual(2, state.Turn);
            Assert.AreEqual(MatchPhase.Aim, state.Phase);
            Assert.AreEqual(1, state.AliveCount(1));
        }

        [Test]
        public void OwnStoneOut_IsJustALoss_AndTurnPasses()
        {
            var state = Started();
            Assert.AreEqual(TurnOutcome.NextTurn, PlayTurn(state, 0, 0));
            Assert.AreEqual(1, state.AliveCount(0));
            Assert.AreEqual(1, state.CurrentPlayer);
        }

        [Test]
        public void ClearingOpponent_WinsRound_AndLoserOpensNextRound()
        {
            var state = Started();
            Assert.AreEqual(TurnOutcome.RoundWon, PlayTurn(state, 0, 2, 3));
            Assert.AreEqual(MatchPhase.RoundEnd, state.Phase);
            Assert.AreEqual(0, state.RoundWinner);
            CollectionAssert.AreEqual(new[] { 1, 0 }, state.Scores);

            state.StartNextRound();
            Assert.AreEqual(2, state.Round);
            Assert.AreEqual(1, state.CurrentPlayer);
            Assert.AreEqual(2, state.AliveCount(0));
            Assert.AreEqual(2, state.AliveCount(1));
        }

        [Test]
        public void SimultaneousWipe_IsDraw_NoPoints_SameOpenerReplays()
        {
            var state = Started();
            PlayTurn(state, 0, 1, 3); // P0 turn: one stone each lost
            Assert.AreEqual(TurnOutcome.RoundDraw, PlayTurn(state, 2, 0, 2)); // P1 turn: both last stones out

            Assert.AreEqual(MatchPhase.RoundEnd, state.Phase);
            Assert.AreEqual(MatchState.NoPlayer, state.RoundWinner);
            CollectionAssert.AreEqual(new[] { 0, 0 }, state.Scores);

            state.StartNextRound();
            Assert.AreEqual(0, state.CurrentPlayer);
        }

        [Test]
        public void ReachingRoundsToWin_EndsMatch_AndRematchResets()
        {
            var state = Started();
            PlayTurn(state, 0, 2, 3);
            state.StartNextRound(); // P1 opens
            PlayTurn(state, 2);     // P1 misses
            Assert.AreEqual(TurnOutcome.MatchWon, PlayTurn(state, 0, 2, 3));

            Assert.AreEqual(MatchPhase.MatchEnd, state.Phase);
            Assert.AreEqual(0, state.MatchWinner);
            Assert.Throws<InvalidOperationException>(() => state.StartNextRound());

            state.StartMatch();
            Assert.AreEqual(MatchPhase.Aim, state.Phase);
            Assert.AreEqual(1, state.Round);
            Assert.AreEqual(MatchState.NoPlayer, state.MatchWinner);
            CollectionAssert.AreEqual(new[] { 0, 0 }, state.Scores);
        }

        [Test]
        public void StoneLayout_PlacesCenteredRows_WithUniqueIds()
        {
            var stones = StoneLayout.CreateRows(new MatchSettings(3, 1, 2f, 1f, 0.3f));
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 4, 5 }, stones.Select(s => s.Id));
            CollectionAssert.AreEqual(new[] { -1f, 0f, 1f }, stones.Take(3).Select(s => s.Position.X));
            Assert.IsTrue(stones.Take(3).All(s => s.Owner == 0 && s.Position.Y == -2f));
            Assert.IsTrue(stones.Skip(3).All(s => s.Owner == 1 && s.Position.Y == 2f));
        }

        [Test]
        public void InvalidSettings_Throw()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new MatchSettings(0, 3, 1f, 1f, 0.3f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new MatchSettings(5, 0, 1f, 1f, 0.3f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new MatchSettings(5, 3, 1f, 1f, 0f));
        }

        [Test]
        public void SkipTurn_PassesTurn_WithoutMovingStones()
        {
            var state = Started();
            var before = state.Stones.ToList();

            Assert.AreEqual(CommandResult.Ok, state.SkipTurn());
            Assert.AreEqual(1, state.CurrentPlayer);
            Assert.AreEqual(2, state.Turn);
            Assert.AreEqual(MatchPhase.Aim, state.Phase);
            CollectionAssert.AreEqual(before.Select(s => s.Id), state.Stones.Select(s => s.Id));
        }

        /// <summary>One stone each; both players hold freeze. P1 freezes P2's only stone.</summary>
        private static MatchState FrozenLastStone(out int p2Stone)
        {
            var catalog = new Alkkagi.Core.Augments.AugmentCatalog(new[]
            {
                new Alkkagi.Core.Augments.AugmentDef("freeze", Alkkagi.Core.Augments.AugmentKind.Active,
                    Alkkagi.Core.Augments.AugmentWindow.Aim, 1, Alkkagi.Core.Augments.AugmentTarget.OpponentStone, StoneEffects.Frozen, 2),
            });
            var setup = new Alkkagi.Core.Augments.AugmentSetup(catalog, new Alkkagi.Core.Augments.AugmentRules(1, 1, 0, 5), new Random(1));
            var state = new MatchState(new MatchSettings(1, 2, 2.4f, 1.2f, 0.3f), setup);
            state.StartMatch();
            state.PickAugment(0, "freeze");
            state.PickAugment(1, "freeze");
            p2Stone = state.Stones.First(s => s.Owner == 1).Id;
            Assert.AreEqual(CommandResult.Ok, state.UseAugment(0, "freeze", p2Stone));
            return state;
        }

        [Test]
        public void PlayerWithEveryStoneFrozen_IsPassedOverAtOnce()
        {
            var state = FrozenLastStone(out _);
            int p1Stone = state.Stones.First(s => s.Owner == 0).Id;
            state.Shoot(0, p1Stone);
            state.CommitTurn(0, NoMoves, Array.Empty<int>(), out _);

            Assert.AreEqual(0, state.CurrentPlayer, "P2 had nothing to shoot, so it is P1's turn again");
            Assert.AreEqual(3, state.Turn);
            CollectionAssert.AreEqual(new[] { 1 }, state.SkippedPlayers);
        }

        [Test]
        public void PassedOverPlayer_PlaysAgain_OnceTheIceMelts()
        {
            var state = FrozenLastStone(out _);
            int p1Stone = state.Stones.First(s => s.Owner == 0).Id;
            state.Shoot(0, p1Stone);
            state.CommitTurn(0, NoMoves, Array.Empty<int>(), out _);
            state.Shoot(0, p1Stone);
            state.CommitTurn(0, NoMoves, Array.Empty<int>(), out _);

            Assert.AreEqual(1, state.CurrentPlayer, "freeze lasted through turn 3, so P2 shoots on turn 4");
            CollectionAssert.IsEmpty(state.SkippedPlayers);
        }

        [Test]
        public void SkipTurn_IsRefused_WhileAShotIsRolling()
        {
            var state = Started();
            state.Shoot(0, 0);
            Assert.AreEqual(CommandResult.WrongPhase, state.SkipTurn());
            Assert.AreEqual(0, state.CurrentPlayer);
        }
    }
}
