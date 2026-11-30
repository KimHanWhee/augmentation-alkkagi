using System.Collections.Generic;
using Alkkagi.Core;
using Alkkagi.Net;
using Alkkagi.Net.Local;
using NUnit.Framework;

namespace Alkkagi.Tests.EditMode
{
    public class LocalHotseatNetworkTests
    {
        private static readonly MatchSettings Settings = new MatchSettings(2, 2, 2.5f, 1.2f, 0.3f);

        [Test]
        public void JoinAndReady_StartsMatch_ActingForBothPlayers()
        {
            var net = new LocalHotseatNetwork(Settings);
            var log = new List<string>();
            net.OnRoundStart += m => log.Add($"round {m.round}");
            net.OnTurnStart += m => log.Add($"turn {m.playerId}");

            net.JoinRoom("local", "me");
            net.SendReady();

            CollectionAssert.AreEqual(new[] { "round 1", "turn p1" }, log);
            CollectionAssert.AreEqual(new[] { "p1", "p2" }, net.LocalPlayerIds);
        }

        [Test]
        public void Sends_AreAttributedToWhoeverHasTheTurn()
        {
            var net = new LocalHotseatNetwork(Settings);
            var turns = new List<string>();
            var errors = new List<string>();
            net.OnTurnStart += m => turns.Add(m.playerId);
            net.OnError += m => errors.Add(m.code);
            net.JoinRoom("local", "me");
            net.SendReady();

            net.SendShoot(new ShootMsg { stoneId = 0 });
            net.SendTurnCommit(new TurnCommitMsg());
            net.SendShoot(new ShootMsg { stoneId = 2 }); // p2's stone, now p2's turn
            net.SendTurnCommit(new TurnCommitMsg());

            CollectionAssert.AreEqual(new[] { "p1", "p2", "p1" }, turns);
            CollectionAssert.IsEmpty(errors);
        }

        [Test]
        public void HandlerSendingDuringDispatch_KeepsMessageOrder()
        {
            var net = new LocalHotseatNetwork(Settings);
            var log = new List<string>();
            bool shotOnce = false;
            net.OnTurnStart += m =>
            {
                log.Add($"turn {m.playerId}");
                if (shotOnce) return;
                shotOnce = true;
                // Re-entrant send from inside a handler: must queue behind the current dispatch.
                net.SendShoot(new ShootMsg { stoneId = 0 });
                net.SendTurnCommit(new TurnCommitMsg());
            };
            net.OnTurnResult += _ => log.Add("result");
            net.JoinRoom("local", "me");
            net.SendReady();

            CollectionAssert.AreEqual(new[] { "turn p1", "result", "turn p2" }, log);
        }
    }
}
