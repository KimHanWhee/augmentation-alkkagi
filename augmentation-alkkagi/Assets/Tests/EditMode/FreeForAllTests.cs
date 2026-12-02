using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Alkkagi.Core;
using Alkkagi.Core.Augments;
using NUnit.Framework;

namespace Alkkagi.Tests.EditMode
{
    /// <summary>Free-for-all for 3-4 players (docs/GDD.md §3.1): seats, turn order, placings, rank points.</summary>
    public class FreeForAllTests
    {
        // 2 stones each: P0 owns 0,1; P1 2,3; P2 4,5; P3 6,7. 2 first places' worth to win.
        private static MatchSettings Settings(int players) => new MatchSettings(2, 2, 3f, 1.2f, 0.3f, 5f, players);
        private static readonly StoneData[] NoMoves = Array.Empty<StoneData>();
        private static readonly int[] NoOuts = Array.Empty<int>();
        private static readonly ChargeUse[] NoCharges = Array.Empty<ChargeUse>();
        private static readonly StoneContact[] NoContacts = Array.Empty<StoneContact>();

        private static MatchState Started(int players)
        {
            var state = new MatchState(Settings(players));
            state.StartMatch();
            return state;
        }

        private static int[] StonesOf(int player) => new[] { player * 2, player * 2 + 1 };

        private static TurnOutcome Commit(MatchState state, params int[] outs)
        {
            int shooter = state.CurrentPlayer;
            Assert.AreEqual(CommandResult.Ok, state.Shoot(shooter, state.Stones.First(s => s.Owner == shooter).Id));
            Assert.AreEqual(CommandResult.Ok, state.CommitTurn(shooter, NoMoves, outs, NoCharges, NoContacts, out var outcome));
            return outcome;
        }

        // ---- Layout ----

        [Test]
        public void Layout_FourPlayers_OneSideEach_NoOverlap()
        {
            var stones = StoneLayout.CreateRows(Settings(4).WithBoard(5f, 3f));
            Assert.IsTrue(stones.Where(s => s.Owner == 0).All(s => s.Position.Y == -3f), "bottom");
            Assert.IsTrue(stones.Where(s => s.Owner == 1).All(s => s.Position.X == -3f), "left");
            Assert.IsTrue(stones.Where(s => s.Owner == 2).All(s => s.Position.Y == 3f), "top");
            Assert.IsTrue(stones.Where(s => s.Owner == 3).All(s => s.Position.X == 3f), "right");
            for (int i = 0; i < stones.Count; i++)
                for (int j = i + 1; j < stones.Count; j++)
                    Assert.Greater(Vector2.Distance(stones[i].Position, stones[j].Position), 0.6f);
        }

        [Test]
        public void Layout_ThreePlayers_BottomLeftRight()
        {
            var stones = StoneLayout.CreateRows(Settings(3));
            Assert.IsTrue(stones.Where(s => s.Owner == 1).All(s => s.Position.X == -3f));
            Assert.IsTrue(stones.Where(s => s.Owner == 2).All(s => s.Position.X == 3f));
        }

        [Test]
        public void Settings_PointsToWin_ScaleWithPlayers()
        {
            Assert.AreEqual(2, Settings(2).PointsToWin);
            Assert.AreEqual(4, Settings(3).PointsToWin);
            Assert.AreEqual(6, Settings(4).PointsToWin);
        }

        // ---- Turns ----

