using System;
using System.Collections.Generic;
using System.Linq;
using Alkkagi.Core;
using Alkkagi.Net;
using Alkkagi.Net.Online;
using NUnit.Framework;

namespace Alkkagi.Tests.EditMode
{
    /// <summary>Host and guest wired through an in-memory transport pair, no sockets.</summary>
    public class OnlineNetworkTests
    {
        private static readonly MatchSettings Settings = new MatchSettings(2, 2, 2.5f, 1.2f, 0.3f);
        private static readonly RoomRules Rules = new RoomRules(new[] { 0, 15 }, new[] { 0, 15 }, 5);

        /// <summary>Two ends of a fake reliable link. Messages are delivered on Poll, like the real transport.</summary>
        private sealed class LoopbackTransport : IMessageTransport
        {
            private readonly Queue<Action> _pending = new Queue<Action>();
            private readonly int _myConnectionToPeer;
            public LoopbackTransport Peer;

            public event Action<int> Connected;
            public event Action<int> Disconnected;
            public event Action<int, string> Received;
            public event Action LinkLost;

            public List<string> Sent { get; } = new List<string>();

            public LoopbackTransport(int connectionToPeer) => _myConnectionToPeer = connectionToPeer;

            public void Send(int connectionId, string payload)
            {
                Sent.Add(payload);
                Peer._pending.Enqueue(() => Peer.Received?.Invoke(Peer._myConnectionToPeer, payload));
            }

            public void Poll()
            {
                while (_pending.Count > 0) _pending.Dequeue()();
            }

            public void Connect()
            {
                _pending.Enqueue(() => Connected?.Invoke(_myConnectionToPeer));
                Peer._pending.Enqueue(() => Peer.Connected?.Invoke(Peer._myConnectionToPeer));
            }

            public void Drop() => Peer._pending.Enqueue(() => Peer.Disconnected?.Invoke(Peer._myConnectionToPeer));

            public void LoseRelay() => _pending.Enqueue(() => LinkLost?.Invoke());

            public void Dispose() { }
        }

        private LoopbackTransport _hostLink;
        private LoopbackTransport _guestLink;
        private OnlineHostNetwork _host;
        private OnlineClientNetwork _guest;

        [SetUp]
        public void SetUp()
        {
            // Host sees the guest as connection 7; the guest sees the host as connection 0.
            _hostLink = new LoopbackTransport(7);
            _guestLink = new LoopbackTransport(0);
            _hostLink.Peer = _guestLink;
            _guestLink.Peer = _hostLink;
            _host = new OnlineHostNetwork(Settings, null, _hostLink, Rules, RoomSettings.NoLimits);
            _guest = new OnlineClientNetwork(_guestLink);
        }

        private void Flush(int rounds = 4)
        {
            for (int i = 0; i < rounds; i++)
            {
                _host.Update(0f);
                _guest.Update();
            }
        }

        private void JoinBoth()
        {
            _host.JoinRoom("ABCD", "host");
            var joined = _guest.JoinRoom("ABCD", "guest");
            _hostLink.Connect();
            Flush();
            Assert.IsTrue(joined.IsCompleted, "guest join should complete once seated");
        }

        /// <summary>Waiting room flow: the guest readies up, then the host starts.</summary>
        private void Start()
        {
            _guest.SendReady();
            Flush();
            _host.SendStartMatch();
            Flush();
        }

        [Test]
        public void Guest_LearnsItsSeat_FromSelfId()
        {
            var hostRooms = new List<RoomStateMsg>();
            var guestRooms = new List<RoomStateMsg>();
            _host.OnRoomState += hostRooms.Add;
            _guest.OnRoomState += guestRooms.Add;
            JoinBoth();

            CollectionAssert.AreEqual(new[] { "p1" }, _host.LocalPlayerIds);
            CollectionAssert.AreEqual(new[] { "p2" }, _guest.LocalPlayerIds);
            Assert.AreEqual("p1", hostRooms.Last().selfId);
            Assert.AreEqual("p2", guestRooms.Last().selfId);
            CollectionAssert.AreEqual(new[] { "host", "guest" }, guestRooms.Last().players.Select(p => p.nickname));
        }

