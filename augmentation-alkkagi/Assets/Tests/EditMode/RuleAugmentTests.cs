using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Alkkagi.Core;
using Alkkagi.Core.Augments;
using Alkkagi.Net;
using Alkkagi.Net.Authority;
using NUnit.Framework;

namespace Alkkagi.Tests.EditMode
{
    /// <summary>내가 만든 내 세상이야 (corner win) and 깨져라, 경화수월 (rewind): passives the authority applies itself.</summary>
    public class RuleAugmentTests
    {
        // Half board 4, zone 1.8 from the board table (1.2 without it): a stone is in a zone when |x| and |y| are both
        // >= 2.2. Corner turns needed: 3 rotations.
        // 2 stones each: P0 owns 0 (-0.6,-2.5), 1 (0.6,-2.5); P1 owns 2 (-0.6,2.5), 3 (0.6,2.5).
        private static readonly MatchSettings Settings = new MatchSettings(2, 2, 2.5f, 1.2f, 0.3f, 4f);
        private static readonly ChargeUse[] NoCharges = Array.Empty<ChargeUse>();
        private static readonly StoneContact[] NoContacts = Array.Empty<StoneContact>();
        private static readonly int[] NoOuts = Array.Empty<int>();
        private static readonly Vector2 Corner = new Vector2(3.5f, -3.5f);

        private static AugmentCatalog Catalog() => new AugmentCatalog(new[]
        {
            new AugmentDef("heavy", AugmentKind.Passive),
            new AugmentDef("power_up", AugmentKind.Passive),
            new AugmentDef("corner_world", AugmentKind.Passive, rule: AugmentRule.CornerWin, ruleZone: 1.2f, ruleTurns: 3,
                ruleZoneByBoard: new[] { (4f, 1.8f), (6f, 2.4f) }),
            new AugmentDef("mirror", AugmentKind.Passive, chargesPerRound: 1, rule: AugmentRule.RewindOnLoss),
            new AugmentDef("jinbo", AugmentKind.Active, AugmentWindow.Aim, 1, turnEffect: AugmentTurnEffect.KnockoutOrLose),
        });

        private static AugmentSetup Setup(int seed) => new AugmentSetup(Catalog(), TestAugments.Rules, new Random(seed));

        /// <summary>A match where the players picked these, with P0 to move first.</summary>
        private static MatchState StartedWith(string p0Augment, string p1Augment)
        {
            for (int seed = 0; seed < 1000; seed++)
            {
                var state = new MatchState(Settings, Setup(seed));
                state.StartMatch();
                if (!state.GetOffer(0).Options.Contains(p0Augment) || !state.GetOffer(1).Options.Contains(p1Augment)) continue;
                state.PickAugment(0, p0Augment);
                state.PickAugment(1, p1Augment);
                if (state.CurrentPlayer != 0) continue;
                return state;
            }
            Assert.Fail($"No seed offered {p0Augment}/{p1Augment} with P0 first");
            return null;
        }

        private static StoneData Move(int id, Vector2 to) => new StoneData(id, 0, to, Vector2.Zero, 0.3f);

        private static TurnOutcome Commit(MatchState state, int[] outs, params StoneData[] moves)
        {
            int shooter = state.CurrentPlayer;
            Assert.AreEqual(CommandResult.Ok, state.Shoot(shooter, state.Stones.First(s => s.Owner == shooter && s.CanBeShot).Id));
            Assert.AreEqual(CommandResult.Ok, state.CommitTurn(shooter, moves, outs, NoCharges, NoContacts, out var outcome));
            return outcome;
        }

        private static StoneData Stone(MatchState state, int id) => state.Stones.Single(s => s.Id == id);

        // ---- 내가 만든 내 세상이야 ----
        // One "턴" = a full rotation (P0 then P1). The rotation a stone enters in counts; 3 rotation ends in the zone win.

        /// <summary>Plays empty turns until the round ends or <paramref name="maxTurns"/> pass; returns how many were played.</summary>
        private static int PlayUntilRoundEnds(MatchState state, int maxTurns)
        {
            for (int i = 1; i <= maxTurns; i++)
            {
                if (Commit(state, NoOuts) != TurnOutcome.NextTurn) return i;
            }
            return maxTurns;
        }

