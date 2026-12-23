using System;
using System.Collections.Generic;
using Alkkagi.Core;
using Alkkagi.Core.Augments;
using Alkkagi.Gameplay.Augments;
using Alkkagi.Gameplay.Config;
using Alkkagi.Net;
using UnityEngine;

namespace Alkkagi.Gameplay
{
    public enum MatchView
    {
        Connecting,
        Lobby,
        AugmentSelect,
        Aiming,
        Simulating,
        WaitingForResult,
        /// <summary>진.보 paid off: the shooter is choosing where their bonus stone goes.</summary>
        Placing,
        RoundOver,
        MatchOver,
        /// <summary>The other side of an online match is gone; nothing more will happen.</summary>
        ConnectionLost,
    }

    /// <summary>
    /// Client side of a match: turns authority messages into board state and local actions into
    /// requests. Knows only IGameNetwork, never a concrete transport (CLAUDE.md rule 5).
    /// </summary>
    public sealed class MatchController : MonoBehaviour
    {
        [SerializeField] private Board _board;
        [SerializeField] private ShootController _shooter;
        [SerializeField] private GameConfig _gameConfig;

        private readonly List<string> _playerIds = new List<string>();
        private readonly List<StoneData> _liveBuffer = new List<StoneData>();
        private readonly List<int> _outBuffer = new List<int>();
        private readonly HashSet<string> _botPlayerIds = new HashSet<string>();
        private readonly Dictionary<string, string> _labels = new Dictionary<string, string>();
        private readonly Dictionary<string, string> _nicknames = new Dictionary<string, string>();
        private readonly List<PlayerDto> _roomPlayers = new List<PlayerDto>();
        // Open offers this client can see, keyed by player id. Same device sees everyone's.
        private readonly Dictionary<string, AugmentOfferMsg> _offers = new Dictionary<string, AugmentOfferMsg>();
        private IGameNetwork _net;
        private AugmentRuntime _augments;
        private int _lastSeq;
        private int _snapshotTick;
        private int _lastRemoteTick;
        private float _snapshotTimer;
        // Hits simulated since the last snapshot, sent along so watchers get the same impact feedback.
        private readonly List<HitDto> _pendingHits = new List<HitDto>();
        private readonly List<FiredBeam> _beamBuffer = new List<FiredBeam>();
        // Every touching pair of this shot, first touch order, for TURN_COMMIT.contacts.
        private readonly List<ContactDto> _turnContacts = new List<ContactDto>();
        private readonly HashSet<(int, int)> _turnContactPairs = new HashSet<(int, int)>();
        // Time.time when the current turn's shot window closes, or a negative value for no limit.
        private float _turnDeadlineAt = -1f;
        // 늦게 내는 권리: a reserved shot was sent and its answer (the next TURN_START, or a refusal) is pending.
        private bool _reserveSent;
        // Our SHOOT has gone out but no TURN_RESULT confirmed it yet.
        private bool _shotUnconfirmed;
        // Last authority-confirmed board, to undo a local shot the authority never accepted.
        private readonly List<StoneData> _confirmedStones = new List<StoneData>();

        public event Action StateChanged;
        /// <summary>The authority refused a request of ours; the argument is an ErrorCodes value.</summary>
        public event Action<string> RequestRefused;
        /// <summary>Player-facing notice text, e.g. a refused augment use or a turn passed for having nothing to shoot.</summary>
        public event Action<string> Notice;

        public MatchView View { get; private set; } = MatchView.Connecting;
        public int Round { get; private set; }
        public int CurrentPlayer { get; private set; } = MatchState.NoPlayer;
        /// <summary>Last round winner index, or NoPlayer for a draw.</summary>
        public int RoundWinner { get; private set; } = MatchState.NoPlayer;
        public int MatchWinner { get; private set; } = MatchState.NoPlayer;
        public IReadOnlyDictionary<string, int> Score { get; private set; } = new Dictionary<string, int>();
        /// <summary>Last round's placing (1 = first) and rank points per player id; empty after a draw.</summary>
        public IReadOnlyDictionary<string, int> RoundRanks { get; private set; } = new Dictionary<string, int>();
        public IReadOnlyDictionary<string, int> RoundPoints { get; private set; } = new Dictionary<string, int>();
        public IReadOnlyList<string> PlayerIds => _playerIds;
        public AugmentRuntime Augments => _augments;
        /// <summary>Active augment waiting for the player to click a target stone, or null.</summary>
        public ActiveAugment Targeting { get; private set; }
        /// <summary>메테오 잼: the stone picked to launch, while its landing spot is still being picked.</summary>
        public Stone LaunchStone { get; private set; }
        /// <summary>포탈: the first portal end picked while targeting, or null before it.</summary>
        public Vector2? PortalFirst { get; private set; }
        /// <summary>미스디렉션 reserved this turn: once the stones stop, the player picks a stone and a spot.</summary>
        public ActiveAugment TurnEndArmed { get; private set; }
        /// <summary>The stones stopped and the reserved turn-end augment is being aimed; the commit waits for it.</summary>
        public bool PickingTurnEnd { get; private set; }
        private float _turnEndDeadlineAt;
        /// <summary>대화가 된다 pressed: waiting for the player to pick which opponent active to borrow, or null.</summary>
        public ActiveAugment Borrowing { get; private set; }
        // The borrowing augment behind the current Targeting (the target click then sends both), or null.
        private ActiveAugment _borrowVia;
        /// <summary>Who is placing a bonus stone (MatchView.Placing), else MatchState.NoPlayer.</summary>
        public int Placer { get; private set; } = MatchState.NoPlayer;
        public bool IsLocalPlacing => View == MatchView.Placing && IsLocalPlayer(Placer);

        /// <summary>Hidden-augment rooms: this seat's augments are not shown on this device.</summary>
        public bool HidesAugmentsOf(int seat) => RoomSettings.HideAugments && !IsLocalPlayer(seat);

        /// <summary>The seat's passives are switched off right now (샷이 맛있어야지).</summary>
        public bool PassivesOff(int seat) => _augments != null && _augments.PassivesOff(seat);

        /// <summary>An augment that decided the last round, for the result card.</summary>
        public readonly struct RoundReason
        {
            public int Player { get; }
            public Augment Augment { get; }
            public bool Failed { get; }

            public RoundReason(int player, Augment augment, bool failed)
            {
                Player = player;
                Augment = augment;
                Failed = failed;
            }
        }

        private readonly List<RoundReason> _roundReasons = new List<RoundReason>();
        public IReadOnlyList<RoundReason> RoundReasons => _roundReasons;
        /// <summary>늦게 내는 권리: this turn's shot is stored, not played; actives are off.</summary>
        public bool IsReserving { get; private set; }
        /// <summary>늦게 내는 권리: the shot rolling now is a stored one being played (RESERVED_SHOT).</summary>
        public bool IsReplaying { get; private set; }
        /// <summary>Waiting room: everyone in the room with their ready flags, in seat order.</summary>
        public IReadOnlyList<PlayerDto> RoomPlayers => _roomPlayers;
        public string HostId { get; private set; }
        public RoomSettings RoomSettings { get; private set; } = RoomSettings.NoLimits;

