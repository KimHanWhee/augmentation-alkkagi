using System.Collections.Generic;
using System.Linq;
using Alkkagi.Core;
using Alkkagi.Net;
using Alkkagi.Net.Authority;
using Alkkagi.Net.Local;
using NUnit.Framework;

namespace Alkkagi.Tests.EditMode
{
    public class MatchAuthorityAugmentTests
    {
        // 2 stones each: p1 owns ids 0,1; p2 owns ids 2,3. First to 2 rounds.
        private static readonly MatchSettings Settings = new MatchSettings(2, 2, 2.5f, 1.2f, 0.3f);

        private MatchAuthority _authority;
        private List<(string to, AuthorityMessage msg)> _sent;

        private void Create(int seed)
        {
            _authority = new MatchAuthority(Settings, TestAugments.Setup(seed));
            _sent = new List<(string, AuthorityMessage)>();
            _authority.MessageSent += (to, msg) => _sent.Add((to, msg));
            _authority.Join("p1", "A");
            _authority.Join("p2", "B");
            _authority.Ready("p1");
            _authority.Ready("p2");
        }

        private AugmentOfferMsg LastOffer(string player) =>
            _sent.Select(s => s.msg).OfType<AugmentOfferMsg>().Last(m => m.playerId == player);

        private T Last<T>() where T : AuthorityMessage => _sent.Select(s => s.msg).OfType<T>().Last();

        /// <summary>Creates a match where p1 can pick <paramref name="p1Augment"/> and p2 its first option.</summary>
        private void StartWith(string p1Augment)
        {
            for (int seed = 0; seed < 500; seed++)
            {
                Create(seed);
                if (!LastOffer("p1").options.Contains(p1Augment)) continue;
                _authority.PickAugment("p1", new PickAugmentMsg { augmentId = p1Augment });
                _authority.PickAugment("p2", new PickAugmentMsg { augmentId = LastOffer("p2").options[0] });
                // Round 1's opener is random; these tests are written from p1's side.
                if (Last<TurnStartMsg>().playerId != "p1") continue;
                _sent.Clear();
                return;
            }
            Assert.Fail($"No seed offered {p1Augment} with p1 first");
        }

        [Test]
        public void MatchStart_SendsPrivateOffers_AndNoRoundYet()
        {
            Create(1);
            var offers = _sent.Where(s => s.msg is AugmentOfferMsg).ToList();
            Assert.AreEqual(2, offers.Count);
            Assert.IsTrue(offers.All(o => o.to == ((AugmentOfferMsg)o.msg).playerId), "offers are private");
            Assert.IsTrue(offers.All(o => ((AugmentOfferMsg)o.msg).options.Count == 3 && !((AugmentOfferMsg)o.msg).canReroll));
            Assert.AreEqual(0, ((AugmentOfferMsg)offers[0].msg).deadlineMs);
            Assert.IsFalse(_sent.Any(s => s.msg is RoundStartMsg));
            Assert.AreEqual(MatchPhase.AugmentSelect, _authority.Phase);
        }

        [Test]
        public void BothPicks_BroadcastPicked_ThenRoundStartWithCharges()
        {
            Create(0);
            string p1Choice = LastOffer("p1").options[0];
            string p2Choice = LastOffer("p2").options[0];
            _sent.Clear();

            _authority.PickAugment("p1", new PickAugmentMsg { augmentId = p1Choice });
            Assert.AreEqual(MessageTypes.AugmentPicked, _sent.Single().msg.type);
            Assert.IsNull(_sent.Single().to, "picks are public");

            _authority.PickAugment("p2", new PickAugmentMsg { augmentId = p2Choice });
            var types = _sent.Select(s => s.msg.type).ToList();
            CollectionAssert.AreEqual(new[] { MessageTypes.AugmentPicked, MessageTypes.AugmentPicked, MessageTypes.RoundStart, MessageTypes.TurnStart }, types);
            CollectionAssert.AreEquivalent(new[] { "p1", "p2" }, Last<RoundStartMsg>().charges.Keys);
        }

        [Test]
        public void InvalidPick_IsAnError_ToSenderOnly()
        {
            Create(2);
            _sent.Clear();
            _authority.PickAugment("p1", new PickAugmentMsg { augmentId = "nope" });
            var (to, msg) = _sent.Single();
            Assert.AreEqual("p1", to);
            Assert.AreEqual(ErrorCodes.InvalidAugment, ((ErrorMsg)msg).code);
        }

