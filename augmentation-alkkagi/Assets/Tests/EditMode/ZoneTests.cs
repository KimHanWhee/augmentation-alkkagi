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
    /// <summary>영역전개: an active aimed at a point leaves a zone the authority tracks for a few turns.</summary>
    public sealed class ZoneTests
    {
        private static readonly MatchSettings Settings = new MatchSettings(2, 2, 2.5f, 1.2f, 0.3f, 4f);
        private const float Radius = 1.2f;
        // 2턴 = two rotations: in a 1v1, the turn it was used and three more.
        private const int Rotations = 2;

        private static AugmentCatalog Catalog() => new AugmentCatalog(new[]
        {
            new AugmentDef("heavy", AugmentKind.Passive),
            new AugmentDef("domain", AugmentKind.Active, AugmentWindow.Aim, 1, AugmentTarget.Point,
                zoneRadius: Radius, zoneTurns: Rotations),
        });

        private static MatchState P0WithDomain()
        {
            for (int seed = 0; seed < 500; seed++)
            {
                var state = new MatchState(Settings, new AugmentSetup(Catalog(), TestAugments.Rules, new Random(seed)));
                state.StartMatch();
                if (!state.GetOffer(0).Options.Contains("domain") || !state.GetOffer(1).Options.Contains("heavy")) continue;
                state.PickAugment(0, "domain");
                state.PickAugment(1, "heavy");
                if (state.CurrentPlayer != 0) continue;
                return state;
            }
            Assert.Fail("No seed gave P0 domain with P0 to move");
            return null;
        }

        private static void PlayTurn(MatchState state)
        {
            int player = state.CurrentPlayer;
            Assert.AreEqual(CommandResult.Ok, state.Shoot(player, state.Stones.First(s => s.Owner == player).Id));
            Assert.AreEqual(CommandResult.Ok, state.CommitTurn(player, Array.Empty<StoneData>(), Array.Empty<int>(), out _));
        }

        [Test]
        public void PointOnBoard_LeavesZone_ForTwoRotations()
        {
            var state = P0WithDomain();
            Assert.AreEqual(CommandResult.Ok, state.UseAugment(0, "domain", null, new Vector2(1f, -1f)));

            var zone = state.Zones.Single();
            Assert.AreEqual(0, zone.Owner);
            Assert.AreEqual(new Vector2(1f, -1f), zone.Center);
            Assert.AreEqual(Radius, zone.Radius);

            for (int i = 0; i < Rotations * 2 - 1; i++)
            {
                PlayTurn(state);
                Assert.AreEqual(1, state.Zones.Count, $"still there after {i + 1} turn end(s)");
            }
            PlayTurn(state);
            Assert.AreEqual(0, state.Zones.Count);
        }

        [Test]
        public void NoPoint_OrOffTheBoard_IsAnInvalidTarget_AndCostsNothing()
        {
            var state = P0WithDomain();
            Assert.AreEqual(CommandResult.InvalidTarget, state.UseAugment(0, "domain", null, null));
            Assert.AreEqual(CommandResult.InvalidTarget, state.UseAugment(0, "domain", null, new Vector2(4.5f, 0f)));
            Assert.AreEqual(0, state.Zones.Count);
            Assert.AreEqual(1, state.GetLoadout(0).Find("domain").ChargesLeft);
        }

        [Test]
        public void NextRound_StartsWithoutZones()
        {
            var state = P0WithDomain();
            state.UseAugment(0, "domain", null, Vector2.Zero);
            state.Shoot(0, state.Stones.First(s => s.Owner == 0).Id);
            state.CommitTurn(0, Array.Empty<StoneData>(), state.Stones.Where(s => s.Owner == 1).Select(s => s.Id).ToArray(), out _);
            Assume.That(state.RoundWinner, Is.EqualTo(0));
            state.StartNextRound();
            for (int player = 0; player < 2; player++) state.PickAugment(player, state.GetOffer(player).Options[0]);
            Assume.That(state.Phase, Is.EqualTo(MatchPhase.Aim));
            Assert.AreEqual(0, state.Zones.Count);
        }

        [Test]
        public void PointTarget_WithoutZone_Throws()
        {
            Assert.Throws<ArgumentException>(() =>
                new AugmentDef("x", AugmentKind.Active, AugmentWindow.Aim, 1, AugmentTarget.Point));
        }

        [Test]
        public void Authority_EchoesThePoint_AndListsZonesAtTurnStart()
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
                if (!sent.OfType<AugmentOfferMsg>().Last(m => m.playerId == "p1").options.Contains("domain")) continue;
                authority.PickAugment("p1", new PickAugmentMsg { augmentId = "domain" });
                authority.PickAugment("p2", new PickAugmentMsg { augmentId = sent.OfType<AugmentOfferMsg>().Last(m => m.playerId == "p2").options[0] });
                if (sent.OfType<TurnStartMsg>().Last().playerId != "p1") continue;

                authority.UseAugment("p1", new UseAugmentMsg { augmentId = "domain", targetX = 0.5f, targetY = 1.5f });
                var used = sent.OfType<AugmentUsedMsg>().Last();
                Assert.AreEqual(0.5f, used.targetX);
                Assert.AreEqual(1.5f, used.targetY);

                authority.Shoot("p1", new ShootMsg { stoneId = 0 });
                authority.TurnCommit("p1", new TurnCommitMsg());
                var zone = sent.OfType<TurnStartMsg>().Last().zones.Single();
                Assert.AreEqual("p1", zone.playerId);
                Assert.AreEqual("domain", zone.augmentId);
                Assert.AreEqual(0.5f, zone.x);
                Assert.AreEqual(1.5f, zone.y);
                Assert.AreEqual(Radius, zone.radius);
                return;
            }
            Assert.Fail("No seed offered domain to p1 with p1 first");
        }
    }
}
