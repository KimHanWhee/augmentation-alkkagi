using System;
using System.Collections.Generic;
using System.Linq;
using Alkkagi.Core;
using Alkkagi.Core.Augments;
using Alkkagi.Net;
using Alkkagi.Net.Authority;
using Alkkagi.Net.Codec;
using NUnit.Framework;

namespace Alkkagi.Tests.EditMode
{
    /// <summary>대화가 된다 대화가 돼: use one of an opponent's actives as your own, paying only your own charge.</summary>
    public class BorrowTests
    {
        // 2 stones each: P0 owns 0 and 1, P1 owns 2 and 3.
        private static readonly MatchSettings Settings = new MatchSettings(2, 2, 2.5f, 1.2f, 0.3f, 4f);

        private static AugmentCatalog Catalog() => new AugmentCatalog(new[]
        {
            new AugmentDef("heavy", AugmentKind.Passive),
            new AugmentDef("power_up", AugmentKind.Passive),
            new AugmentDef("freeze", AugmentKind.Active, AugmentWindow.Aim, 1, AugmentTarget.OpponentStone, StoneEffects.Frozen, 2),
            new AugmentDef("brake", AugmentKind.Active, AugmentWindow.Simulating, 2),
            new AugmentDef("talk", AugmentKind.Active, AugmentWindow.Aim, 1, borrowsActive: true),
        });

        private static AugmentSetup Setup(int seed) => new AugmentSetup(Catalog(), TestAugments.Rules, new Random(seed));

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

        [Test]
        public void BorrowedFreeze_FreezesForTheBorrower_AndOnlyTheirChargeIsSpent()
        {
            var state = StartedWith("talk", "freeze");
            Assert.AreEqual(CommandResult.Ok, state.UseAugment(0, "talk", 2, null, "freeze"));
            Assert.IsFalse(state.Stones.Single(s => s.Id == 2).CanBeShot);
            Assert.AreEqual(0, state.GetLoadout(0).Find("talk").ChargesLeft);
            Assert.AreEqual(1, state.GetLoadout(1).Find("freeze").ChargesLeft);
        }

        [Test]
        public void Borrowed_FollowsTheBorrowedTargetRule()
        {
            var state = StartedWith("talk", "freeze");
            // Freeze aims at an opponent's stone; for the borrower that means P1's, not their own.
            Assert.AreEqual(CommandResult.InvalidTarget, state.UseAugment(0, "talk", 0, null, "freeze"));
            Assert.AreEqual(1, state.GetLoadout(0).Find("talk").ChargesLeft);
        }

        [Test]
        public void Borrowed_FollowsTheBorrowedWindow()
        {
            var state = StartedWith("talk", "brake");
            Assert.AreEqual(CommandResult.WrongPhase, state.UseAugment(0, "talk", null, null, "brake"));
            state.Shoot(0, 0);
            Assert.AreEqual(CommandResult.Ok, state.UseAugment(0, "talk", null, null, "brake"));
        }

        [Test]
        public void OnlyAnOpponentsActive_CanBeBorrowed()
        {
            var state = StartedWith("talk", "heavy");
            Assert.AreEqual(CommandResult.InvalidAugment, state.UseAugment(0, "talk", null, null, "heavy"));   // passive
            Assert.AreEqual(CommandResult.InvalidAugment, state.UseAugment(0, "talk", 2, null, "freeze"));    // nobody has it
            Assert.AreEqual(CommandResult.InvalidAugment, state.UseAugment(0, "talk", null, null, null));      // nothing picked
        }

        [Test]
        public void BorrowId_OnAPlainActive_IsRefused()
        {
            var state = StartedWith("freeze", "freeze");
            Assert.AreEqual(CommandResult.InvalidAugment, state.UseAugment(0, "freeze", 2, null, "freeze"));
        }

        [Test]
        public void Authority_EchoesTheBorrowedAugment()
        {
            for (int seed = 0; seed < 1000; seed++)
            {
                var authority = new MatchAuthority(Settings, Setup(seed));
                var sent = new List<AuthorityMessage>();
                authority.MessageSent += (_, msg) => sent.Add(msg);
                authority.Join("p1", "A");
                authority.Join("p2", "B");
                authority.Ready("p1");
                authority.Ready("p2");
                if (!sent.OfType<AugmentOfferMsg>().First(o => o.playerId == "p1").options.Contains("talk")) continue;
                if (!sent.OfType<AugmentOfferMsg>().First(o => o.playerId == "p2").options.Contains("freeze")) continue;
                authority.PickAugment("p1", new PickAugmentMsg { augmentId = "talk" });
                authority.PickAugment("p2", new PickAugmentMsg { augmentId = "freeze" });
                if (sent.OfType<TurnStartMsg>().Last().playerId != "p1") continue;

                sent.Clear();
                authority.UseAugment("p1", new UseAugmentMsg { augmentId = "talk", borrowAugmentId = "freeze", targetStoneId = 2 });
                var used = (AugmentUsedMsg)MessageCodec.Decode(MessageCodec.Encode(sent.OfType<AugmentUsedMsg>().Single()));
                Assert.AreEqual("talk", used.augmentId);
                Assert.AreEqual("freeze", used.borrowAugmentId);
                Assert.AreEqual(0, used.chargesLeft);
                return;
            }
            Assert.Fail("No seed offered talk to p1 and freeze to p2 with p1 first");
        }

        [Test]
        public void Borrowing_MustBeAPlainActive()
        {
            Assert.Throws<ArgumentException>(() => new AugmentDef("x", AugmentKind.Passive, borrowsActive: true));
            Assert.Throws<ArgumentException>(() =>
                new AugmentDef("y", AugmentKind.Active, AugmentWindow.Aim, 1, AugmentTarget.OwnStone, borrowsActive: true));
        }
    }
}
