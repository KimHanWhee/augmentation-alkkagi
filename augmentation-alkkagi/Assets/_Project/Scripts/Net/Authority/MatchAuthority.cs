using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Alkkagi.Core;
using Alkkagi.Core.Augments;

namespace Alkkagi.Net.Authority
{
    /// <summary>
    /// Authority side of docs/NETWORK.md: validates client requests against MatchState and
    /// publishes confirmed state. Transport-free so any host (same device, UGS host) can embed it.
    /// </summary>
    public sealed class MatchAuthority
    {
        private sealed class Player
        {
            public string Id;
            public string Nickname;
            public bool Ready;
        }

        private readonly MatchState _state;
        private readonly List<Player> _players = new List<Player>();
        private int _seq;
        private float _selectionElapsed;

        /// <summary>Seconds each player has to pick an augment; 0 means no limit (same device / bot).</summary>
        public float PickTimeoutSeconds { get; set; }

        /// <summary>Recipient player id, or null to broadcast to everyone.</summary>
        public event Action<string, AuthorityMessage> MessageSent;

        public MatchPhase Phase => _state.Phase;

        public MatchAuthority(MatchSettings settings, AugmentSetup augments = null)
        {
            _state = new MatchState(settings, augments);
        }

        public void Join(string playerId, string nickname)
        {
            if (Find(playerId) == null)
            {
                if (_players.Count >= _state.Settings.PlayerCount)
                {
                    SendError(playerId, ErrorCodes.RoomFull, "Room is full.");
                    return;
                }
                _players.Add(new Player { Id = playerId, Nickname = nickname });
            }
            BroadcastRoomState();
        }

        /// <summary>
        /// Lobby: start the match. Between rounds: start the next round. After the match: rematch.
        /// Each transition waits until every player is ready.
        /// </summary>
        public void Ready(string playerId)
        {
            var player = Find(playerId);
            if (player == null)
            {
                SendError(playerId, ErrorCodes.UnknownPlayer, "Join the room first.");
                return;
            }
            // A stale ready flag set mid-round would skip the other player's confirmation at round end.
            if (_state.Phase != MatchPhase.Lobby && _state.Phase != MatchPhase.RoundEnd && _state.Phase != MatchPhase.MatchEnd)
            {
                SendError(playerId, ErrorCodes.WrongPhase, $"Not allowed during {_state.Phase}.");
                return;
            }

            player.Ready = true;
            BroadcastRoomState();

            if (_players.Count < _state.Settings.PlayerCount || _players.Any(p => !p.Ready)) return;

            ClearReady();
            if (_state.Phase == MatchPhase.RoundEnd) _state.StartNextRound();
            else _state.StartMatch();
            AnnounceRoundOrSelection();
        }

        /// <summary>Advance authority timers. Hosts call this every frame.</summary>
        public void Tick(float deltaSeconds)
        {
            if (_state.Phase != MatchPhase.AugmentSelect || PickTimeoutSeconds <= 0f) return;
            _selectionElapsed += deltaSeconds;
            if (_selectionElapsed < PickTimeoutSeconds) return;

            // docs/GDD.md §4.1: time's up, pick at random for whoever is still choosing.
            for (int i = 0; i < _players.Count && _state.Phase == MatchPhase.AugmentSelect; i++)
            {
                if (_state.GetOffer(i).IsDone) continue;
                _state.AutoPick(i);
                AnnouncePick(_players[i].Id, _state.GetLoadout(i).Items[_state.GetLoadout(i).Items.Count - 1].Def.Id);
            }
        }

        /// <summary>Forward the shooter's live positions to everyone else. Only the current shooter may send.</summary>
        public void RelaySnapshot(string playerId, SnapshotMsg msg)
        {
            int index = IndexOf(playerId);
            if (index < 0 || _state.Phase != MatchPhase.Simulating || index != _state.CurrentPlayer) return;
            foreach (var other in _players)
            {
                if (other.Id == playerId) continue;
                var relay = new SnapshotRelayMsg { tick = msg.tick };
                relay.stones.AddRange(msg.stones);
                Send(other.Id, relay);
            }
        }

        public void PickAugment(string playerId, PickAugmentMsg msg)
        {
            int index = IndexOf(playerId);
            if (index < 0)
            {
                SendError(playerId, ErrorCodes.UnknownPlayer, "Join the room first.");
                return;
            }

            var result = _state.PickAugment(index, msg.augmentId);
            if (result != CommandResult.Ok)
            {
                SendRejection(playerId, result);
                return;
            }

            AnnouncePick(playerId, msg.augmentId);
        }

