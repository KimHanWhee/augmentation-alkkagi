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
    /// <summary>
    /// 늦게 내는 권리: the holder passes; the other turns until theirs comes back only store their shots; after the
    /// holder's next turn the stored shots play in order, each as its owner's turn, and the order goes on from the last.
    /// </summary>
    public class LateRightTests
    {
        // 3 stones each: P0 owns 0, 1, 2; P1 owns 3, 4, 5 (P2 owns 6, 7, 8 with three players).
        private static readonly MatchSettings Settings = new MatchSettings(3, 2, 2.5f, 1.2f, 0.3f, 4f);
        private static readonly MatchSettings FourPlayers = new MatchSettings(3, 2, 2.5f, 1.2f, 0.3f, 4f, playerCount: 4);
        private static readonly MatchSettings ThreePlayers = new MatchSettings(3, 2, 2.5f, 1.2f, 0.3f, 4f, playerCount: 3);

        private static AugmentCatalog Catalog() => new AugmentCatalog(new[]
        {
            new AugmentDef("heavy", AugmentKind.Passive),
            new AugmentDef("power_up", AugmentKind.Passive),
            new AugmentDef("knockback", AugmentKind.Passive),
            new AugmentDef("rope", AugmentKind.Passive),
            new AugmentDef("freeze", AugmentKind.Active, AugmentWindow.Aim, 1, AugmentTarget.AnyStone, "frozen", 1),
            new AugmentDef("late_right", AugmentKind.Active, AugmentWindow.Aim, 1, defersShots: true,
                randomShotMinPower: 0.3f, randomShotMaxPower: 0.8f),
        });

        /// <summary>P0 holds late_right, every other player holds freeze, and P0 is on turn.</summary>
        private static MatchState P0WithLateRight() => P0WithLateRight(Settings);

        private static MatchState P0WithLateRight(MatchSettings settings)
        {
            for (int seed = 0; seed < 3000; seed++)
            {
                var state = new MatchState(settings, new AugmentSetup(Catalog(), TestAugments.Rules, new Random(seed)));
                state.StartMatch();
                if (!state.GetOffer(0).Options.Contains("late_right")) continue;
                bool othersFreeze = true;
                for (int p = 1; p < settings.PlayerCount; p++) othersFreeze &= state.GetOffer(p).Options.Contains("freeze");
                if (!othersFreeze) continue;
                state.PickAugment(0, "late_right");
                for (int p = 1; p < settings.PlayerCount; p++) state.PickAugment(p, "freeze");
                if (state.CurrentPlayer != 0) continue;
                return state;
            }
            Assert.Fail("No seed gave P0 late_right, the rest freeze, and P0 the first turn");
            return null;
        }

        private static void Defer(MatchState state)
        {
            Assert.AreEqual(CommandResult.Ok, state.UseAugment(0, "late_right", null));
            Assert.IsTrue(state.DeferredThisTurn);
            Assert.AreEqual(CommandResult.Ok, state.SkipTurn(out _));
        }

        private static readonly Vector2 Right = new Vector2(1f, 0f);

        [Test]
        public void Use_PassesTheTurn_AndTheNextTurnReserves()
        {
            var state = P0WithLateRight();
            var before = state.Stones.ToList();
            Defer(state);

            Assert.AreEqual(1, state.CurrentPlayer);
            Assert.AreEqual(MatchPhase.Aim, state.Phase);
            Assert.IsTrue(state.IsReserving);
            CollectionAssert.AreEqual(before, state.Stones.ToList(), "nothing moved");
        }

        [Test]
        public void Reserving_RefusesShootAndActives_StoresTheShot()
        {
            var state = P0WithLateRight();
            Defer(state);

            Assert.AreEqual(CommandResult.WrongPhase, state.Shoot(1, 3));
            Assert.AreEqual(CommandResult.WrongPhase, state.UseAugment(1, "freeze", 0));
            Assert.AreEqual(CommandResult.Ok, state.ReserveShot(1, 3, new Vector2(0f, -2f), 0.6f, out var outcome));

            Assert.AreEqual(TurnOutcome.NextTurn, outcome);
            Assert.AreEqual(0, state.CurrentPlayer, "back to the holder");
            Assert.IsFalse(state.IsReserving);
            var shown = state.ReservedShotsToShow.Single();
            Assert.AreEqual(1, shown.Player);
            Assert.AreEqual(3, shown.StoneId);
            Assert.AreEqual(new Vector2(0f, -1f), shown.Direction, "stored as a unit direction");
            Assert.AreEqual(0.6f, shown.Power);
        }

        [Test]
        public void ReserveShot_RefusesBadInput()
        {
            var state = P0WithLateRight();
            Defer(state);

            Assert.AreEqual(CommandResult.InvalidStone, state.ReserveShot(1, 0, Right, 0.5f, out _), "not theirs");
            Assert.AreEqual(CommandResult.InvalidStone, state.ReserveShot(1, 3, Vector2.Zero, 0.5f, out _));
            Assert.AreEqual(CommandResult.InvalidStone, state.ReserveShot(1, 3, Right, 1.5f, out _));
            Assert.AreEqual(CommandResult.NotYourTurn, state.ReserveShot(0, 0, Right, 0.5f, out _));
            Assert.IsTrue(state.IsReserving, "still waiting for a good one");
        }

        [Test]
        public void NotReserving_ReserveShotIsRefused()
        {
            var state = P0WithLateRight();
            Assert.AreEqual(CommandResult.WrongPhase, state.ReserveShot(0, 0, Right, 0.5f, out _));
        }

        [Test]
        public void HolderShot_ThenReservedShotPlaysAsItsOwnersTurn_ThenTheOrderGoesOn()
        {
            var state = P0WithLateRight();
            Defer(state);
            state.ReserveShot(1, 4, Right, 0.7f, out _);
            int turn = state.Turn;

            Assert.AreEqual(CommandResult.Ok, state.Shoot(0, 1));
            Assert.AreEqual(CommandResult.Ok, state.CommitTurn(0, Array.Empty<StoneData>(), Array.Empty<int>(), out var outcome));

            Assert.AreEqual(TurnOutcome.ReservedShot, outcome);
            Assert.AreEqual(MatchPhase.Simulating, state.Phase);
            Assert.AreEqual(1, state.CurrentPlayer, "the reserved shot's owner simulates it");
            Assert.AreEqual(4, state.ReplayingShot.Value.StoneId);
            Assert.AreEqual(turn + 1, state.Turn, "a replayed shot is its owner's turn");
            Assert.AreEqual(CommandResult.WrongPhase, state.UseAugment(1, "freeze", 0));

            Assert.AreEqual(CommandResult.Ok, state.CommitTurn(1, Array.Empty<StoneData>(), new[] { 0 }, out outcome));
            Assert.AreEqual(TurnOutcome.NextTurn, outcome);
            Assert.IsNull(state.ReplayingShot);
            Assert.AreEqual(0, state.CurrentPlayer, "P1 used their turn on the replayed shot: back to the holder");
            Assert.AreEqual(turn + 2, state.Turn);
            Assert.IsFalse(state.IsReserving);
            Assert.AreEqual(2, state.AliveCount(0), "the replayed shot's knockout counts");
        }

        [Test]
        public void ReservedShot_WithItsStoneGone_IsVoid()
        {
            var state = P0WithLateRight();
            Defer(state);
            state.ReserveShot(1, 4, Right, 0.7f, out _);

            state.Shoot(0, 1);
            state.CommitTurn(0, Array.Empty<StoneData>(), new[] { 4 }, out var outcome);

            Assert.AreEqual(TurnOutcome.NextTurn, outcome, "nothing left to play");
            Assert.AreEqual(1, state.CurrentPlayer, "a void shot uses no turn: the order goes on from the holder");
            Assert.AreEqual(MatchPhase.Aim, state.Phase);
        }

        [Test]
        public void ReservingTimeout_StoresARandomShotInRange()
        {
            var state = P0WithLateRight();
            Defer(state);
            Assert.AreEqual(CommandResult.Ok, state.SkipTurn(out _));

            var shot = state.ReservedShotsToShow.Single();
            Assert.AreEqual(1, shot.Player);
            Assert.That(new[] { 3, 4, 5 }, Has.Member(shot.StoneId));
            Assert.That(shot.Power, Is.InRange(0.3f, 0.8f));
            Assert.AreEqual(1f, shot.Direction.Length(), 1e-4f);
        }

        [Test]
        public void HolderTimesOut_ReservedShotsStillPlay()
        {
            var state = P0WithLateRight();
            Defer(state);
            state.ReserveShot(1, 4, Right, 0.7f, out _);

            state.SkipTurn(out var outcome);

            Assert.AreEqual(TurnOutcome.ReservedShot, outcome);
            Assert.AreEqual(1, state.CurrentPlayer);
        }

        [Test]
        public void HolderShotEndsTheRound_ReservedShotsAreDropped()
        {
            var state = P0WithLateRight();
            Defer(state);
            state.ReserveShot(1, 4, Right, 0.7f, out _);

            state.Shoot(0, 1);
            state.CommitTurn(0, Array.Empty<StoneData>(), new[] { 3, 4, 5 }, out var outcome);

            Assert.AreEqual(TurnOutcome.RoundWon, outcome);
            Assert.IsNull(state.ReplayingShot);
        }

        [Test]
        public void ThreePlayers_BothReserve_AndPlayInOrder()
        {
            var state = P0WithLateRight(ThreePlayers);
            Defer(state);
            Assert.AreEqual(1, state.CurrentPlayer);
            state.ReserveShot(1, 3, Right, 0.5f, out _);
            Assert.AreEqual(2, state.CurrentPlayer);
            Assert.IsTrue(state.IsReserving);
            state.ReserveShot(2, 6, Right, 0.5f, out _);
            Assert.AreEqual(0, state.CurrentPlayer);
            Assert.AreEqual(2, state.ReservedShotsToShow.Count);

            state.Shoot(0, 0);
            state.CommitTurn(0, Array.Empty<StoneData>(), Array.Empty<int>(), out var outcome);
            Assert.AreEqual(TurnOutcome.ReservedShot, outcome);
            Assert.AreEqual(1, state.CurrentPlayer);
            state.CommitTurn(1, Array.Empty<StoneData>(), Array.Empty<int>(), out outcome);
            Assert.AreEqual(TurnOutcome.ReservedShot, outcome);
            Assert.AreEqual(2, state.CurrentPlayer);
            state.CommitTurn(2, Array.Empty<StoneData>(), Array.Empty<int>(), out outcome);
            Assert.AreEqual(TurnOutcome.NextTurn, outcome);
            Assert.AreEqual(0, state.CurrentPlayer, "after P2's replayed turn comes the holder");
            Assert.AreEqual(MatchPhase.Aim, state.Phase);
        }

        [Test]
        public void FourPlayers_TwoAlreadyOut_ReserveGoesBackToTheHolder()
        {
            // P2 owns 6-8 and P3 owns 9-11: both are knocked out before P0 uses it.
            var state = P0WithLateRight(FourPlayers);
            state.Shoot(0, 0);
            state.CommitTurn(0, Array.Empty<StoneData>(), new[] { 6, 7, 8 }, out _);
            Assert.AreEqual(1, state.CurrentPlayer);
            state.Shoot(1, 3);
            state.CommitTurn(1, Array.Empty<StoneData>(), new[] { 9, 10, 11 }, out _);
            Assert.AreEqual(0, state.CurrentPlayer, "P2 and P3 are out");

            Defer(state);
            Assert.AreEqual(1, state.CurrentPlayer);
            Assert.IsTrue(state.IsReserving);
            Assert.AreEqual(CommandResult.Ok, state.ReserveShot(1, 4, Right, 0.5f, out var outcome));
            Assert.AreEqual(TurnOutcome.NextTurn, outcome);
            Assert.AreEqual(0, state.CurrentPlayer);
            Assert.AreEqual(MatchPhase.Aim, state.Phase);
            Assert.AreEqual(1, state.ReservedShotsToShow.Count);
        }

        [Test]
        public void Authority_FourPlayers_TwoOut_ReserveMovesOn()
        {
            for (int seed = 0; seed < 5000; seed++)
            {
                var authority = new MatchAuthority(FourPlayers, new AugmentSetup(Catalog(), TestAugments.Rules, new Random(seed)));
                var sent = new List<AuthorityMessage>();
                authority.MessageSent += (to, msg) => sent.Add(msg);
                foreach (var id in new[] { "p1", "p2", "p3", "p4" }) authority.Join(id, id);
                foreach (var id in new[] { "p1", "p2", "p3", "p4" }) authority.Ready(id);
                if (!sent.OfType<AugmentOfferMsg>().Last(m => m.playerId == "p1").options.Contains("late_right")) continue;
                authority.PickAugment("p1", new PickAugmentMsg { augmentId = "late_right" });
                foreach (var id in new[] { "p2", "p3", "p4" })
                    authority.PickAugment(id, new PickAugmentMsg { augmentId = sent.OfType<AugmentOfferMsg>().Last(m => m.playerId == id).options.First(o => o != "late_right") });
                if (sent.OfType<TurnStartMsg>().Last().playerId != "p1") continue;

                authority.Shoot("p1", new ShootMsg { stoneId = 0 });
                var c1 = new TurnCommitMsg();
                c1.outStoneIds.AddRange(new[] { 6, 7, 8 });
                authority.TurnCommit("p1", c1);
                Assert.AreEqual("p2", sent.OfType<TurnStartMsg>().Last().playerId);
                authority.Shoot("p2", new ShootMsg { stoneId = 3 });
                var c2 = new TurnCommitMsg();
                c2.outStoneIds.AddRange(new[] { 9, 10, 11 });
                authority.TurnCommit("p2", c2);
                Assert.AreEqual("p1", sent.OfType<TurnStartMsg>().Last().playerId);

                sent.Clear();
                authority.UseAugment("p1", new UseAugmentMsg { augmentId = "late_right" });
                var reserving = sent.OfType<TurnStartMsg>().Last();
                Assert.AreEqual("p2", reserving.playerId);
                Assert.IsTrue(reserving.reserving);

                sent.Clear();
                authority.Shoot("p2", new ShootMsg { stoneId = 4, dirX = 1f, dirY = 0f, power = 0.5f });
                Assert.IsEmpty(sent.OfType<ErrorMsg>(), string.Join(",", sent.OfType<ErrorMsg>().Select(e => e.code)));
                var back = sent.OfType<TurnStartMsg>().Single();
                Assert.AreEqual("p1", back.playerId);
                Assert.AreEqual(1, back.reservedShots.Count);

                sent.Clear();
                authority.Shoot("p1", new ShootMsg { stoneId = 1 });
                authority.TurnCommit("p1", new TurnCommitMsg());
                Assert.IsEmpty(sent.OfType<ErrorMsg>(), string.Join(",", sent.OfType<ErrorMsg>().Select(e => e.code)));
                Assert.AreEqual("p2", sent.OfType<ReservedShotMsg>().Single().playerId, string.Join(",", sent.Select(m => m.type)));

                sent.Clear();
                authority.TurnCommit("p2", new TurnCommitMsg());
                Assert.IsEmpty(sent.OfType<ErrorMsg>(), string.Join(",", sent.OfType<ErrorMsg>().Select(e => e.code)));
                Assert.AreEqual("p1", sent.OfType<TurnStartMsg>().Single().playerId, string.Join(",", sent.Select(m => m.type)));
                return;
            }
            Assert.Fail("No seed offered late_right to p1 with p1 first");
        }

        [Test]
        public void Def_ValidatesItsShape()
        {
            Assert.Throws<ArgumentException>(() => new AugmentDef("x", AugmentKind.Active, AugmentWindow.Simulating, 1, defersShots: true));
            Assert.Throws<ArgumentException>(() => new AugmentDef("x", AugmentKind.Active, AugmentWindow.Aim, 1, AugmentTarget.OwnStone, defersShots: true));
            Assert.Throws<ArgumentException>(() => new AugmentDef("x", AugmentKind.Active, AugmentWindow.Aim, 1, defersShots: true,
                randomShotMinPower: 0.9f, randomShotMaxPower: 0.2f));
        }

        [Test]
        public void Authority_ReservesThenReplays_WithTheSpecMessages()
        {
            for (int seed = 0; seed < 3000; seed++)
            {
                var authority = new MatchAuthority(Settings, new AugmentSetup(Catalog(), TestAugments.Rules, new Random(seed)));
                var sent = new List<AuthorityMessage>();
                authority.MessageSent += (to, msg) => sent.Add(msg);
                authority.Join("p1", "A");
                authority.Join("p2", "B");
                authority.Ready("p1");
                authority.Ready("p2");
                if (!sent.OfType<AugmentOfferMsg>().Last(m => m.playerId == "p1").options.Contains("late_right")) continue;
                authority.PickAugment("p1", new PickAugmentMsg { augmentId = "late_right" });
                authority.PickAugment("p2", new PickAugmentMsg { augmentId = sent.OfType<AugmentOfferMsg>().Last(m => m.playerId == "p2").options[0] });
                if (sent.OfType<TurnStartMsg>().Last().playerId != "p1") continue;

                sent.Clear();
                authority.UseAugment("p1", new UseAugmentMsg { augmentId = "late_right" });
                CollectionAssert.AreEqual(new[] { MessageTypes.AugmentUsed, MessageTypes.TurnStart }, sent.Select(m => m.type).ToArray());
                var reservingStart = (TurnStartMsg)sent[1];
                Assert.AreEqual("p2", reservingStart.playerId);
                Assert.IsTrue(reservingStart.reserving);

                sent.Clear();
                authority.Shoot("p2", new ShootMsg { stoneId = 3, dirX = 0f, dirY = -1f, power = 0.5f });
                var holderStart = (TurnStartMsg)sent.Single();
                Assert.AreEqual("p1", holderStart.playerId);
                Assert.IsFalse(holderStart.reserving);
                Assert.AreEqual(3, holderStart.reservedShots.Single().stoneId);

                authority.Shoot("p1", new ShootMsg { stoneId = 0 });
                sent.Clear();
                authority.TurnCommit("p1", new TurnCommitMsg());
                CollectionAssert.AreEqual(new[] { MessageTypes.TurnResult, MessageTypes.ReservedShot }, sent.Select(m => m.type).ToArray());
                var replay = (ReservedShotMsg)sent[1];
                Assert.AreEqual("p2", replay.playerId);
                Assert.AreEqual(3, replay.stoneId);
                Assert.AreEqual(-1f, replay.dirY);

                sent.Clear();
                authority.TurnCommit("p2", new TurnCommitMsg());
                CollectionAssert.AreEqual(new[] { MessageTypes.TurnResult, MessageTypes.TurnStart }, sent.Select(m => m.type).ToArray());
                Assert.AreEqual("p1", ((TurnStartMsg)sent[1]).playerId, "p2's replayed shot was their turn");
                Assert.IsFalse(((TurnStartMsg)sent[1]).reserving);
                Assert.IsEmpty(((TurnStartMsg)sent[1]).reservedShots);
                return;
            }
            Assert.Fail("No seed offered late_right to p1 with p1 first");
        }
    }
}