        [Test]
        public void Reroll_WithoutPrivilege_IsRejected()
        {
            Create(3);
            _sent.Clear();
            _authority.RerollAugment("p1");
            Assert.AreEqual(ErrorCodes.NoRerolls, ((ErrorMsg)_sent.Single().msg).code);
        }

        [Test]
        public void ReadyDuringSelection_IsRejected()
        {
            Create(4);
            _sent.Clear();
            _authority.Ready("p1");
            Assert.AreEqual(ErrorCodes.WrongPhase, ((ErrorMsg)_sent.Single().msg).code);
        }

        [Test]
        public void UseAugment_Broadcasts_WithChargesLeft_AndTargetEffectShowsInTurnResult()
        {
            StartWith("freeze");
            _authority.UseAugment("p1", new UseAugmentMsg { augmentId = "freeze", targetStoneId = 2 });
            var used = Last<AugmentUsedMsg>();
            Assert.AreEqual("p1", used.playerId);
            Assert.AreEqual(2, used.targetStoneId);
            Assert.AreEqual(0, used.chargesLeft);
            Assert.IsNull(_sent.Last().to);

            _authority.Shoot("p1", new ShootMsg { stoneId = 0 });
            _authority.TurnCommit("p1", new TurnCommitMsg());
            var frozen = Last<TurnResultMsg>().stones.Single(s => s.id == 2);
            Assert.AreEqual(StoneEffects.Frozen, frozen.effects.Single().id);
            Assert.AreEqual(4, frozen.effects.Single().untilTurn, "2턴 = two rotations: turns 1-4");
            Assert.AreEqual(0, Last<TurnResultMsg>().charges["p1"]["freeze"]);
        }

        [Test]
        public void RefusedUse_SendsAugmentRejected_ToRequesterOnly()
        {
            StartWith("brake");
            _authority.UseAugment("p1", new UseAugmentMsg { augmentId = "brake" }); // Aim, but brake is Simulating-only
            var (to, msg) = _sent.Single();
            Assert.AreEqual("p1", to);
            var rejected = (AugmentRejectedMsg)msg;
            Assert.AreEqual("brake", rejected.augmentId);
            Assert.AreEqual(ErrorCodes.WrongPhase, rejected.reason);
        }

        [Test]
        public void ChargeUses_InCommit_AreAppliedToTheOwner()
        {
            for (int seed = 0; seed < 500; seed++)
            {
                Create(seed);
                if (!LastOffer("p2").options.Contains("cushion")) continue;
                _authority.PickAugment("p1", new PickAugmentMsg { augmentId = LastOffer("p1").options[0] });
                _authority.PickAugment("p2", new PickAugmentMsg { augmentId = "cushion" });

                _authority.Shoot("p1", new ShootMsg { stoneId = 0 });
                var commit = new TurnCommitMsg();
                commit.chargeUses.Add(new ChargeUseDto { playerId = "p2", augmentId = "cushion" });
                _authority.TurnCommit("p1", commit);
                Assert.AreEqual(0, Last<TurnResultMsg>().charges["p2"]["cushion"]);
                return;
            }
            Assert.Fail("No seed offered cushion to p2");
        }

        [Test]
        public void Hotseat_AttributesPicksInSeatOrder()
        {
            var net = new LocalHotseatNetwork(Settings, TestAugments.Setup(5));
            var offers = new Dictionary<string, AugmentOfferMsg>();
            var picks = new List<string>();
            int roundStarts = 0;
            net.OnAugmentOffer += m => offers[m.playerId] = m;
            net.OnAugmentPicked += m => picks.Add($"{m.playerId}:{m.augmentId}");
            net.OnRoundStart += _ => roundStarts++;
            net.JoinRoom("local", "me");
            net.SendReady();

            net.SendPickAugment(offers["p1"].options[1]);
            net.SendPickAugment(offers["p2"].options[2]);

            CollectionAssert.AreEqual(new[] { $"p1:{offers["p1"].options[1]}", $"p2:{offers["p2"].options[2]}" }, picks);
            Assert.AreEqual(1, roundStarts);
        }
    }
}
