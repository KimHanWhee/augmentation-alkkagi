using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Alkkagi.Core;
using Alkkagi.Core.Augments;
using Alkkagi.Net.Authority;
using Alkkagi.Net.Codec;

namespace Alkkagi.Net.Online
{
    /// <summary>
    /// The hosting player's side of an online match: runs MatchAuthority in-process for everyone,
    /// plays seat p1 locally, and talks JSON to the guest over the transport.
    /// </summary>
    public sealed class OnlineHostNetwork : IGameNetwork
    {
        public const string HostPlayerId = "p1";
        public const string GuestPlayerId = "p2";
        // Free-for-all rooms: the host plus up to three guests.
        private const int MaxSeats = 4;

        private readonly MatchAuthority _authority;
        private readonly IMessageTransport _transport;
        private readonly Dictionary<int, string> _playerByConnection = new Dictionary<int, string>();
        private readonly Queue<AuthorityMessage> _inbox = new Queue<AuthorityMessage>();
        private readonly string[] _localIds = { HostPlayerId };
        private string _lostReason;
        private bool _pumping;

        public event Action<RoomStateMsg> OnRoomState;
        public event Action<AugmentOfferMsg> OnAugmentOffer;
        public event Action<AugmentPickedMsg> OnAugmentPicked;
        public event Action<RoundStartMsg> OnRoundStart;
        public event Action<TurnStartMsg> OnTurnStart;
        public event Action<SnapshotRelayMsg> OnSnapshot;
        public event Action<AugmentUsedMsg> OnAugmentUsed;
        public event Action<AugmentTriggeredMsg> OnAugmentTriggered;
        public event Action<PlacementStartMsg> OnPlacementStart;
        public event Action<ReservedShotMsg> OnReservedShot;
        public event Action<AugmentRejectedMsg> OnAugmentRejected;
        public event Action<TurnResultMsg> OnTurnResult;
        public event Action<RoundEndMsg> OnRoundEnd;
        public event Action<MatchEndMsg> OnMatchEnd;
        public event Action<ErrorMsg> OnError;
        public event Action<EndVoteStateMsg> OnEndVote;
        public event Action<StandoffStateMsg> OnStandoff;
        public event Action<EmoteMsg> OnEmote;
        public event Action<string> OnConnectionLost;

        public IReadOnlyList<string> LocalPlayerIds => _localIds;

        public OnlineHostNetwork(MatchSettings settings, AugmentSetup augments, IMessageTransport transport,
            RoomRules roomRules, RoomSettings initialRoom)
        {
            _authority = new MatchAuthority(settings, augments, roomRules, initialRoom);
            _authority.MessageSent += Route;
            _transport = transport;
            _transport.Received += HandleRemote;
            _transport.Disconnected += HandleDisconnected;
            _transport.LinkLost += HandleLinkLost;
        }

        public Task JoinRoom(string roomCode, string nickname)
        {
            _authority.Join(HostPlayerId, nickname);
            Pump();
            return Task.CompletedTask;
        }

        /// <summary>Poll the transport and run authority timers. Call every frame.</summary>
        public void Update(float deltaSeconds)
        {
            _transport.Poll();
            _authority.Tick(deltaSeconds);
            Pump();
        }

        public void SendReady(bool ready = true) => Act(() => _authority.Ready(HostPlayerId, ready));
        public void SendRoomSettings(RoomSettingsMsg msg) => Act(() => _authority.UpdateRoomSettings(HostPlayerId, msg));
        public void SendStartMatch() => Act(() => _authority.StartMatch(HostPlayerId));
        public void SendEndVote(bool agree) => Act(() => _authority.EndVote(HostPlayerId, agree));
        public void SendEmote(string emoteId) => Act(() => _authority.Emote(HostPlayerId, emoteId));
        public void SendStandoffVote(bool agree) => Act(() => _authority.VoteStandoff(HostPlayerId, agree));
        public void SendRpsPick(string hand) => Act(() => _authority.PickHand(HostPlayerId, new RpsPickMsg { hand = hand }));
        public void SendPickAugment(string augmentId) => Act(() => _authority.PickAugment(HostPlayerId, new PickAugmentMsg { augmentId = augmentId }));
        public void SendReroll() => Act(() => _authority.RerollAugment(HostPlayerId));
        public void SendShoot(ShootMsg msg) => Act(() => _authority.Shoot(HostPlayerId, msg));
        public void SendTurnCommit(TurnCommitMsg msg) => Act(() => _authority.TurnCommit(HostPlayerId, msg));
        public void SendUseAugment(UseAugmentMsg msg) => Act(() => _authority.UseAugment(HostPlayerId, msg));

        public void SendPlaceStone(PlaceStoneMsg msg) => Act(() => _authority.PlaceStone(HostPlayerId, msg));
        public void SendSnapshot(SnapshotMsg msg) => Act(() => _authority.RelaySnapshot(HostPlayerId, msg));

        private void Act(Action action)
        {
            action();
            Pump();
        }