        [Test]
        public void Corner_ThreeTurnsIncludingTheEntry_WinsTheRound()
        {
            var state = StartedWith("corner_world", "heavy");
            Commit(state, NoOuts, Move(0, Corner));                     // turn 1: enters
            Assert.AreEqual(0, state.CornerTurns(0));
            Commit(state, NoOuts);                                      // turn 2: rotation 1 ends, counts
            Assert.AreEqual(1, state.CornerTurns(0));
            Commit(state, NoOuts); Commit(state, NoOuts);               // turns 3-4
            Assert.AreEqual(2, state.CornerTurns(0));
            Assert.AreEqual(TurnOutcome.NextTurn, Commit(state, NoOuts)); // turn 5
            Assert.AreEqual(TurnOutcome.RoundWon, Commit(state, NoOuts)); // turn 6: third rotation end
            Assert.AreEqual(0, state.RoundWinner);
            Assert.AreEqual("corner_world", state.LastTriggers.Single().AugmentId);
            Assert.AreEqual("corner_world", state.RoundDecidedBy.Single().AugmentId, "the result card names it");
        }

        [Test]
        public void Corner_ZoneSizeComesFromTheBoardTable()
        {
            // 2.5 is inside a 1.8 zone on a half-4 board (>= 2.2) but would be outside the 1.2 fallback (>= 2.8).
            var state = StartedWith("corner_world", "heavy");
            Commit(state, NoOuts, Move(0, new Vector2(2.5f, -2.5f)));
            Commit(state, NoOuts);
            Assert.AreEqual(1, state.CornerTurns(0));
        }

        [Test]
        public void RuleZoneFor_PicksTheLargestBoardNotBiggerThanThis()
        {
            var def = new AugmentDef("c", AugmentKind.Passive, rule: AugmentRule.CornerWin, ruleZone: 1.2f, ruleTurns: 1,
                ruleZoneByBoard: new[] { (4f, 1.8f), (5f, 2.4f), (7f, 3.0f) });
            Assert.AreEqual(1.8f, def.RuleZoneFor(3f), "below the table: smallest entry");
            Assert.AreEqual(1.8f, def.RuleZoneFor(4f));
            Assert.AreEqual(2.4f, def.RuleZoneFor(5f));
            Assert.AreEqual(2.4f, def.RuleZoneFor(6f), "between entries: the smaller board's");
            Assert.AreEqual(3.0f, def.RuleZoneFor(7f));
            Assert.AreEqual(1.2f, new AugmentDef("d", AugmentKind.Passive, rule: AugmentRule.CornerWin, ruleZone: 1.2f, ruleTurns: 1)
                .RuleZoneFor(5f), "no table: the plain size");
        }

        [Test]
        public void RuleZoneByBoard_RejectsUnorderedOrEmptySizes()
        {
            Assert.Throws<ArgumentException>(() => new AugmentDef("c", AugmentKind.Passive, rule: AugmentRule.CornerWin,
                ruleZone: 1.2f, ruleTurns: 1, ruleZoneByBoard: new[] { (5f, 2.4f), (4f, 1.8f) }));
            Assert.Throws<ArgumentException>(() => new AugmentDef("c", AugmentKind.Passive, rule: AugmentRule.CornerWin,
                ruleZone: 1.2f, ruleTurns: 1, ruleZoneByBoard: new[] { (4f, 0f) }));
        }

        [Test]
        public void Corner_PushedOut_StartsOver()
        {
            var state = StartedWith("corner_world", "heavy");
            Commit(state, NoOuts, Move(0, Corner));
            Commit(state, NoOuts);
            Commit(state, NoOuts);
            Commit(state, NoOuts, Move(0, new Vector2(0f, -3.5f)));  // turn 4: P1 pushes it along the edge, out of the zone
            Assert.AreEqual(0, state.CornerTurns(0));
            Commit(state, NoOuts, Move(0, Corner));                  // turn 5: back in
            Assert.AreEqual(5, PlayUntilRoundEnds(state, 20), "turns 6-10: rotations end at 6, 8, 10");
        }

        [Test]
        public void Corner_OnlyTheHoldersStonesCount()
        {
            var state = StartedWith("corner_world", "heavy");
            Commit(state, NoOuts, Move(2, new Vector2(3.5f, 3.5f)));
            Assert.AreEqual(20, PlayUntilRoundEnds(state, 20));
            Assert.AreEqual(0, state.CornerTurns(2));
        }

        [Test]
        public void Corner_TimedOutTurnsCountToo()
        {
            var state = StartedWith("corner_world", "heavy");
            Commit(state, NoOuts, Move(0, Corner));
            TurnOutcome outcome = TurnOutcome.None;
            int skips = 0;
            while (outcome != TurnOutcome.RoundWon && skips < 20)
            {
                Assert.AreEqual(CommandResult.Ok, state.SkipTurn(out outcome));
                skips++;
            }
            Assert.AreEqual(5, skips, "turns 2-6 all timed out");
            Assert.AreEqual(0, state.RoundWinner);
        }

