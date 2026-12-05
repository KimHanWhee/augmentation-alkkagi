using System;
using System.Collections.Generic;
using System.Linq;
using Alkkagi.Core;
using Alkkagi.Core.Augments;
using Alkkagi.Net;
using Alkkagi.Net.Authority;
using NUnit.Framework;

namespace Alkkagi.Tests.EditMode
{
    /// <summary>돌바오 돌아오는 주파수: stacks at the holder's turn starts while they miss stones; a hit returns one.</summary>
    public class ReturnChanceTests
    {
        // 2 stones each: P0 owns 0 and 1, P1 owns 2 and 3.
        private static readonly MatchSettings Settings = new MatchSettings(2, 2, 2.5f, 1.2f, 0.3f, 4f);
        private static readonly StoneContact[] NoContacts = Array.Empty<StoneContact>();
        private static readonly ChargeUse[] NoCharges = Array.Empty<ChargeUse>();
        private static readonly int[] NoOuts = Array.Empty<int>();

        private static AugmentCatalog Catalog() => new AugmentCatalog(new[]
        {
            new AugmentDef("heavy", AugmentKind.Passive),
            new AugmentDef("power_up", AugmentKind.Passive),
            new AugmentDef("knockback", AugmentKind.Passive),
            // Certain and (nearly) never, so the rolls are known whatever the seed.
            new AugmentDef("dolbao", AugmentKind.Passive, rule: AugmentRule.ReturnChance, ruleChance: 1f),
            new AugmentDef("dolbao_never", AugmentKind.Passive, rule: AugmentRule.ReturnChance, ruleChance: 1e-9f),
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

        private static int Stacks(MatchState state) => state.GetLoadout(0).Items.Single(i => i.Def.Rule == AugmentRule.ReturnChance).Stacks;

        private static void Commit(MatchState state, params int[] outs)
        {
            int shooter = state.CurrentPlayer;
            Assert.AreEqual(CommandResult.Ok, state.Shoot(shooter, state.Stones.First(s => s.Owner == shooter).Id));
            Assert.AreEqual(CommandResult.Ok, state.CommitTurn(shooter, Array.Empty<StoneData>(), outs, NoCharges, NoContacts, out _));
        }

        [Test]
        public void NothingLost_NoRoll()
        {
            var state = StartedWith("dolbao", "heavy");
            Commit(state);
            Commit(state);              // back to P0
            Assert.IsEmpty(state.LastTriggers);
            Assert.AreEqual(0, Stacks(state));
        }

        [Test]
        public void LostStone_ReturnsNearTheCenter_OnTheHoldersNextTurn()
        {
            var state = StartedWith("dolbao", "heavy");
            Commit(state, 0);           // P0 loses a stone
            Assert.IsEmpty(state.LastTriggers);   // P1's turn start: not the holder
            Commit(state);              // P0's turn starts: 1 stack at 100%
            var trigger = state.LastTriggers.Single();
            Assert.AreEqual("dolbao", trigger.AugmentId);
            Assert.IsFalse(trigger.Failed);
            Assert.AreEqual(2, state.AliveCount(0));
            Assert.AreEqual(0, Stacks(state));
            var returned = state.Stones.Where(s => s.Owner == 0).OrderBy(s => s.Position.Length()).First();
            Assert.Less(returned.Position.Length(), Settings.StoneRadius * 2f + 1e-3f);
        }

        [Test]
        public void Miss_IsReported_AndStacksKeepGrowing()
        {
            var state = StartedWith("dolbao_never", "heavy");
            Commit(state, 0);
            Commit(state);
            Assert.IsTrue(state.LastTriggers.Single().Failed);
            Assert.AreEqual(1, Stacks(state));
            Commit(state);
            Commit(state);
            Assert.AreEqual(2, Stacks(state));
            Assert.AreEqual(1, state.AliveCount(0));
        }

        [Test]
        public void TurnStart_CarriesTheStacks()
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
                if (!sent.OfType<AugmentOfferMsg>().First(o => o.playerId == "p1").options.Contains("dolbao_never")) continue;
                authority.PickAugment("p1", new PickAugmentMsg { augmentId = "dolbao_never" });
                authority.PickAugment("p2", new PickAugmentMsg { augmentId = sent.OfType<AugmentOfferMsg>().First(o => o.playerId == "p2").options[0] });
                if (sent.OfType<TurnStartMsg>().Last().playerId != "p1") continue;

                authority.Shoot("p1", new ShootMsg { stoneId = 0 });
                var commit = new TurnCommitMsg();
                commit.outStoneIds.Add(0);
                authority.TurnCommit("p1", commit);
                authority.Shoot("p2", new ShootMsg { stoneId = 2 });
                authority.TurnCommit("p2", new TurnCommitMsg());
                var stack = sent.OfType<TurnStartMsg>().Last().stacks.Single();
                Assert.AreEqual("p1", stack.playerId);
                Assert.AreEqual("dolbao_never", stack.augmentId);
                Assert.AreEqual(1, stack.count);
                return;
            }
            Assert.Fail("No seed offered dolbao_never to p1 with p1 first");
        }

        [Test]
        public void TimedOutTurn_StillSendsTheReturnedStone()
        {
            for (int seed = 0; seed < 1000; seed++)
            {
                var authority = new MatchAuthority(Settings, Setup(seed), initialRoom: new RoomSettings(1, 0, Array.Empty<string>()));
                var sent = new List<AuthorityMessage>();
                authority.MessageSent += (_, msg) => sent.Add(msg);
                authority.Join("p1", "A");
                authority.Join("p2", "B");
                authority.Ready("p1");
                authority.Ready("p2");
                if (!sent.OfType<AugmentOfferMsg>().First(o => o.playerId == "p1").options.Contains("dolbao")) continue;
                authority.PickAugment("p1", new PickAugmentMsg { augmentId = "dolbao" });
                authority.PickAugment("p2", new PickAugmentMsg { augmentId = sent.OfType<AugmentOfferMsg>().First(o => o.playerId == "p2").options[0] });
                if (sent.OfType<TurnStartMsg>().Last().playerId != "p1") continue;

                authority.Shoot("p1", new ShootMsg { stoneId = 0 });
                var commit = new TurnCommitMsg();
                commit.outStoneIds.Add(0);
                authority.TurnCommit("p1", commit);
                // p2 lets the clock run out: p1's turn starts and the stone comes back without a shot.
                sent.Clear();
                authority.Tick(2f);
                CollectionAssert.AreEqual(new[] { MessageTypes.AugmentTriggered, MessageTypes.TurnResult, MessageTypes.TurnStart },
                    sent.Select(m => m.type).ToArray());
                Assert.AreEqual(2, ((TurnResultMsg)sent[1]).stones.Count(s => s.owner == "p1"));
                Assert.IsEmpty(((TurnStartMsg)sent[2]).stacks);   // returned: stacks start over
                return;
            }
            Assert.Fail("No seed offered dolbao to p1 with p1 first");
        }
    }
}
