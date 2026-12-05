using System.Collections.Generic;
using System.Linq;
using Alkkagi.Core;
using Alkkagi.Core.Augments;
using Alkkagi.Net;
using Alkkagi.Net.Authority;
using NUnit.Framework;

namespace Alkkagi.Tests.EditMode
{
    /// <summary>얼음! on your own last shootable stone: the turn has nothing left and passes at once.</summary>
    public class FreezeOwnStoneTests
    {
        // 2 stones each: P0 owns 0 and 1, P1 owns 2 and 3.
        private static readonly MatchSettings Settings = new MatchSettings(2, 2, 2.5f, 1.2f, 0.3f, 4f);

        private static AugmentCatalog Catalog() => new AugmentCatalog(new[]
        {
            new AugmentDef("freeze", AugmentKind.Active, AugmentWindow.Aim, 2, AugmentTarget.AnyStone, StoneEffects.Frozen, 2),
            new AugmentDef("heavy", AugmentKind.Passive),
            new AugmentDef("power_up", AugmentKind.Passive),
            new AugmentDef("brake", AugmentKind.Active, AugmentWindow.Simulating, 2),
            new AugmentDef("knockback", AugmentKind.Passive),
        });

        private static AugmentSetup Setup(int seed) => new AugmentSetup(Catalog(), TestAugments.Rules, new System.Random(seed));

        private static (MatchAuthority authority, List<AuthorityMessage> sent) StartedWithFreeze()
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
                var offer = sent.OfType<AugmentOfferMsg>().First(o => o.playerId == "p1");
                if (!offer.options.Contains("freeze")) continue;
                authority.PickAugment("p1", new PickAugmentMsg { augmentId = "freeze" });
                authority.PickAugment("p2", new PickAugmentMsg { augmentId = sent.OfType<AugmentOfferMsg>().First(o => o.playerId == "p2").options[0] });
                if (sent.OfType<TurnStartMsg>().Last().playerId != "p1") continue;
                return (authority, sent);
            }
            Assert.Fail("No seed offered freeze to p1 with p1 first");
            return default;
        }

        [Test]
        public void FreezingYourOwnLastShootableStone_PassesTheTurn()
        {
            var (authority, sent) = StartedWithFreeze();
            int turn = sent.OfType<TurnStartMsg>().Last().turn;

            authority.UseAugment("p1", new UseAugmentMsg { augmentId = "freeze", targetStoneId = 0 });
            Assert.AreEqual("p1", sent.OfType<TurnStartMsg>().Last().playerId, "one stone still free: keep aiming");

            authority.UseAugment("p1", new UseAugmentMsg { augmentId = "freeze", targetStoneId = 1 });
            var next = sent.OfType<TurnStartMsg>().Last();
            Assert.AreEqual("p2", next.playerId);
            Assert.AreEqual(turn + 1, next.turn);
            Assert.AreEqual(MatchPhase.Aim, authority.Phase);
        }

        [Test]
        public void FreezingAnOpponentsStone_KeepsYourTurn()
        {
            var (authority, sent) = StartedWithFreeze();
            authority.UseAugment("p1", new UseAugmentMsg { augmentId = "freeze", targetStoneId = 2 });
            authority.UseAugment("p1", new UseAugmentMsg { augmentId = "freeze", targetStoneId = 3 });
            Assert.AreEqual("p1", sent.OfType<TurnStartMsg>().Last().playerId);
        }
    }
}