        [Test]
        public void Corner_BothEnterInTheSameTurn_Draw()
        {
            var state = StartedWith("corner_world", "corner_world");
            Commit(state, NoOuts, Move(0, Corner));                  // turn 1: P0 in
            Commit(state, NoOuts, Move(2, new Vector2(3.5f, 3.5f))); // turn 2: P1 in, same rotation
            Assert.AreEqual(4, PlayUntilRoundEnds(state, 20));       // both finish at turn 6
            Assert.AreEqual(MatchPhase.RoundEnd, state.Phase);
            Assert.AreEqual(MatchState.NoPlayer, state.RoundWinner);
            Assert.AreEqual(2, state.LastTriggers.Count);
            Assert.AreEqual(2, state.RoundDecidedBy.Count);
            CollectionAssert.AreEqual(new[] { 0, 0 }, state.Scores);
        }

        [Test]
        public void Corner_EnteredARotationEarlier_Wins()
        {
            var state = StartedWith("corner_world", "corner_world");
            Commit(state, NoOuts, Move(0, Corner));                  // turn 1: P0 in
            Commit(state, NoOuts);
            Commit(state, NoOuts, Move(2, new Vector2(3.5f, 3.5f))); // turn 3: P1 in, next rotation
            PlayUntilRoundEnds(state, 20);
            Assert.AreEqual(0, state.RoundWinner);
        }

        [Test]
        public void Corner_CountsResetEachRound()
        {
            var state = StartedWith("corner_world", "heavy");
            Commit(state, NoOuts, Move(0, Corner));
            Commit(state, NoOuts);
            Commit(state, new[] { 0, 1 });  // P0 knocks out its own stones: P1 wins the round by wipe-out
            Assert.AreEqual(0, state.CornerTurns(0));
            Assert.IsEmpty(state.RoundDecidedBy, "a plain wipe-out has no augment reason");
        }

        // ---- 깨져라, 경화수월 ----

        [Test]
        public void Rewind_MyStoneKnockedOut_AllMyStonesReturn_OpponentsStay()
        {
            var state = StartedWith("heavy", "mirror");
            var p0Moved = new Vector2(1f, 0f);
            Commit(state, new[] { 2 }, Move(1, p0Moved), Move(3, new Vector2(0.5f, 1f)));

            Assert.AreEqual(new Vector2(-0.6f, 2.5f), Stone(state, 2).Position, "knocked-out stone is back");
            Assert.AreEqual(new Vector2(0.6f, 2.5f), Stone(state, 3).Position, "moved stone is back too");
            Assert.AreEqual(p0Moved, Stone(state, 1).Position, "opponent's stones stay");
            Assert.AreEqual(0, state.GetLoadout(1).Find("mirror").ChargesLeft);
            Assert.AreEqual("mirror", state.LastTriggers.Single().AugmentId);
        }

        [Test]
        public void Rewind_OwnShotOut_ShootsAgain()
        {
            var state = StartedWith("heavy", "mirror");
            Commit(state, NoOuts);                       // P0
            int turn = state.Turn;
            Commit(state, new[] { 2 });                  // P1 sends its own stone out
            Assert.AreEqual(1, state.CurrentPlayer, "the rewind takes the next turn");
            Assert.AreEqual(turn + 1, state.Turn);
            Assert.AreEqual(2, state.AliveCount(1));
        }

        [Test]
        public void Rewind_OncePerRound()
        {
            var state = StartedWith("heavy", "mirror");
            Commit(state, new[] { 2 });  // rewound, P1 to move
            Commit(state, NoOuts);       // P1
            Commit(state, new[] { 2 });  // P0 knocks it out again: no charge left
            Assert.AreEqual(1, state.AliveCount(1));
            Assert.IsEmpty(state.LastTriggers);
        }

        [Test]
        public void Rewind_SavesTheRound()
        {
            var state = StartedWith("heavy", "mirror");
            Assert.AreEqual(TurnOutcome.NextTurn, Commit(state, new[] { 2, 3 }));
            Assert.AreEqual(2, state.AliveCount(1));
        }