        /// <summary>Points that win this match: the room's target, or automatic for this many players.</summary>
        public int PointsToWin => RoomSettings.TargetScore > 0
            ? RoomSettings.TargetScore
            : MatchSettings.AutoPointsToWin(_gameConfig.RoundsToWin, Math.Max(MatchSettings.MinPlayerCount, _playerIds.Count));

        /// <summary>This round's placing for a seat once it is decided (3+ players), else 0.</summary>
        public int PlacingOf(int seat) =>
            seat >= 0 && seat < _playerIds.Count && RoundRanks.TryGetValue(_playerIds[seat], out int rank) ? rank : 0;
        public bool IsLocalHost => HostId != null && _net != null && Contains(_net.LocalPlayerIds, HostId);
        public bool IsLocalReady => _roomPlayers.Exists(p => p.ready && _net != null && Contains(_net.LocalPlayerIds, p.playerId));
        /// <summary>The room is full and everyone but the host is ready, so the host may start.</summary>
        public bool CanHostStart =>
            _roomPlayers.Count >= MatchSettings.MinPlayerCount && _roomPlayers.TrueForAll(p => p.playerId == HostId || p.ready);

        /// <summary>Seconds left to shoot this turn, or -1 when the turn has no time limit.</summary>
        public float TurnSecondsLeft => _turnDeadlineAt < 0f ? -1f : Mathf.Max(0f, _turnDeadlineAt - Time.time);

        private bool TurnTimeUp => _turnDeadlineAt >= 0f && Time.time >= _turnDeadlineAt;

        /// <summary>The open end-match vote, or null. Online only.</summary>
        public EndVoteStateMsg EndVote { get; private set; }
        /// <summary>Seconds left on the open vote, or -1 with no vote open.</summary>
        public float EndVoteSecondsLeft => EndVote == null ? -1f : Mathf.Max(0f, _endVoteDeadlineAt - Time.time);
        private float _endVoteDeadlineAt;

        /// <summary>Raised when a vote closes, with its EndVoteOutcomes value.</summary>
        public event Action<string> EndVoteClosed;

        /// <summary>가위바위보 결판: the open vote or throw (stage VOTE / RPS), or null.</summary>
        public StandoffStateMsg Standoff { get; private set; }
        /// <summary>Seconds left to answer or pick, or -1 with nothing open or no limit.</summary>
        public float StandoffSecondsLeft => Standoff == null || _standoffDeadlineAt < 0f ? -1f : Mathf.Max(0f, _standoffDeadlineAt - Time.time);
        private float _standoffDeadlineAt = -1f;
        /// <summary>Turns left before the 가위바위보 vote opens, or -1 when the last two aren't on one stone each.</summary>
        public int StandoffTurnsLeft { get; private set; } = -1;
        /// <summary>Every STANDOFF_STATE, open or closed (DECLINED / DECIDED), after Standoff is updated.</summary>
        public event Action<StandoffStateMsg> StandoffChanged;

        /// <summary>
        /// The seat on this device that should answer or pick now, or -1. Same device: the first of the two who
        /// hasn't yet (the network attributes the next answer the same way); online: this player, if still owing.
        /// </summary>
        public int StandoffActingSeat
        {
            get
            {
                if (Standoff == null) return -1;
                foreach (var id in Standoff.playerIds)
                {
                    if (Standoff.answered.Contains(id)) continue;
                    int seat = _playerIds.IndexOf(id);
                    if (seat >= 0 && IsLocalPlayer(seat) && !IsBot(seat)) return seat;
                }
                return -1;
            }
        }

        public void VoteStandoff(bool agree) => _net.SendStandoffVote(agree);
        /// <summary>One of RpsHands.</summary>
        public void PickHand(string hand) => _net.SendRpsPick(hand);

        /// <summary>Why the match stopped, when View is ConnectionLost.</summary>
        public string ConnectionLostReason { get; private set; }

        public bool IsLocalTurn => IsLocalPlayer(CurrentPlayer);
        public bool IsBotTurn => CurrentPlayer >= 0 && IsBot(CurrentPlayer);
        /// <summary>A person on this device should act now (not a bot, not a remote player).</summary>
        public bool IsHumanTurn => IsLocalTurn && !IsBotTurn;

        public bool IsBot(int playerIndex) =>
            playerIndex >= 0 && playerIndex < _playerIds.Count && _botPlayerIds.Contains(_playerIds[playerIndex]);

        /// <summary>
        /// Seat whose offer this client should show or answer next: the first seat with an open offer
        /// (same as LocalHotseatNetwork's pick attribution), or NoPlayer.
        /// </summary>
        public int PendingPicker
        {
            get
            {
                for (int i = 0; i < _playerIds.Count; i++)
                {
                    if (_offers.ContainsKey(_playerIds[i])) return i;
                }
                return MatchState.NoPlayer;
            }
        }

        public AugmentOfferMsg OfferFor(int playerIndex) =>
            playerIndex >= 0 && playerIndex < _playerIds.Count && _offers.TryGetValue(_playerIds[playerIndex], out var offer) ? offer : null;

        /// <summary>Players driven by a bot on this device; human input is blocked on their turns.</summary>
        public void SetBotPlayers(IEnumerable<string> playerIds)
        {
            _botPlayerIds.Clear();
            foreach (var id in playerIds) _botPlayerIds.Add(id);
        }

        /// <summary>Display names that override nicknames, e.g. "나" / "봇" against a bot.</summary>
        public void SetPlayerLabel(string playerId, string label) => _labels[playerId] = label;

        /// <summary>Override label, else the nickname from ROOM_STATE, else "P1"...</summary>
        public string GetPlayerLabel(int playerIndex)
        {
            if (playerIndex < 0 || playerIndex >= _playerIds.Count) return string.Empty;
            string id = _playerIds[playerIndex];
            if (_labels.TryGetValue(id, out var label)) return label;
            return _nicknames.TryGetValue(id, out var nickname) && !string.IsNullOrEmpty(nickname) ? nickname : $"P{playerIndex + 1}";
        }

        /// <summary>This client plays that seat (online: just one seat; same device: all of them).</summary>
        public bool IsLocalPlayer(int playerIndex) =>
            _net != null && playerIndex >= 0 && playerIndex < _playerIds.Count && Contains(_net.LocalPlayerIds, _playerIds[playerIndex]);

        /// <summary>The one seat this screen plays (online), shown at the bottom; NoViewSeat on a shared screen.</summary>
        public int ViewSeat
        {
            get
            {
                int seat = BoardView.NoViewSeat;
                for (int i = 0; i < _playerIds.Count; i++)
                {
                    if (!IsLocalPlayer(i)) continue;
                    if (seat != BoardView.NoViewSeat) return BoardView.NoViewSeat;
                    seat = i;
                }
                return seat;
            }
        }

