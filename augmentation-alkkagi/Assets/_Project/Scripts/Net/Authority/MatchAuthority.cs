using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Alkkagi.Core;

namespace Alkkagi.Net.Authority
{
    /// <summary>
    /// Authority side of docs/NETWORK.md: validates client requests against MatchState and
    /// publishes confirmed state. Transport-free so any host (hotseat, UGS host) can embed it.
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

        /// <summary>Recipient player id, or null to broadcast to everyone.</summary>
        public event Action<string, AuthorityMessage> MessageSent;

        public MatchPhase Phase => _state.Phase;

        public MatchAuthority(MatchSettings settings)
        {
            _state = new MatchState(settings);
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
            if (_state.Phase == MatchPhase.Aim || _state.Phase == MatchPhase.Simulating)
            {
                SendError(playerId, ErrorCodes.WrongPhase, $"Not allowed during {_state.Phase}.");
                return;
            }

            player.Ready = true;
            BroadcastRoomState();

            if (_players.Count < _state.Settings.PlayerCount || _players.Any(p => !p.Ready)) return;

            switch (_state.Phase)
            {
                case MatchPhase.Lobby:
                case MatchPhase.MatchEnd:
                    ClearReady();
                    _state.StartMatch();
                    BroadcastRoundStart();
                    break;
                case MatchPhase.RoundEnd:
                    ClearReady();
                    _state.StartNextRound();
                    BroadcastRoundStart();
                    break;
            }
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

        public void TurnCommit(string playerId, TurnCommitMsg msg)
        {
            int index = IndexOf(playerId);
            if (index < 0)
            {
                SendError(playerId, ErrorCodes.UnknownPlayer, "Join the room first.");
                return;
            }

            var stones = msg.stones.Select(FromDto).ToList();
            var result = _state.CommitTurn(index, stones, msg.outStoneIds, out var outcome);
            if (result != CommandResult.Ok)
            {
                SendRejection(playerId, result);
                return;
            }

            var turnResult = new TurnResultMsg();
            turnResult.stones.AddRange(_state.Stones.Select(ToDto));
            turnResult.outStoneIds.AddRange(msg.outStoneIds);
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

        private void SendRejection(string playerId, CommandResult result)
        {
            switch (result)
            {
                case CommandResult.WrongPhase:
                    SendError(playerId, ErrorCodes.WrongPhase, $"Not allowed during {_state.Phase}.");
                    break;
                case CommandResult.NotYourTurn:
                    SendError(playerId, ErrorCodes.NotYourTurn, "It is not your turn.");
                    break;
                case CommandResult.InvalidStone:
                    SendError(playerId, ErrorCodes.InvalidStone, "Unknown, dead, or foreign stone.");
                    break;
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

        private StoneDto ToDto(StoneData s) => new StoneDto
        {
            id = s.Id,
            owner = _players[s.Owner].Id,
            x = s.Position.X,
            y = s.Position.Y,
            vx = s.Velocity.X,
            vy = s.Velocity.Y,
            radius = s.Radius,
        };

        // Owner and radius from clients are ignored by MatchState; only id and motion matter.
        private static StoneData FromDto(StoneDto d) =>
            new StoneData(d.id, MatchState.NoPlayer, new Vector2(d.x, d.y), new Vector2(d.vx, d.vy), d.radius);
    }
}
