using System;
using System.Collections.Generic;
using System.Linq;
using Alkkagi.Core;
using Alkkagi.Net;
using Alkkagi.Net.Codec;
using Alkkagi.Net.Online;
using NUnit.Framework;

namespace Alkkagi.Tests.EditMode
{
    /// <summary>An online host with several guests (free-for-all rooms of up to 4).</summary>
    public class MultiGuestTests
    {
        private static readonly MatchSettings Settings = new MatchSettings(5, 2, 3f, 1.2f, 0.3f, 5f);
        private static readonly RoomRules Rules = new RoomRules(new[] { 0 }, new[] { 0 }, 0,
            sizing: new BoardSizing(new[] { 4f, 5f, 6f, 7f }, 2, 3, 0.6f, 0.6f, 3f));

        /// <summary>Host side of the link: guests arrive and talk on their own connection ids; sends are recorded per id.</summary>
        private sealed class HostTransport : IMessageTransport
        {
            public event Action<int> Connected;
            public event Action<int> Disconnected;
            public event Action<int, string> Received;
            public event Action LinkLost;
            public readonly Dictionary<int, List<NetMessage>> SentTo = new Dictionary<int, List<NetMessage>>();

            public void Send(int connectionId, string payload)
            {
                if (!SentTo.TryGetValue(connectionId, out var list)) SentTo[connectionId] = list = new List<NetMessage>();
                list.Add(MessageCodec.Decode(payload));
            }

            public void Arrive(int connection, string nickname)
            {
                Connected?.Invoke(connection);
                Received?.Invoke(connection, MessageCodec.Encode(new JoinRoomMsg { nickname = nickname }));
            }

            public void Say(int connection, NetMessage msg) => Received?.Invoke(connection, MessageCodec.Encode(msg));
            public void Leave(int connection) => Disconnected?.Invoke(connection);
            public void Poll() { }
            public void Dispose() { }
            public void Unused() { LinkLost?.Invoke(); }
        }

        private HostTransport _link;
        private OnlineHostNetwork _host;

        [SetUp]
        public void SetUp()
        {
            _link = new HostTransport();
            _host = new OnlineHostNetwork(Settings, null, _link, Rules, RoomSettings.NoLimits);
            _host.JoinRoom(null, "Host");
            _host.Update(0f);
        }

        private T Last<T>(int connection) where T : NetMessage => _link.SentTo[connection].OfType<T>().Last();

        [Test]
        public void Guests_GetSeatsP2ToP4_TheFifthIsTurnedAway()
        {
            _link.Arrive(11, "A");
            _link.Arrive(12, "B");
            _link.Arrive(13, "C");
            _link.Arrive(14, "D");
            _host.Update(0f);

            Assert.AreEqual("p2", Last<RoomStateMsg>(11).selfId);
            Assert.AreEqual("p3", Last<RoomStateMsg>(12).selfId);
            Assert.AreEqual("p4", Last<RoomStateMsg>(13).selfId);
            Assert.AreEqual(4, Last<RoomStateMsg>(13).players.Count);
            Assert.AreEqual(ErrorCodes.RoomFull, Last<ErrorMsg>(14).code);
        }

        [Test]
        public void ALeavingGuest_FreesTheirSeatId()
        {
            _link.Arrive(11, "A");
            _link.Arrive(12, "B");
            _link.Leave(11);
            _link.Arrive(15, "E");
            _host.Update(0f);
            Assert.AreEqual("p2", Last<RoomStateMsg>(15).selfId);
        }

        [Test]
        public void ThreePlayerRound_RoundEndCarriesRanksAndPoints()
        {
            _link.Arrive(11, "A");
            _link.Arrive(12, "B");
            _link.Say(11, new ReadyMsg { ready = true });
            _link.Say(12, new ReadyMsg { ready = true });
            _host.Update(0f);
            _host.SendStartMatch();
            _host.Update(0f);

            // p1 (host) knocks p2 out, then p3 knocks p1 out: p3 1st, p1 2nd, p2 3rd.
            _host.SendShoot(new ShootMsg { stoneId = 0, dirX = 0f, dirY = 1f, power = 1f });
            var first = new TurnCommitMsg();
            first.outStoneIds.AddRange(Enumerable.Range(5, 5));
            _host.SendTurnCommit(first);
            _host.Update(0f);

            _link.Say(12, new ShootMsg { stoneId = 10, dirX = 0f, dirY = 1f, power = 1f });
            var second = new TurnCommitMsg();
            second.outStoneIds.AddRange(Enumerable.Range(0, 5));
            _link.Say(12, second);
            _host.Update(0f);

            var end = Last<RoundEndMsg>(11);
            Assert.AreEqual("p3", end.winnerId);
            CollectionAssert.AreEquivalent(new Dictionary<string, int> { ["p1"] = 2, ["p2"] = 3, ["p3"] = 1 }, end.ranks);
            CollectionAssert.AreEquivalent(new Dictionary<string, int> { ["p1"] = 1, ["p2"] = 0, ["p3"] = 2 }, end.points);
            CollectionAssert.AreEquivalent(new Dictionary<string, int> { ["p1"] = 1, ["p2"] = 0, ["p3"] = 2 }, end.score);
        }
    }
}