        /// <summary>Called once by the bootstrap before Start. Pass a library to play with augments.</summary>
        public void Bind(IGameNetwork net, AugmentLibrary augmentLibrary = null)
        {
            _net = net;
            if (augmentLibrary != null)
            {
                _augments = new AugmentRuntime(augmentLibrary, _board, MatchSettings.MaxPlayerCount);
                _board.StatsProvider = (stone, baseline) => _augments.StatsFor(stone.Owner, baseline, stone.Level, stone.Absorbs);
                _board.AuraProvider = _augments.AuraFor;
                _board.OutRescue = _augments.TryRescue;
                _augments.IsLocalPlayer = IsLocalPlayer;
            }

            _net.OnRoomState += HandleRoomState;
            _net.OnAugmentOffer += HandleAugmentOffer;
            _net.OnAugmentPicked += HandleAugmentPicked;
            _net.OnRoundStart += HandleRoundStart;
            _net.OnTurnStart += HandleTurnStart;
            _net.OnAugmentUsed += HandleAugmentUsed;
            _net.OnAugmentTriggered += HandleAugmentTriggered;
            _net.OnPlacementStart += HandlePlacementStart;
            _net.OnReservedShot += HandleReservedShot;
            _net.OnAugmentRejected += HandleAugmentRejected;
            _net.OnTurnResult += HandleTurnResult;
            _net.OnRoundEnd += HandleRoundEnd;
            _net.OnMatchEnd += HandleMatchEnd;
            _net.OnError += HandleError;
            _net.OnSnapshot += HandleSnapshot;
            _net.OnConnectionLost += HandleConnectionLost;
            _net.OnEndVote += HandleEndVote;
            _net.OnEmote += HandleEmote;
            _net.OnStandoff += HandleStandoff;
        }

        /// <summary>Lobby: start. Round over: next round. Match over: rematch.</summary>
        public void Ready() => _net.SendReady();

        /// <summary>Someone sent an emote: their seat and the EmoteIds value.</summary>
        public event Action<int, string> EmoteReceived;

        /// <summary>Online only; everyone sees it by this player's panel once the host echoes it.</summary>
        public void SendEmote(string emoteId) => _net.SendEmote(emoteId);

        /// <summary>Propose ending the match, or answer the open vote.</summary>
        public void VoteEndMatch(bool agree) => _net.SendEndVote(agree);

        /// <summary>This device's player has already answered the open vote (or proposed it).</summary>
        public bool HasVotedOnEnd =>
            EndVote != null && _net != null && EndVote.agreed.Exists(id => Contains(_net.LocalPlayerIds, id));

        /// <summary>Waiting room: toggle this player's ready flag.</summary>
        public void SetReady(bool ready) => _net.SendReady(ready);

        /// <summary>Waiting room, host only.</summary>
        public void StartMatch() => _net.SendStartMatch();

        /// <summary>Waiting room, host only. Sends the whole settings set.</summary>
        public void ChangeRoomSettings(RoomSettings settings)
        {
            var msg = new RoomSettingsMsg { turnSeconds = settings.TurnSeconds, pickSeconds = settings.PickSeconds, hideAugments = settings.HideAugments, boardSize = settings.BoardSize, targetScore = settings.TargetScore };
            msg.disabledAugments.AddRange(settings.DisabledAugments);
            _net.SendRoomSettings(msg);
        }

        public void PickAugment(string augmentId) => _net.SendPickAugment(augmentId);

        public void RerollAugment() => _net.SendReroll();

        /// <summary>True when the current human player may press this active augment right now.</summary>
        public bool CanUseNow(ActiveAugment augment)
        {
            // Pressing a reserved one again takes the reservation back.
            if (augment.UsedAtTurnEnd && TurnEndArmed == augment) return !PickingTurnEnd;
            if (_augments == null || !IsHumanTurn || Targeting != null || Borrowing != null) return false;
            if (!_augments.HasCharge(CurrentPlayer, augment.Id)) return false;
            // A borrowing augment has no window of its own: it is usable whenever something borrowable is.
            if (augment.BorrowsActive) return BorrowOptions().Count > 0;
            return InWindow(augment.Window);
        }

        private bool InWindow(AugmentWindow window) =>
            (window == AugmentWindow.Aim && View == MatchView.Aiming && !TurnTimeUp && !IsReserving)
            || (window == AugmentWindow.Simulating && View == MatchView.Simulating)
            // Reserved any time during the own turn, then used when the stones stop.
            || (window == AugmentWindow.TurnEnd && IsLocalTurn && !PickingTurnEnd && !IsReserving
                && ((View == MatchView.Aiming && !TurnTimeUp) || View == MatchView.Simulating));

        /// <summary>
        /// 대화가 된다: opponents' actives the current player could borrow right now (usable in this window), one per
        /// kind. Shown even in hidden-augment rooms: borrowing means looking at what they have.
        /// </summary>
        public List<ActiveAugment> BorrowOptions()
        {
            var options = new List<ActiveAugment>();
            if (_augments == null || CurrentPlayer < 0) return options;
            for (int seat = 0; seat < _playerIds.Count; seat++)
            {
                if (seat == CurrentPlayer) continue;
                foreach (var augment in _augments.Owned(seat))
                {
                    if (augment is ActiveAugment active && active.Borrowable && InWindow(active.Window) && !options.Contains(active))
                        options.Add(active);
                }
            }
            return options;
        }

        /// <summary>Use now, or start picking a target first if the augment needs one.</summary>
        public void UseAugment(ActiveAugment augment)
        {
            if (!CanUseNow(augment)) return;
            if (augment.UsedAtTurnEnd)
            {
                TurnEndArmed = TurnEndArmed == augment ? null : augment;
                StateChanged?.Invoke();
                return;
            }
            if (augment.BorrowsActive)
            {
                Borrowing = augment;
                StateChanged?.Invoke();
                return;
            }
            if (augment.NeedsTarget)
            {
                SetTargeting(augment);
                StateChanged?.Invoke();
                return;
            }
            _net.SendUseAugment(new UseAugmentMsg { augmentId = augment.Id });
        }

        /// <summary>The opponent active picked while borrowing: use it now, or pick its target first.</summary>
        public void Borrow(ActiveAugment borrowed)
        {
            var via = Borrowing;
            if (via == null || !BorrowOptions().Contains(borrowed)) return;
            Borrowing = null;
            if (borrowed.NeedsTarget)
            {
                SetTargeting(borrowed);
                _borrowVia = via;
            }
            else _net.SendUseAugment(new UseAugmentMsg { augmentId = via.Id, borrowAugmentId = borrowed.Id });
            StateChanged?.Invoke();
        }

        /// <summary>The request for the augment waiting for a target, borrowed or not.</summary>
        private UseAugmentMsg TargetedUse() => _borrowVia != null
            ? new UseAugmentMsg { augmentId = _borrowVia.Id, borrowAugmentId = Targeting.Id }
            : new UseAugmentMsg { augmentId = Targeting.Id };

        public void CancelTargeting()
        {
            if (Targeting == null && Borrowing == null) return;
            Borrowing = null;
            SetTargeting(null);
            // Backing out of the turn-end pick ends the turn without it.
            if (PickingTurnEnd) FinishTurnEnd(null);
            StateChanged?.Invoke();
        }

        private void Awake()
        {
            _shooter.SelectionFilter = CanSelect;
            _shooter.StoneClickInterceptor = InterceptTargetClick;
            _shooter.BoardClickInterceptor = InterceptPlacementClick;
            _shooter.PointerHover = ShowPlacementPreview;
            _shooter.ShotOverride = ReplaceShot;
        }

