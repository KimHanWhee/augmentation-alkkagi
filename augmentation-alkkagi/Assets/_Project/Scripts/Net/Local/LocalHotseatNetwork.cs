using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Alkkagi.Core;
using Alkkagi.Net.Authority;

namespace Alkkagi.Net.Local
{
    /// <summary>
    /// Two players sharing one device. Embeds the authority in-process and acts for whichever
    /// player's turn it is, so gameplay code runs exactly as it would against a remote authority.
    /// </summary>
    public sealed class LocalHotseatNetwork : IGameNetwork
    {
        private static readonly string[] PlayerIds = { "p1", "p2" };

        private readonly MatchAuthority _authority;
        private readonly Queue<AuthorityMessage> _inbox = new Queue<AuthorityMessage>();
        private bool _pumping;
        private string _currentTurnPlayer;

        public event Action<RoomStateMsg> OnRoomState;
        public event Action<RoundStartMsg> OnRoundStart;
        public event Action<TurnStartMsg> OnTurnStart;
        public event Action<TurnResultMsg> OnTurnResult;
        public event Action<RoundEndMsg> OnRoundEnd;
        public event Action<MatchEndMsg> OnMatchEnd;
        public event Action<ErrorMsg> OnError;

        public IReadOnlyList<string> LocalPlayerIds => PlayerIds;

        public LocalHotseatNetwork(MatchSettings settings)
        {
            _authority = new MatchAuthority(settings);
            // Every message is addressed to a local player, so recipients don't filter anything here.
            _authority.MessageSent += (_, msg) => _inbox.Enqueue(msg);
        }

        public Task JoinRoom(string roomCode, string nickname)
        {
            for (int i = 0; i < PlayerIds.Length; i++) _authority.Join(PlayerIds[i], $"P{i + 1}");
            Pump();
            return Task.CompletedTask;
        }

        public void SendReady()
        {
            foreach (var id in PlayerIds) _authority.Ready(id);
            Pump();
        }

        public void SendShoot(ShootMsg msg)
        {
            _authority.Shoot(_currentTurnPlayer, msg);
            Pump();
        }

        public void SendTurnCommit(TurnCommitMsg msg)
        {
            _authority.TurnCommit(_currentTurnPlayer, msg);
            Pump();
        }

        // Deliver in order and never re-enter: a handler that sends while we dispatch just queues more work.
        private void Pump()
        {
            if (_pumping) return;
            _pumping = true;
            try
            {
                while (_inbox.Count > 0) Dispatch(_inbox.Dequeue());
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
                case RoundStartMsg m: OnRoundStart?.Invoke(m); break;
                case TurnStartMsg m:
                    _currentTurnPlayer = m.playerId;
                    OnTurnStart?.Invoke(m);
                    break;
                case TurnResultMsg m: OnTurnResult?.Invoke(m); break;
                case RoundEndMsg m: OnRoundEnd?.Invoke(m); break;
                case MatchEndMsg m: OnMatchEnd?.Invoke(m); break;
                case ErrorMsg m: OnError?.Invoke(m); break;
            }
        }
    }
}
