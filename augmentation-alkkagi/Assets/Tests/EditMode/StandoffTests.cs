using System;
using System.Linq;
using Alkkagi.Core;
using NUnit.Framework;

namespace Alkkagi.Tests.EditMode
{
    /// <summary>가위바위보 결판 (docs/GDD.md §3.1): last two on one stone each → vote → rock-paper-scissors.</summary>
    public class StandoffTests
    {
        private const int Turns = 3;
        private static readonly StoneData[] NoMoves = Array.Empty<StoneData>();
        private static readonly int[] NoOuts = Array.Empty<int>();
        private static readonly ChargeUse[] NoCharges = Array.Empty<ChargeUse>();
        private static readonly StoneContact[] NoContacts = Array.Empty<StoneContact>();

        // 2 stones each: P0 owns 0,1; P1 2,3; P2 4,5. Win on 2 first places' worth.
        private static MatchSettings Settings(int players, StandoffRules standoff) =>
            new MatchSettings(2, 2, 3f, 1.2f, 0.3f, 5f, players, 0, standoff);

        private static MatchState Started(int players = 2, bool on = true)
        {
            var state = new MatchState(Settings(players, on ? new StandoffRules(Turns, 10f, 10f) : null));
            state.StartMatch();
            return state;
        }

        private static TurnOutcome Commit(MatchState state, params int[] outs)
        {
            int shooter = state.CurrentPlayer;
            Assert.AreEqual(CommandResult.Ok, state.Shoot(shooter, state.Stones.First(s => s.Owner == shooter).Id));
            Assert.AreEqual(CommandResult.Ok, state.CommitTurn(shooter, NoMoves, outs, NoCharges, NoContacts, out var outcome));
            return outcome;
        }

        /// <summary>One stone each for P0 and P1, then the standoff turns until the vote is due.</summary>
        private static MatchState AtVote(int players = 2)
        {
            var state = Started(players);
            var outs = players == 2 ? new[] { 1, 3 } : new[] { 1, 3, 4, 5 };
            Assert.AreEqual(TurnOutcome.NextTurn, Commit(state, outs));
            for (int i = 0; i < Turns - 1; i++) Assert.AreEqual(TurnOutcome.NextTurn, Commit(state));
            Assert.AreEqual(TurnOutcome.StandoffVote, Commit(state));
            return state;
        }

        private static MatchState AtRps()
        {
            var state = AtVote();
            Assert.AreEqual(CommandResult.Ok, state.VoteStandoff(0, true, out _));
            Assert.AreEqual(CommandResult.Ok, state.VoteStandoff(1, true, out var outcome));
            Assert.AreEqual(TurnOutcome.Rps, outcome);
            return state;
        }

        [Test]
        public void RpsRules_EachHandBeatsOne()
        {
            Assert.AreEqual(1, RpsRules.Compare(RpsHand.Rock, RpsHand.Scissors));
            Assert.AreEqual(1, RpsRules.Compare(RpsHand.Paper, RpsHand.Rock));
            Assert.AreEqual(1, RpsRules.Compare(RpsHand.Scissors, RpsHand.Paper));
            Assert.AreEqual(-1, RpsRules.Compare(RpsHand.Rock, RpsHand.Paper));
            Assert.AreEqual(0, RpsRules.Compare(RpsHand.Paper, RpsHand.Paper));
        }

        [Test]
        public void TurnThatLeavesOneEach_DoesNotCount_ThenCountsDown()
        {
            var state = Started();
            Assert.AreEqual(-1, state.StandoffTurnsLeft);
            Commit(state, 1, 3);
            Assert.IsTrue(state.InStandoff);
            Assert.AreEqual(Turns, state.StandoffTurnsLeft);
            Commit(state);
            Assert.AreEqual(Turns - 1, state.StandoffTurnsLeft);
        }

        [Test]
        public void AfterTheTurns_VoteOpens_AndShootingWaits()
        {
            var state = AtVote();
            Assert.AreEqual(MatchPhase.StandoffVote, state.Phase);
            CollectionAssert.AreEqual(new[] { 0, 1 }, state.StandoffPlayers);
            Assert.AreNotEqual(CommandResult.Ok, state.Shoot(state.CurrentPlayer, state.Stones.First(s => s.Owner == state.CurrentPlayer).Id));
        }

        [Test]
        public void RuleOff_NoVote()
        {
            var state = Started(on: false);
            Commit(state, 1, 3);
            for (int i = 0; i < Turns * 3; i++) Assert.AreEqual(TurnOutcome.NextTurn, Commit(state));
            Assert.AreEqual(-1, state.StandoffTurnsLeft);
        }

        [Test]
        public void SecondStone_StartsTheCountOver()
        {
            var state = Started();
            Commit(state, 1, 3);
            Commit(state);
            Assert.AreEqual(Turns - 1, state.StandoffTurnsLeft);
            // Three players, one with two stones left: not a standoff.
            var three = Started(3);
            Commit(three, 1, 3, 4);
            Assert.IsTrue(three.InStandoff == false);
        }