        private void AnnouncePick(string playerId, string augmentId)
        {
            Broadcast(new AugmentPickedMsg { playerId = playerId, augmentId = augmentId });
            if (_state.Phase == MatchPhase.Aim) BroadcastRoundStart();
        }

        public void RerollAugment(string playerId)
        {
            int index = IndexOf(playerId);
            if (index < 0)
            {
                SendError(playerId, ErrorCodes.UnknownPlayer, "Join the room first.");
                return;
            }

            var result = _state.RerollAugment(index);
            if (result != CommandResult.Ok) SendRejection(playerId, result);
            else SendOffer(index);
        }

        public void Shoot(string playerId, ShootMsg msg)
        {
            int index = IndexOf(playerId);
            if (index < 0)
            {
                SendError(playerId, ErrorCodes.UnknownPlayer, "Join the room first.");
                return;
            }

            var result = _state.Shoot(index, msg.stoneId);
            if (result != CommandResult.Ok) SendRejection(playerId, result);
        }

        public void UseAugment(string playerId, UseAugmentMsg msg)
        {
            int index = IndexOf(playerId);
            if (index < 0)
            {
                SendError(playerId, ErrorCodes.UnknownPlayer, "Join the room first.");
                return;
            }

            var result = _state.UseAugment(index, msg.augmentId, msg.targetStoneId);
            if (result != CommandResult.Ok)
            {
                // NETWORK.md: refused augment use goes back to the requester only, as AUGMENT_REJECTED.
                Send(playerId, new AugmentRejectedMsg { augmentId = msg.augmentId, reason = ToErrorCode(result) });
                return;
            }

            Broadcast(new AugmentUsedMsg
            {
                playerId = playerId,
                augmentId = msg.augmentId,
                targetStoneId = msg.targetStoneId,
                chargesLeft = _state.GetLoadout(index).Find(msg.augmentId).ChargesLeft,
            });
        }

        public void TurnCommit(string playerId, TurnCommitMsg msg)
        {
            int index = IndexOf(playerId);
            if (index < 0)
            {
                SendError(playerId, ErrorCodes.UnknownPlayer, "Join the room first.");
                return;
            }

            var stones = msg.stones.Select(FromDto).ToList();
            var chargeUses = new List<ChargeUse>(msg.chargeUses.Count);
            foreach (var use in msg.chargeUses)
            {
                int owner = IndexOf(use.playerId);
                if (owner < 0)
                {
                    SendRejection(playerId, CommandResult.InvalidAugment);
                    return;
                }
                chargeUses.Add(new ChargeUse(owner, use.augmentId));
            }

            var result = _state.CommitTurn(index, stones, msg.outStoneIds, chargeUses, out var outcome);
            if (result != CommandResult.Ok)
            {
                SendRejection(playerId, result);
                return;
            }

            var turnResult = new TurnResultMsg();
            turnResult.stones.AddRange(_state.Stones.Select(ToDto));
            turnResult.outStoneIds.AddRange(msg.outStoneIds);
            FillCharges(turnResult.charges);
            Broadcast(turnResult);

            switch (outcome)
            {
                case TurnOutcome.NextTurn:
                    BroadcastTurnStart();
                    break;
                case TurnOutcome.RoundWon:
                case TurnOutcome.RoundDraw:
                    BroadcastRoundEnd();
                    break;
                case TurnOutcome.MatchWon:
                    BroadcastRoundEnd();
                    var matchEnd = new MatchEndMsg { winnerId = _players[_state.MatchWinner].Id };
                    FillScore(matchEnd.score);
                    Broadcast(matchEnd);
                    break;
            }
        }

        private void AnnounceRoundOrSelection()
        {
            if (_state.Phase != MatchPhase.AugmentSelect)
            {
                BroadcastRoundStart();
                return;
            }
            _selectionElapsed = 0f;
            for (int i = 0; i < _players.Count; i++)
            {
                if (!_state.GetOffer(i).IsDone) SendOffer(i);
            }
        }

        private void SendOffer(int index)
        {
            var offer = _state.GetOffer(index);
            var msg = new AugmentOfferMsg
            {
                playerId = _players[index].Id,
                canReroll = offer.RerollsLeft > 0,
                // Remaining time, so a reroll late in the phase doesn't look like a fresh 15 seconds.
                deadlineMs = PickTimeoutSeconds > 0f ? (int)((PickTimeoutSeconds - _selectionElapsed) * 1000f) : 0,
            };
            msg.options.AddRange(offer.Options);
            Send(_players[index].Id, msg);
        }