        private bool ReplaceShot(Stone stone, Shot shot) =>
            // A reserving turn's release only stores the shot: the stone stays put.
            (IsReserving && View == MatchView.Aiming && IsLocalTurn)
            || (_augments != null && View == MatchView.Aiming && IsLocalTurn && _augments.TryReplaceShot(CurrentPlayer, stone, shot));

        private void OnEnable()
        {
            GameEvents.OnShoot += HandleLocalShot;
            GameEvents.OnSettled += HandleSettled;
            GameEvents.OnCollision += HandleCollision;
        }

        private void OnDisable()
        {
            GameEvents.OnShoot -= HandleLocalShot;
            GameEvents.OnSettled -= HandleSettled;
            GameEvents.OnCollision -= HandleCollision;
        }

        private void OnDestroy()
        {
            if (_net == null) return;
            _net.OnRoomState -= HandleRoomState;
            _net.OnAugmentOffer -= HandleAugmentOffer;
            _net.OnAugmentPicked -= HandleAugmentPicked;
            _net.OnRoundStart -= HandleRoundStart;
            _net.OnTurnStart -= HandleTurnStart;
            _net.OnAugmentUsed -= HandleAugmentUsed;
            _net.OnAugmentTriggered -= HandleAugmentTriggered;
            _net.OnPlacementStart -= HandlePlacementStart;
            _net.OnReservedShot -= HandleReservedShot;
            _net.OnAugmentRejected -= HandleAugmentRejected;
            _net.OnTurnResult -= HandleTurnResult;
            _net.OnRoundEnd -= HandleRoundEnd;
            _net.OnMatchEnd -= HandleMatchEnd;
            _net.OnError -= HandleError;
            _net.OnSnapshot -= HandleSnapshot;
            _net.OnConnectionLost -= HandleConnectionLost;
            _net.OnEndVote -= HandleEndVote;
            _net.OnStandoff -= HandleStandoff;
            _net.OnEmote -= HandleEmote;
        }

        private void Update()
        {
            if (View != MatchView.Simulating || !IsLocalTurn) return;
            if (PickingTurnEnd)
            {
                // The stones are at rest: nothing to stream. Out of time, the turn ends without the augment.
                if (Time.time >= _turnEndDeadlineAt)
                {
                    SetTargeting(null);
                    FinishTurnEnd(null);
                    StateChanged?.Invoke();
                }
                return;
            }
            // The shooter streams its simulation so the other side can watch it (NETWORK.md SNAPSHOT).
            _snapshotTimer += Time.deltaTime;
            if (_snapshotTimer < _gameConfig.SnapshotInterval) return;
            _snapshotTimer = 0f;
            SendSnapshot();
        }

        private void SendSnapshot()
        {
            _board.CollectTurnState(_liveBuffer, _outBuffer);
            var msg = new SnapshotMsg { tick = ++_snapshotTick };
            foreach (var s in _liveBuffer) msg.stones.Add(ToDto(s));
            msg.hits.AddRange(_pendingHits);
            _pendingHits.Clear();
            if (_augments != null)
            {
                _beamBuffer.Clear();
                _augments.TakePendingBeams(_beamBuffer);
                foreach (var beam in _beamBuffer)
                    msg.beams.Add(new BeamDto { augmentId = beam.AugmentId, x1 = beam.From.x, y1 = beam.From.y, x2 = beam.To.x, y2 = beam.To.y, hit = beam.Hit });
            }
            _net.SendSnapshot(msg);
        }

        private bool CanSelect(Stone stone) =>
            View == MatchView.Aiming && IsHumanTurn && !TurnTimeUp && Targeting == null && Borrowing == null && stone.Owner == CurrentPlayer && !stone.IsFrozen;

        private bool InterceptPlacementClick(Vector2 world)
        {
            if (Targeting != null && Targeting.Target == AugmentTarget.OwnStoneAndPoint)
            {
                // A press on a stone that may be picked goes on to the stone click (first pick, or switching).
                var pressed = Physics2D.OverlapPoint(world);
                if (pressed != null && pressed.TryGetComponent(out Stone under) && IsValidTarget(under)) return false;
                // Until a stone is picked, a click on the empty board does nothing (targeting stays open).
                if (LaunchStone == null) return true;
                if (CanLand(world) && PickingTurnEnd)
                {
                    var turnEnd = new TurnEndAugmentDto
                    {
                        augmentId = Targeting.Id, targetStoneId = LaunchStone.Id, targetX = world.x, targetY = world.y,
                    };
                    SetTargeting(null);
                    FinishTurnEnd(turnEnd);
                    StateChanged?.Invoke();
                }
                else if (CanLand(world))
                {
                    var use = TargetedUse();
                    use.targetStoneId = LaunchStone.Id;
                    use.targetX = world.x;
                    use.targetY = world.y;
                    _net.SendUseAugment(use);
                    SetTargeting(null);
                    StateChanged?.Invoke();
                }
                else Notice?.Invoke(PickingTurnEnd ? "거기로는 옮길 수 없어요" : "거기에는 내려찍을 수 없어요");
                return true;
            }
            if (Targeting != null && Targeting.Target == AugmentTarget.TwoPoints)
            {
                // First click picks one end, the second the other; clicks off the board keep targeting open.
                if (!_board.IsInside(world)) return true;
                if (!CanPlacePortal(world))
                {
                    Notice?.Invoke("거기에는 포탈을 놓을 수 없어요");
                    return true;
                }
                if (PortalFirst == null)
                {
                    PortalFirst = world;
                    StateChanged?.Invoke();
                    return true;
                }
                var use = TargetedUse();
                use.targetX = PortalFirst.Value.x;
                use.targetY = PortalFirst.Value.y;
                use.targetX2 = world.x;
                use.targetY2 = world.y;
                _net.SendUseAugment(use);
                SetTargeting(null);
                StateChanged?.Invoke();
                return true;
            }
            if (Targeting != null && Targeting.Target == AugmentTarget.Point)
            {
                // Clicks anywhere off the board keep targeting open, like a click on a stone that can't be picked.
                if (_board.IsInside(world))
                {
                    var use = TargetedUse();
                    use.targetX = world.x;
                    use.targetY = world.y;
                    _net.SendUseAugment(use);
                    SetTargeting(null);
                    StateChanged?.Invoke();
                }
                return true;
            }
            if (!IsLocalPlacing) return false;
            if (_board.IsFreeSpot(world)) _net.SendPlaceStone(new PlaceStoneMsg { x = world.x, y = world.y });
            else Notice?.Invoke("거기에는 놓을 수 없어요");
            // Placing swallows every click: no aiming until the stone is down.
            return true;
        }