        [Test]
        public void Turns_GoAroundTheSeats()
        {
            var state = Started(4);
            var order = new List<int>();
            for (int i = 0; i < 5; i++)
            {
                order.Add(state.CurrentPlayer);
                Commit(state);
            }
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 0 }, order);
        }

        [Test]
        public void Eliminated_PlayerIsSkipped_AndPlacesLast()
        {
            var state = Started(4);
            Assert.AreEqual(TurnOutcome.NextTurn, Commit(state, StonesOf(1)));   // P0 knocks P1 out
            Assert.AreEqual(4, state.RoundRanks[1]);
            Assert.AreEqual(2, state.CurrentPlayer, "P1 is skipped");
            Assert.IsFalse(state.Stones.Any(s => s.Owner == 1));
        }

        [Test]
        public void SimultaneousElimination_SharesThePlacing()
        {
            var state = Started(4);
            Commit(state, StonesOf(1).Concat(StonesOf(2)).ToArray());
            Assert.AreEqual(3, state.RoundRanks[1]);
            Assert.AreEqual(3, state.RoundRanks[2]);
            Assert.AreEqual(3, state.CurrentPlayer);
        }

        // ---- Round end and points ----

        [Test]
        public void LastOneStanding_WinsTheRound_RankPoints()
        {
            var state = Started(4);
            Commit(state, StonesOf(1));                    // P0: P1 out -> 4th
            Commit(state, StonesOf(3));                    // P2: P3 out -> 3rd
            Assert.AreEqual(TurnOutcome.RoundWon, Commit(state, StonesOf(2)));  // P0 (P3 skipped... P0 next after P2) knocks P2 out -> 2nd

            CollectionAssert.AreEqual(new[] { 1, 4, 2, 3 }, state.RoundRanks);
            CollectionAssert.AreEqual(new[] { 3, 0, 2, 1 }, state.RoundPoints);
            CollectionAssert.AreEqual(new[] { 3, 0, 2, 1 }, state.Scores);
            Assert.AreEqual(0, state.RoundWinner);
            Assert.AreEqual(MatchPhase.RoundEnd, state.Phase);
        }

        [Test]
        public void EveryoneLeftWipedTogether_IsADraw_NoPoints()
        {
            var state = Started(3);
            Commit(state, StonesOf(1));                                      // P1 -> 3rd
            Assert.AreEqual(TurnOutcome.RoundDraw, Commit(state, StonesOf(0).Concat(StonesOf(2)).ToArray()));
            CollectionAssert.AreEqual(new[] { 0, 0, 0 }, state.Scores);
            Assert.AreEqual(MatchState.NoPlayer, state.RoundWinner);
        }

        [Test]
        public void NextRound_LastPlaceOpens()
        {
            var state = Started(3);
            Commit(state, StonesOf(2));         // P0: P2 -> 3rd
            Commit(state, StonesOf(0));         // P1: P0 -> 2nd, P1 wins
            state.StartNextRound();
            Assert.AreEqual(2, state.CurrentPlayer, "last place opens the next round");
        }

        [Test]
        public void Match_TieAtTheTopPlaysOn_ThenFirstClearLeaderPastTargetWins()
        {
            var state = Started(3);                            // target 4; 1st 2pts, 2nd 1pt, 3rd 0
            Commit(state, StonesOf(2)); Commit(state, StonesOf(0));   // R1 (P0 opens): P2 3rd, P0 2nd, P1 1st -> 1/2/0
            state.StartNextRound();                                     // P2 last, opens
            Commit(state, StonesOf(1)); Commit(state, StonesOf(2));   // R2: P1 3rd, P2 2nd, P0 1st -> 3/2/1
            state.StartNextRound();                                     // P1 opens
            Commit(state, StonesOf(0));                                 // R3: P0 3rd
            Assert.AreEqual(TurnOutcome.RoundWon, Commit(state, StonesOf(1)));  // P1 2nd, P2 1st -> 3/3/3: tied below target
            CollectionAssert.AreEqual(new[] { 3, 3, 3 }, state.Scores);
            state.StartNextRound();                                     // P0 opens (3rd last round)
            Commit(state, StonesOf(1));                                 // R4: P1 3rd
            Assert.AreEqual(TurnOutcome.MatchWon, Commit(state, StonesOf(0)));  // P0 2nd, P2 1st -> 4/3/5
            Assert.AreEqual(2, state.MatchWinner);
        }

        // ---- Augments in a free-for-all ----

        private static AugmentCatalog Catalog() => new AugmentCatalog(new[]
        {
            new AugmentDef("heavy", AugmentKind.Passive),
            new AugmentDef("power_up", AugmentKind.Passive),
            new AugmentDef("knockback", AugmentKind.Passive),
            new AugmentDef("corner_world", AugmentKind.Passive, rule: AugmentRule.CornerWin, ruleZone: 1.2f, ruleTurns: 1),
            new AugmentDef("jinbo", AugmentKind.Active, AugmentWindow.Aim, 1, turnEffect: AugmentTurnEffect.KnockoutOrLose),
        });

        /// <summary>3 players; P0 picks the given augment, the others their first option; P0 moves first.</summary>
        private static MatchState ThreeWith(string p0Augment)
        {
            for (int seed = 0; seed < 2000; seed++)
            {
                var state = new MatchState(Settings(3), new AugmentSetup(Catalog(), TestAugments.Rules, new Random(seed)));
                state.StartMatch();
                if (!state.GetOffer(0).Options.Contains(p0Augment)) continue;
                state.PickAugment(0, p0Augment);
                state.PickAugment(1, state.GetOffer(1).Options.First(o => o != "corner_world" && o != "jinbo"));
                state.PickAugment(2, state.GetOffer(2).Options.First(o => o != "corner_world" && o != "jinbo"));
                if (state.CurrentPlayer != 0) continue;
                return state;
            }
            Assert.Fail("no seed");
            return null;
        }

        [Test]
        public void Jinbo_Miss_InFreeForAll_ShooterPlacesLast_OthersPlayOn()
        {
            var state = ThreeWith("jinbo");
            state.UseAugment(0, "jinbo", null);
            Assert.AreEqual(TurnOutcome.NextTurn, Commit(state));
            Assert.AreEqual(3, state.RoundRanks[0]);
            Assert.IsFalse(state.Stones.Any(s => s.Owner == 0), "an eliminated player's stones leave");
            Assert.AreEqual(1, state.CurrentPlayer);
        }

        [Test]
        public void CornerWin_InFreeForAll_TakesFirst_OthersPlayOn()
        {
            var state = ThreeWith("corner_world");
            var corner = new Vector2(4.5f, -4.5f);
            Assert.AreEqual(CommandResult.Ok, state.Shoot(0, 0));
            state.CommitTurn(0, new[] { new StoneData(0, 0, corner, Vector2.Zero, 0.3f) }, NoOuts, NoCharges, NoContacts, out _);  // turn 1: in
            Commit(state);                                  // P1
            Commit(state);                                  // P2: rotation ends, armed
            Commit(state);                                  // P0
            Commit(state);                                  // P1
            Assert.AreEqual(TurnOutcome.NextTurn, Commit(state));  // P2: one full rotation -> P0 finishes 1st
            Assert.AreEqual(1, state.RoundRanks[0]);
            Assert.IsFalse(state.Stones.Any(s => s.Owner == 0));
            Assert.AreEqual(1, state.CurrentPlayer, "P0 is out of the turn order");

            Assert.AreEqual(TurnOutcome.RoundWon, Commit(state, StonesOf(2)));  // P1 knocks P2 out: P1 2nd, P2 3rd
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, state.RoundRanks);
            CollectionAssert.AreEqual(new[] { 2, 1, 0 }, state.RoundPoints);
        }
    }
}