        [Test]
        public void ThreePlayers_LastTwoOnOneEach_VoteOpens()
        {
            var state = AtVote(3);
            CollectionAssert.AreEqual(new[] { 0, 1 }, state.StandoffPlayers);
        }

        [Test]
        public void OnlyThePairVotes_AndOnlyOnce()
        {
            var state = AtVote(3);
            Assert.AreEqual(CommandResult.NotYourTurn, state.VoteStandoff(2, true, out _));
            Assert.AreEqual(CommandResult.Ok, state.VoteStandoff(0, true, out var outcome));
            Assert.AreEqual(TurnOutcome.None, outcome);
            Assert.AreEqual(CommandResult.WrongPhase, state.VoteStandoff(0, true, out _));
        }

        [Test]
        public void ANo_ResumesPlay_AndCountsAgain()
        {
            var state = AtVote();
            int next = state.CurrentPlayer;
            Assert.AreEqual(CommandResult.Ok, state.VoteStandoff(1, false, out var outcome));
            Assert.AreEqual(TurnOutcome.NextTurn, outcome);
            Assert.AreEqual(MatchPhase.Aim, state.Phase);
            Assert.AreNotEqual(next, state.CurrentPlayer, "the turn moved on from the last shooter");
            Assert.AreEqual(Turns, state.StandoffTurnsLeft);
            for (int i = 0; i < Turns - 1; i++) Assert.AreEqual(TurnOutcome.NextTurn, Commit(state));
            Assert.AreEqual(TurnOutcome.StandoffVote, Commit(state));
        }

        [Test]
        public void VoteTimesOut_CountsAsNo()
        {
            var state = AtVote();
            state.VoteStandoff(0, true, out _);
            Assert.AreEqual(CommandResult.Ok, state.ExpireStandoffVote(out var outcome));
            Assert.AreEqual(TurnOutcome.NextTurn, outcome);
            Assert.AreEqual(MatchPhase.Aim, state.Phase);
        }

        [Test]
        public void BothAgree_Rps_WinnerTakesTheRound()
        {
            var state = AtRps();
            Assert.AreEqual(CommandResult.Ok, state.PickHand(1, RpsHand.Rock, out var first));
            Assert.AreEqual(TurnOutcome.None, first);
            Assert.IsTrue(state.HasPickedHand(1));
            Assert.AreEqual(CommandResult.Ok, state.PickHand(0, RpsHand.Paper, out var outcome));
            Assert.AreEqual(TurnOutcome.RoundWon, outcome);
            Assert.AreEqual(0, state.LastRps.Value.Winner);
            Assert.AreEqual(1, state.Scores[0]);
            Assert.AreEqual(0, state.Scores[1]);
        }

        [Test]
        public void Tie_ThrowsAgain()
        {
            var state = AtRps();
            state.PickHand(0, RpsHand.Rock, out _);
            state.PickHand(1, RpsHand.Rock, out var outcome);
            Assert.AreEqual(TurnOutcome.Rps, outcome);
            Assert.IsTrue(state.LastRps.Value.IsTie);
            Assert.AreEqual(MatchPhase.Rps, state.Phase);
            Assert.IsFalse(state.HasPickedHand(0));
            state.PickHand(0, RpsHand.Scissors, out _);
            state.PickHand(1, RpsHand.Rock, out outcome);
            Assert.AreEqual(TurnOutcome.RoundWon, outcome);
            Assert.AreEqual(1, state.LastRps.Value.Winner);
        }

        [Test]
        public void PickTimesOut_MissingHandIsRandom_AndResolves()
        {
            var state = AtRps();
            state.PickHand(0, RpsHand.Rock, out _);
            Assert.AreEqual(CommandResult.Ok, state.ExpireRps(out var outcome));
            Assert.IsTrue(outcome == TurnOutcome.Rps || outcome == TurnOutcome.RoundWon);
            Assert.AreEqual(RpsHand.Rock, state.LastRps.Value.HandA);
        }

        [Test]
        public void ThreePlayers_RpsLoser_PlacesSecond()
        {
            var state = AtVote(3);
            state.VoteStandoff(0, true, out _);
            state.VoteStandoff(1, true, out _);
            state.PickHand(0, RpsHand.Scissors, out _);
            state.PickHand(1, RpsHand.Paper, out var outcome);
            Assert.AreEqual(TurnOutcome.RoundWon, outcome);
            Assert.AreEqual(1, state.RoundRanks[0]);
            Assert.AreEqual(2, state.RoundRanks[1]);
            Assert.AreEqual(3, state.RoundRanks[2]);
        }

        [Test]
        public void NewRound_StartsWithNoStandoff()
        {
            var state = AtRps();
            state.PickHand(0, RpsHand.Paper, out _);
            state.PickHand(1, RpsHand.Rock, out _);
            state.StartNextRound();
            Assert.IsFalse(state.InStandoff);
            Assert.AreEqual(-1, state.StandoffTurnsLeft);
            Assert.IsEmpty(state.StandoffPlayers);
        }
    }
}
