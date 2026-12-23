using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Alkkagi.Net.Codec;

namespace Alkkagi.Net.Online
{
    /// <summary>A guest in an online match: every request goes to the host, every event comes back from it.</summary>
    public sealed class OnlineClientNetwork : IGameNetwork
    {
        private const int HostConnection = 0;
        private static readonly string[] NoPlayers = Array.Empty<string>();

        private readonly IMessageTransport _transport;
        private TaskCompletionSource<bool> _joined;
        private JoinRoomMsg _pendingJoin;
        private bool _connected;
        private string[] _localIds = NoPlayers;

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

        /// <summary>Empty until the host's first ROOM_STATE tells us our seat.</summary>
        public IReadOnlyList<string> LocalPlayerIds => _localIds;

        public OnlineClientNetwork(IMessageTransport transport)
        {
            _transport = transport;
            _transport.Connected += HandleConnected;
            _transport.Disconnected += _ => OnConnectionLost?.Invoke("방장과의 연결이 끊겼습니다.");
            _transport.LinkLost += () => OnConnectionLost?.Invoke("서버와의 연결이 끊겼습니다.");
            _transport.Received += HandleReceived;
        }

        /// <summary>Completes when the host has seated us (first ROOM_STATE with our selfId).</summary>
        public Task JoinRoom(string roomCode, string nickname)
        {
            _joined = new TaskCompletionSource<bool>();
            _pendingJoin = new JoinRoomMsg { roomCode = roomCode, nickname = nickname };
            if (_connected) FlushJoin();
            return _joined.Task;
        }

        public void Update() => _transport.Poll();

        public void SendReady(bool ready = true) => Send(new ReadyMsg { ready = ready });
        public void SendRoomSettings(RoomSettingsMsg msg) => Send(msg);
        public void SendStartMatch() => Send(new StartMatchMsg());
        public void SendEndVote(bool agree) => Send(new EndVoteMsg { agree = agree });
        public void SendStandoffVote(bool agree) => Send(new StandoffVoteMsg { agree = agree });
        public void SendRpsPick(string hand) => Send(new RpsPickMsg { hand = hand });
        public void SendEmote(string emoteId) => Send(new SendEmoteMsg { emoteId = emoteId });
        public void SendPickAugment(string augmentId) => Send(new PickAugmentMsg { augmentId = augmentId });
        public void SendReroll() => Send(new RerollAugmentMsg());
        public void SendShoot(ShootMsg msg) => Send(msg);
        public void SendTurnCommit(TurnCommitMsg msg) => Send(msg);
        public void SendUseAugment(UseAugmentMsg msg) => Send(msg);

        public void SendPlaceStone(PlaceStoneMsg msg) => Send(msg);
        public void SendSnapshot(SnapshotMsg msg) => Send(msg);

        private void Send(NetMessage msg) => _transport.Send(HostConnection, MessageCodec.Encode(msg));

        private void HandleConnected(int connection)
        {
            _connected = true;
            if (_pendingJoin != null) FlushJoin();
        }

        private void FlushJoin()
        {
            Send(_pendingJoin);
            _pendingJoin = null;
        }

        private void HandleReceived(int connection, string json)
        {
            NetMessage msg;
            try
            {
                msg = MessageCodec.Decode(json);
            }
            catch (FormatException)
            {
                return;
            }

            switch (msg)
            {
                case RoomStateMsg m:
                    if (m.selfId != null && _localIds.Length == 0) _localIds = new[] { m.selfId };
                    OnRoomState?.Invoke(m);
                    _joined?.TrySetResult(true);
                    break;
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
                case EndVoteStateMsg m: OnEndVote?.Invoke(m); break;
                case StandoffStateMsg m: OnStandoff?.Invoke(m); break;
                case EmoteMsg m: OnEmote?.Invoke(m); break;
                case ErrorMsg m:
                    OnError?.Invoke(m);
                    if (m.code == ErrorCodes.RoomFull) _joined?.TrySetException(new InvalidOperationException("방이 가득 찼습니다."));
                    break;
            }
        }
    }
}