        private void BroadcastRoomState()
        {
            var msg = new RoomStateMsg { hostId = _players.Count > 0 ? _players[0].Id : null };
            foreach (var p in _players) msg.players.Add(new PlayerDto { playerId = p.Id, nickname = p.Nickname, ready = p.Ready });
            Broadcast(msg);
        }

        private void BroadcastRoundStart()
        {
            var msg = new RoundStartMsg { round = _state.Round };
            msg.stones.AddRange(_state.Stones.Select(ToDto));
            FillCharges(msg.charges);
            Broadcast(msg);
            BroadcastTurnStart();
        }

        private void BroadcastTurnStart()
        {
            Broadcast(new TurnStartMsg { playerId = _players[_state.CurrentPlayer].Id, turn = _state.Turn });
        }

        private void BroadcastRoundEnd()
        {
            var msg = new RoundEndMsg
            {
                winnerId = _state.RoundWinner == MatchState.NoPlayer ? null : _players[_state.RoundWinner].Id,
            };
            FillScore(msg.score);
            Broadcast(msg);
        }

        private void FillScore(Dictionary<string, int> score)
        {
            for (int i = 0; i < _players.Count; i++) score[_players[i].Id] = _state.Scores[i];
        }

        private void FillCharges(Dictionary<string, Dictionary<string, int>> charges)
        {
            for (int i = 0; i < _players.Count; i++)
            {
                var perAugment = new Dictionary<string, int>();
                foreach (var item in _state.GetLoadout(i).Items)
                {
                    if (item.TracksCharges) perAugment[item.Def.Id] = item.ChargesLeft;
                }
                charges[_players[i].Id] = perAugment;
            }
        }

        private void SendRejection(string playerId, CommandResult result)
        {
            SendError(playerId, ToErrorCode(result), Describe(result));
        }

        private string Describe(CommandResult result)
        {
            switch (result)
            {
                case CommandResult.WrongPhase: return $"Not allowed during {_state.Phase}.";
                case CommandResult.NotYourTurn: return "It is not your turn.";
                case CommandResult.InvalidStone: return "Unknown, dead, frozen, or foreign stone.";
                case CommandResult.InvalidAugment: return "Augment not offered, not owned, or wrong kind.";
                case CommandResult.NoCharges: return "No charges left this round.";
                case CommandResult.InvalidTarget: return "Missing or invalid target stone.";
                case CommandResult.NoRerolls: return "No rerolls left.";
                default: return result.ToString();
            }
        }

        private static string ToErrorCode(CommandResult result)
        {
            switch (result)
            {
                case CommandResult.WrongPhase: return ErrorCodes.WrongPhase;
                case CommandResult.NotYourTurn: return ErrorCodes.NotYourTurn;
                case CommandResult.InvalidStone: return ErrorCodes.InvalidStone;
                case CommandResult.InvalidAugment: return ErrorCodes.InvalidAugment;
                case CommandResult.NoCharges: return ErrorCodes.NoCharges;
                case CommandResult.InvalidTarget: return ErrorCodes.InvalidTarget;
                case CommandResult.NoRerolls: return ErrorCodes.NoRerolls;
                default: throw new ArgumentOutOfRangeException(nameof(result), result, "Not an error.");
            }
        }

        private void SendError(string playerId, string code, string message)
        {
            Send(playerId, new ErrorMsg { code = code, message = message });
        }

        private void Broadcast(AuthorityMessage msg) => Send(null, msg);

        private void Send(string recipient, AuthorityMessage msg)
        {
            msg.seq = ++_seq;
            MessageSent?.Invoke(recipient, msg);
        }

        private void ClearReady()
        {
            foreach (var p in _players) p.Ready = false;
        }

        private Player Find(string playerId) => _players.FirstOrDefault(p => p.Id == playerId);

        private int IndexOf(string playerId) => _players.FindIndex(p => p.Id == playerId);

        private StoneDto ToDto(StoneData s)
        {
            var dto = new StoneDto
            {
                id = s.Id,
                owner = _players[s.Owner].Id,
                x = s.Position.X,
                y = s.Position.Y,
                vx = s.Velocity.X,
                vy = s.Velocity.Y,
                radius = s.Radius,
            };
            foreach (var effect in s.Effects) dto.effects.Add(new StoneEffectDto { id = effect.Id, untilTurn = effect.UntilTurn });
            return dto;
        }

        // Owner, radius, and effects from clients are ignored by MatchState; only id and motion matter.
        private static StoneData FromDto(StoneDto d) =>
            new StoneData(d.id, MatchState.NoPlayer, new Vector2(d.x, d.y), new Vector2(d.vx, d.vy), d.radius);
    }
}