        private void ShowPlacementPreview(Vector2 world)
        {
            if (Targeting != null && Targeting.Target == AugmentTarget.Point)
                _board.ShowZoneGhost(world, Targeting.ZoneRadius, Targeting.Zone, CurrentPlayer, _board.IsInside(world));
            else _board.HideZoneGhost();
            if (Targeting != null && Targeting.Target == AugmentTarget.TwoPoints)
                _board.ShowPortalGhost(world, PortalFirst, Targeting.ZoneRadius, Targeting.Portal, CurrentPlayer, CanPlacePortal(world));
            else _board.HidePortalGhost();
            if (IsLocalPlacing) _board.ShowPlacementGhost(world, Placer, _board.IsFreeSpot(world));
            else if (Targeting != null && Targeting.Target == AugmentTarget.OwnStoneAndPoint && LaunchStone != null)
                _board.ShowPlacementGhost(world, CurrentPlayer, CanLand(world));
            else _board.HidePlacementGhost();
            if (Targeting != null && LaunchStone != null && Targeting.LandingAreaWidths > 0f)
                _board.ShowLandingArea(world, Targeting.LandingAreaWidths * _board.StoneRadius * 2f, Targeting.LandingAreaColor, CanLand(world));
            else _board.HideLandingArea();
        }

        /// <summary>포탈: an end may go here, and as the second end, the pair is valid (same rule the authority checks).</summary>
        private bool CanPlacePortal(Vector2 world)
        {
            if (Targeting == null) return false;
            var existing = _board.PortalsForPlacement();
            return PortalFirst.HasValue
                ? PortalPlacement.IsValid(_board.HalfSize, Targeting.ZoneRadius, PortalFirst.Value.ToNumerics(), world.ToNumerics(), existing)
                : PortalPlacement.IsValidEnd(_board.HalfSize, Targeting.ZoneRadius, world.ToNumerics(), existing);
        }

        /// <summary>메테오 잼: the picked stone may land here (same rule the authority checks).</summary>
        private bool CanLand(Vector2 world)
        {
            if (Targeting == null || LaunchStone == null || LaunchStone.IsOut) return false;
            _board.CollectTurnState(_liveBuffer, _outBuffer);
            var launched = _liveBuffer.Find(s => s.Id == LaunchStone.Id);
            float reach = Targeting.LaunchReachWidths * _board.StoneRadius * 2f;
            return LaunchLanding.IsValid(_board.HalfSize, _liveBuffer, launched, world.ToNumerics(), reach, Targeting.LaunchCornerZone);
        }

        private void EndPlacement()
        {
            Placer = MatchState.NoPlayer;
            _board.HidePlacementGhost();
        }

        private bool InterceptTargetClick(Stone stone)
        {
            if (Targeting == null) return false;
            if (Targeting.Target == AugmentTarget.OwnStoneAndPoint)
            {
                // First the stone (another of yours switches the pick), then the spot (InterceptPlacementClick).
                if (IsValidTarget(stone))
                {
                    LaunchStone = stone;
                    _board.HighlightTargets(s => s == LaunchStone);
                    _board.ShowReach(stone.Position, Targeting.LaunchReachWidths * _board.StoneRadius * 2f);
                    StateChanged?.Invoke();
                }
                return true;
            }
            // A click on a stone that isn't a valid target just keeps targeting open.
            if (IsValidTarget(stone))
            {
                var use = TargetedUse();
                use.targetStoneId = stone.Id;
                _net.SendUseAugment(use);
                SetTargeting(null);
                StateChanged?.Invoke();
            }
            return true;
        }

        /// <summary>The stone can be picked for the augment currently waiting for a target.</summary>
        public bool IsValidTarget(Stone stone) =>
            Targeting != null && !stone.IsOut && AugmentTargeting.Allows(Targeting.Target, stone.Owner, CurrentPlayer)
            // A launch is the turn's shot: only a stone that could be shot.
            && !(Targeting.LaunchesStone && stone.IsFrozen)
            // 미스디렉션: a stone not drawn here can't be picked (that would give it away).
            && !stone.IsConcealed;

        private void SetTargeting(ActiveAugment augment)
        {
            Targeting = augment;
            LaunchStone = null;
            PortalFirst = null;
            _board.HidePortalGhost();
            _board.HidePlacementGhost();
            _board.HideReach();
            _board.HideLandingArea();
            _borrowVia = null;
            if (augment == null) Borrowing = null;
            _board.HighlightTargets(augment != null ? (Predicate<Stone>)IsValidTarget : null);
        }

        // ---- Local events -> requests ----

        private void HandleLocalShot(Stone stone, Shot shot)
        {
            // Only a shot this device may take; a release landing after the turn passed is ignored.
            if (View != MatchView.Aiming || !IsLocalTurn) return;
            if (IsReserving)
            {
                // NETWORK.md TURN_START.reserving: the authority stores it and moves on; nothing to simulate.
                // Set before sending: a local authority answers (the next TURN_START) inside SendShoot.
                _reserveSent = true;
                SetView(MatchView.WaitingForResult);
                Notice?.Invoke("샷을 예약했어요");
                _net.SendShoot(new ShootMsg { stoneId = stone.Id, dirX = shot.Direction.X, dirY = shot.Direction.Y, power = shot.Power01 });
                return;
            }
            _shotUnconfirmed = true;
            _augments?.BeginShot(stone);
            _net.SendShoot(new ShootMsg
            {
                stoneId = stone.Id,
                dirX = shot.Direction.X,
                dirY = shot.Direction.Y,
                power = shot.Power01,
            });
            SetView(MatchView.Simulating);
        }

        private void HandleCollision(CollisionInfo hit)
        {
            // Only the shooter's client simulates, and only while the shot is live.
            if (View != MatchView.Simulating || !IsLocalTurn) return;
            if (hit.A != null && hit.B != null)
            {
                _pendingHits.Add(new HitDto
                {
                    a = hit.A.Id, b = hit.B.Id, x = hit.Point.x, y = hit.Point.y,
                    impulse = hit.Impulse, speed = hit.RelativeSpeed,
                });
                var pair = hit.A.Id < hit.B.Id ? (hit.A.Id, hit.B.Id) : (hit.B.Id, hit.A.Id);
                if (_turnContactPairs.Add(pair)) _turnContacts.Add(new ContactDto { a = pair.Item1, b = pair.Item2 });
            }
            _augments?.HandleCollision(hit);
            _augments?.HandleHitSeen(hit);
        }

        private void HandleSettled(SettleState state)
        {
            if (View != MatchView.Simulating) return;
            // 미스디렉션 reserved: pick the stone and spot first; the commit carries them (NETWORK.md TURN_COMMIT).
            if (IsLocalTurn && TurnEndArmed != null && _augments != null && _augments.HasCharge(CurrentPlayer, TurnEndArmed.Id))
            {
                PickingTurnEnd = true;
                _turnEndDeadlineAt = Time.time + _gameConfig.TurnEndPickSeconds;
                SetTargeting(TurnEndArmed);
                StateChanged?.Invoke();
                return;
            }
            SendCommit(null);
        }

        private void FinishTurnEnd(TurnEndAugmentDto use)
        {
            if (!PickingTurnEnd) return;
            PickingTurnEnd = false;
            TurnEndArmed = null;
            SendCommit(use);
        }

