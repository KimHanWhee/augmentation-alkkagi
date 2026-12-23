using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Alkkagi.Core;
using Alkkagi.Core.Augments;
using Alkkagi.Net.Authority;

namespace Alkkagi.Net.Local
{
    /// <summary>
    /// Every player on one device (people taking turns, or a person and a bot). Embeds the authority
    /// in-process and acts for whichever player is due, so gameplay code runs exactly as it would
    /// against a remote authority.
    /// </summary>
    public sealed class LocalHotseatNetwork : IGameNetwork
    {
        private static readonly string[] PlayerIds = { "p1", "p2" };

        private readonly MatchAuthority _authority;
        private readonly Queue<AuthorityMessage> _inbox = new Queue<AuthorityMessage>();
        // Seat-ordered players who still owe a pick in the current selection phase.
        private readonly List<string> _pendingPickers = new List<string>();
        private bool _pumping;
        private string _currentTurnPlayer;
        // 가위바위보 결판: the two, in seat order, who still owe an answer or a hand.
        private readonly List<string> _pendingStandoff = new List<string>();

        public event Action<RoomStateMsg> OnRoomState;
        public event Action<AugmentOfferMsg> OnAugmentOffer;
        public event Action<AugmentPickedMsg> OnAugmentPicked;
        public event Action<RoundStartMsg> OnRoundStart;
        public event Action<TurnStartMsg> OnTurnStart;
        // Everyone shares the screen, so there is no remote view to feed and no connection to lose.
        public event Action<SnapshotRelayMsg> OnSnapshot { add { } remove { } }
        public event Action<string> OnConnectionLost { add { } remove { } }
        public event Action<AugmentUsedMsg> OnAugmentUsed;
        public event Action<AugmentTriggeredMsg> OnAugmentTriggered;
        public event Action<PlacementStartMsg> OnPlacementStart;
        public event Action<ReservedShotMsg> OnReservedShot;
        public event Action<AugmentRejectedMsg> OnAugmentRejected;
        public event Action<TurnResultMsg> OnTurnResult;
        public event Action<RoundEndMsg> OnRoundEnd;
        public event Action<MatchEndMsg> OnMatchEnd;
        public event Action<ErrorMsg> OnError;
        public event Action<EndVoteStateMsg> OnEndVote { add { } remove { } }
        public event Action<StandoffStateMsg> OnStandoff;
        // Everyone sees the same screen; there is nobody to send an emote to.
        public event Action<EmoteMsg> OnEmote { add { } remove { } }

        public IReadOnlyList<string> LocalPlayerIds => PlayerIds;

        public LocalHotseatNetwork(MatchSettings settings, AugmentSetup augments = null)
        {
            _authority = new MatchAuthority(settings, augments);
            // Every message is addressed to a local player, so recipients don't filter anything here.
            _authority.MessageSent += (_, msg) => _inbox.Enqueue(msg);
        }

        public Task JoinRoom(string roomCode, string nickname)
        {
            for (int i = 0; i < PlayerIds.Length; i++) _authority.Join(PlayerIds[i], $"P{i + 1}");
            Pump();
            return Task.CompletedTask;
        }

        public void SendReady(bool ready = true)
        {
            foreach (var id in PlayerIds) _authority.Ready(id, ready);
            Pump();
        }

        // Same device has no waiting room; the first seat stands in for the host so the calls stay valid.
        public void SendRoomSettings(RoomSettingsMsg msg)
        {
            _authority.UpdateRoomSettings(PlayerIds[0], msg);
            Pump();
        }

        public void SendStartMatch()
        {
            _authority.StartMatch(PlayerIds[0]);
            Pump();
        }

        // No votes on one device; the authority refuses it (no waiting room), which keeps behavior uniform.
        public void SendEndVote(bool agree)
        {
            _authority.EndVote(PlayerIds[0], agree);
            Pump();
        }

        public void SendEmote(string emoteId) { }

        public void SendStandoffVote(bool agree)
        {
            _authority.VoteStandoff(NextStandoffPlayer(), agree);
            Pump();
        }

        public void SendRpsPick(string hand)
        {
            _authority.PickHand(NextStandoffPlayer(), new RpsPickMsg { hand = hand });
            Pump();
        }

        // With nobody pending, send as p1 so the authority answers with a proper WRONG_PHASE error.
        private string NextStandoffPlayer() => _pendingStandoff.Count > 0 ? _pendingStandoff[0] : PlayerIds[0];

        public void SendPickAugment(string augmentId)
        {
            _authority.PickAugment(NextPicker(), new PickAugmentMsg { augmentId = augmentId });
            Pump();
        }

        public void SendReroll()
        {
            _authority.RerollAugment(NextPicker());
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

        public void SendSnapshot(SnapshotMsg msg) { }

        // The placer is always the player whose turn it is.
        public void SendPlaceStone(PlaceStoneMsg msg)
        {
            _authority.PlaceStone(_currentTurnPlayer, msg);
            Pump();
        }

        public void SendUseAugment(UseAugmentMsg msg)
        {
            _authority.UseAugment(_currentTurnPlayer, msg);
            Pump();
        }

        // With nobody pending, send as p1 so the authority answers with a proper WRONG_PHASE error.
        private string NextPicker() => _pendingPickers.Count > 0 ? _pendingPickers[0] : PlayerIds[0];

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
                case AugmentOfferMsg m:
                    if (!_pendingPickers.Contains(m.playerId))
                    {
                        _pendingPickers.Add(m.playerId);
                        _pendingPickers.Sort((a, b) => Array.IndexOf(PlayerIds, a).CompareTo(Array.IndexOf(PlayerIds, b)));
                    }
                    OnAugmentOffer?.Invoke(m);
                    break;
                case AugmentPickedMsg m:
                    _pendingPickers.Remove(m.playerId);
                    OnAugmentPicked?.Invoke(m);
                    break;
                case RoundStartMsg m:
                    _pendingPickers.Clear();
                    OnRoundStart?.Invoke(m);
                    break;
                case TurnStartMsg m:
                    _currentTurnPlayer = m.playerId;
                    OnTurnStart?.Invoke(m);
                    break;
                case AugmentUsedMsg m: OnAugmentUsed?.Invoke(m); break;
                case AugmentRejectedMsg m: OnAugmentRejected?.Invoke(m); break;
                case AugmentTriggeredMsg m: OnAugmentTriggered?.Invoke(m); break;
                case PlacementStartMsg m: OnPlacementStart?.Invoke(m); break;
                case ReservedShotMsg m:
                    // The stored shot's owner simulates and commits it, as on their own turn.
                    _currentTurnPlayer = m.playerId;
                    OnReservedShot?.Invoke(m);
                    break;
                case TurnResultMsg m: OnTurnResult?.Invoke(m); break;
                case RoundEndMsg m: OnRoundEnd?.Invoke(m); break;
                case MatchEndMsg m: OnMatchEnd?.Invoke(m); break;
                case ErrorMsg m: OnError?.Invoke(m); break;
                case StandoffStateMsg m:
                    _pendingStandoff.Clear();
                    bool open = m.stage == StandoffStages.Vote || m.stage == StandoffStages.Rps;
                    if (open) _pendingStandoff.AddRange(m.playerIds.Where(id => !m.answered.Contains(id)));
                    OnStandoff?.Invoke(m);
                    break;
            }
        }
    }
}
