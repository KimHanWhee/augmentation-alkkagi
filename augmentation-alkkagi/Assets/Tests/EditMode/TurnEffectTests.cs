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
    /// <summary>알을 가져가 (convert) and 돌이 복사가 된다고 (copy): turn-end effects resolved by the authority.</summary>
    public class TurnEffectTests
    {
        // 2 stones each on a 4-unit half board: P0 owns 0,1 (y=-2.5); P1 owns 2,3 (y=2.5).
        private static readonly MatchSettings Settings = new MatchSettings(2, 2, 2.5f, 1.2f, 0.3f, 4f);
        private static readonly StoneData[] NoMoves = Array.Empty<StoneData>();
        private static readonly int[] NoOuts = Array.Empty<int>();
        private static readonly ChargeUse[] NoCharges = Array.Empty<ChargeUse>();

        private static AugmentCatalog Catalog() => new AugmentCatalog(new[]
        {
            new AugmentDef("heavy", AugmentKind.Passive),
            new AugmentDef("power_up", AugmentKind.Passive),
            new AugmentDef("steal", AugmentKind.Active, AugmentWindow.Aim, 1, turnEffect: AugmentTurnEffect.ConvertHitStones),
            new AugmentDef("copy", AugmentKind.Active, AugmentWindow.Aim, 1, turnEffect: AugmentTurnEffect.CopyOnFirstHit),
            new AugmentDef("jinbo", AugmentKind.Active, AugmentWindow.Aim, 1, turnEffect: AugmentTurnEffect.KnockoutOrLose),
        });

        private static MatchState StartedWith(string p0Augment, string p1Augment)
        {
            for (int seed = 0; seed < 500; seed++)
            {
                var state = new MatchState(Settings, new AugmentSetup(Catalog(), TestAugments.Rules, new Random(seed)));
                state.StartMatch();
                if (!state.GetOffer(0).Options.Contains(p0Augment) || !state.GetOffer(1).Options.Contains(p1Augment)) continue;
                Assert.AreEqual(CommandResult.Ok, state.PickAugment(0, p0Augment));
                Assert.AreEqual(CommandResult.Ok, state.PickAugment(1, p1Augment));
                // Round 1's opener is random; these tests are written from P0's side.
                if (state.CurrentPlayer != 0) continue;
                return state;
            }
            Assert.Fail($"No seed offered {p0Augment}/{p1Augment} with P0 first");
            return null;
        }

        /// <summary>P0 to move, holding the given active.</summary>
        private static MatchState P0Turn(string active)
        {
            var state = StartedWith(active, "heavy");
            Assume.That(state.CurrentPlayer, Is.EqualTo(0));
            return state;
        }

        private static CommandResult Commit(MatchState state, int[] outs, params StoneContact[] contacts)
        {
            Assert.AreEqual(CommandResult.Ok, state.Shoot(state.CurrentPlayer, state.Stones.First(s => s.Owner == state.CurrentPlayer).Id));
            return state.CommitTurn(state.CurrentPlayer, NoMoves, outs, NoCharges, contacts, out _);
        }

        private static StoneData Stone(MatchState state, int id) => state.Stones.Single(s => s.Id == id);

        // ---- 알을 가져가 ----

        [Test]
        public void Steal_HitOpponentStone_BecomesMine()
        {
            var state = P0Turn("steal");
            Assert.AreEqual(CommandResult.Ok, state.UseAugment(0, "steal", null));
            Assert.AreEqual(CommandResult.Ok, Commit(state, NoOuts, new StoneContact(0, 2)));

            Assert.AreEqual(0, Stone(state, 2).Owner);
            Assert.AreEqual(1, Stone(state, 3).Owner, "untouched stone stays");
            Assert.AreEqual(3, state.AliveCount(0));
        }

        [Test]
        public void Steal_StoneThatWentOut_IsNotConverted()
        {
            var state = P0Turn("steal");
            state.UseAugment(0, "steal", null);
            Commit(state, new[] { 2 }, new StoneContact(0, 2), new StoneContact(1, 3));

            Assert.IsFalse(state.Stones.Any(s => s.Id == 2));
            Assert.AreEqual(0, Stone(state, 3).Owner);
        }

        [Test]
        public void Steal_OnlyOpponentStonesTouchedByMine()
        {
            var state = P0Turn("steal");
            state.UseAugment(0, "steal", null);
            // Opponent stones touching each other, and my stones touching each other, convert nothing.
            Commit(state, NoOuts, new StoneContact(2, 3), new StoneContact(0, 1));

            Assert.AreEqual(1, Stone(state, 2).Owner);
            Assert.AreEqual(1, Stone(state, 3).Owner);
        }

        [Test]
        public void Steal_LastOpponentStones_WinsTheRound()
        {
            var state = P0Turn("steal");
            state.UseAugment(0, "steal", null);
            Commit(state, NoOuts, new StoneContact(0, 2), new StoneContact(1, 3));

            Assert.AreEqual(0, state.RoundWinner);
        }

        [Test]
        public void WithoutUsing_ContactsChangeNothing()
        {
            var state = P0Turn("steal");
            Commit(state, NoOuts, new StoneContact(0, 2));
            Assert.AreEqual(1, Stone(state, 2).Owner);
        }

        [Test]
        public void Effect_LastsOnlyTheTurnItWasUsed()
        {
            var state = P0Turn("steal");
            state.UseAugment(0, "steal", null);
            Commit(state, NoOuts);                        // P0's turn: no hit
            Commit(state, NoOuts, new StoneContact(2, 0)); // P1 hits P0's stone
            Assert.AreEqual(0, Stone(state, 0).Owner, "P1 did not use steal");
            Assert.AreEqual(1, Stone(state, 2).Owner, "P0's steal ended with its turn");
        }

        [Test]
        public void UnknownContactStone_RejectsTheCommit()
        {
            var state = P0Turn("steal");
            Assert.AreEqual(CommandResult.InvalidStone, Commit(state, NoOuts, new StoneContact(0, 99)));
        }

        // ---- 돌이 복사가 된다고 ----

        [Test]
        public void Copy_NothingKnockedOut_CopiesBothStones()
        {
            var state = P0Turn("copy");
            state.UseAugment(0, "copy", null);
            Commit(state, NoOuts, new StoneContact(0, 2));

            Assert.AreEqual(3, state.AliveCount(0));
            Assert.AreEqual(3, state.AliveCount(1));
            CollectionAssert.AllItemsAreUnique(state.Stones.Select(s => s.Id));
            AssertNoOverlapAndInside(state);
        }

        [Test]
        public void Copy_OpponentKnockedOut_CopiesOnlyMine()
        {
            var state = P0Turn("copy");
            state.UseAugment(0, "copy", null);
            Commit(state, new[] { 3 }, new StoneContact(0, 2), new StoneContact(2, 3));

            Assert.AreEqual(3, state.AliveCount(0));
            Assert.AreEqual(1, state.AliveCount(1), "3 went out, 2 not copied");
        }

        [Test]
        public void Copy_OnlyTheFirstHit()
        {
            var state = P0Turn("copy");
            state.UseAugment(0, "copy", null);
            Commit(state, new[] { 3 }, new StoneContact(1, 3), new StoneContact(0, 2));

            Assert.AreEqual(3, state.AliveCount(0));
            var copy = state.Stones.Single(s => s.Id >= 4);
            Assert.Less(Vector2.Distance(copy.Position, Stone(state, 1).Position), 1f, "copied next to stone 1, the first hitter");
        }

        [Test]
        public void Copy_MyStoneWentOut_NoCopyOfMine()
        {
            var state = P0Turn("copy");
            state.UseAugment(0, "copy", null);
            Commit(state, new[] { 0 }, new StoneContact(0, 2));

            Assert.AreEqual(1, state.AliveCount(0));
            Assert.AreEqual(3, state.AliveCount(1), "no opponent stone went out, so theirs is copied");
        }

        [Test]
        public void Copy_NewIdsKeepCountingAcrossTurns()
        {
            var state = P0Turn("copy");
            state.UseAugment(0, "copy", null);
            Commit(state, NoOuts, new StoneContact(0, 2));
            CollectionAssert.AreEquivalent(new[] { 0, 1, 2, 3, 4, 5 }, state.Stones.Select(s => s.Id));
        }

        [Test]
        public void CopyUsedBeforeSteal_StolenStoneStillCopiesAsMine()
        {
            for (int seed = 0; seed < 2000; seed++)
            {
                var state = new MatchState(Settings, new AugmentSetup(Catalog(), TestAugments.Rules, new Random(seed)));
                state.StartMatch();
                if (!state.GetOffer(0).Options.Contains("copy")) continue;
                state.PickAugment(0, "copy");
                state.PickAugment(1, state.GetOffer(1).Options[0]);
                // P0 knocks out its own stones: P1 takes round 1 and P0 picks again.
                state.Shoot(state.CurrentPlayer, state.Stones.First(s => s.Owner == state.CurrentPlayer).Id);
                state.CommitTurn(state.CurrentPlayer, NoMoves, state.Stones.Where(s => s.Owner == 0).Select(s => s.Id).ToArray(),
                    NoCharges, Array.Empty<StoneContact>(), out _);
                if (state.RoundWinner != 1) continue;
                state.StartNextRound();
                if (!state.GetOffer(0).Options.Contains("steal")) continue;
                state.PickAugment(0, "steal");
                state.PickAugment(1, state.GetOffer(1).Options[0]);
                if (state.Phase != MatchPhase.Aim || state.CurrentPlayer != 0) continue;

                int mine = state.Stones.First(s => s.Owner == 0).Id;
                int theirs = state.Stones.First(s => s.Owner == 1).Id;
                Assert.AreEqual(CommandResult.Ok, state.UseAugment(0, "copy", null));
                Assert.AreEqual(CommandResult.Ok, state.UseAugment(0, "steal", null));
                Assert.AreEqual(CommandResult.Ok, Commit(state, NoOuts, new StoneContact(mine, theirs)));

                Assert.AreEqual(0, Stone(state, theirs).Owner);
                Assert.AreEqual(5, state.AliveCount(0), "own 2 + stolen 1 + copy of mine + copy of the stolen stone");
                Assert.AreEqual(1, state.AliveCount(1));
                return;
            }
            Assert.Fail("No seed gave P0 copy then steal with P0 to move");
        }

        [Test]
        public void Authority_ContactsInCommit_ShowInTurnResult()
        {
            for (int seed = 0; seed < 500; seed++)
            {
                var authority = new MatchAuthority(Settings, new AugmentSetup(Catalog(), TestAugments.Rules, new Random(seed)));
                var sent = new List<AuthorityMessage>();
                authority.MessageSent += (to, msg) => sent.Add(msg);
                authority.Join("p1", "A");
                authority.Join("p2", "B");
                authority.Ready("p1");
                authority.Ready("p2");
                var offer = sent.OfType<AugmentOfferMsg>().Last(m => m.playerId == "p1");
                if (!offer.options.Contains("copy")) continue;
                authority.PickAugment("p1", new PickAugmentMsg { augmentId = "copy" });
                authority.PickAugment("p2", new PickAugmentMsg { augmentId = sent.OfType<AugmentOfferMsg>().Last(m => m.playerId == "p2").options[0] });
                if (sent.OfType<TurnStartMsg>().Last().playerId != "p1") continue;

                authority.UseAugment("p1", new UseAugmentMsg { augmentId = "copy" });
                authority.Shoot("p1", new ShootMsg { stoneId = 0 });
                var commit = new TurnCommitMsg();
                commit.contacts.Add(new ContactDto { a = 0, b = 2 });
                authority.TurnCommit("p1", commit);

                var result = sent.OfType<TurnResultMsg>().Last();
                Assert.AreEqual(3, result.stones.Count(s => s.owner == "p1"));
                Assert.AreEqual(3, result.stones.Count(s => s.owner == "p2"));
                return;
            }
            Assert.Fail("No seed offered copy to p1 with p1 first");
        }

        // ---- 진짜 보내야 돼! 진.보! ----

        [Test]
        public void Jinbo_KnockOut_WaitsForPlacement_ThenTurnPasses()
        {
            var state = P0Turn("jinbo");
            state.UseAugment(0, "jinbo", null);
            Assert.AreEqual(CommandResult.Ok, state.Shoot(0, 0));
            Assert.AreEqual(CommandResult.Ok, state.CommitTurn(0, NoMoves, new[] { 2 }, NoCharges, Array.Empty<StoneContact>(), out var outcome));

            Assert.AreEqual(TurnOutcome.AwaitingPlacement, outcome);
            Assert.AreEqual(MatchPhase.Placing, state.Phase);
            Assert.AreEqual(0, state.Placer);
            Assert.AreEqual(0, state.CurrentPlayer, "the turn has not ended yet");

            Assert.AreEqual(CommandResult.Ok, state.PlaceStone(0, new Vector2(0f, 0f), out var placed));
            Assert.AreEqual(TurnOutcome.NextTurn, placed);
            Assert.AreEqual(3, state.AliveCount(0));
            Assert.AreEqual(1, state.CurrentPlayer);
            Assert.AreEqual(MatchState.NoPlayer, state.Placer);
            CollectionAssert.AllItemsAreUnique(state.Stones.Select(s => s.Id));
        }

        [Test]
        public void Jinbo_Miss_LosesTheRound()
        {
            var state = P0Turn("jinbo");
            state.UseAugment(0, "jinbo", null);
            state.Shoot(0, 0);
            state.CommitTurn(0, NoMoves, NoOuts, NoCharges, Array.Empty<StoneContact>(), out var outcome);

            Assert.AreEqual(TurnOutcome.RoundWon, outcome);
            Assert.AreEqual(1, state.RoundWinner);
            Assert.IsTrue(state.LastTriggers.Single().Failed);
            Assert.IsTrue(state.RoundDecidedBy.Single().Failed);
            Assert.AreEqual(0, state.RoundDecidedBy.Single().Player);
        }

        [Test]
        public void Jinbo_OwnStoneOutOnly_StillAMiss()
        {
            var state = P0Turn("jinbo");
            state.UseAugment(0, "jinbo", null);
            state.Shoot(0, 0);
            state.CommitTurn(0, NoMoves, new[] { 1 }, NoCharges, Array.Empty<StoneContact>(), out _);
            Assert.AreEqual(1, state.RoundWinner);
        }

        [Test]
        public void Jinbo_WipesOutOpponent_RoundWonWithoutPlacing()
        {
            var state = P0Turn("jinbo");
            state.UseAugment(0, "jinbo", null);
            state.Shoot(0, 0);
            state.CommitTurn(0, NoMoves, new[] { 2, 3 }, NoCharges, Array.Empty<StoneContact>(), out var outcome);
            Assert.AreEqual(TurnOutcome.RoundWon, outcome);
            Assert.AreEqual(0, state.RoundWinner);
        }

        [Test]
        public void Jinbo_Placement_RejectsOverlapsOutsideAndOthers()
        {
            var state = P0Turn("jinbo");
            state.UseAugment(0, "jinbo", null);
            state.Shoot(0, 0);
            state.CommitTurn(0, NoMoves, new[] { 2 }, NoCharges, Array.Empty<StoneContact>(), out _);

            var onStone = Stone(state, 3).Position;
            Assert.AreEqual(CommandResult.InvalidPlacement, state.PlaceStone(0, onStone, out _));
            Assert.AreEqual(CommandResult.InvalidPlacement, state.PlaceStone(0, new Vector2(3.9f, 0f), out _), "would hang over the edge");
            Assert.AreEqual(CommandResult.NotYourTurn, state.PlaceStone(1, Vector2.Zero, out _));
            Assert.AreEqual(MatchPhase.Placing, state.Phase, "a refused spot keeps waiting");
        }

        [Test]
        public void Jinbo_PlacementTimeout_ForfeitsTheStone()
        {
            var state = P0Turn("jinbo");
            state.UseAugment(0, "jinbo", null);
            state.Shoot(0, 0);
            state.CommitTurn(0, NoMoves, new[] { 2 }, NoCharges, Array.Empty<StoneContact>(), out _);
            Assert.AreEqual(CommandResult.Ok, state.SkipPlacement(out var outcome));
            Assert.AreEqual(TurnOutcome.NextTurn, outcome);
            Assert.AreEqual(2, state.AliveCount(0));
            Assert.AreEqual(1, state.CurrentPlayer);
        }

        [Test]
        public void Authority_Jinbo_PlacementStart_ThenPlaceStone()
        {
            for (int seed = 0; seed < 500; seed++)
            {
                var authority = new MatchAuthority(Settings, new AugmentSetup(Catalog(), TestAugments.Rules, new Random(seed)));
                var sent = new List<AuthorityMessage>();
                authority.MessageSent += (to, msg) => sent.Add(msg);
                authority.Join("p1", "A");
                authority.Join("p2", "B");
                authority.Ready("p1");
                authority.Ready("p2");
                if (!sent.OfType<AugmentOfferMsg>().Last(m => m.playerId == "p1").options.Contains("jinbo")) continue;
                authority.PickAugment("p1", new PickAugmentMsg { augmentId = "jinbo" });
                authority.PickAugment("p2", new PickAugmentMsg { augmentId = sent.OfType<AugmentOfferMsg>().Last(m => m.playerId == "p2").options[0] });
                if (sent.OfType<TurnStartMsg>().Last().playerId != "p1") continue;

                authority.UseAugment("p1", new UseAugmentMsg { augmentId = "jinbo" });
                authority.Shoot("p1", new ShootMsg { stoneId = 0 });
                var commit = new TurnCommitMsg();
                commit.outStoneIds.Add(2);
                sent.Clear();
                authority.TurnCommit("p1", commit);
                CollectionAssert.AreEqual(new[] { MessageTypes.AugmentTriggered, MessageTypes.TurnResult, MessageTypes.PlacementStart },
                    sent.Select(m => m.type).ToArray());
                Assert.AreEqual("p1", ((PlacementStartMsg)sent[2]).playerId);

                sent.Clear();
                authority.PlaceStone("p1", new PlaceStoneMsg { x = 0f, y = 0f });
                CollectionAssert.AreEqual(new[] { MessageTypes.TurnResult, MessageTypes.TurnStart }, sent.Select(m => m.type).ToArray());
                Assert.AreEqual(3, ((TurnResultMsg)sent[0]).stones.Count(s => s.owner == "p1"));
                return;
            }
            Assert.Fail("No seed offered jinbo to p1 with p1 first");
        }

        [Test]
        public void TurnEffect_OnPassive_Throws()
        {
            Assert.Throws<ArgumentException>(() =>
                new AugmentDef("x", AugmentKind.Passive, turnEffect: AugmentTurnEffect.ConvertHitStones));
        }

        private static void AssertNoOverlapAndInside(MatchState state)
        {
            var stones = state.Stones.ToList();
            foreach (var s in stones)
            {
                Assert.LessOrEqual(Math.Abs(s.Position.X), Settings.BoardHalfSize - s.Radius);
                Assert.LessOrEqual(Math.Abs(s.Position.Y), Settings.BoardHalfSize - s.Radius);
            }
            for (int i = 0; i < stones.Count; i++)
                for (int j = i + 1; j < stones.Count; j++)
                    Assert.GreaterOrEqual(Vector2.Distance(stones[i].Position, stones[j].Position), stones[i].Radius + stones[j].Radius - 1e-4f);
        }
    }
}
