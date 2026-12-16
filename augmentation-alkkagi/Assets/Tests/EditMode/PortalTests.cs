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
    /// <summary>포탈: an active aimed at two points leaves a linked portal pair the authority tracks until the round ends.</summary>
    public sealed class PortalTests
    {
        // Board half size 4.
        private static readonly MatchSettings Settings = new MatchSettings(2, 2, 2.5f, 1.2f, 0.3f, 4f);
        private const float Radius = 0.5f;
        private const float Half = 4f;
        private static readonly Vector2 A = new Vector2(-1f, 0.5f);
        private static readonly Vector2 B = new Vector2(1.5f, -0.5f);

        private static AugmentCatalog Catalog() => new AugmentCatalog(new[]
        {
            new AugmentDef("heavy", AugmentKind.Passive),
            new AugmentDef("portal", AugmentKind.Active, AugmentWindow.Aim, 1, AugmentTarget.TwoPoints, zoneRadius: Radius),
        });

        private static MatchState P0WithPortal()
        {
            for (int seed = 0; seed < 500; seed++)
            {
                var state = new MatchState(Settings, new AugmentSetup(Catalog(), TestAugments.Rules, new Random(seed)));
                state.StartMatch();
                if (!state.GetOffer(0).Options.Contains("portal") || !state.GetOffer(1).Options.Contains("heavy")) continue;
                state.PickAugment(0, "portal");
                state.PickAugment(1, "heavy");
                if (state.CurrentPlayer != 0) continue;
                return state;
            }
            Assert.Fail("No seed gave P0 portal with P0 to move");
            return null;
        }

        private static CommandResult Use(MatchState state, Vector2? a, Vector2? b) => state.UseAugment(0, "portal", null, a, null, b);

        private static void PlayTurn(MatchState state)
        {
            int player = state.CurrentPlayer;
            Assert.AreEqual(CommandResult.Ok, state.Shoot(player, state.Stones.First(s => s.Owner == player).Id));
            Assert.AreEqual(CommandResult.Ok, state.CommitTurn(player, Array.Empty<StoneData>(), Array.Empty<int>(), out _));
        }

        [Test]
        public void TwoPoints_LeaveAPortalPair_ForTheWholeRound()
        {
            var state = P0WithPortal();
            Assert.AreEqual(CommandResult.Ok, Use(state, A, B));
            Assert.AreEqual(0, state.GetLoadout(0).Find("portal").ChargesLeft);

            var portal = state.Portals.Single();
            Assert.AreEqual(0, portal.Owner);
            Assert.AreEqual(A, portal.A);
            Assert.AreEqual(B, portal.B);
            Assert.AreEqual(Radius, portal.Radius);

            for (int i = 0; i < 6; i++) PlayTurn(state);
            Assert.AreEqual(1, state.Portals.Count, "portals don't run out within the round");
        }

        [Test]
        public void MissingSecondPoint_IsRefused()
        {
            var state = P0WithPortal();
            Assert.AreEqual(CommandResult.InvalidTarget, Use(state, A, null));
            Assert.AreEqual(CommandResult.InvalidTarget, state.UseAugment(0, "portal", null, A));
            Assert.AreEqual(1, state.GetLoadout(0).Find("portal").ChargesLeft, "a refused use spends nothing");
            Assert.IsEmpty(state.Portals);
        }

        [Test]
        public void OverlappingEnds_AreRefused()
        {
            var state = P0WithPortal();
            Assert.AreEqual(CommandResult.InvalidTarget, Use(state, A, A + new Vector2(Radius, 0f)));
        }

        [Test]
        public void EndPokingOffTheBoard_IsRefused()
        {
            var state = P0WithPortal();
            Assert.AreEqual(CommandResult.InvalidTarget, Use(state, A, new Vector2(Half - Radius * 0.5f, 0f)), "half the portal off the edge");
            Assert.AreEqual(CommandResult.Ok, Use(state, A, new Vector2(Half - Radius, 0f)), "touching the edge from inside is fine");
        }

        [Test]
        public void NewPair_MayNotOverlapOneAlreadyThere()
        {
            var existing = new[] { new BoardPortal(0, "portal", A, B, Radius) };
            Assert.IsFalse(PortalPlacement.IsValid(Half, Radius, A + new Vector2(0.3f, 0f), new Vector2(0f, -2f), existing));
            Assert.IsFalse(PortalPlacement.IsValid(Half, Radius, new Vector2(0f, -2f), B, existing));
            Assert.IsTrue(PortalPlacement.IsValid(Half, Radius, new Vector2(-1.5f, -1.5f), new Vector2(0f, 1.8f), existing));
        }

        [Test]
        public void Portals_AreGoneNextRound()
        {
            var state = P0WithPortal();
            Assert.AreEqual(CommandResult.Ok, Use(state, A, B));
            int player = state.CurrentPlayer;
            Assert.AreEqual(CommandResult.Ok, state.Shoot(player, state.Stones.First(s => s.Owner == player).Id));
            // P0 knocks its own stones out: the round ends.
            var own = state.Stones.Where(s => s.Owner == 0).Select(s => s.Id).ToArray();
            Assert.AreEqual(CommandResult.Ok, state.CommitTurn(player, Array.Empty<StoneData>(), own, out var outcome));
            Assert.AreEqual(TurnOutcome.RoundWon, outcome);

            state.StartNextRound();
            for (int seat = 0; seat < 2 && state.Phase == MatchPhase.AugmentSelect; seat++)
            {
                var offer = state.GetOffer(seat);
                if (offer != null && !offer.IsDone) state.PickAugment(seat, offer.Options[0]);
            }
            Assert.IsEmpty(state.Portals);
        }

        [Test]
        public void PortalRule_NeedsARadius_AndAiming()
        {
            Assert.Throws<ArgumentException>(() => new AugmentDef("portal", AugmentKind.Active, AugmentWindow.Aim, 1, AugmentTarget.TwoPoints));
            Assert.Throws<ArgumentException>(() =>
                new AugmentDef("portal", AugmentKind.Active, AugmentWindow.Simulating, 1, AugmentTarget.TwoPoints, zoneRadius: Radius));
        }

        [Test]
        public void Authority_EchoesBothPoints_AndListsPortalsAtTurnStart()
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
                if (!sent.OfType<AugmentOfferMsg>().Last(m => m.playerId == "p1").options.Contains("portal")) continue;
                authority.PickAugment("p1", new PickAugmentMsg { augmentId = "portal" });
                authority.PickAugment("p2", new PickAugmentMsg { augmentId = sent.OfType<AugmentOfferMsg>().Last(m => m.playerId == "p2").options[0] });
                if (sent.OfType<TurnStartMsg>().Last().playerId != "p1") continue;

                authority.UseAugment("p1", new UseAugmentMsg { augmentId = "portal", targetX = A.X, targetY = A.Y, targetX2 = B.X, targetY2 = B.Y });
                var used = sent.OfType<AugmentUsedMsg>().Last();
                Assert.AreEqual(A.X, used.targetX);
                Assert.AreEqual(A.Y, used.targetY);
                Assert.AreEqual(B.X, used.targetX2);
                Assert.AreEqual(B.Y, used.targetY2);

                authority.Shoot("p1", new ShootMsg { stoneId = 0 });
                authority.TurnCommit("p1", new TurnCommitMsg());
                var portal = sent.OfType<TurnStartMsg>().Last().portals.Single();
                Assert.AreEqual("p1", portal.playerId);
                Assert.AreEqual("portal", portal.augmentId);
                Assert.AreEqual(A.X, portal.ax);
                Assert.AreEqual(A.Y, portal.ay);
                Assert.AreEqual(B.X, portal.bx);
                Assert.AreEqual(B.Y, portal.by);
                Assert.AreEqual(Radius, portal.radius);
                return;
            }
            Assert.Fail("No seed offered portal to p1 with p1 first");
        }
    }
}