        [Test]
        public void Emotes_FromEitherSide_ReachBothScreens()
        {
            var hostSaw = new List<string>();
            var guestSaw = new List<string>();
            _host.OnEmote += m => hostSaw.Add(m.playerId + ":" + m.emoteId);
            _guest.OnEmote += m => guestSaw.Add(m.playerId + ":" + m.emoteId);
            JoinBoth();
            Start();

            _guest.SendEmote(EmoteIds.Beg);
            Flush();
            _host.SendEmote(EmoteIds.Snicker);
            Flush();

            var expected = new[] { "p2:beg", "p1:snicker" };
            CollectionAssert.AreEqual(expected, hostSaw);
            CollectionAssert.AreEqual(expected, guestSaw);
        }

        [Test]
        public void MatchStarts_WhenHostStarts_AfterGuestIsReady()
        {
            var starts = new List<string>();
            var hostErrors = new List<string>();
            _host.OnRoundStart += _ => starts.Add("host");
            _guest.OnRoundStart += _ => starts.Add("guest");
            _host.OnError += m => hostErrors.Add(m.code);
            JoinBoth();

            _host.SendStartMatch();
            Flush();
            CollectionAssert.IsEmpty(starts);
            CollectionAssert.AreEqual(new[] { ErrorCodes.NotReady }, hostErrors);

            _guest.SendReady();
            Flush();
            CollectionAssert.IsEmpty(starts, "a ready guest alone never starts the match");

            _host.SendStartMatch();
            Flush();
            CollectionAssert.AreEquivalent(new[] { "host", "guest" }, starts);
        }

        [Test]
        public void HostSettings_ReachTheGuest_AndUnreadyIt()
        {
            var rooms = new List<RoomStateMsg>();
            _guest.OnRoomState += rooms.Add;
            JoinBoth();
            _guest.SendReady();
            Flush();
            Assert.IsTrue(rooms.Last().players.Single(p => p.playerId == "p2").ready);

            _host.SendRoomSettings(new RoomSettingsMsg { turnSeconds = 15, pickSeconds = 0 });
            Flush();
            var room = rooms.Last();
            Assert.AreEqual(15, room.settings.turnSeconds);
            Assert.AreEqual(0, room.settings.pickSeconds);
            Assert.IsFalse(room.players.Single(p => p.playerId == "p2").ready);
        }

        [Test]
        public void GuestCannotChangeSettings_OrStart()
        {
            var errors = new List<string>();
            _guest.OnError += m => errors.Add(m.code);
            JoinBoth();

            _guest.SendRoomSettings(new RoomSettingsMsg { turnSeconds = 15 });
            _guest.SendStartMatch();
            Flush();
            CollectionAssert.AreEqual(new[] { ErrorCodes.NotHost, ErrorCodes.NotHost }, errors);
        }

        [Test]
        public void GuestTurn_IsValidatedByHostAuthority()
        {
            var guestErrors = new List<string>();
            var hostTurns = new List<string>();
            _guest.OnError += m => guestErrors.Add(m.code);
            _host.OnTurnStart += m => hostTurns.Add(m.playerId);
            JoinBoth();
            Start();

            _guest.SendShoot(new ShootMsg { stoneId = 2 }); // p1 opens, so this is out of turn
            Flush();
            CollectionAssert.AreEqual(new[] { ErrorCodes.NotYourTurn }, guestErrors);

            _host.SendShoot(new ShootMsg { stoneId = 0 });
            _host.SendTurnCommit(new TurnCommitMsg());
            _guest.SendShoot(new ShootMsg { stoneId = 2 });
            _guest.SendTurnCommit(new TurnCommitMsg());
            Flush();
            CollectionAssert.AreEqual(new[] { "p1", "p2", "p1" }, hostTurns);
            Assert.AreEqual(1, guestErrors.Count);
        }