        private void SendCommit(TurnEndAugmentDto turnEnd)
        {
            // Hits (and a beam that hit nothing, which settles at once) would otherwise never reach the watchers.
            if (_pendingHits.Count > 0 || (_augments != null && _augments.HasPendingBeams)) SendSnapshot();
            _board.CollectTurnState(_liveBuffer, _outBuffer);
            var msg = new TurnCommitMsg();
            foreach (var s in _liveBuffer) msg.stones.Add(ToDto(s));
            msg.outStoneIds.AddRange(_outBuffer);
            msg.contacts.AddRange(_turnContacts);
            msg.revealedStoneIds.AddRange(_board.RevealedThisShot);
            msg.turnEndAugment = turnEnd;
            if (_augments != null)
            {
                foreach (var use in _augments.PendingUses)
                    msg.chargeUses.Add(new ChargeUseDto { playerId = _playerIds[use.Player], augmentId = use.AugmentId });
            }

            // Set before sending: a local authority may answer synchronously inside SendTurnCommit.
            SetView(MatchView.WaitingForResult);
            _net.SendTurnCommit(msg);
        }

        // ---- Authority messages -> state ----

        private bool Accept(AuthorityMessage msg)
        {
            // NETWORK.md: drop anything whose seq goes backwards.
            if (View == MatchView.ConnectionLost || msg.seq <= _lastSeq) return false;
            _lastSeq = msg.seq;
            return true;
        }

        private void HandleRoomState(RoomStateMsg msg)
        {
            if (!Accept(msg)) return;
            _playerIds.Clear();
            _roomPlayers.Clear();
            foreach (var p in msg.players)
            {
                _playerIds.Add(p.playerId);
                _nicknames[p.playerId] = p.nickname;
                _roomPlayers.Add(p);
            }
            HostId = msg.hostId;
            if (msg.settings != null)
                RoomSettings = new RoomSettings(msg.settings.turnSeconds, msg.settings.pickSeconds, msg.settings.disabledAugments, msg.settings.hideAugments, msg.settings.boardSize, msg.settings.targetScore);
            if (View == MatchView.Connecting) SetView(MatchView.Lobby);
            // After the match, or after an end vote passed mid-match.
            else if (msg.inLobby && View != MatchView.Lobby && View != MatchView.ConnectionLost) ReturnToLobby();
            else StateChanged?.Invoke();
        }

        private void ReturnToLobby()
        {
            CurrentPlayer = MatchState.NoPlayer;
            SetTargeting(null);
            _turnDeadlineAt = -1f;
            _shotUnconfirmed = false;
            _offers.Clear();
            _board.SetRemoteControlled(false);
            ClearStandoff();
            SetView(MatchView.Lobby);
        }

        private void HandleStandoff(StandoffStateMsg msg)
        {
            if (!Accept(msg)) return;
            bool open = msg.stage == StandoffStages.Vote || msg.stage == StandoffStages.Rps;
            Standoff = open ? msg : null;
            _standoffDeadlineAt = open && msg.deadlineMs > 0 ? Time.time + msg.deadlineMs / 1000f : -1f;
            if (open)
            {
                // Nobody aims while the two settle it; TURN_START (a no) or ROUND_END (a throw) moves on from here.
                _turnDeadlineAt = -1f;
                StandoffTurnsLeft = -1;
                if (View == MatchView.Aiming || View == MatchView.Simulating) SetView(MatchView.WaitingForResult);
            }
            StandoffChanged?.Invoke(msg);
            StateChanged?.Invoke();
        }

        private void ClearStandoff()
        {
            Standoff = null;
            _standoffDeadlineAt = -1f;
            StandoffTurnsLeft = -1;
        }

        private void HandleEndVote(EndVoteStateMsg msg)
        {
            if (!Accept(msg)) return;
            bool open = msg.outcome == EndVoteOutcomes.Pending;
            EndVote = open ? msg : null;
            if (open) _endVoteDeadlineAt = Time.time + msg.deadlineMs / 1000f;
            if (!open) EndVoteClosed?.Invoke(msg.outcome);
            StateChanged?.Invoke();
        }

        private void HandleEmote(EmoteMsg msg)
        {
            if (!Accept(msg)) return;
            int seat = _playerIds.IndexOf(msg.playerId);
            if (seat >= 0) EmoteReceived?.Invoke(seat, msg.emoteId);
        }

        private void HandleAugmentOffer(AugmentOfferMsg msg)
        {
            if (!Accept(msg)) return;
            // First offer of a new match: forget the previous match's picks.
            if (View == MatchView.Lobby || View == MatchView.Connecting || View == MatchView.MatchOver)
            {
                _augments?.ResetMatch();
                Round = 0;
                Score = new Dictionary<string, int>();
            }
            _offers[msg.playerId] = msg;
            SetView(MatchView.AugmentSelect);
        }

        private void HandleAugmentPicked(AugmentPickedMsg msg)
        {
            if (!Accept(msg)) return;
            _offers.Remove(msg.playerId);
            int picker = _playerIds.IndexOf(msg.playerId);
            _augments?.Grant(picker, msg.augmentId, IsLocalPlayer(picker));
            StateChanged?.Invoke();
        }

        private void HandleRoundStart(RoundStartMsg msg)
        {
            if (!Accept(msg)) return;
            _offers.Clear();
            ClearStandoff();
            Round = msg.round;
            RoundWinner = MatchState.NoPlayer;
            MatchWinner = MatchState.NoPlayer;
            RoundRanks = new Dictionary<string, int>();
            ApplyCharges(msg.charges);
            if (msg.boardHalfSize > 0f) _board.SetHalfSize(msg.boardHalfSize);
            _board.SetViewSide(BoardView.ViewSide(ViewSeat, _playerIds.Count));
            var stones = new List<StoneData>(msg.stones.Count);
            foreach (var dto in msg.stones) stones.Add(FromDto(dto));
            _board.Spawn(stones);
            _board.ClearZones();
            _board.ClearPortals();
            RememberConfirmed(stones);
            _shotUnconfirmed = false;
        }

        private void RememberConfirmed(List<StoneData> stones)
        {
            _confirmedStones.Clear();
            _confirmedStones.AddRange(stones);
        }

        private void HandleTurnStart(TurnStartMsg msg)
        {
            if (!Accept(msg)) return;
            _reserveSent = false;
            // The authority moved on without confirming our shot (turn timer won the race): put the board back.
            if (_shotUnconfirmed) _board.Spawn(_confirmedStones);
            _shotUnconfirmed = false;
            TurnEndArmed = null;
            PickingTurnEnd = false;
            CurrentPlayer = _playerIds.IndexOf(msg.playerId);
            SetTargeting(null);
            EndPlacement();
            Standoff = null;
            StandoffTurnsLeft = msg.standoffTurnsLeft;
            _turnDeadlineAt = msg.deadlineMs > 0 ? Time.time + msg.deadlineMs / 1000f : -1f;
            foreach (var skipped in msg.skippedPlayerIds)
                Notice?.Invoke($"{GetPlayerLabel(_playerIds.IndexOf(skipped))}: 쏠 수 있는 돌이 없어 턴을 넘겨요");
            _snapshotTick = 0;
            _lastRemoteTick = 0;
            _pendingHits.Clear();
            _turnContacts.Clear();
            _turnContactPairs.Clear();
            _snapshotTimer = 0f;
            _board.SetRemoteControlled(!IsLocalTurn);
            _board.TurnPlayer = CurrentPlayer;
            _board.SetZones(ZoneViews(msg.zones));
            _board.SetPortals(PortalViews(msg.portals));
            IsReserving = msg.reserving;
            IsReplaying = false;
            if (IsReserving && IsHumanTurn) Notice?.Invoke("늦게 내는 권리: 이번 샷은 예약만 돼요");
            ShowReservedShots(msg.reservedShots);
            if (_augments != null)
            {
                for (int seat = 0; seat < _playerIds.Count; seat++) _augments.SetPassivesOff(seat, msg.passivesOff.Contains(_playerIds[seat]));
                var stacks = new List<(int, string, int)>(msg.stacks.Count);
                foreach (var s in msg.stacks) stacks.Add((_playerIds.IndexOf(s.playerId), s.augmentId, s.count));
                _augments.SetStacks(stacks);
            }
            // Stones may have gone out last turn; stat augments that depend on the count update now.
            _board.RefreshStats();
            _augments?.EndTurn();
            SetView(MatchView.Aiming);
        }

