using System;
using System.Linq;
using System.Numerics;
using Alkkagi.Core;
using Alkkagi.Core.Augments;
using Alkkagi.Net;
using Alkkagi.Net.Authority;
using NUnit.Framework;

namespace Alkkagi.Tests.EditMode
{
    /// <summary>그건 증강이 맛있는 거잖아! 샷이 맛있어야지!!!: every opponent's passives go quiet for 2 turns.</summary>
    public class PassiveBlockTests
    {
        // 2 stones each: P0 owns 0 and 1, P1 owns 2 and 3.
        private static readonly MatchSettings Settings = new MatchSettings(2, 2, 2.5f, 1.2f, 0.3f, 4f);
        private static readonly StoneContact[] NoContacts = Array.Empty<StoneContact>();
        private static readonly ChargeUse[] NoCharges = Array.Empty<ChargeUse>();
        private static readonly int[] NoOuts = Array.Empty<int>();

        private static AugmentCatalog Catalog() => new AugmentCatalog(new[]
        {
            new AugmentDef("heavy", AugmentKind.Passive),
            new AugmentDef("cushion", AugmentKind.Passive, chargesPerRound: 1),
            new AugmentDef("corner_world", AugmentKind.Passive, rule: AugmentRule.CornerWin, ruleZone: 1.2f, ruleTurns: 3),
            new AugmentDef("mirror", AugmentKind.Passive, chargesPerRound: 1, rule: AugmentRule.RewindOnLoss),
            new AugmentDef("tasty_hand", AugmentKind.Active, AugmentWindow.Aim, 1, suppressPassiveTurns: 2),
        });

        private static MatchState StartedWith(string p0Augment, string p1Augment)
        {
            for (int seed = 0; seed < 1000; seed++)
            {
                var state = new MatchState(Settings, new AugmentSetup(Catalog(), TestAugments.Rules, new Random(seed)));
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

        private static TurnOutcome Commit(MatchState state, int[] outs, params ChargeUse[] uses)
        {
            int shooter = state.CurrentPlayer;
            Assert.AreEqual(CommandResult.Ok, state.Shoot(shooter, state.Stones.First(s => s.Owner == shooter).Id));
            Assert.AreEqual(CommandResult.Ok, state.CommitTurn(shooter, Array.Empty<StoneData>(), outs, uses, NoContacts, out var outcome));
            return outcome;
        }

        [Test]
        public void Use_SwitchesOffOpponentsOnly_ForTwoRotations()
        {
            var state = StartedWith("tasty_hand", "heavy");
            Assert.AreEqual(CommandResult.Ok, state.UseAugment(0, "tasty_hand", null));
            Assert.IsTrue(state.PassivesOff(1));
            Assert.IsFalse(state.PassivesOff(0));
            Commit(state, NoOuts);                       // turn 1 ends
            Assert.IsTrue(state.PassivesOff(1));         // turn 2 (P1)
            Commit(state, NoOuts);
            Assert.IsTrue(state.PassivesOff(1));         // turn 3 (P0)
            Commit(state, NoOuts);
            Assert.IsTrue(state.PassivesOff(1));         // turn 4 (P1): the second rotation's end
            Commit(state, NoOuts);
            Assert.IsFalse(state.PassivesOff(1));        // turn 5: back on
        }

        [Test]
        public void SwitchedOffRewind_DoesNotFire()
        {
            var state = StartedWith("tasty_hand", "mirror");
            state.UseAugment(0, "tasty_hand", null);
            Commit(state, new[] { 2 });
            Assert.IsEmpty(state.LastTriggers);
            Assert.AreEqual(1, state.AliveCount(1));
            Assert.AreEqual(1, state.GetLoadout(1).Find("mirror").ChargesLeft);
        }

        [Test]
        public void SwitchedOffPlayer_CannotReportACharge()
        {
            var state = StartedWith("tasty_hand", "cushion");
            state.UseAugment(0, "tasty_hand", null);
            int shooter = state.CurrentPlayer;
            state.Shoot(shooter, 0);
            Assert.AreEqual(CommandResult.InvalidAugment,
                state.CommitTurn(shooter, Array.Empty<StoneData>(), NoOuts, new[] { new ChargeUse(1, "cushion") }, NoContacts, out _));
        }

        [Test]
        public void SwitchedOffCornerHolder_KeepsProgressWithoutGaining()
        {
            var state = StartedWith("corner_world", "tasty_hand");
            var corner = new StoneData(0, 0, new Vector2(3.5f, -3.5f), Vector2.Zero, 0.3f);
            state.Shoot(0, 0);
            state.CommitTurn(0, new[] { corner }, NoOuts, NoCharges, NoContacts, out _);   // turn 1: P0 enters
            state.UseAugment(1, "tasty_hand", null);                                         // turn 2: P1 switches P0 off
            Commit(state, NoOuts);
            Assert.AreEqual(0, state.CornerTurns(0));
            Commit(state, NoOuts); Commit(state, NoOuts);                                    // turns 3-4: still off
            Assert.AreEqual(0, state.CornerTurns(0));
            Commit(state, NoOuts); Commit(state, NoOuts);                                    // turns 5-6: counting again
            Assert.AreEqual(1, state.CornerTurns(0));
        }

        [Test]
        public void TurnStart_ListsSwitchedOffPlayers()
        {
            for (int seed = 0; seed < 1000; seed++)
            {
                var authority = new MatchAuthority(Settings, new AugmentSetup(Catalog(), TestAugments.Rules, new Random(seed)));
                var sent = new System.Collections.Generic.List<AuthorityMessage>();
                authority.MessageSent += (_, msg) => sent.Add(msg);
                authority.Join("p1", "A");
                authority.Join("p2", "B");
                authority.Ready("p1");
                authority.Ready("p2");
                var offer = sent.OfType<AugmentOfferMsg>().First(o => o.playerId == "p1");
                if (!offer.options.Contains("tasty_hand")) continue;
                authority.PickAugment("p1", new PickAugmentMsg { augmentId = "tasty_hand" });
                authority.PickAugment("p2", new PickAugmentMsg { augmentId = sent.OfType<AugmentOfferMsg>().First(o => o.playerId == "p2").options[0] });
                if (sent.OfType<TurnStartMsg>().Last().playerId != "p1") continue;

                authority.UseAugment("p1", new UseAugmentMsg { augmentId = "tasty_hand" });
                authority.Shoot("p1", new ShootMsg { stoneId = 0 });
                authority.TurnCommit("p1", new TurnCommitMsg());
                CollectionAssert.AreEqual(new[] { "p2" }, sent.OfType<TurnStartMsg>().Last().passivesOff);
                return;
            }
            Assert.Fail("No seed offered tasty_hand to p1 with p1 first");
        }
    }
}
