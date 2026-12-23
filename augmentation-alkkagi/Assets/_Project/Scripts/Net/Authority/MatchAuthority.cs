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

        private MatchState _state;
        private readonly AugmentCatalog _catalog;
        private readonly RoomRules _roomRules;
        private readonly List<Player> _players = new List<Player>();
        private int _seq;
        private float _selectionElapsed;
        private float _turnElapsed;
        private float _placementElapsed;
        private float _standoffElapsed;
        // Open end-match vote: proposer and each answer so far. Null proposer = no vote.
        private string _voteProposer;
        private readonly Dictionary<string, bool> _votes = new Dictionary<string, bool>();
        private float _voteElapsed;
        // Seconds since this authority started, for the emote spam guard.
        private float _clock;
        private readonly Dictionary<string, float> _lastEmoteAt = new Dictionary<string, float>();

        /// <summary>Current waiting-room settings: timers and the augment pool.</summary>
        public RoomSettings Room { get; private set; }

        /// <summary>
        /// Online rooms have rules: the host edits settings and starts the match from the waiting room.
        /// Without rules (same device) everyone readying up starts the match, as before.
        /// </summary>
        public bool HasWaitingRoom => _roomRules != null;

        // Online rooms take up to 4 (free-for-all); same-device matches keep their fixed seat count.
        private int Capacity => HasWaitingRoom ? MatchSettings.MaxPlayerCount : _baseSettings.PlayerCount;
        private readonly MatchSettings _baseSettings;
        private readonly AugmentSetup _augments;

        /// <summary>Recipient player id, or null to broadcast to everyone.</summary>
        public event Action<string, AuthorityMessage> MessageSent;

        public MatchPhase Phase => _state.Phase;

        public MatchAuthority(MatchSettings settings, AugmentSetup augments = null,
            RoomRules roomRules = null, RoomSettings initialRoom = null)
        {
            _baseSettings = settings;
            _augments = augments;
            _state = new MatchState(settings, augments);
            _catalog = augments?.Catalog;
            _roomRules = roomRules;
            Room = initialRoom ?? RoomSettings.NoLimits;
            if (roomRules != null && !roomRules.IsValid(Room, _catalog, out string reason))
                throw new ArgumentException($"Initial room settings are invalid: {reason}", nameof(initialRoom));
        }

        public void Join(string playerId, string nickname)
        {
            if (Find(playerId) == null)
            {
                if (_players.Count >= Capacity)
                {
                    SendError(playerId, ErrorCodes.RoomFull, "Room is full.");
                    return;
                }
                // Names come from other clients; keep them within the same rules the menu enforces.
                _players.Add(new Player { Id = playerId, Nickname = PlayerName.Sanitize(nickname, $"P{_players.Count + 1}") });
            }
            BroadcastRoomState();
        }

        /// <summary>
        /// A player left the room. Others stay: an open vote closes, a running match is abandoned back to
        /// the waiting room (its seat order would no longer match), and the seat is free for someone new.
        /// </summary>
        public void Leave(string playerId)
        {
            var player = Find(playerId);
            if (player == null) return;
            _players.Remove(player);

            if (_voteProposer != null)
            {
                _voteProposer = null;
                _votes.Clear();
                BroadcastVote(EndVoteOutcomes.Rejected);
            }
            if (_state.Phase != MatchPhase.Lobby) _state.AbortToLobby();
            ClearReady();
            BroadcastRoomState();
        }

        /// <summary>
        /// Waiting room: mark ready (or not); the host then starts. Same device lobby, between rounds, and
        /// after the match: the transition happens once every player is ready.
        /// </summary>
        public void Ready(string playerId, bool ready = true)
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

            player.Ready = ready;
            BroadcastRoomState();

            // In a waiting room only the host's START_MATCH begins the match.
            if (!ready || (HasWaitingRoom && _state.Phase == MatchPhase.Lobby)) return;
            if (_players.Count < _baseSettings.PlayerCount || _players.Any(p => !p.Ready)) return;

            ClearReady();
            if (_state.Phase == MatchPhase.RoundEnd)
            {
                _state.StartNextRound();
                AnnounceRoundOrSelection();
            }
            else if (HasWaitingRoom && _state.Phase == MatchPhase.MatchEnd)
            {
                // Back to the waiting room so the host can change settings before the next match.
                _state.ReturnToLobby();
                BroadcastRoomState();
            }
            else BeginMatch();
        }

        /// <summary>Host only: start from the waiting room once everyone else is ready.</summary>
        public void StartMatch(string playerId)
        {
            if (Find(playerId) == null)
            {
                SendError(playerId, ErrorCodes.UnknownPlayer, "Join the room first.");
                return;
            }
            if (!HasWaitingRoom || _state.Phase != MatchPhase.Lobby)
            {
                SendError(playerId, ErrorCodes.WrongPhase, $"Not allowed during {_state.Phase}.");
                return;
            }
            if (playerId != HostId)
            {
                SendError(playerId, ErrorCodes.NotHost, "Only the host can start.");
                return;
            }
            if (_players.Count < MatchSettings.MinPlayerCount || _players.Any(p => p.Id != HostId && !p.Ready))
            {
                SendError(playerId, ErrorCodes.NotReady, "Everyone else must be ready first.");
                return;
            }

            ClearReady();
            BeginMatch();
        }

        /// <summary>Host only, waiting room only. Any change un-readies the others so nobody starts on unseen settings.</summary>
        public void UpdateRoomSettings(string playerId, RoomSettingsMsg msg)
        {
            if (Find(playerId) == null)
            {
                SendError(playerId, ErrorCodes.UnknownPlayer, "Join the room first.");
                return;
            }
            if (!HasWaitingRoom || _state.Phase != MatchPhase.Lobby)
            {
                SendError(playerId, ErrorCodes.WrongPhase, $"Not allowed during {_state.Phase}.");
                return;
            }
            if (playerId != HostId)
            {
                SendError(playerId, ErrorCodes.NotHost, "Only the host can change settings.");
                return;
            }

            var settings = new RoomSettings(msg.turnSeconds, msg.pickSeconds, msg.disabledAugments, msg.hideAugments, msg.boardSize, msg.targetScore);
            if (!_roomRules.IsValid(settings, _catalog, out string reason))
            {
                SendError(playerId, ErrorCodes.InvalidSettings, reason);
                return;
            }

            Room = settings;
            ClearReady();
            BroadcastRoomState();
        }

        /// <summary>
        /// Online only, any time a match is running: the first agree opens a vote, then each player answers.
        /// Everyone agreeing ends the match and returns the room to the waiting room; one no, or the timer, closes it.
        /// </summary>
        public void EndVote(string playerId, bool agree)
        {
            if (Find(playerId) == null)
            {
                SendError(playerId, ErrorCodes.UnknownPlayer, "Join the room first.");
                return;
            }
            if (!HasWaitingRoom || _state.Phase == MatchPhase.Lobby)
            {
                SendError(playerId, ErrorCodes.WrongPhase, $"Not allowed during {_state.Phase}.");
                return;
            }

            if (_voteProposer == null)
            {
                // Declining a vote that isn't open means nothing.
                if (!agree) return;
                _voteProposer = playerId;
                _votes.Clear();
                _voteElapsed = 0f;
            }
            else if (_votes.ContainsKey(playerId))
            {
                return;
            }
            _votes[playerId] = agree;
            ResolveVote();
        }

        /// <summary>
        /// Online only, while a match runs: everyone sees the sender's emote. Unknown emotes and ones sent within the
        /// cooldown of the sender's last are dropped silently; there is nothing for the sender to fix.
        /// </summary>
        public void Emote(string playerId, string emoteId)
        {
            if (Find(playerId) == null || !HasWaitingRoom || _state.Phase == MatchPhase.Lobby) return;
            if (!EmoteIds.All.Contains(emoteId)) return;
            if (_lastEmoteAt.TryGetValue(playerId, out float last) && _clock - last < _roomRules.EmoteCooldownSeconds) return;
            _lastEmoteAt[playerId] = _clock;
            Broadcast(new EmoteMsg { playerId = playerId, emoteId = emoteId });
        }

        private void ResolveVote()
        {
            if (_votes.ContainsValue(false)) CloseVote(EndVoteOutcomes.Rejected);
            else if (_players.All(p => _votes.TryGetValue(p.Id, out bool yes) && yes)) CloseVote(EndVoteOutcomes.Passed);
            else BroadcastVote(EndVoteOutcomes.Pending);
        }

        private void TickVote(float deltaSeconds)
        {
            if (_voteProposer == null) return;
            _voteElapsed += deltaSeconds;
            if (_voteElapsed >= _roomRules.EndVoteSeconds) CloseVote(EndVoteOutcomes.Expired);
        }

        private void CloseVote(string outcome)
        {
            BroadcastVote(outcome);
            _voteProposer = null;
            _votes.Clear();
            if (outcome != EndVoteOutcomes.Passed) return;

            ClearReady();
            _state.AbortToLobby();
            BroadcastRoomState();
        }

        private void BroadcastVote(string outcome)
        {
            var msg = new EndVoteStateMsg { proposerId = _voteProposer, outcome = outcome };
            foreach (var pair in _votes)
            {
                if (pair.Value) msg.agreed.Add(pair.Key);
            }
            if (outcome == EndVoteOutcomes.Pending)
                msg.deadlineMs = (int)((_roomRules.EndVoteSeconds - _voteElapsed) * 1000f);
            Broadcast(msg);
        }

        private void BeginMatch()
        {
            // A fresh state per match: the seat count (and with it the board) is whoever is in the room right now.
            if (HasWaitingRoom)
            {
                var settings = _roomRules.Sizing.Apply(_baseSettings.WithPlayerCount(_players.Count), Room.BoardSize)
                    .WithTargetScore(Room.TargetScore);
                _state = new MatchState(settings, _augments);
            }
            _state.SetDisabledAugments(Room.DisabledAugments);
            _state.StartMatch();
            AnnounceRoundOrSelection();
        }

        /// <summary>Advance authority timers. Hosts call this every frame.</summary>
        public void Tick(float deltaSeconds)
        {
            _clock += deltaSeconds;
            TickVote(deltaSeconds);
            if (_state.Phase == MatchPhase.Aim) TickTurn(deltaSeconds);
            else if (_state.Phase == MatchPhase.Placing) TickPlacement(deltaSeconds);
            else if (_state.Phase == MatchPhase.AugmentSelect) TickSelection(deltaSeconds);
            else if (_state.Phase == MatchPhase.StandoffVote || _state.Phase == MatchPhase.Rps) TickStandoff(deltaSeconds);
        }

        // ---- 가위바위보 결판 ----

        private StandoffRules Standoff => _state.Settings.Standoff;

        private void TickStandoff(float deltaSeconds)
        {
            bool voting = _state.Phase == MatchPhase.StandoffVote;
            float limit = voting ? Standoff.VoteSeconds : Standoff.PickSeconds;
            if (limit <= 0f) return;
            _standoffElapsed += deltaSeconds;
            if (_standoffElapsed < limit) return;
            var pair = _state.StandoffPlayers.ToArray();
            if (voting)
            {
                _state.ExpireStandoffVote(out var declined);
                AnnounceStandoffVote(declined, pair);
            }
            else
            {
                _state.ExpireRps(out var thrown);
                AnnounceThrow(thrown, pair);
            }
        }

        /// <summary>One of the last two answers the 가위바위보 결판 vote.</summary>
        public void VoteStandoff(string playerId, bool agree)
        {
            int index = IndexOf(playerId);
            if (index < 0)
            {
                SendError(playerId, ErrorCodes.UnknownPlayer, "Join the room first.");
                return;
            }
            var pair = _state.StandoffPlayers.ToArray();
            var result = _state.VoteStandoff(index, agree, out var outcome);
            if (result != CommandResult.Ok)
            {
                SendRejection(playerId, result);
                return;
            }
            AnnounceStandoffVote(outcome, pair);
        }

        private void AnnounceStandoffVote(TurnOutcome outcome, IReadOnlyList<int> pair)
        {
            if (outcome == TurnOutcome.None)
            {
                BroadcastStandoff(StandoffStages.Vote, pair);
                return;
            }
            // A no (or time out) goes straight on to the next turn, which may bring its own turn-start effects.
            if (outcome != TurnOutcome.Rps)
            {
                BroadcastStandoff(StandoffStages.Declined, pair);
                AnnouncePass(outcome);
                return;
            }
            BroadcastOutcome(outcome);
        }

        /// <summary>One of the last two picks a hand.</summary>
        public void PickHand(string playerId, RpsPickMsg msg)
        {
            int index = IndexOf(playerId);
            if (index < 0)
            {
                SendError(playerId, ErrorCodes.UnknownPlayer, "Join the room first.");
                return;
            }
            if (!TryParseHand(msg.hand, out var hand))
            {
                SendError(playerId, ErrorCodes.InvalidHand, $"Unknown hand '{msg.hand}'.");
                return;
            }
            var pair = _state.StandoffPlayers.ToArray();
            var result = _state.PickHand(index, hand, out var outcome);
            if (result != CommandResult.Ok)
            {
                SendRejection(playerId, result);
                return;
            }
            AnnounceThrow(outcome, pair);
        }

        private void AnnounceThrow(TurnOutcome outcome, IReadOnlyList<int> pair)
        {
            if (outcome == TurnOutcome.None)
            {
                BroadcastStandoff(StandoffStages.Rps, pair);
                return;
            }
            if (outcome == TurnOutcome.Rps)
            {
                // A tie: show it and throw again.
                BroadcastOutcome(outcome);
                return;
            }
            BroadcastStandoff(StandoffStages.Decided, pair);
            // TURN_RESULT carries the new placings before ROUND_END, as after a shot.
            BroadcastBoard();
            BroadcastOutcome(outcome);
        }

        // The pair is passed in because a closed vote or throw has already left the state.
        private void BroadcastStandoff(string stage, IReadOnlyList<int> pair)
        {
            var msg = new StandoffStateMsg { stage = stage };
            foreach (int player in pair) msg.playerIds.Add(_players[player].Id);
            if (stage == StandoffStages.Vote)
            {
                foreach (var vote in _state.StandoffVotes)
                {
                    msg.answered.Add(_players[vote.Key].Id);
                    if (vote.Value) msg.agreed.Add(_players[vote.Key].Id);
                }
                msg.deadlineMs = DeadlineMs(Standoff.VoteSeconds);
            }
            else if (stage == StandoffStages.Rps)
            {
                foreach (int player in pair)
                {
                    if (_state.HasPickedHand(player)) msg.answered.Add(_players[player].Id);
                }
                msg.deadlineMs = DeadlineMs(Standoff.PickSeconds);
            }
            var last = _state.LastRps;
            // RPS with nobody picked yet right after a throw = a tie to show; DECIDED = the winning throw.
            bool showThrow = stage == StandoffStages.Decided || (stage == StandoffStages.Rps && msg.answered.Count == 0);
            if (last.HasValue && showThrow)
            {
                msg.hands[_players[last.Value.PlayerA].Id] = ToWire(last.Value.HandA);
                msg.hands[_players[last.Value.PlayerB].Id] = ToWire(last.Value.HandB);
                if (!last.Value.IsTie) msg.winnerId = _players[last.Value.Winner].Id;
            }
            Broadcast(msg);
        }

        private int DeadlineMs(float limit) => limit > 0f ? (int)((limit - _standoffElapsed) * 1000f) : 0;

        private static bool TryParseHand(string wire, out RpsHand hand)
        {
            switch (wire)
            {
                case RpsHands.Rock: hand = RpsHand.Rock; return true;
                case RpsHands.Paper: hand = RpsHand.Paper; return true;
                case RpsHands.Scissors: hand = RpsHand.Scissors; return true;
                default: hand = default; return false;
            }
        }

        private static string ToWire(RpsHand hand) =>
            hand == RpsHand.Rock ? RpsHands.Rock : hand == RpsHand.Paper ? RpsHands.Paper : RpsHands.Scissors;

        private void TickPlacement(float deltaSeconds)
        {
            // Same budget as a turn; out of time forfeits the bonus stone rather than stalling the match.
            if (Room.TurnSeconds <= 0) return;
            _placementElapsed += deltaSeconds;
            if (_placementElapsed < Room.TurnSeconds) return;
            _state.SkipPlacement(out var outcome);
            BroadcastBoard();
            BroadcastOutcome(outcome);
        }

        public void PlaceStone(string playerId, PlaceStoneMsg msg)
        {
            int index = IndexOf(playerId);
            if (index < 0)
            {
                SendError(playerId, ErrorCodes.UnknownPlayer, "Join the room first.");
                return;
            }
            var result = _state.PlaceStone(index, new Vector2(msg.x, msg.y), out var outcome);
            if (result != CommandResult.Ok)
            {
                SendRejection(playerId, result);
                return;
            }
            BroadcastTriggers();
            BroadcastBoard();
            BroadcastOutcome(outcome);
        }

        private TurnResultMsg NewTurnResult()
        {
            var result = new TurnResultMsg();
            result.stones.AddRange(_state.Stones.Select(ToDto));
            FillCharges(result.charges);
            for (int i = 0; i < _players.Count && i < _state.RoundRanks.Count; i++)
            {
                if (_state.RoundRanks[i] > 0) result.ranks[_players[i].Id] = _state.RoundRanks[i];
            }
            return result;
        }

        /// <summary>A TURN_RESULT outside a commit: the board changed by rule (a placed stone), nothing moved or fell.</summary>
        private void BroadcastBoard()
        {
            var result = NewTurnResult();
            Broadcast(result);
        }

        private void TickTurn(float deltaSeconds)
        {
            // Only aiming is timed; a shot already rolling always gets to finish.
            if (Room.TurnSeconds <= 0) return;
            _turnElapsed += deltaSeconds;
            if (_turnElapsed < Room.TurnSeconds) return;
            PassTurn();
        }

        /// <summary>The aiming player's turn ends without a shot (out of time, or nothing left to shoot).</summary>
        private void PassTurn()
        {
            _state.SkipTurn(out var outcome);
            AnnouncePass(outcome);
        }

        private void AnnouncePass(TurnOutcome outcome)
        {
            // A passed turn is still a turn end: a corner win can end the round here.
            BroadcastTriggers();
            // The next turn's start can bring a stone back (돌바오) even though nothing was shot.
            if (_state.LastTriggers.Any(t => !t.Failed)) BroadcastBoard();
            BroadcastOutcome(outcome);
        }

        private void TickSelection(float deltaSeconds)
        {
            if (Room.PickSeconds <= 0) return;
            _selectionElapsed += deltaSeconds;
            if (_selectionElapsed < Room.PickSeconds) return;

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
                relay.hits.AddRange(msg.hits);
                relay.beams.AddRange(msg.beams);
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

            // 늦게 내는 권리: a reserving turn's shot is stored and the turn ends; nothing moves now.
            if (_state.IsReserving)
            {
                var reserved = _state.ReserveShot(index, msg.stoneId, new Vector2(msg.dirX, msg.dirY), msg.power, out var outcome);
                if (reserved != CommandResult.Ok) SendRejection(playerId, reserved);
                else AnnouncePass(outcome);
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

            var point = msg.targetX.HasValue && msg.targetY.HasValue ? new Vector2(msg.targetX.Value, msg.targetY.Value) : (Vector2?)null;
            var second = msg.targetX2.HasValue && msg.targetY2.HasValue ? new Vector2(msg.targetX2.Value, msg.targetY2.Value) : (Vector2?)null;
            var result = _state.UseAugment(index, msg.augmentId, msg.targetStoneId, point, msg.borrowAugmentId, second);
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
                targetX = point?.X,
                targetY = point?.Y,
                targetX2 = second?.X,
                targetY2 = second?.Y,
                borrowAugmentId = msg.borrowAugmentId,
                chargesLeft = _state.GetLoadout(index).Find(msg.augmentId).ChargesLeft,
            });
            // Freezing your own last stone leaves nothing to shoot; don't wait out the timer (or forever).
            // 늦게 내는 권리 gives the turn away on purpose.
            if (_state.Phase == MatchPhase.Aim && (!_state.CurrentPlayerCanShoot || _state.DeferredThisTurn)) PassTurn();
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

            var contacts = new List<StoneContact>(msg.contacts.Count);
            foreach (var contact in msg.contacts) contacts.Add(new StoneContact(contact.a, contact.b));

            TurnEndUse? turnEndUse = null;
            if (msg.turnEndAugment != null)
            {
                var use = msg.turnEndAugment;
                turnEndUse = new TurnEndUse(use.augmentId, use.targetStoneId, new Vector2(use.targetX, use.targetY));
            }
            var result = _state.CommitTurn(index, stones, msg.outStoneIds, chargeUses, contacts, turnEndUse,
                (IReadOnlyCollection<int>)msg.revealedStoneIds ?? Array.Empty<int>(), out var outcome);
            if (result != CommandResult.Ok)
            {
                SendRejection(playerId, result);
                return;
            }

            // NETWORK.md: a turn-end active is announced before the TURN_RESULT that carries the moved stone.
            var move = _state.LastTurnEndMove;
            if (move != null)
            {
                Broadcast(new AugmentUsedMsg
                {
                    playerId = playerId,
                    augmentId = move.AugmentId,
                    targetStoneId = move.StoneId,
                    targetX = move.To.X,
                    targetY = move.To.Y,
                    ghostX = move.From.X,
                    ghostY = move.From.Y,
                    chargesLeft = move.ChargesLeft,
                });
            }
            else if (msg.turnEndAugment != null)
                Send(playerId, new AugmentRejectedMsg { augmentId = msg.turnEndAugment.augmentId, reason = ToErrorCode(_state.LastTurnEndResult) });

            var turnResult = NewTurnResult();
            turnResult.outStoneIds.AddRange(msg.outStoneIds);
            // Triggers first: effects (the rewind's breaking screen) need the board as it was before this result.
            BroadcastTriggers();
            Broadcast(turnResult);
            BroadcastOutcome(outcome);
        }

        private void BroadcastTriggers()
        {
            foreach (var trigger in _state.LastTriggers)
                Broadcast(new AugmentTriggeredMsg { playerId = _players[trigger.Player].Id, augmentId = trigger.AugmentId, failed = trigger.Failed });
        }

        private void BroadcastOutcome(TurnOutcome outcome)
        {
            switch (outcome)
            {
                case TurnOutcome.NextTurn:
                    BroadcastTurnStart();
                    break;
                case TurnOutcome.ReservedShot:
                    var shot = _state.ReplayingShot.Value;
                    Broadcast(new ReservedShotMsg
                    {
                        playerId = _players[shot.Player].Id, stoneId = shot.StoneId,
                        dirX = shot.Direction.X, dirY = shot.Direction.Y, power = shot.Power,
                    });
                    break;
                case TurnOutcome.StandoffVote:
                    _standoffElapsed = 0f;
                    BroadcastStandoff(StandoffStages.Vote, _state.StandoffPlayers);
                    break;
                case TurnOutcome.Rps:
                    _standoffElapsed = 0f;
                    BroadcastStandoff(StandoffStages.Rps, _state.StandoffPlayers);
                    break;
                case TurnOutcome.AwaitingPlacement:
                    _placementElapsed = 0f;
                    Broadcast(new PlacementStartMsg { playerId = _players[_state.Placer].Id, deadlineMs = Room.TurnSeconds * 1000 });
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
                deadlineMs = Room.PickSeconds > 0 ? (int)((Room.PickSeconds - _selectionElapsed) * 1000f) : 0,
            };
            msg.options.AddRange(offer.Options);
            Send(_players[index].Id, msg);
        }

        private void BroadcastRoomState()
        {
            var msg = new RoomStateMsg { hostId = HostId, inLobby = _state.Phase == MatchPhase.Lobby };
            foreach (var p in _players) msg.players.Add(new PlayerDto { playerId = p.Id, nickname = p.Nickname, ready = p.Ready });
            msg.settings.turnSeconds = Room.TurnSeconds;
            msg.settings.pickSeconds = Room.PickSeconds;
            msg.settings.disabledAugments.AddRange(Room.DisabledAugments);
            msg.settings.hideAugments = Room.HideAugments;
            msg.settings.boardSize = Room.BoardSize;
            msg.settings.targetScore = Room.TargetScore;
            Broadcast(msg);
        }

        private void BroadcastRoundStart()
        {
            var msg = new RoundStartMsg { round = _state.Round, boardHalfSize = _state.Settings.BoardHalfSize };
            msg.stones.AddRange(_state.Stones.Select(ToDto));
            FillCharges(msg.charges);
            Broadcast(msg);
            BroadcastTurnStart();
        }

        private void BroadcastTurnStart()
        {
            _turnElapsed = 0f;
            var msg = new TurnStartMsg
            {
                playerId = _players[_state.CurrentPlayer].Id,
                turn = _state.Turn,
                deadlineMs = Room.TurnSeconds * 1000,
            };
            foreach (int skipped in _state.SkippedPlayers) msg.skippedPlayerIds.Add(_players[skipped].Id);
            for (int i = 0; i < _players.Count && i < _state.Settings.PlayerCount; i++)
            {
                if (_state.PassivesOff(i)) msg.passivesOff.Add(_players[i].Id);
                foreach (var instance in _state.GetLoadout(i).Items)
                {
                    if (instance.Stacks > 0)
                        msg.stacks.Add(new StackDto { playerId = _players[i].Id, augmentId = instance.Def.Id, count = instance.Stacks });
                }
            }
            msg.reserving = _state.IsReserving;
            msg.standoffTurnsLeft = _state.StandoffTurnsLeft;
            foreach (var shot in _state.ReservedShotsToShow)
            {
                msg.reservedShots.Add(new ReservedShotDto
                {
                    playerId = _players[shot.Player].Id, stoneId = shot.StoneId,
                    dirX = shot.Direction.X, dirY = shot.Direction.Y, power = shot.Power,
                });
            }
            foreach (var zone in _state.Zones)
            {
                msg.zones.Add(new ZoneDto
                {
                    playerId = _players[zone.Owner].Id, augmentId = zone.AugmentId,
                    x = zone.Center.X, y = zone.Center.Y, radius = zone.Radius,
                });
            }
            foreach (var portal in _state.Portals)
            {
                msg.portals.Add(new PortalDto
                {
                    playerId = _players[portal.Owner].Id, augmentId = portal.AugmentId,
                    ax = portal.A.X, ay = portal.A.Y, bx = portal.B.X, by = portal.B.Y, radius = portal.Radius,
                });
            }
            Broadcast(msg);
        }

        private void BroadcastRoundEnd()
        {
            var msg = new RoundEndMsg
            {
                winnerId = _state.RoundWinner == MatchState.NoPlayer ? null : _players[_state.RoundWinner].Id,
            };
            FillScore(msg.score);
            for (int i = 0; i < _players.Count; i++)
            {
                if (_state.RoundRanks[i] > 0) msg.ranks[_players[i].Id] = _state.RoundRanks[i];
                msg.points[_players[i].Id] = _state.RoundPoints[i];
            }
            foreach (var reason in _state.RoundDecidedBy)
                msg.decidedBy.Add(new AugmentReasonDto { playerId = _players[reason.Player].Id, augmentId = reason.AugmentId, failed = reason.Failed });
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
                case CommandResult.InvalidPlacement: return "Outside the board or touching another stone.";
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
                case CommandResult.InvalidPlacement: return ErrorCodes.InvalidPlacement;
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

        private string HostId => _players.Count > 0 ? _players[0].Id : null;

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
                level = s.Level,
                absorbed = s.Absorbs,
            };
            foreach (var effect in s.Effects) dto.effects.Add(new StoneEffectDto { id = effect.Id, untilTurn = effect.UntilTurn });
            return dto;
        }

        // Owner, radius, and effects from clients are ignored by MatchState; only id and motion matter.
        private static StoneData FromDto(StoneDto d) =>
            new StoneData(d.id, MatchState.NoPlayer, new Vector2(d.x, d.y), new Vector2(d.vx, d.vy), d.radius);
    }
}