        private void HandleSnapshot(SnapshotRelayMsg msg)
        {
            if (!Accept(msg) || IsLocalTurn || msg.tick <= _lastRemoteTick) return;
            _lastRemoteTick = msg.tick;
            var stones = new List<StoneData>(msg.stones.Count);
            foreach (var dto in msg.stones) stones.Add(FromDto(dto));
            _board.ApplySnapshot(stones);
            // Watcher stones are kinematic and never collide here; replay the shooter's hits for sound and shake.
            foreach (var h in msg.hits)
            {
                var replayed = new CollisionInfo(new Vector2(h.x, h.y), h.impulse, h.speed, FindStone(h.a), FindStone(h.b));
                GameEvents.RaiseCollision(replayed);
                _augments?.HandleHitSeen(replayed);
            }
            foreach (var beam in msg.beams)
                _augments?.HandleBeamSeen(beam.augmentId, new Vector2(beam.x1, beam.y1), new Vector2(beam.x2, beam.y2), beam.hit);
            // The first snapshot is how a watcher learns the opponent has shot.
            if (View == MatchView.Aiming) SetView(MatchView.Simulating);
        }

        private void HandleConnectionLost(string reason)
        {
            ConnectionLostReason = reason;
            SetTargeting(null);
            SetView(MatchView.ConnectionLost);
        }

        private void HandleAugmentTriggered(AugmentTriggeredMsg msg)
        {
            if (!Accept(msg) || _augments == null) return;
            var augment = _augments.Library.Find(msg.augmentId);
            if (augment == null) return;
            int owner = _playerIds.IndexOf(msg.playerId);
            if (!augment.ShowsOwnRuleTrigger)
            {
                if (msg.failed) Notice?.Invoke($"{GetPlayerLabel(owner)}: {augment.DisplayName} 실패! 라운드를 잃었어요");
                else GameEvents.RaiseAugmentTriggered(augment, owner, null);
            }
            _augments.HandleRuleTriggered(augment, owner, msg.failed);
        }

        private void HandlePlacementStart(PlacementStartMsg msg)
        {
            if (!Accept(msg)) return;
            Placer = _playerIds.IndexOf(msg.playerId);
            _turnDeadlineAt = msg.deadlineMs > 0 ? Time.time + msg.deadlineMs / 1000f : -1f;
            SetView(MatchView.Placing);
            if (!IsLocalPlayer(Placer)) Notice?.Invoke($"{GetPlayerLabel(Placer)}: 돌을 놓을 곳을 고르는 중이에요");
        }

        private void HandleAugmentUsed(AugmentUsedMsg msg)
        {
            if (!Accept(msg) || _augments == null) return;
            int player = _playerIds.IndexOf(msg.playerId);
            _augments.SetCharge(player, msg.augmentId, msg.chargesLeft);
            var target = msg.targetStoneId.HasValue ? FindStone(msg.targetStoneId.Value) : null;
            // Borrowed (대화가 된다): the opponent's active is the one that acts, zone and popup included.
            bool borrowed = !string.IsNullOrEmpty(msg.borrowAugmentId);
            var augment = _augments.Library.Find(borrowed ? msg.borrowAugmentId : msg.augmentId);
            Vector2? point = msg.targetX.HasValue && msg.targetY.HasValue ? new Vector2(msg.targetX.Value, msg.targetY.Value) : (Vector2?)null;
            var active = augment as ActiveAugment;
            if (active != null && active.LaunchesStone && target != null)
            {
                // NETWORK.md: the approval is this turn's shot. The shooter simulates it from here like a SHOOT.
                if (IsLocalTurn)
                {
                    SetTargeting(null);
                    _shotUnconfirmed = true;
                    _augments.BeginShot(target);
                }
                if (View == MatchView.Aiming) SetView(MatchView.Simulating);
            }
            if (borrowed) _augments.ApplyBorrowed(player, msg.borrowAugmentId, target, point);
            else
            {
                Vector2? ghost = msg.ghostX.HasValue && msg.ghostY.HasValue ? new Vector2(msg.ghostX.Value, msg.ghostY.Value) : (Vector2?)null;
                _augments.ApplyActive(player, msg.augmentId, target, point, ghost);
            }
            // 미스디렉션 is a secret: only its owner's screen announces it.
            if (active != null && active.UsedAtTurnEnd && !IsLocalPlayer(player))
            {
                StateChanged?.Invoke();
                return;
            }
            if (point.HasValue && active != null && active.Target == AugmentTarget.Point)
                _board.AddZone(new Board.ZoneView(player, point.Value, active.ZoneRadius, augment.Zone));
            if (point.HasValue && msg.targetX2.HasValue && msg.targetY2.HasValue && active != null && active.Target == AugmentTarget.TwoPoints)
                _board.AddPortal(new Board.PortalView(player, point.Value, new Vector2(msg.targetX2.Value, msg.targetY2.Value),
                    active.ZoneRadius, augment.Portal));
            // Pop the name where it acted: the target or spot, else the stone just shot (known only to the shooter).
            var where = target != null ? target.Position : point ?? (_augments.Context.ShotStone != null ? _augments.Context.ShotStone.Position : (Vector2?)null);
            var via = borrowed ? _augments.Library.Find(msg.augmentId) : null;
            if (via != null && augment != null)
                GameEvents.RaiseFloatingText($"{via.DisplayName}: {augment.DisplayName}", where);
            else if (augment != null) GameEvents.RaiseAugmentTriggered(augment, player, where);
            StateChanged?.Invoke();
        }

        /// <summary>
        /// 늦게 내는 권리: shots stored during the reserving turns, drawn on the holder's returning turn so they can play
        /// around them. Empty hides them.
        /// </summary>
        private void ShowReservedShots(List<ReservedShotDto> shots)
        {
            var indicator = _shooter.Indicator;
            if (indicator == null) return;
            var arrows = new List<AimIndicator.ReservedArrow>(shots.Count);
            foreach (var shot in shots)
            {
                var stone = FindStone(shot.stoneId);
                if (stone == null || stone.IsOut) continue;
                arrows.Add(new AimIndicator.ReservedArrow(stone.Position, stone.Radius, new Vector2(shot.dirX, shot.dirY).normalized,
                    shot.power, _gameConfig.GetPlayerColor(_playerIds.IndexOf(shot.playerId))));
            }
            if (arrows.Count > 0) indicator.ShowReserved(arrows);
            else indicator.HideReserved();
            if (arrows.Count > 0 && IsHumanTurn) Notice?.Invoke("상대가 예약한 샷이에요. 내 샷이 끝나면 실행돼요");
        }