        [Test]
        public void Snapshots_FromShooter_ReachTheOtherSideOnly()
        {
            var hostSnaps = new List<int>();
            var guestSnaps = new List<int>();
            _host.OnSnapshot += m => hostSnaps.Add(m.tick);
            _guest.OnSnapshot += m => guestSnaps.Add(m.tick);
            JoinBoth();
            Start();

            _host.SendSnapshot(new SnapshotMsg { tick = 1 }); // Aim phase: ignored
            _host.SendShoot(new ShootMsg { stoneId = 0 });
            _host.SendSnapshot(new SnapshotMsg { tick = 2 });
            _guest.SendSnapshot(new SnapshotMsg { tick = 3 }); // not the shooter: ignored
            Flush();

            CollectionAssert.AreEqual(new[] { 2 }, guestSnaps);
            CollectionAssert.IsEmpty(hostSnaps);
        }

        [Test]
        public void SnapshotHits_ReachTheWatcher()
        {
            var relayed = new List<SnapshotRelayMsg>();
            _guest.OnSnapshot += relayed.Add;
            JoinBoth();
            Start();

            _host.SendShoot(new ShootMsg { stoneId = 0 });
            var snapshot = new SnapshotMsg { tick = 1 };
            snapshot.hits.Add(new HitDto { a = 0, b = 2, x = 0.5f, y = 1f, impulse = 3f, speed = 4f });
            _host.SendSnapshot(snapshot);
            Flush();

            var hit = relayed.Single().hits.Single();
            Assert.AreEqual(0, hit.a);
            Assert.AreEqual(2, hit.b);
            Assert.AreEqual(3f, hit.impulse);
        }

        [Test]
        public void PickTimeout_AutoPicksForTheSlowPlayer()
        {
            _host = new OnlineHostNetwork(Settings, TestAugments.Setup(3), _hostLink, Rules, new RoomSettings(0, 15, null));
            var offers = new Dictionary<string, AugmentOfferMsg>();
            var picks = new List<string>();
            _guest.OnAugmentOffer += m => offers[m.playerId] = m;
            _guest.OnAugmentPicked += m => picks.Add(m.playerId);
            int starts = 0;
            _guest.OnRoundStart += _ => starts++;
            JoinBoth();
            Start();
            Assert.AreEqual(15000, offers["p2"].deadlineMs);

            _host.SendPickAugment("not-offered"); // rejected, so the host is still choosing
            _host.Update(14f);
            Flush();
            CollectionAssert.IsEmpty(picks);

            _host.Update(1.5f);
            Flush();
            CollectionAssert.AreEquivalent(new[] { "p1", "p2" }, picks);
            Assert.AreEqual(1, starts);
        }

        [Test]
        public void GuestLeaving_KeepsTheHostsRoomOpen()
        {
            var hostLost = new List<string>();
            var rooms = new List<RoomStateMsg>();
            _host.OnConnectionLost += hostLost.Add;
            _host.OnRoomState += rooms.Add;
            JoinBoth();
            Start();

            _guestLink.Drop();
            Flush();
            CollectionAssert.IsEmpty(hostLost, "a guest leaving is not the host's connection dropping");
            var room = rooms.Last();
            Assert.IsTrue(room.inLobby, "the running match is abandoned back to the waiting room");
            CollectionAssert.AreEqual(new[] { "p1" }, room.players.Select(p => p.playerId));
        }

        [Test]
        public void HostLeaving_OrLosingTheRelay_EndsItForTheGuest()
        {
            var guestLost = new List<string>();
            var hostLost = new List<string>();
            _guest.OnConnectionLost += guestLost.Add;
            _host.OnConnectionLost += hostLost.Add;
            JoinBoth();

            _hostLink.Drop();
            Flush();
            Assert.AreEqual(1, guestLost.Count);

            _hostLink.LoseRelay();
            Flush();
            Assert.AreEqual(1, hostLost.Count, "the host losing the relay itself ends the room");
        }

        [Test]
        public void GarbageFromGuest_IsIgnored()
        {
            JoinBoth();
            Assert.DoesNotThrow(() =>
            {
                _guestLink.Send(0, "{not json");
                _guestLink.Send(0, "{\"type\":\"HACK\"}");
                Flush();
            });
        }
    }
}
