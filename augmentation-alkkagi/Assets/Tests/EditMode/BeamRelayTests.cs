using System.Collections.Generic;
using System.Linq;
using Alkkagi.Core;
using Alkkagi.Net;
using Alkkagi.Net.Authority;
using Alkkagi.Net.Codec;
using NUnit.Framework;

namespace Alkkagi.Tests.EditMode
{
    /// <summary>에네르기파's beam is drawn on the shooter's screen and reaches the watchers inside the snapshot.</summary>
    public sealed class BeamRelayTests
    {
        private static BeamDto Beam() => new BeamDto { augmentId = "energy_wave", x1 = 0f, y1 = -3f, x2 = 0f, y2 = 2.7f, hit = true };

        [Test]
        public void Snapshot_Beams_RoundTrip()
        {
            var msg = new SnapshotMsg { tick = 1 };
            msg.beams.Add(Beam());
            var decoded = (SnapshotMsg)MessageCodec.Decode(MessageCodec.Encode(msg));
            var beam = decoded.beams.Single();
            Assert.AreEqual("energy_wave", beam.augmentId);
            Assert.AreEqual(-3f, beam.y1);
            Assert.AreEqual(2.7f, beam.y2);
            Assert.IsTrue(beam.hit);
        }

        [Test]
        public void Authority_RelaysBeams_ToEveryoneButTheShooter()
        {
            var settings = new MatchSettings(2, 2, 2.5f, 1.2f, 0.3f, 4f);
            var authority = new MatchAuthority(settings);
            var sent = new List<(string to, AuthorityMessage msg)>();
            authority.MessageSent += (to, msg) => sent.Add((to, msg));
            authority.Join("p1", "A");
            authority.Join("p2", "B");
            authority.Ready("p1");
            authority.Ready("p2");
            string shooter = sent.Select(s => s.msg).OfType<TurnStartMsg>().Last().playerId;
            string watcher = shooter == "p1" ? "p2" : "p1";
            int stone = shooter == "p1" ? 0 : sent.Select(s => s.msg).OfType<RoundStartMsg>().Last().stones.First(s => s.owner == shooter).id;

            authority.Shoot(shooter, new ShootMsg { stoneId = stone, dirX = 0f, dirY = 1f, power = 0.5f });
            var snapshot = new SnapshotMsg { tick = 1 };
            snapshot.beams.Add(Beam());
            sent.Clear();
            authority.RelaySnapshot(shooter, snapshot);

            var relay = sent.Single();
            Assert.AreEqual(watcher, relay.to);
            Assert.AreEqual("energy_wave", ((SnapshotRelayMsg)relay.msg).beams.Single().augmentId);
        }
    }
}