        private void HandleRemote(int connection, string json)
        {
            NetMessage msg;
            try
            {
                msg = MessageCodec.Decode(json);
            }
            catch (FormatException)
            {
                // A garbled message from a guest must never take the host down; drop it.
                return;
            }

            if (msg is JoinRoomMsg join)
            {
                if (!_playerByConnection.TryGetValue(connection, out var id))
                {
                    id = FreeGuestId(connection);
                    _playerByConnection[connection] = id;
                }
                _authority.Join(id, join.nickname);
                Pump();
                return;
            }

            if (!_playerByConnection.TryGetValue(connection, out var player)) return;
            switch (msg)
            {
                case ReadyMsg m: _authority.Ready(player, m.ready); break;
                case RoomSettingsMsg m: _authority.UpdateRoomSettings(player, m); break;
                case StartMatchMsg _: _authority.StartMatch(player); break;
                case EndVoteMsg m: _authority.EndVote(player, m.agree); break;
                case SendEmoteMsg m: _authority.Emote(player, m.emoteId); break;
                case PickAugmentMsg m: _authority.PickAugment(player, m); break;
                case RerollAugmentMsg _: _authority.RerollAugment(player); break;
                case ShootMsg m: _authority.Shoot(player, m); break;
                case TurnCommitMsg m: _authority.TurnCommit(player, m); break;
                case UseAugmentMsg m: _authority.UseAugment(player, m); break;
                case PlaceStoneMsg m: _authority.PlaceStone(player, m); break;
                case SnapshotMsg m: _authority.RelaySnapshot(player, m); break;
                case StandoffVoteMsg m: _authority.VoteStandoff(player, m.agree); break;
                case RpsPickMsg m: _authority.PickHand(player, m); break;
            }
            Pump();
        }

        /// <summary>
        /// Lowest free seat id after the host (p2, p3, p4). Past the room's size the id is a placeholder so the
        /// authority can still answer ROOM_FULL to that connection.
        /// </summary>
        private string FreeGuestId(int connection)
        {
            for (int seat = 2; seat <= MaxSeats; seat++)
            {
                string id = $"p{seat}";
                if (!_playerByConnection.ContainsValue(id)) return id;
            }
            return $"c{connection}";
        }

        /// <summary>
        /// A guest left (or dropped). The room stays open: they leave the seat list, a running match is
        /// abandoned back to the waiting room, and someone can join with the same code again.
        /// </summary>
        private void HandleDisconnected(int connection)
        {
            if (!_playerByConnection.TryGetValue(connection, out var player)) return;
            _playerByConnection.Remove(connection);
            _authority.Leave(player);
            Pump();
        }

        // The host itself lost the relay: the room is gone for everyone.
        private void HandleLinkLost()
        {
            _lostReason = "서버와의 연결이 끊겼습니다.";
            Pump();
        }

        /// <summary>Authority output: remote copies go out now, the host's own copy is queued for in-order dispatch.</summary>
        private void Route(string recipient, AuthorityMessage msg)
        {
            foreach (var pair in _playerByConnection)
            {
                if (recipient != null && recipient != pair.Value) continue;
                // ROOM_STATE tells each receiver who they are (docs/NETWORK.md selfId).
                if (msg is RoomStateMsg room) room.selfId = pair.Value;
                _transport.Send(pair.Key, MessageCodec.Encode(msg));
            }

            if (recipient == null || recipient == HostPlayerId)
            {
                if (msg is RoomStateMsg room) room.selfId = HostPlayerId;
                _inbox.Enqueue(msg);
            }
        }

        // Deliver in order and never re-enter: a handler that sends while we dispatch just queues more work.
        private void Pump()
        {
            if (_pumping) return;
            _pumping = true;
            try
            {
                while (_inbox.Count > 0) Dispatch(_inbox.Dequeue());
                if (_lostReason != null)
                {
                    string reason = _lostReason;
                    _lostReason = null;
                    OnConnectionLost?.Invoke(reason);
                }
            }
            finally
            {
                _pumping = false;
            }
        }

        private void Dispatch(AuthorityMessage msg)
        {
            switch (msg)
            {
                case RoomStateMsg m: OnRoomState?.Invoke(m); break;
                case AugmentOfferMsg m: OnAugmentOffer?.Invoke(m); break;
                case AugmentPickedMsg m: OnAugmentPicked?.Invoke(m); break;
                case RoundStartMsg m: OnRoundStart?.Invoke(m); break;
                case TurnStartMsg m: OnTurnStart?.Invoke(m); break;
                case SnapshotRelayMsg m: OnSnapshot?.Invoke(m); break;
                case AugmentUsedMsg m: OnAugmentUsed?.Invoke(m); break;
                case AugmentRejectedMsg m: OnAugmentRejected?.Invoke(m); break;
                case AugmentTriggeredMsg m: OnAugmentTriggered?.Invoke(m); break;
                case PlacementStartMsg m: OnPlacementStart?.Invoke(m); break;
                case ReservedShotMsg m: OnReservedShot?.Invoke(m); break;
                case TurnResultMsg m: OnTurnResult?.Invoke(m); break;
                case RoundEndMsg m: OnRoundEnd?.Invoke(m); break;
                case MatchEndMsg m: OnMatchEnd?.Invoke(m); break;
                case ErrorMsg m: OnError?.Invoke(m); break;
                case EndVoteStateMsg m: OnEndVote?.Invoke(m); break;
                case StandoffStateMsg m: OnStandoff?.Invoke(m); break;
                case EmoteMsg m: OnEmote?.Invoke(m); break;
            }
        }
    }
}