        /// <summary>
        /// 늦게 내는 권리: a stored shot plays now. Its owner's client simulates and commits it like its own shot; the
        /// rest watch the snapshots. It is not a turn: no timer, no actives.
        /// </summary>
        private void HandleReservedShot(ReservedShotMsg msg)
        {
            if (!Accept(msg)) return;
            _reserveSent = false;
            _shooter.Indicator?.HideReserved();
            IsReserving = false;
            IsReplaying = true;
            TurnEndArmed = null;
            PickingTurnEnd = false;
            CurrentPlayer = _playerIds.IndexOf(msg.playerId);
            SetTargeting(null);
            _turnDeadlineAt = -1f;
            _snapshotTick = 0;
            _lastRemoteTick = 0;
            _pendingHits.Clear();
            _turnContacts.Clear();
            _turnContactPairs.Clear();
            _snapshotTimer = 0f;
            _board.SetRemoteControlled(!IsLocalTurn);
            _board.TurnPlayer = CurrentPlayer;
            _augments?.EndTurn();

            var stone = FindStone(msg.stoneId);
            if (stone != null) GameEvents.RaiseFloatingText("예약된 샷!", stone.Position);
            // Simulating first, so the shot event below isn't taken for a fresh local shot.
            SetView(MatchView.Simulating);
            if (!IsLocalTurn || stone == null || stone.IsOut) return;
            var shot = _shooter.ShotFrom(new Vector2(msg.dirX, msg.dirY), msg.power);
            _shotUnconfirmed = true;
            _augments?.BeginShot(stone);
            stone.ApplyShot(shot);
            GameEvents.RaiseShoot(stone, shot);
        }

        private void HandleAugmentRejected(AugmentRejectedMsg msg)
        {
            if (!Accept(msg)) return;
            Debug.LogWarning($"[MatchController] Augment {msg.augmentId} refused: {msg.reason}");
            Notice?.Invoke(DescribeRefusal(msg.reason));
        }

        private void HandleTurnResult(TurnResultMsg msg)
        {
            if (!Accept(msg)) return;
            ApplyCharges(msg.charges);
            RoundRanks = msg.ranks;
            var stones = new List<StoneData>(msg.stones.Count);
            foreach (var dto in msg.stones) stones.Add(FromDto(dto));
            _board.ApplyConfirmedState(stones);
            RememberConfirmed(stones);
            _shotUnconfirmed = false;
        }

        private void HandleRoundEnd(RoundEndMsg msg)
        {
            if (!Accept(msg)) return;
            RoundWinner = msg.winnerId == null ? MatchState.NoPlayer : _playerIds.IndexOf(msg.winnerId);
            Score = msg.score;
            RoundRanks = msg.ranks;
            RoundPoints = msg.points;
            _roundReasons.Clear();
            foreach (var reason in msg.decidedBy)
            {
                var augment = _augments?.Library.Find(reason.augmentId);
                if (augment != null) _roundReasons.Add(new RoundReason(_playerIds.IndexOf(reason.playerId), augment, reason.failed));
            }
            EndPlacement();
            SetView(MatchView.RoundOver);
        }

        private void HandleMatchEnd(MatchEndMsg msg)
        {
            if (!Accept(msg)) return;
            MatchWinner = _playerIds.IndexOf(msg.winnerId);
            Score = msg.score;
            SetView(MatchView.MatchOver);
        }

        private void HandleError(ErrorMsg msg)
        {
            if (!Accept(msg)) return;
            Debug.LogWarning($"[MatchController] Authority rejected request: {msg.code} {msg.message}");
            if (msg.code == ErrorCodes.InvalidPlacement) Notice?.Invoke("거기에는 놓을 수 없어요");
            // A refused reservation would leave this screen waiting for a turn that isn't coming: aim again (the turn
            // timer still runs on the authority).
            if (_reserveSent && IsReserving && View == MatchView.WaitingForResult)
            {
                _reserveSent = false;
                Notice?.Invoke("예약이 거절됐어요. 다시 쏴 주세요");
                SetView(MatchView.Aiming);
            }
            RequestRefused?.Invoke(msg.code);
        }

        private static string DescribeRefusal(string code)
        {
            switch (code)
            {
                case ErrorCodes.NoCharges: return "이번 라운드에는 더 쓸 수 없어요";
                case ErrorCodes.InvalidTarget: return "그 돌에는 쓸 수 없어요";
                case ErrorCodes.WrongPhase: return "지금은 쓸 수 없어요";
                default: return "증강을 쓸 수 없어요";
            }
        }

        private void ApplyCharges(Dictionary<string, Dictionary<string, int>> charges)
        {
            if (_augments == null) return;
            foreach (var pair in charges)
            {
                int player = _playerIds.IndexOf(pair.Key);
                if (player >= 0) _augments.SetCharges(player, pair.Value);
            }
        }

        private IEnumerable<Board.ZoneView> ZoneViews(List<ZoneDto> zones)
        {
            if (zones == null || _augments == null) yield break;
            foreach (var zone in zones)
            {
                var augment = _augments.Library.Find(zone.augmentId);
                if (augment == null) continue;
                yield return new Board.ZoneView(_playerIds.IndexOf(zone.playerId), new Vector2(zone.x, zone.y), zone.radius, augment.Zone);
            }
        }

        private IEnumerable<Board.PortalView> PortalViews(List<PortalDto> portals)
        {
            if (portals == null || _augments == null) yield break;
            foreach (var portal in portals)
            {
                var augment = _augments.Library.Find(portal.augmentId);
                if (augment == null) continue;
                yield return new Board.PortalView(_playerIds.IndexOf(portal.playerId), new Vector2(portal.ax, portal.ay),
                    new Vector2(portal.bx, portal.by), portal.radius, augment.Portal);
            }
        }

        private Stone FindStone(int id)
        {
            foreach (var stone in _board.Stones)
            {
                if (stone.Id == id) return stone;
            }
            return null;
        }

        private void SetView(MatchView view)
        {
            View = view;
            StateChanged?.Invoke();
        }

        private StoneDto ToDto(StoneData s) => new StoneDto
        {
            id = s.Id,
            owner = _playerIds[s.Owner],
            x = s.Position.X,
            y = s.Position.Y,
            vx = s.Velocity.X,
            vy = s.Velocity.Y,
            radius = s.Radius,
            // 흡수 happens mid-shot: watchers grow the stone from the snapshot.
            absorbed = s.Absorbs,
        };

        private StoneData FromDto(StoneDto d)
        {
            List<StoneEffect> effects = null;
            if (d.effects != null && d.effects.Count > 0)
            {
                effects = new List<StoneEffect>(d.effects.Count);
                foreach (var e in d.effects) effects.Add(new StoneEffect(e.id, e.untilTurn));
            }
            return new StoneData(d.id, _playerIds.IndexOf(d.owner),
                new System.Numerics.Vector2(d.x, d.y), new System.Numerics.Vector2(d.vx, d.vy), d.radius, effects, d.level, d.absorbed);
        }

        private static bool Contains(IReadOnlyList<string> list, string value)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == value) return true;
            }
            return false;
        }
    }
}