        [Test]
        public void Rewind_BothLoseStones_BothReturn_OrderUnchanged()
        {
            var state = StartedWith("mirror", "mirror");
            Commit(state, new[] { 0, 2 });
            Assert.AreEqual(2, state.AliveCount(0));
            Assert.AreEqual(2, state.AliveCount(1));
            Assert.AreEqual(1, state.CurrentPlayer, "nobody takes the turn; P1 is next as usual");
        }

        [Test]
        public void Rewind_SpotTaken_StoneMovesAside()
        {
            var state = StartedWith("heavy", "mirror");
            var spot = new Vector2(-0.6f, 2.5f);
            Commit(state, new[] { 2 }, Move(0, spot));   // P0's stone ends where P1's stone 2 used to be

            Assert.AreEqual(spot, Stone(state, 0).Position);
            Assert.GreaterOrEqual(Vector2.Distance(Stone(state, 2).Position, spot), 0.6f - 1e-3f, "no overlap");
            Assert.AreEqual(new Vector2(0.6f, 2.5f), Stone(state, 3).Position, "a neighbour whose spot is free goes straight back");
        }

        [Test]
        public void Rewind_CountersJinbo_TheKnockoutDoesNotCount()
        {
            var state = StartedWith("jinbo", "mirror");
            Assert.AreEqual(CommandResult.Ok, state.UseAugment(0, "jinbo", null));
            var outcome = Commit(state, new[] { 2 });

            Assert.AreEqual(TurnOutcome.RoundWon, outcome, "no knockout left, so 진.보 missed");
            Assert.AreEqual(1, state.RoundWinner);
            Assert.AreNotEqual(MatchPhase.Placing, state.Phase);
            CollectionAssert.AreEquivalent(new[] { "mirror", "jinbo" }, state.LastTriggers.Select(t => t.AugmentId));
            Assert.IsTrue(state.RoundDecidedBy.Single().Failed);
        }

        [Test]
        public void Rewind_Spent_JinboKnockoutCounts()
        {
            var state = StartedWith("jinbo", "mirror");
            Commit(state, new[] { 2 });                       // P0 (no jinbo): P1's rewind is used up
            Commit(state, NoOuts);                            // P1
            state.UseAugment(0, "jinbo", null);
            Assert.AreEqual(TurnOutcome.AwaitingPlacement, Commit(state, new[] { 3 }));
        }

        [Test]
        public void Authority_BroadcastsTrigger_BeforeTurnResult()
        {
            for (int seed = 0; seed < 1000; seed++)
            {
                var authority = new MatchAuthority(Settings, Setup(seed));
                var sent = new List<AuthorityMessage>();
                authority.MessageSent += (to, msg) => sent.Add(msg);
                authority.Join("p1", "A");
                authority.Join("p2", "B");
                authority.Ready("p1");
                authority.Ready("p2");
                var p2Offer = sent.OfType<AugmentOfferMsg>().Last(m => m.playerId == "p2");
                if (!p2Offer.options.Contains("mirror")) continue;
                authority.PickAugment("p1", new PickAugmentMsg { augmentId = sent.OfType<AugmentOfferMsg>().Last(m => m.playerId == "p1").options[0] });
                authority.PickAugment("p2", new PickAugmentMsg { augmentId = "mirror" });
                if (sent.OfType<TurnStartMsg>().Last().playerId != "p1") continue;

                authority.Shoot("p1", new ShootMsg { stoneId = 0 });
                var commit = new TurnCommitMsg();
                commit.outStoneIds.Add(2);
                sent.Clear();
                authority.TurnCommit("p1", commit);

                // The trigger comes first so clients can play the effect over the board as it was.
                CollectionAssert.AreEqual(new[] { MessageTypes.AugmentTriggered, MessageTypes.TurnResult, MessageTypes.TurnStart },
                    sent.Select(m => m.type).ToArray());
                var trigger = (AugmentTriggeredMsg)sent[0];
                Assert.AreEqual("p2", trigger.playerId);
                Assert.AreEqual("mirror", trigger.augmentId);
                Assert.AreEqual(2, ((TurnResultMsg)sent[1]).stones.Count(s => s.owner == "p2"));
                return;
            }
            Assert.Fail("No seed offered mirror to p2 with p1 first");
        }

        [Test]
        public void Rule_OnActive_Throws()
        {
            Assert.Throws<ArgumentException>(() =>
                new AugmentDef("x", AugmentKind.Active, AugmentWindow.Aim, 1, rule: AugmentRule.RewindOnLoss));
            Assert.Throws<ArgumentException>(() =>
                new AugmentDef("y", AugmentKind.Passive, rule: AugmentRule.CornerWin));
        }
    }
}
