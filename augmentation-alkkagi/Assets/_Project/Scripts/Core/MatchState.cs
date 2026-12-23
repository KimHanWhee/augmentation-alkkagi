using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Alkkagi.Core.Augments;

namespace Alkkagi.Core
{
    public enum MatchPhase
    {
        Lobby,
        AugmentSelect,
        Aim,
        Simulating,
        RoundEnd,
        MatchEnd,
        /// <summary>The shooter earned a stone (진.보) and is choosing where to put it; the turn ends after.</summary>
        Placing,
        /// <summary>가위바위보 결판: the last two players vote on settling the round by rock-paper-scissors.</summary>
        StandoffVote,
        /// <summary>가위바위보 결판: both agreed; each picks a hand. The winner takes the round.</summary>
        Rps,
    }

    public enum CommandResult
    {
        Ok,
        WrongPhase,
        NotYourTurn,
        InvalidStone,
        InvalidAugment,
        NoCharges,
        InvalidTarget,
        NoRerolls,
        InvalidPlacement,
    }

    /// <summary>A turn-end active the shooter sent with TURN_COMMIT (미스디렉션): which stone goes where.</summary>
    public readonly struct TurnEndUse
    {
        public string AugmentId { get; }
        public int StoneId { get; }
        public Vector2 Spot { get; }

        public TurnEndUse(string augmentId, int stoneId, Vector2 spot)
        {
            AugmentId = augmentId;
            StoneId = stoneId;
            Spot = spot;
        }
    }

    /// <summary>A turn-end active the authority applied: the stone moved From → To.</summary>
    public sealed class TurnEndMove
    {
        public int Player { get; }
        public string AugmentId { get; }
        public int StoneId { get; }
        public Vector2 From { get; }
        public Vector2 To { get; }
        public int ChargesLeft { get; }

        public TurnEndMove(int player, string augmentId, int stoneId, Vector2 from, Vector2 to, int chargesLeft)
        {
            Player = player;
            AugmentId = augmentId;
            StoneId = stoneId;
            From = from;
            To = to;
            ChargesLeft = chargesLeft;
        }
    }

    public enum TurnOutcome
    {
        None,
        NextTurn,
        RoundWon,
        RoundDraw,
        MatchWon,
        /// <summary>The turn waits for PlaceStone (or SkipPlacement) before it ends.</summary>
        AwaitingPlacement,
        /// <summary>
        /// 늦게 내는 권리: a reserved shot is played now (<see cref="MatchState.ReplayingShot"/>). It is its owner's turn:
        /// they simulate and commit it like a normal shot, and the order goes on from them.
        /// </summary>
        ReservedShot,
        /// <summary>가위바위보 결판: the vote opened (<see cref="MatchState.StandoffPlayers"/>). The next turn waits for it.</summary>
        StandoffVote,
        /// <summary>가위바위보 결판: a throw starts (both agreed, or the last one was a tie; see <see cref="MatchState.LastRps"/>).</summary>
        Rps,
    }

    /// <summary>A shot stored during a reserving turn (늦게 내는 권리), played later exactly as aimed.</summary>
    public readonly struct ReservedShot
    {
        public int Player { get; }
        public int StoneId { get; }
        /// <summary>Unit direction of the shot.</summary>
        public Vector2 Direction { get; }
        /// <summary>0-1, as SHOOT.power.</summary>
        public float Power { get; }

        public ReservedShot(int player, int stoneId, Vector2 direction, float power)
        {
            Player = player;
            StoneId = stoneId;
            Direction = direction;
            Power = power;
        }
    }

    /// <summary>A round-limited passive that fired during a shot (e.g. cushion), reported by the shooter.</summary>
    public readonly struct ChargeUse
    {
        public int Player { get; }
        public string AugmentId { get; }

        public ChargeUse(int player, string augmentId)
        {
            Player = player;
            AugmentId = augmentId;
        }
    }

    /// <summary>An augment the authority itself resolved (rewind, corner win, 진.보, 돌바오). Failed: it backfired (진.보 missed) or missed its roll (돌바오).</summary>
    public readonly struct AugmentTrigger
    {
        public int Player { get; }
        public string AugmentId { get; }
        public bool Failed { get; }

        public AugmentTrigger(int player, string augmentId, bool failed = false)
        {
            Player = player;
            AugmentId = augmentId;
            Failed = failed;
        }
    }

    /// <summary>
    /// Authoritative free-for-all match rules for 2-4 players (docs/GDD.md §3-5). Rejected commands never change state.
    /// Without an AugmentSetup the augment selection phase is skipped entirely.
    /// </summary>
    public sealed class MatchState
    {
        public const int NoPlayer = -1;
        private static readonly ChargeUse[] NoChargeUses = Array.Empty<ChargeUse>();
        private static readonly StoneContact[] NoContacts = Array.Empty<StoneContact>();

        private readonly MatchSettings _settings;
        private readonly AugmentSetup _augments;
        private readonly SortedDictionary<int, StoneData> _stones = new SortedDictionary<int, StoneData>();
        private readonly int[] _scores;
        private readonly AugmentLoadout[] _loadouts;
        private readonly AugmentOffer[] _offers;
        private int _roundFirstPlayer;
        private readonly List<int> _skippedPlayers = new List<int>();
        // Frozen effects end within a couple of turns, so a handful of passes always reaches someone who can shoot.
        private const int MaxBlockedPasses = 8;
        private int _pendingFirstPlayer;
        // Rules can add stones mid-round (copies); ids keep counting up so they never collide.
        private int _nextStoneId;
        // Actives used this turn whose effect lands when the turn is committed.
        private readonly List<AugmentDef> _turnEffects = new List<AugmentDef>();
        private readonly List<BoardZone> _zones = new List<BoardZone>();
        private readonly List<BoardPortal> _portals = new List<BoardPortal>();

        /// <summary>The turn-end active applied by the last commit, or null (none sent, refused, or the round ended).</summary>
        public TurnEndMove LastTurnEndMove { get; private set; }
        /// <summary>Why the last commit's turn-end active was refused; Ok when it applied or none was sent.</summary>
        public CommandResult LastTurnEndResult { get; private set; } = CommandResult.Ok;
        // An augment that takes the place of the shot was used this turn (only one may be).
        private bool _shotReplaced;
        /// <summary>The stone shot (or launched) this turn, or -1. 나혼자만 레벨업 levels it up.</summary>
        private int _shotStoneId = -1;
        // 늦게 내는 권리: who passed their turn (NoPlayer = nobody), and whether their turn has come back around.
        private int _lateHolder = NoPlayer;
        // 가위바위보 결판: turns spent with the last two players on one stone each, and the open vote or throw.
        private int _standoffTurns;
        private bool _inStandoff;
        private int _standoffForced = NoPlayer;
        private int[] _standoffPlayers = Array.Empty<int>();
        private readonly Dictionary<int, bool> _standoffVotes = new Dictionary<int, bool>();
        private readonly Dictionary<int, RpsHand> _rpsPicks = new Dictionary<int, RpsHand>();
        private Random _standoffRandom;
        private bool _lateReturned;
        private AugmentDef _lateDef;
        private readonly List<ReservedShot> _reserved = new List<ReservedShot>();
        // Reserved shots being played after the holder's turn, and who a rewind during them hands the next turn to.
        private readonly Queue<ReservedShot> _replay = new Queue<ReservedShot>();
        private bool _replaying;
        private int _replayForced = NoPlayer;
        // 철심: where each stone started the round, and the lost stone each holder is waiting for.
        private readonly Dictionary<int, Vector2> _roundStartSpots = new Dictionary<int, Vector2>();
        private readonly Dictionary<int, IronHeartReturn> _ironHearts = new Dictionary<int, IronHeartReturn>();

        private readonly struct IronHeartReturn
        {
            public readonly int StoneId;
            public readonly int ReturnTurn;
            public readonly AugmentInstance Instance;

            public IronHeartReturn(int stoneId, int returnTurn, AugmentInstance instance)
            {
                StoneId = stoneId;
                ReturnTurn = returnTurn;
                Instance = instance;
            }
        }
        // 진.보 succeeded: who is placing, and who moves after (a rewind may have claimed the next turn).
        private int _placer = NoPlayer;
        private int _afterPlacement = NoPlayer;
        // CornerWin: per stone, whose stone it was and how many full rotations it has spent in a corner.
        private Dictionary<int, CornerCount> _cornerTurns = new Dictionary<int, CornerCount>();
        private readonly List<AugmentTrigger> _triggers = new List<AugmentTrigger>();
        private readonly List<AugmentTrigger> _roundDecidedBy = new List<AugmentTrigger>();
        // Round placings: 0 = still playing. Eliminations fill from the bottom, corner wins from the top.
        private readonly int[] _ranks;
        private readonly int[] _roundPoints;
        private int _topRank;
        private int _bottomRank;
        // Players who have taken a turn in the current rotation (corner counting: a rotation = everyone still in shot once).
        private readonly HashSet<int> _rotation = new HashSet<int>();
        // 샷이 맛있어야지: per player, the last turn their passives are switched off (0 = never this round).
        private readonly int[] _passivesOffUntil;
        // Augments that can be drawn this match: the full catalog minus whatever the room switched off.
        private AugmentCatalog _pool;

        public MatchPhase Phase { get; private set; } = MatchPhase.Lobby;
        /// <summary>1-based count of rounds started, including replays after a draw.</summary>
        public int Round { get; private set; }
        /// <summary>1-based turn number within the current round.</summary>
        public int Turn { get; private set; }

        /// <summary>가위바위보 결판: the last two players are on one stone each (the turn count is running).</summary>
        public bool InStandoff => _inStandoff;
        /// <summary>Turns played so far in the standoff (starts over after a declined vote).</summary>
        public int StandoffTurns => _standoffTurns;
        /// <summary>Turns left before the vote opens, or -1 when there is no standoff (or the rule is off).</summary>
        public int StandoffTurnsLeft => _inStandoff && _settings.Standoff != null ? Math.Max(0, _settings.Standoff.Turns - _standoffTurns) : -1;
        /// <summary>The two players of the open vote or throw; empty otherwise.</summary>
        public IReadOnlyList<int> StandoffPlayers => _standoffPlayers;
        /// <summary>Vote answers so far (player → agreed).</summary>
        public IReadOnlyDictionary<int, bool> StandoffVotes => _standoffVotes;
        public bool HasPickedHand(int player) => _rpsPicks.ContainsKey(player);
        /// <summary>The last throw that was resolved (a tie, or the one that decided the round), or null.</summary>
        public RpsResult? LastRps { get; private set; }
        public int CurrentPlayer { get; private set; } = NoPlayer;
        /// <summary>Sole 1st place of the last finished round, or NoPlayer for a draw (or a shared 1st).</summary>
        public int RoundWinner { get; private set; } = NoPlayer;
        /// <summary>Placing per player in the current/last round: 1 = first, 0 = still playing (or a draw).</summary>
        public IReadOnlyList<int> RoundRanks => _ranks;
        /// <summary>Points each player got for the last finished round (all 0 after a draw).</summary>
        public IReadOnlyList<int> RoundPoints => _roundPoints;
        public int MatchWinner { get; private set; } = NoPlayer;
        public IReadOnlyList<int> Scores => _scores;
        public IEnumerable<StoneData> Stones => _stones.Values;
        public MatchSettings Settings => _settings;
        /// <summary>Zones augments left on the board this round (영역전개), oldest first.</summary>
        public IReadOnlyList<BoardZone> Zones => _zones;
        /// <summary>Portal pairs on the board (포탈); they last until the round ends.</summary>
        public IReadOnlyList<BoardPortal> Portals => _portals;
        /// <summary>Players passed over at the start of the current turn because none of their stones could be shot.</summary>
        public IReadOnlyList<int> SkippedPlayers => _skippedPlayers;
        /// <summary>Rule-side passives that fired during the last commit or skipped turn (for AUGMENT_TRIGGERED).</summary>
        public IReadOnlyList<AugmentTrigger> LastTriggers => _triggers;
        /// <summary>Augments that ended the current round (corner win, 진.보 miss); empty for a plain wipe-out.</summary>
        public IReadOnlyList<AugmentTrigger> RoundDecidedBy => _roundDecidedBy;
        /// <summary>The player placing a stone during MatchPhase.Placing, else NoPlayer.</summary>
        public int Placer => _placer;
        public bool HasAugments => _augments != null;

        /// <summary>늦게 내는 권리: this turn's shot is stored, not played. Actives are off.</summary>
        public bool IsReserving => Phase == MatchPhase.Aim && _lateHolder != NoPlayer && !_lateReturned && CurrentPlayer != _lateHolder;

        /// <summary>The current player just used 늦게 내는 권리: their turn passes without a shot.</summary>
        public bool DeferredThisTurn => Phase == MatchPhase.Aim && _lateHolder == CurrentPlayer && !_lateReturned;

        /// <summary>Shots stored for the current player, shown on their returning turn and played after it; else empty.</summary>
        public IReadOnlyList<ReservedShot> ReservedShotsToShow =>
            _lateReturned && CurrentPlayer == _lateHolder ? (IReadOnlyList<ReservedShot>)_reserved : Array.Empty<ReservedShot>();

        /// <summary>The reserved shot being played now (after <see cref="TurnOutcome.ReservedShot"/>), else null.</summary>
        public ReservedShot? ReplayingShot { get; private set; }

        public MatchState(MatchSettings settings, AugmentSetup augments = null)
        {
            _settings = settings;
            _augments = augments;
            _standoffRandom = augments?.Random ?? new Random();
            _scores = new int[settings.PlayerCount];
            _ranks = new int[settings.PlayerCount];
            _roundPoints = new int[settings.PlayerCount];
            _passivesOffUntil = new int[settings.PlayerCount];
            _loadouts = new AugmentLoadout[settings.PlayerCount];
            _offers = new AugmentOffer[settings.PlayerCount];
            for (int i = 0; i < settings.PlayerCount; i++)
            {
                _loadouts[i] = new AugmentLoadout();
                _offers[i] = new AugmentOffer();
            }
            _pool = augments?.Catalog;
        }

        public AugmentLoadout GetLoadout(int player) => _loadouts[player];

        /// <summary>The player's passives are switched off this turn (샷이 맛있어야지): rules skip them, clients too.</summary>
        public bool PassivesOff(int player) => _passivesOffUntil[player] >= Turn;

        /// <summary>The player's offer for the current selection phase.</summary>
        public AugmentOffer GetOffer(int player) => _offers[player];

        /// <summary>Leave these augments out of every draw (docs/GDD.md §2.2 pool editing). Only between matches.</summary>
        public void SetDisabledAugments(IReadOnlyCollection<string> disabled)
        {
            if (Phase != MatchPhase.Lobby && Phase != MatchPhase.MatchEnd)
                throw new InvalidOperationException($"Cannot change the augment pool during {Phase}.");
            if (_augments == null) return;
            var kept = new List<AugmentDef>();
            foreach (var def in _augments.Catalog.All)
            {
                if (!disabled.Contains(def.Id)) kept.Add(def);
            }
            _pool = new AugmentCatalog(kept);
        }

        /// <summary>Starts a new match from the lobby or as a rematch after MatchEnd.</summary>
        public void StartMatch()
        {
            if (Phase != MatchPhase.Lobby && Phase != MatchPhase.MatchEnd)
                throw new InvalidOperationException($"Cannot start a match during {Phase}.");

            Array.Clear(_scores, 0, _scores.Length);
            foreach (var loadout in _loadouts) loadout.Clear();
            Round = 0;
            RoundWinner = NoPlayer;
            MatchWinner = NoPlayer;
            PrepareRound(FirstPlayerOfMatch(), comebackPlayer: NoPlayer);
        }

        /// <summary>
        /// Round 1 opens with a random seat so the host doesn't always go first (later rounds: the last placed).
        /// Uses the seeded augment random so a match replays the same; a rules-only state has none and keeps seat 0.
        /// </summary>
        private int FirstPlayerOfMatch() => _augments != null ? _augments.Random.Next(_settings.PlayerCount) : 0;

        /// <summary>Everyone voted to end the match early: drop it wherever it is and go back to the waiting room.</summary>
        public void AbortToLobby()
        {
            if (Phase == MatchPhase.Lobby)
                throw new InvalidOperationException("Already in the lobby.");
            Phase = MatchPhase.Lobby;
            CurrentPlayer = NoPlayer;
            ClearStandoff();
        }

        /// <summary>Online rooms go back to the waiting room after a match instead of rematching directly.</summary>
        public void ReturnToLobby()
        {
            if (Phase != MatchPhase.MatchEnd)
                throw new InvalidOperationException($"Cannot return to the lobby during {Phase}.");
            Phase = MatchPhase.Lobby;
            CurrentPlayer = NoPlayer;
        }

        public void StartNextRound()
        {
            if (Phase != MatchPhase.RoundEnd)
                throw new InvalidOperationException($"Cannot start the next round during {Phase}.");

            // A draw replays with the same opener and no comeback bonus; otherwise last place opens and gets the bonus.
            int last = LastPlace();
            if (last == NoPlayer) PrepareRound(_roundFirstPlayer, NoPlayer);
            else PrepareRound(last, last);
        }

        public CommandResult PickAugment(int player, string augmentId)
        {
            if (Phase != MatchPhase.AugmentSelect) return CommandResult.WrongPhase;
            var offer = _offers[player];
            if (offer.IsDone) return CommandResult.WrongPhase;
            if (!Contains(offer.Options, augmentId) || !_augments.Catalog.TryGet(augmentId, out var def))
                return CommandResult.InvalidAugment;

            offer.Picked = augmentId;
            _loadouts[player].Add(def);
            if (AllOffersDone()) BeginRound(_pendingFirstPlayer);
            return CommandResult.Ok;
        }

        /// <summary>Pick a random option for a player who ran out of time.</summary>
        public CommandResult AutoPick(int player)
        {
            if (Phase != MatchPhase.AugmentSelect) return CommandResult.WrongPhase;
            var offer = _offers[player];
            if (offer.IsDone) return CommandResult.WrongPhase;
            return PickAugment(player, offer.Options[_augments.Random.Next(offer.Options.Count)]);
        }

        public CommandResult RerollAugment(int player)
        {
            if (Phase != MatchPhase.AugmentSelect) return CommandResult.WrongPhase;
            var offer = _offers[player];
            if (offer.IsDone) return CommandResult.WrongPhase;
            if (offer.RerollsLeft <= 0) return CommandResult.NoRerolls;

            var previous = new List<string>(offer.Options);
            offer.SetOptions(AugmentDraw.Draw(_pool, _loadouts[player], _augments.Rules,
                previous.Count, _augments.Random, previous));
            offer.RerollsLeft--;
            return CommandResult.Ok;
        }

        public CommandResult Shoot(int player, int stoneId)
        {
            if (Phase != MatchPhase.Aim) return CommandResult.WrongPhase;
            if (player != CurrentPlayer) return CommandResult.NotYourTurn;
            if (IsReserving) return CommandResult.WrongPhase;
            if (!_stones.TryGetValue(stoneId, out var stone) || stone.Owner != player || !stone.CanBeShot)
                return CommandResult.InvalidStone;

            _shotStoneId = stoneId;
            Phase = MatchPhase.Simulating;
            return CommandResult.Ok;
        }

        public CommandResult UseAugment(int player, string augmentId, int? targetStoneId) =>
            UseAugment(player, augmentId, targetStoneId, null);

        public CommandResult UseAugment(int player, string augmentId, int? targetStoneId, Vector2? targetPoint) =>
            UseAugment(player, augmentId, targetStoneId, targetPoint, null);

        /// <param name="targetStoneId">Required when the augment targets a stone; ignored otherwise.</param>
        /// <param name="targetPoint">Required when the augment targets a point on the board; ignored otherwise.</param>
        /// <param name="borrowId">
        /// Required for a borrowing augment (대화가 된다): an opponent's active that acts for this use. Its window, target
        /// and effect apply; only <paramref name="augmentId"/>'s charge is spent. Must be null for every other augment.
        /// </param>
        public CommandResult UseAugment(int player, string augmentId, int? targetStoneId, Vector2? targetPoint, string borrowId) =>
            UseAugment(player, augmentId, targetStoneId, targetPoint, borrowId, null);

        /// <param name="secondPoint">Required with <paramref name="targetPoint"/> when the augment places a portal pair (포탈).</param>
        public CommandResult UseAugment(int player, string augmentId, int? targetStoneId, Vector2? targetPoint, string borrowId,
            Vector2? secondPoint)
        {
            if (Phase != MatchPhase.Aim && Phase != MatchPhase.Simulating) return CommandResult.WrongPhase;
            if (player != CurrentPlayer) return CommandResult.NotYourTurn;
            // A reserving turn only stores a shot; a replayed one is just that shot.
            if (IsReserving || _replaying) return CommandResult.WrongPhase;

            var instance = _loadouts[player].Find(augmentId);
            if (instance == null || instance.Def.Kind != AugmentKind.Active) return CommandResult.InvalidAugment;
            AugmentDef def = instance.Def;
            if (def.BorrowsActive)
            {
                def = BorrowableFrom(player, borrowId);
                if (def == null) return CommandResult.InvalidAugment;
            }
            else if (borrowId != null) return CommandResult.InvalidAugment;
            if (!WindowMatches(def.Window)) return CommandResult.WrongPhase;
            if (!instance.CanUse) return CommandResult.NoCharges;
            if (def.ReplacesShot && _shotReplaced) return CommandResult.InvalidAugment;

            StoneData target = default;
            if (def.LaunchesStone)
            {
                if (targetStoneId == null || targetPoint == null || !_stones.TryGetValue(targetStoneId.Value, out target)
                    || target.Owner != player || !target.CanBeShot)
                    return CommandResult.InvalidTarget;
                float reach = def.LaunchReachWidths * _settings.StoneRadius * 2f;
                if (!LaunchLanding.IsValid(_settings.BoardHalfSize, _stones.Values, target, targetPoint.Value, reach, def.LaunchCornerZone))
                    return CommandResult.InvalidTarget;
            }
            else if (def.TargetsTwoPoints)
            {
                if (targetPoint == null || secondPoint == null
                    || !PortalPlacement.IsValid(_settings.BoardHalfSize, def.ZoneRadius, targetPoint.Value, secondPoint.Value, _portals))
                    return CommandResult.InvalidTarget;
            }
            else if (def.TargetsPoint)
            {
                if (targetPoint == null || new BoardRules(_settings.BoardHalfSize).IsOut(targetPoint.Value))
                    return CommandResult.InvalidTarget;
            }
            else if (def.NeedsTarget)
            {
                if (targetStoneId == null || !_stones.TryGetValue(targetStoneId.Value, out target))
                    return CommandResult.InvalidTarget;
                if (!AugmentTargeting.Allows(def.Target, target.Owner, player))
                    return CommandResult.InvalidTarget;
            }

            instance.Consume();
            if (def.TurnEffect != AugmentTurnEffect.None) _turnEffects.Add(def);
            if (def.TargetEffectId != null)
                AddEffect(target, new StoneEffect(def.TargetEffectId, def.TargetEffectForRound ? int.MaxValue : LastTurnOf(def.TargetEffectTurns)));
            if (def.SuppressPassiveTurns > 0)
            {
                for (int other = 0; other < _settings.PlayerCount; other++)
                {
                    if (other != player && IsStillIn(other)) _passivesOffUntil[other] = LastTurnOf(def.SuppressPassiveTurns);
                }
            }
            if (def.TargetsPoint)
                _zones.Add(new BoardZone(player, def.Id, targetPoint.Value, def.ZoneRadius, LastTurnOf(def.ZoneTurns)));
            if (def.TargetsTwoPoints)
                _portals.Add(new BoardPortal(player, def.Id, targetPoint.Value, secondPoint.Value, def.ZoneRadius));
            if (def.ReplacesShot) _shotReplaced = true;
            if (def.DefersShots)
            {
                // The caller passes the turn (DeferredThisTurn); the next turns reserve until it comes back.
                _lateHolder = player;
                _lateReturned = false;
                _lateDef = def;
                _reserved.Clear();
            }
            // The launch is this turn's shot: the shooter simulates it and commits like any other.
            if (def.LaunchesStone)
            {
                _shotStoneId = target.Id;
                Phase = MatchPhase.Simulating;
            }
            return CommandResult.Ok;
        }

        /// <summary>An active some other player owns that a borrowing augment may stand in for, or null.</summary>
        private AugmentDef BorrowableFrom(int player, string borrowId)
        {
            if (borrowId == null) return null;
            for (int other = 0; other < _loadouts.Length; other++)
            {
                if (other == player) continue;
                var owned = _loadouts[other].Find(borrowId);
                if (owned != null && owned.Def.Kind == AugmentKind.Active && !owned.Def.BorrowsActive) return owned.Def;
            }
            return null;
        }

        public CommandResult CommitTurn(int player, IReadOnlyList<StoneData> stones, IReadOnlyCollection<int> outStoneIds, out TurnOutcome outcome) =>
            CommitTurn(player, stones, outStoneIds, NoChargeUses, NoContacts, out outcome);

        public CommandResult CommitTurn(int player, IReadOnlyList<StoneData> stones, IReadOnlyCollection<int> outStoneIds,
            IReadOnlyList<ChargeUse> chargeUses, out TurnOutcome outcome) =>
            CommitTurn(player, stones, outStoneIds, chargeUses, NoContacts, out outcome);

        /// <param name="stones">Resting state reported by the shooter. Unreported live stones keep their last state.</param>
        /// <param name="outStoneIds">Stones that left the board during this turn.</param>
        /// <param name="chargeUses">Round-limited passives that fired during the shot.</param>
        /// <param name="contacts">Stones that touched during the shot, in order; drives turn-end augment effects.</param>
        public CommandResult CommitTurn(int player, IReadOnlyList<StoneData> stones, IReadOnlyCollection<int> outStoneIds,
            IReadOnlyList<ChargeUse> chargeUses, IReadOnlyList<StoneContact> contacts, out TurnOutcome outcome) =>
            CommitTurn(player, stones, outStoneIds, chargeUses, contacts, null, out outcome);

        /// <param name="turnEndUse">
        /// A turn-end active (미스디렉션), checked once everything else in the commit is applied. A bad one is only
        /// dropped (see <see cref="LastTurnEndResult"/>): the commit itself still goes through.
        /// </param>
        public CommandResult CommitTurn(int player, IReadOnlyList<StoneData> stones, IReadOnlyCollection<int> outStoneIds,
            IReadOnlyList<ChargeUse> chargeUses, IReadOnlyList<StoneContact> contacts, TurnEndUse? turnEndUse, out TurnOutcome outcome) =>
            CommitTurn(player, stones, outStoneIds, chargeUses, contacts, turnEndUse, Array.Empty<int>(), out outcome);

        /// <param name="revealedStoneIds">
        /// Stones the shooter saw given away in ways only the motion shows (an afterimage passed over); their
        /// touch-ended effects end like a touch. Unknown ids are ignored.
        /// </param>
        public CommandResult CommitTurn(int player, IReadOnlyList<StoneData> stones, IReadOnlyCollection<int> outStoneIds,
            IReadOnlyList<ChargeUse> chargeUses, IReadOnlyList<StoneContact> contacts, TurnEndUse? turnEndUse,
            IReadOnlyCollection<int> revealedStoneIds, out TurnOutcome outcome)
        {
            outcome = TurnOutcome.None;
            if (Phase != MatchPhase.Simulating) return CommandResult.WrongPhase;
            if (player != CurrentPlayer) return CommandResult.NotYourTurn;

            // Validate everything before mutating so a bad commit leaves state untouched.
            foreach (var stone in stones)
            {
                if (!_stones.ContainsKey(stone.Id)) return CommandResult.InvalidStone;
            }
            foreach (int id in outStoneIds)
            {
                if (!_stones.ContainsKey(id)) return CommandResult.InvalidStone;
            }
            foreach (var contact in contacts)
            {
                if (!_stones.ContainsKey(contact.A) || !_stones.ContainsKey(contact.B)) return CommandResult.InvalidStone;
            }
            var chargeResult = ValidateChargeUses(chargeUses);
            if (chargeResult != CommandResult.Ok) return chargeResult;

            _triggers.Clear();
            // Effects judge "my stone hit theirs" by who owned what before the shot; rewinds restore this state.
            var beforeTurn = new Dictionary<int, StoneData>(_stones);
            var ownerBefore = new Dictionary<int, int>(beforeTurn.Count);
            foreach (var stone in beforeTurn.Values) ownerBefore[stone.Id] = stone.Owner;

            foreach (var stone in stones)
            {
                // Owner, radius, and effects stay authoritative; only motion comes from the shooter.
                _stones[stone.Id] = _stones[stone.Id].WithMotion(stone.Position, stone.Velocity);
            }
            foreach (int id in outStoneIds) _stones.Remove(id);
            foreach (var use in chargeUses) _loadouts[use.Player].Find(use.AugmentId).Consume();

            var rewound = RewindLosers(beforeTurn, ownerBefore, outStoneIds);
            AugmentDef knockoutOrLose = null;
            if (_turnEffects.Count > 0)
            {
                var resolver = new TurnEffectResolver(_settings, _stones, ownerBefore, contacts, outStoneIds.ToList(), player);
                foreach (var def in _turnEffects.OrderBy(d => TurnEffectResolver.OrderOf(d.TurnEffect)))
                {
                    if (def.TurnEffect == AugmentTurnEffect.KnockoutOrLose) knockoutOrLose = def;
                    else resolver.Apply(def.TurnEffect, ref _nextStoneId);
                }
            }
            _turnEffects.Clear();
            NoteIronHeartLosses(outStoneIds, ownerBefore);

            // A stone the opponent's rewind brought back was never really knocked out: 경화수월 counters 진.보.
            bool knockedOutOpponent = false;
            foreach (int id in outStoneIds)
            {
                if (ownerBefore.TryGetValue(id, out int owner) && owner != player && !rewound.Contains(owner)) knockedOutOpponent = true;
            }

            LevelUpShotStone(player, ownerBefore, outStoneIds, rewound);
            StackCleanShot(player, ownerBefore, outStoneIds, contacts);
            AbsorbTouchedStones(player, beforeTurn, contacts);
            // Before the turn-end move, so a stone hidden at this turn's end isn't given away by this turn's shot.
            EndTouchedEffects(contacts, revealedStoneIds);

            LastTurnEndMove = null;
            LastTurnEndResult = turnEndUse.HasValue ? ApplyTurnEndUse(player, turnEndUse.Value) : CommandResult.Ok;

            // Exactly one rewind takes the next turn; with several, nobody gains and the order stays (docs/GDD.md §4.6).
            outcome = ResolveTurn(rewound.Count == 1 ? rewound[0] : NoPlayer, knockoutOrLose, knockedOutOpponent);
            // The round is over: the board is about to be reset, so the move means nothing (and isn't announced).
            if (LastTurnEndMove != null && (outcome == TurnOutcome.RoundWon || outcome == TurnOutcome.RoundDraw || outcome == TurnOutcome.MatchWon))
            {
                LastTurnEndMove = null;
                LastTurnEndResult = CommandResult.WrongPhase;
            }
            return CommandResult.Ok;
        }

        /// <summary>
        /// 나혼자만 레벨업: the shooter's shot stone, if still on the board and still theirs, gains a level per opponent
        /// stone that left the board this turn (one a rewind brought back doesn't count), up to the augment's top level.
        /// </summary>
        private void LevelUpShotStone(int player, Dictionary<int, int> ownerBefore, IReadOnlyCollection<int> outStoneIds, List<int> rewound)
        {
            if (!_stones.TryGetValue(_shotStoneId, out var shot) || shot.Owner != player) return;
            foreach (var (holder, instance) in RuleHolders(AugmentRule.LevelUp))
            {
                if (holder != player) continue;
                int knockedOut = 0;
                foreach (int id in outStoneIds)
                {
                    if (_stones.ContainsKey(id) || !ownerBefore.TryGetValue(id, out int owner)) continue;
                    if (owner != player && !rewound.Contains(owner)) knockedOut++;
                }
                int level = Math.Min(shot.Level + knockedOut, instance.Def.MaxLevel);
                if (level == shot.Level) return;
                _stones[shot.Id] = shot.WithLevel(level);
                _triggers.Add(new AugmentTrigger(player, instance.Def.Id));
                return;
            }
        }

        /// <summary>
        /// 왕의 귀환: the shooter's shot touched no opponent stone (by who owned what before the shot) and knocked none
        /// out: one more stack, up to the top. Otherwise the stacks start over.
        /// </summary>
        private void StackCleanShot(int player, Dictionary<int, int> ownerBefore, IReadOnlyCollection<int> outStoneIds,
            IReadOnlyList<StoneContact> contacts)
        {
            foreach (var (holder, instance) in RuleHolders(AugmentRule.KingsReturn))
            {
                if (holder != player) continue;
                if (HitAnOpponent(player, ownerBefore, outStoneIds, contacts)) instance.ClearStacks();
                else if (instance.Stacks < instance.Def.MaxStacks) instance.AddStack();
            }
        }

        /// <summary>
        /// 흡수: each of the shooter's stones that carried a holder's mark before the shot swallows, in touch order, every
        /// stone it touched this shot that was the shooter's before the shot and is still on the board, without limit.
        /// The shooter's client already swallowed them at the touch; a marked stone that left the board afterwards still
        /// keeps them gone. An active, so switched-off passives don't stop it.
        /// </summary>
        private void AbsorbTouchedStones(int player, Dictionary<int, StoneData> beforeTurn, IReadOnlyList<StoneContact> contacts)
        {
            foreach (var instance in _loadouts[player].Items)
            {
                var def = instance.Def;
                if (def.Rule != AugmentRule.Absorb) continue;
                bool swallowed = false;
                foreach (var marked in beforeTurn.Values)
                {
                    if (marked.Owner != player || !marked.HasEffect(def.TargetEffectId)) continue;
                    int absorbs = marked.Absorbs;
                    float radius = marked.Radius;
                    foreach (var contact in contacts)
                    {
                        int other = contact.A == marked.Id ? contact.B : contact.B == marked.Id ? contact.A : -1;
                        if (other < 0 || other == marked.Id) continue;
                        if (!beforeTurn.TryGetValue(other, out var prey) || prey.Owner != player) continue;
                        if (!_stones.Remove(other)) continue;
                        absorbs++;
                        radius *= def.AbsorbGrowth;
                        swallowed = true;
                    }
                    if (absorbs != marked.Absorbs && _stones.TryGetValue(marked.Id, out var now))
                        _stones[marked.Id] = now.WithAbsorbs(absorbs, radius);
                }
                if (swallowed) _triggers.Add(new AugmentTrigger(player, def.Id));
            }
        }

        private static bool HitAnOpponent(int player, Dictionary<int, int> ownerBefore, IReadOnlyCollection<int> outStoneIds,
            IReadOnlyList<StoneContact> contacts)
        {
            foreach (var contact in contacts)
            {
                if (!ownerBefore.TryGetValue(contact.A, out int a) || !ownerBefore.TryGetValue(contact.B, out int b)) continue;
                if ((a == player) != (b == player)) return true;
            }
            foreach (int id in outStoneIds)
            {
                if (ownerBefore.TryGetValue(id, out int owner) && owner != player) return true;
            }
            return false;
        }

        /// <summary>미스디렉션: move one of the shooter's stones that is still on the board to a free spot nearby.</summary>
        private CommandResult ApplyTurnEndUse(int player, TurnEndUse use)
        {
            var instance = _loadouts[player].Find(use.AugmentId);
            if (instance == null || instance.Def.Kind != AugmentKind.Active || !instance.Def.UsedAtTurnEnd) return CommandResult.InvalidAugment;
            if (!instance.CanUse) return CommandResult.NoCharges;
            if (!_stones.TryGetValue(use.StoneId, out var stone) || stone.Owner != player) return CommandResult.InvalidTarget;
            var def = instance.Def;
            float reach = def.LaunchReachWidths * _settings.StoneRadius * 2f;
            if (!LaunchLanding.IsValid(_settings.BoardHalfSize, _stones.Values, stone, use.Spot, reach, def.LaunchCornerZone))
                return CommandResult.InvalidTarget;

            instance.Consume();
            _stones[stone.Id] = stone.WithMotion(use.Spot, Vector2.Zero);
            if (def.TargetEffectId != null)
                AddEffect(_stones[stone.Id], new StoneEffect(def.TargetEffectId, def.TargetEffectForRound ? int.MaxValue : Turn + def.TargetEffectTurns));
            LastTurnEndMove = new TurnEndMove(player, def.Id, stone.Id, stone.Position, use.Spot, instance.ChargesLeft);
            return CommandResult.Ok;
        }

        /// <summary>진.보 paid off: put one of the placer's stones at a free spot inside the board, then end the turn.</summary>
        public CommandResult PlaceStone(int player, Vector2 position, out TurnOutcome outcome)
        {
            outcome = TurnOutcome.None;
            if (Phase != MatchPhase.Placing) return CommandResult.WrongPhase;
            if (player != _placer) return CommandResult.NotYourTurn;
            if (!StonePlacement.IsFree(_settings, _stones.Values, position, _settings.StoneRadius)) return CommandResult.InvalidPlacement;

            _triggers.Clear();
            int id = _nextStoneId++;
            _stones[id] = new StoneData(id, player, position, Vector2.Zero, _settings.StoneRadius);
            outcome = EndPlacement();
            return CommandResult.Ok;
        }

        /// <summary>The placer ran out of time: the bonus stone is forfeited and the turn ends.</summary>
        public CommandResult SkipPlacement(out TurnOutcome outcome)
        {
            outcome = TurnOutcome.None;
            if (Phase != MatchPhase.Placing) return CommandResult.WrongPhase;
            _triggers.Clear();
            outcome = EndPlacement();
            return CommandResult.Ok;
        }

        private TurnOutcome EndPlacement()
        {
            int next = _afterPlacement;
            _placer = NoPlayer;
            _afterPlacement = NoPlayer;
            return EndTurn(next);
        }

        /// <summary>
        /// 깨져라, 경화수월: each holder with a charge who lost a stone this turn gets all their stones back where they
        /// were before it. Opponents' stones stay where they ended up; a restored stone that would overlap one moves aside.
        /// </summary>
        private List<int> RewindLosers(Dictionary<int, StoneData> beforeTurn, Dictionary<int, int> ownerBefore, IReadOnlyCollection<int> outStoneIds)
        {
            var rewound = new List<int>();
            foreach (var (player, instance) in RuleHolders(AugmentRule.RewindOnLoss))
            {
                if (!instance.CanUse) continue;
                bool lostOne = false;
                foreach (int id in outStoneIds)
                {
                    if (ownerBefore.TryGetValue(id, out int owner) && owner == player) lostOne = true;
                }
                if (!lostOne) continue;

                instance.Consume();
                _triggers.Add(new AugmentTrigger(player, instance.Def.Id));
                rewound.Add(player);
                foreach (var before in beforeTurn.Values)
                {
                    if (before.Owner == player) _stones.Remove(before.Id);
                }
                // Stones whose old spot is free go straight back first, so a displaced one never pushes a neighbour aside.
                var blocked = new List<StoneData>();
                foreach (var before in beforeTurn.Values)
                {
                    if (before.Owner != player) continue;
                    if (StonePlacement.IsFree(_settings, _stones.Values, before.Position, before.Radius))
                        _stones[before.Id] = before.WithMotion(before.Position, Vector2.Zero);
                    else blocked.Add(before);
                }
                foreach (var before in blocked)
                {
                    if (StonePlacement.TryFindSpot(_settings, _stones.Values, before.Position, before.Radius, false, before.Radius * 2f, out var spot))
                        _stones[before.Id] = before.WithMotion(spot, Vector2.Zero);
                }
            }
            return rewound;
        }

        private IEnumerable<(int player, AugmentInstance instance)> RuleHolders(AugmentRule rule)
        {
            if (_augments == null) yield break;
            for (int player = 0; player < _loadouts.Length; player++)
            {
                if (PassivesOff(player)) continue;
                foreach (var instance in _loadouts[player].Items)
                {
                    if (instance.Def.Rule == rule) yield return (player, instance);
                }
            }
        }

        /// <summary>
        /// 내가 만든 내 세상이야: called at every turn end. A "턴" here is one full rotation (every player shoots once).
        /// A holder's stone must stay in a corner zone at every turn end; every rotation that ends with it there counts
        /// once, the rotation it entered in included. Leaving the zone or changing hands starts over.
        /// Reaching the count wins the round; several holders reaching it at the same rotation end draw it.
        /// </summary>
        private TurnOutcome CountCornerTurnEnd()
        {
            var counts = new Dictionary<int, CornerCount>();
            // Switched-off holders neither gain nor lose progress until their passives come back.
            foreach (var pair in _cornerTurns)
            {
                if (PassivesOff(pair.Value.Owner)) counts[pair.Key] = pair.Value;
            }
            var winners = new List<ChargeUse>();
            _rotation.Add(CurrentPlayer);
            bool rotationEnds = true;
            for (int player = 0; player < _settings.PlayerCount; player++)
            {
                if (IsStillIn(player) && !_rotation.Contains(player)) rotationEnds = false;
            }
            if (rotationEnds) _rotation.Clear();
            float half = _settings.BoardHalfSize;
            foreach (var (player, instance) in RuleHolders(AugmentRule.CornerWin))
            {
                if (half <= 0f) break;
                if (!IsStillIn(player)) continue;
                float inner = half - instance.Def.RuleZoneFor(half);
                foreach (var stone in _stones.Values)
                {
                    if (stone.Owner != player) continue;
                    if (MathF.Abs(stone.Position.X) < inner || MathF.Abs(stone.Position.Y) < inner) continue;
                    var count = _cornerTurns.TryGetValue(stone.Id, out var previous) && previous.Owner == player
                        ? previous
                        : new CornerCount(player, 0);
                    if (rotationEnds) count = new CornerCount(player, count.Rotations + 1);
                    counts[stone.Id] = count;
                    if (count.Rotations >= instance.Def.RuleTurns && !winners.Exists(w => w.Player == player))
                        winners.Add(new ChargeUse(player, instance.Def.Id));
                }
            }
            _cornerTurns = counts;
            if (winners.Count == 0) return TurnOutcome.None;
            foreach (var winner in winners)
            {
                var trigger = new AugmentTrigger(winner.Player, winner.AugmentId);
                _triggers.Add(trigger);
                _roundDecidedBy.Add(trigger);
            }
            var finishers = new List<int>();
            foreach (var winner in winners) finishers.Add(winner.Player);
            return Finish(finishers);
        }

        private readonly struct CornerCount
        {
            public int Owner { get; }
            public int Rotations { get; }

            public CornerCount(int owner, int rotations)
            {
                Owner = owner;
                Rotations = rotations;
            }
        }

        /// <summary>Rotations (every player shot once) that ended with the stone in a corner zone, for 내가 만든 내 세상이야.</summary>
        public int CornerTurns(int stoneId) => _cornerTurns.TryGetValue(stoneId, out var entry) ? entry.Rotations : 0;

        public int AliveCount(int player)
        {
            int count = 0;
            foreach (var stone in _stones.Values)
            {
                if (stone.Owner == player) count++;
            }
            return count;
        }

        private CommandResult ValidateChargeUses(IReadOnlyList<ChargeUse> uses)
        {
            if (uses.Count == 0) return CommandResult.Ok;
            var pending = new Dictionary<AugmentInstance, int>();
            foreach (var use in uses)
            {
                if (use.Player < 0 || use.Player >= _loadouts.Length || PassivesOff(use.Player)) return CommandResult.InvalidAugment;
                var instance = _loadouts[use.Player].Find(use.AugmentId);
                if (instance == null || instance.Def.Kind != AugmentKind.Passive || !instance.TracksCharges)
                    return CommandResult.InvalidAugment;
                pending.TryGetValue(instance, out int already);
                if (already + 1 > instance.ChargesLeft) return CommandResult.NoCharges;
                pending[instance] = already + 1;
            }
            return CommandResult.Ok;
        }

        private TurnOutcome ResolveTurn(int forcedNext, AugmentDef knockoutOrLose, bool knockedOutOpponent)
        {
            BreakExpiringStones();
            var eliminated = new List<int>();
            for (int player = 0; player < _settings.PlayerCount; player++)
            {
                if (IsStillIn(player) && AliveCount(player) == 0) eliminated.Add(player);
            }
            if (knockoutOrLose != null && !knockedOutOpponent)
            {
                // 진.보 missed: the shooter is out of this round with whoever else just lost their last stone.
                var miss = new AugmentTrigger(CurrentPlayer, knockoutOrLose.Id, failed: true);
                _triggers.Add(miss);
                _roundDecidedBy.Add(miss);
                if (!eliminated.Contains(CurrentPlayer)) eliminated.Add(CurrentPlayer);
            }
            if (eliminated.Count > 0)
            {
                var outcome = Eliminate(eliminated);
                if (outcome != TurnOutcome.None) return outcome;
            }

            if (knockoutOrLose != null && IsStillIn(CurrentPlayer))
            {
                _triggers.Add(new AugmentTrigger(CurrentPlayer, knockoutOrLose.Id));
                _placer = CurrentPlayer;
                _afterPlacement = forcedNext;
                Phase = MatchPhase.Placing;
                return TurnOutcome.AwaitingPlacement;
            }

            return EndTurn(forcedNext);
        }

        /// <summary>Everything that happens once a turn is really over: corner counting, then the next player.</summary>
        private TurnOutcome EndTurn(int forcedNext)
        {
            var corner = CountCornerTurnEnd();
            if (corner != TurnOutcome.None) return corner;

            // Strict alternation: knocking out a stone never grants an extra turn (only a rewind takes one).
            return AdvanceTurn(forcedNext);
        }

        private bool IsStillIn(int player) => _ranks[player] == 0;

        /// <summary>
        /// The last turn of an "N턴" augment started this turn. One 턴 is a full rotation: every player still in the round
        /// shoots once (docs/GDD.md §4.6), so in a 1v1 "3턴" is 나-상대-나-상대-나-상대 counting the current turn.
        /// Players knocked out later don't shorten what was already granted.
        /// </summary>
        private int LastTurnOf(int rotations)
        {
            int playing = 0;
            for (int player = 0; player < _settings.PlayerCount; player++)
            {
                if (IsStillIn(player)) playing++;
            }
            return Turn + rotations * Math.Max(playing, 1) - 1;
        }

        private int StillInCount()
        {
            int count = 0;
            for (int player = 0; player < _settings.PlayerCount; player++)
            {
                if (IsStillIn(player)) count++;
            }
            return count;
        }

        /// <summary>
        /// These players lost their last stone together: they share the worst open placing. If that was everyone
        /// still playing, nobody placed above anybody and the round is a draw (docs/GDD.md §3.1).
        /// </summary>
        private TurnOutcome Eliminate(List<int> players)
        {
            if (players.Count >= StillInCount()) return DrawRound();
            int rank = _bottomRank - players.Count + 1;
            foreach (int player in players) LeaveRound(player, rank);
            _bottomRank -= players.Count;
            return EndRoundIfDecided();
        }

        /// <summary>These players won their way out (corner win) together: they share the best open placing.</summary>
        private TurnOutcome Finish(List<int> players)
        {
            if (players.Count >= StillInCount()) return DrawRound();
            foreach (int player in players) LeaveRound(player, _topRank);
            _topRank += players.Count;
            return EndRoundIfDecided();
        }

        /// <summary>Placed players are done for the round; whatever stones they still had leave the board.</summary>
        private void LeaveRound(int player, int rank)
        {
            _ranks[player] = rank;
            var ids = new List<int>();
            foreach (var stone in _stones.Values)
            {
                if (stone.Owner == player) ids.Add(stone.Id);
            }
            foreach (int id in ids) _stones.Remove(id);
        }

        private TurnOutcome EndRoundIfDecided()
        {
            if (StillInCount() > 1) return TurnOutcome.None;
            for (int player = 0; player < _settings.PlayerCount; player++)
            {
                if (IsStillIn(player)) _ranks[player] = _topRank;
            }
            return EndRound();
        }

        /// <summary>Everyone has a placing: hand out rank points and see whether the match is over.</summary>
        private TurnOutcome EndRound()
        {
            _cornerTurns.Clear();
            int firsts = 0;
            RoundWinner = NoPlayer;
            for (int player = 0; player < _settings.PlayerCount; player++)
            {
                _roundPoints[player] = _settings.PlayerCount - _ranks[player];
                _scores[player] += _roundPoints[player];
                if (_ranks[player] == 1)
                {
                    firsts++;
                    RoundWinner = player;
                }
            }
            if (firsts != 1) RoundWinner = NoPlayer;

            // The top score at or past the target wins; a tie for it plays another round.
            int best = NoPlayer;
            bool tied = false;
            for (int player = 0; player < _settings.PlayerCount; player++)
            {
                if (best == NoPlayer || _scores[player] > _scores[best]) { best = player; tied = false; }
                else if (_scores[player] == _scores[best]) tied = true;
            }
            if (!tied && _scores[best] >= _settings.PointsToWin)
            {
                MatchWinner = best;
                Phase = MatchPhase.MatchEnd;
                return TurnOutcome.MatchWon;
            }
            Phase = MatchPhase.RoundEnd;
            return TurnOutcome.RoundWon;
        }

        private TurnOutcome DrawRound()
        {
            _cornerTurns.Clear();
            Array.Clear(_ranks, 0, _ranks.Length);
            Array.Clear(_roundPoints, 0, _roundPoints.Length);
            RoundWinner = NoPlayer;
            Phase = MatchPhase.RoundEnd;
            return TurnOutcome.RoundDraw;
        }

        /// <summary>Worst placing of the last round (first such seat), or NoPlayer after a draw.</summary>
        private int LastPlace()
        {
            int last = NoPlayer;
            for (int player = 0; player < _settings.PlayerCount; player++)
            {
                if (_ranks[player] > 0 && (last == NoPlayer || _ranks[player] > _ranks[last])) last = player;
            }
            return last;
        }

        /// <summary>The next seat after this one that is still in the round.</summary>
        private int NextPlayer(int after)
        {
            for (int step = 1; step <= _settings.PlayerCount; step++)
            {
                int player = (after + step) % _settings.PlayerCount;
                if (IsStillIn(player)) return player;
            }
            return after;
        }

        /// <summary>The turn timer ran out before a shot (docs/GDD.md §2.2): the turn passes, nothing moves.</summary>
        public CommandResult SkipTurn() => SkipTurn(out _);

        public CommandResult SkipTurn(out TurnOutcome outcome)
        {
            outcome = TurnOutcome.None;
            if (Phase != MatchPhase.Aim) return CommandResult.WrongPhase;
            if (IsReserving) ReserveRandomShot();
            outcome = PassWithoutShot();
            return CommandResult.Ok;
        }

        /// <summary>
        /// 늦게 내는 권리: store this reserving turn's shot and end the turn. Nothing moves now; the shot is played as is
        /// after the holder's next turn.
        /// </summary>
        public CommandResult ReserveShot(int player, int stoneId, Vector2 direction, float power, out TurnOutcome outcome)
        {
            outcome = TurnOutcome.None;
            if (Phase != MatchPhase.Aim) return CommandResult.WrongPhase;
            if (player != CurrentPlayer) return CommandResult.NotYourTurn;
            if (!IsReserving) return CommandResult.WrongPhase;
            if (!_stones.TryGetValue(stoneId, out var stone) || stone.Owner != player || !stone.CanBeShot)
                return CommandResult.InvalidStone;
            if (float.IsNaN(power) || power <= 0f || power > 1f || !(direction.Length() > 0f)) return CommandResult.InvalidStone;

            _reserved.Add(new ReservedShot(player, stoneId, Vector2.Normalize(direction), power));
            outcome = PassWithoutShot();
            return CommandResult.Ok;
        }

        /// <summary>Out of time while reserving: one of the player's stones gets a random direction and power.</summary>
        private void ReserveRandomShot()
        {
            var shootable = _stones.Values.Where(s => s.Owner == CurrentPlayer && s.CanBeShot).ToList();
            if (shootable.Count == 0 || _augments == null) return;
            var random = _augments.Random;
            var stone = shootable[random.Next(shootable.Count)];
            double angle = random.NextDouble() * Math.PI * 2.0;
            float min = _lateDef.RandomShotMinPower, max = _lateDef.RandomShotMaxPower;
            float power = Math.Max(min + (float)random.NextDouble() * (max - min), float.Epsilon);
            _reserved.Add(new ReservedShot(CurrentPlayer, stone.Id, new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)), power));
        }

        /// <summary>The aiming turn ends with nothing moving (timer, 늦게 내는 권리, a reserved shot).</summary>
        private TurnOutcome PassWithoutShot()
        {
            TurnOutcome outcome;
            _triggers.Clear();
            BreakExpiringStones();
            outcome = EliminateEmptied();
            if (outcome != TurnOutcome.None) return outcome;
            // A turn without a shot still ends: stones resting in a corner keep counting.
            outcome = CountCornerTurnEnd();
            if (outcome == TurnOutcome.None) outcome = AdvanceTurn(NoPlayer);
            return outcome;
        }

        private TurnOutcome AdvanceTurn(int forcedNext)
        {
            if (CountStandoffTurn())
            {
                // The next turn waits for the vote; a declined vote picks up from here.
                _standoffForced = forcedNext;
                _standoffVotes.Clear();
                Phase = MatchPhase.StandoffVote;
                return TurnOutcome.StandoffVote;
            }
            return StepToNextTurn(forcedNext);
        }

        private TurnOutcome StepToNextTurn(int forcedNext)
        {
            // 늦게 내는 권리: the holder's returning turn is over, however it ended. The stored shots go now.
            if (_lateReturned && CurrentPlayer == _lateHolder)
            {
                foreach (var shot in _reserved) _replay.Enqueue(shot);
                _replaying = true;
                _replayForced = forcedNext;
                ClearLate();
            }
            if (_replaying) return PlayNextReserved(forcedNext);
            StepTurn(forcedNext != NoPlayer && IsStillIn(forcedNext) ? forcedNext : NextPlayer(CurrentPlayer));
            return PassBlockedTurns();
        }

        /// <summary>
        /// Start the next reserved shot that can still be played (its stone is on the board, still the owner's and not
        /// frozen, and the owner is still in) as its owner's turn, or go on to whoever is after the last one played
        /// (the holder if none was) once none is left.
        /// </summary>
        private TurnOutcome PlayNextReserved(int forcedNext)
        {
            // A rewind during a replayed shot claims the next turn, as it would have after a normal one.
            if (forcedNext != NoPlayer) _replayForced = forcedNext;
            while (_replay.Count > 0)
            {
                var shot = _replay.Dequeue();
                if (!IsStillIn(shot.Player) || !_stones.TryGetValue(shot.StoneId, out var stone) || stone.Owner != shot.Player || !stone.CanBeShot)
                    continue;
                // A played reservation is the owner's turn, start of turn included (it may bring a stone back, or
                // end an effect on the very stone: checked again below).
                StepTurn(shot.Player);
                if (!_stones.TryGetValue(shot.StoneId, out stone) || stone.Owner != shot.Player || !stone.CanBeShot)
                    return EndTurn(NoPlayer);
                ReplayingShot = shot;
                _shotStoneId = shot.StoneId;
                Phase = MatchPhase.Simulating;
                return TurnOutcome.ReservedShot;
            }

            _replaying = false;
            ReplayingShot = null;
            int forced = _replayForced;
            _replayForced = NoPlayer;
            StepTurn(forced != NoPlayer && IsStillIn(forced) ? forced : NextPlayer(CurrentPlayer));
            return PassBlockedTurns();
        }

        private void ClearLate()
        {
            _lateHolder = NoPlayer;
            _lateReturned = false;
            _lateDef = null;
            _reserved.Clear();
        }

        private void StepTurn(int next)
        {
            CurrentPlayer = next;
            Turn++;
            if (_lateHolder != NoPlayer && !_lateReturned)
            {
                // A holder out of the round never comes back for the shots: they are dropped.
                if (!IsStillIn(_lateHolder)) ClearLate();
                else if (next == _lateHolder) _lateReturned = true;
            }
            _turnEffects.Clear();
            ExpireEffects();
            _zones.RemoveAll(zone => zone.UntilTurn < Turn);
            Phase = MatchPhase.Aim;
            _shotReplaced = false;
            _shotStoneId = -1;
            ReturnIronHearts();
            RollReturn();
        }

        /// <summary>
        /// 돌바오 돌아오는 주파수, at the start of the holder's own turn while they have lost stones: one more stack, then
        /// a roll at stacks × chance. A hit brings one stone back at the free spot nearest the center and clears the stacks.
        /// Either way it is reported (a miss as failed) so every screen can show it. A stone 철심 is about to bring back
        /// doesn't count as lost, so with both the stacks only start from the second loss.
        /// </summary>
        private void RollReturn()
        {
            foreach (var (player, instance) in RuleHolders(AugmentRule.ReturnChance))
            {
                if (player != CurrentPlayer || !IsStillIn(player) || AliveCount(player) + WaitingIronHearts(player) >= _settings.StonesPerPlayer) continue;
                instance.AddStack();
                float chance = Math.Min(1f, instance.Stacks * instance.Def.RuleChance);
                bool returned = _augments.Random.NextDouble() < chance
                    && StonePlacement.TryFindSpot(_settings, _stones.Values, Vector2.Zero, _settings.StoneRadius, true, _settings.StoneRadius * 2f, out var spot)
                    && AddReturnedStone(player, spot);
                if (returned) instance.ClearStacks();
                _triggers.Add(new AugmentTrigger(player, instance.Def.Id, failed: !returned));
            }
        }

        private bool AddReturnedStone(int player, Vector2 spot)
        {
            int id = _nextStoneId++;
            _stones[id] = new StoneData(id, player, spot, Vector2.Zero, _settings.StoneRadius);
            return true;
        }

        /// <summary>
        /// A player whose remaining stones are all frozen has nothing to shoot; their turn passes at once
        /// instead of waiting out the timer (or forever, with no timer). Each pass also ages the effects.
        /// </summary>
        private TurnOutcome PassBlockedTurns()
        {
            _skippedPlayers.Clear();
            for (int i = 0; i < MaxBlockedPasses && !HasShootableStone(CurrentPlayer); i++)
            {
                _skippedPlayers.Add(CurrentPlayer);
                // A passed turn is still a turn end: breaking stones go, and corners count.
                BreakExpiringStones();
                var emptied = EliminateEmptied();
                if (emptied != TurnOutcome.None) return emptied;
                var corner = CountCornerTurnEnd();
                if (corner != TurnOutcome.None) return corner;
                // The holder can't shoot on their returning turn: it still ends, and the reserved shots still go.
                if (_lateReturned && CurrentPlayer == _lateHolder) return AdvanceTurn(NoPlayer);
                StepTurn(NextPlayer(CurrentPlayer));
            }
            return TurnOutcome.NextTurn;
        }

        /// <summary>
        /// False when every stone the current player has left is frozen, e.g. after freezing their own last one
        /// (얼음!): the turn has nothing left to do and should pass like a timed-out one.
        /// </summary>
        public bool CurrentPlayerCanShoot => HasShootableStone(CurrentPlayer);

        private bool HasShootableStone(int player)
        {
            foreach (var stone in _stones.Values)
            {
                if (stone.Owner == player && stone.CanBeShot) return true;
            }
            return false;
        }

        private void PrepareRound(int firstPlayer, int comebackPlayer)
        {
            _pendingFirstPlayer = firstPlayer;
            if (_augments == null)
            {
                BeginRound(firstPlayer);
                return;
            }

            Phase = MatchPhase.AugmentSelect;
            var rules = _augments.Rules;
            for (int player = 0; player < _offers.Length; player++)
            {
                bool comeback = player == comebackPlayer;
                var offer = _offers[player];
                offer.Picked = null;
                offer.RerollsLeft = comeback ? rules.ComebackRerolls : 0;
                offer.SetOptions(AugmentDraw.Draw(_pool, _loadouts[player], rules,
                    comeback ? rules.ComebackOptions : rules.OptionsPerOffer, _augments.Random));
            }
            // Nothing left to offer anyone (catalog exhausted): go straight to the round.
            if (AllOffersDone()) BeginRound(firstPlayer);
        }

        private void BeginRound(int firstPlayer)
        {
            Round++;
            Turn = 1;
            _roundFirstPlayer = firstPlayer;
            CurrentPlayer = firstPlayer;

            _stones.Clear();
            foreach (var stone in StoneLayout.CreateRows(_settings)) _stones.Add(stone.Id, stone);
            _roundStartSpots.Clear();
            foreach (var stone in _stones.Values) _roundStartSpots[stone.Id] = stone.Position;
            _ironHearts.Clear();
            _nextStoneId = _stones.Count == 0 ? 0 : _stones.Keys.Max() + 1;
            _turnEffects.Clear();
            _zones.Clear();
            _portals.Clear();
            ClearLate();
            ClearStandoff();
            _standoffTurns = 0;
            _inStandoff = false;
            LastRps = null;
            _replay.Clear();
            _replaying = false;
            ReplayingShot = null;
            _replayForced = NoPlayer;
            _placer = NoPlayer;
            _afterPlacement = NoPlayer;
            _cornerTurns.Clear();
            _roundDecidedBy.Clear();
            Array.Clear(_ranks, 0, _ranks.Length);
            Array.Clear(_roundPoints, 0, _roundPoints.Length);
            Array.Clear(_passivesOffUntil, 0, _passivesOffUntil.Length);
            _topRank = 1;
            _bottomRank = _settings.PlayerCount;
            _rotation.Clear();
            foreach (var loadout in _loadouts) loadout.RechargeAll();

            Phase = MatchPhase.Aim;
            _shotReplaced = false;
            _shotStoneId = -1;
            _skippedPlayers.Clear();
        }

        private bool AllOffersDone()
        {
            foreach (var offer in _offers)
            {
                if (!offer.IsDone) return false;
            }
            return true;
        }

        private bool WindowMatches(AugmentWindow window) =>
            (window == AugmentWindow.Aim && Phase == MatchPhase.Aim)
            || (window == AugmentWindow.Simulating && Phase == MatchPhase.Simulating);

        /// <summary>
        /// 가위바위보 결판: one more turn is over. Counts the turns played with the last two players on one stone each
        /// (the turn that brought them there doesn't count; anything else, such as either getting a second stone back,
        /// starts over) and says whether the vote is due. The vote waits while 늦게 내는 권리's shots are pending.
        /// </summary>
        private bool CountStandoffTurn()
        {
            var rules = _settings.Standoff;
            if (rules == null) return false;
            var pair = new List<int>();
            for (int player = 0; player < _settings.PlayerCount; player++)
            {
                if (IsStillIn(player)) pair.Add(player);
            }
            if (pair.Count != 2 || AliveCount(pair[0]) != 1 || AliveCount(pair[1]) != 1)
            {
                _inStandoff = false;
                _standoffTurns = 0;
                return false;
            }
            if (!_inStandoff)
            {
                _inStandoff = true;
                _standoffTurns = 0;
                return false;
            }
            _standoffTurns++;
            if (_standoffTurns < rules.Turns || _lateHolder != NoPlayer || _replaying) return false;
            _standoffPlayers = pair.ToArray();
            return true;
        }

        /// <summary>One of the two answers the standoff vote. A no ends it at once (the count starts over).</summary>
        public CommandResult VoteStandoff(int player, bool agree, out TurnOutcome outcome)
        {
            outcome = TurnOutcome.None;
            if (Phase != MatchPhase.StandoffVote) return CommandResult.WrongPhase;
            if (Array.IndexOf(_standoffPlayers, player) < 0) return CommandResult.NotYourTurn;
            if (_standoffVotes.ContainsKey(player)) return CommandResult.WrongPhase;
            _standoffVotes[player] = agree;
            if (!agree)
            {
                outcome = DeclineStandoff();
                return CommandResult.Ok;
            }
            if (_standoffVotes.Count < _standoffPlayers.Length) return CommandResult.Ok;
            _rpsPicks.Clear();
            LastRps = null;
            Phase = MatchPhase.Rps;
            outcome = TurnOutcome.Rps;
            return CommandResult.Ok;
        }

        /// <summary>The vote ran out of time: whoever hasn't answered declines.</summary>
        public CommandResult ExpireStandoffVote(out TurnOutcome outcome)
        {
            outcome = TurnOutcome.None;
            if (Phase != MatchPhase.StandoffVote) return CommandResult.WrongPhase;
            outcome = DeclineStandoff();
            return CommandResult.Ok;
        }

        private TurnOutcome DeclineStandoff()
        {
            int forced = _standoffForced;
            ClearStandoff();
            _standoffTurns = 0;
            return StepToNextTurn(forced);
        }

        /// <summary>One of the two picks a hand. Once both have, the throw is resolved: a tie throws again.</summary>
        public CommandResult PickHand(int player, RpsHand hand, out TurnOutcome outcome)
        {
            outcome = TurnOutcome.None;
            if (Phase != MatchPhase.Rps) return CommandResult.WrongPhase;
            if (Array.IndexOf(_standoffPlayers, player) < 0) return CommandResult.NotYourTurn;
            if (_rpsPicks.ContainsKey(player)) return CommandResult.WrongPhase;
            _rpsPicks[player] = hand;
            if (_rpsPicks.Count == _standoffPlayers.Length) outcome = ResolveThrow();
            return CommandResult.Ok;
        }

        /// <summary>Picking ran out of time: whoever hasn't picked gets a random hand, then the throw is resolved.</summary>
        public CommandResult ExpireRps(out TurnOutcome outcome)
        {
            outcome = TurnOutcome.None;
            if (Phase != MatchPhase.Rps) return CommandResult.WrongPhase;
            foreach (int player in _standoffPlayers)
            {
                if (!_rpsPicks.ContainsKey(player)) _rpsPicks[player] = (RpsHand)_standoffRandom.Next(RpsRules.HandCount);
            }
            outcome = ResolveThrow();
            return CommandResult.Ok;
        }

        private TurnOutcome ResolveThrow()
        {
            int a = _standoffPlayers[0], b = _standoffPlayers[1];
            var result = new RpsResult(a, _rpsPicks[a], b, _rpsPicks[b]);
            LastRps = result;
            _rpsPicks.Clear();
            if (result.IsTie) return TurnOutcome.Rps;
            int loser = result.Winner == a ? b : a;
            ClearStandoff();
            _standoffTurns = 0;
            // The loser places as if their last stone had gone; the winner takes the round's top open placing.
            return Eliminate(new List<int> { loser });
        }

        private void ClearStandoff()
        {
            _standoffPlayers = Array.Empty<int>();
            _standoffVotes.Clear();
            _rpsPicks.Clear();
            _standoffForced = NoPlayer;
        }

        /// <summary>Touch-ended effects (미스디렉션) end on stones that touched, were shot, or were reported given away.</summary>
        private void EndTouchedEffects(IReadOnlyList<StoneContact> contacts, IReadOnlyCollection<int> revealedStoneIds)
        {
            var effectIds = new HashSet<string>();
            foreach (var loadout in _loadouts)
            {
                foreach (var instance in loadout.Items)
                {
                    if (instance.Def.TargetEffectEndsOnTouch) effectIds.Add(instance.Def.TargetEffectId);
                }
            }
            if (effectIds.Count == 0) return;

            var disturbed = new HashSet<int>(revealedStoneIds) { _shotStoneId };
            foreach (var contact in contacts)
            {
                disturbed.Add(contact.A);
                disturbed.Add(contact.B);
            }
            foreach (int id in disturbed)
            {
                if (!_stones.TryGetValue(id, out var stone)) continue;
                var kept = stone.Effects.Where(e => !effectIds.Contains(e.Id)).ToList();
                if (kept.Count != stone.Effects.Count) _stones[id] = stone.WithEffects(kept);
            }
        }

        private void AddEffect(StoneData target, StoneEffect effect)
        {
            var effects = new List<StoneEffect>();
            foreach (var existing in target.Effects)
            {
                // Re-applying the same effect refreshes it instead of stacking.
                if (existing.Id != effect.Id) effects.Add(existing);
            }
            effects.Add(effect);
            _stones[target.Id] = target.WithEffects(effects);
        }

        /// <summary>
        /// 존: a stone whose effect breaks it at the end leaves the board when the effect's last turn ends. Called at
        /// every turn end before anyone is judged out of stones, so breaking your last stone loses like any other loss.
        /// </summary>
        private void BreakExpiringStones()
        {
            var broken = new List<int>();
            foreach (var stone in _stones.Values)
            {
                foreach (var effect in stone.Effects)
                {
                    if (!StoneEffects.BreaksOnExpiry(effect.Id) || effect.UntilTurn > Turn) continue;
                    broken.Add(stone.Id);
                    break;
                }
            }
            var ownerBefore = new Dictionary<int, int>(broken.Count);
            foreach (int id in broken) ownerBefore[id] = _stones[id].Owner;
            foreach (int id in broken) _stones.Remove(id);
            NoteIronHeartLosses(broken, ownerBefore);
        }

        /// <summary>
        /// 철심: the first stone each holder loses this round (and that a rewind didn't bring back) starts waiting.
        /// Stones a rule kept on the board (cushion, rope) never get here.
        /// </summary>
        private void NoteIronHeartLosses(IEnumerable<int> lostIds, Dictionary<int, int> ownerBefore)
        {
            foreach (var (player, instance) in RuleHolders(AugmentRule.IronHeart))
            {
                if (!instance.CanUse || _ironHearts.ContainsKey(player) || !IsStillIn(player)) continue;
                foreach (int id in lostIds)
                {
                    if (_stones.ContainsKey(id) || !ownerBefore.TryGetValue(id, out int owner) || owner != player) continue;
                    _ironHearts[player] = new IronHeartReturn(id, LastTurnOf(instance.Def.RuleTurns) + 1, instance);
                    break;
                }
            }
        }

        /// <summary>
        /// 철심: at the start of the turn after the last waiting turn end, the stone comes back to where it started the
        /// round (or the nearest free spot), and the charge is spent: that is what switches the holder's boost on.
        /// A holder already out of the round gets nothing back; with no free spot at all it waits another turn.
        /// </summary>
        private void ReturnIronHearts()
        {
            if (_ironHearts.Count == 0) return;
            foreach (int player in new List<int>(_ironHearts.Keys))
            {
                var pending = _ironHearts[player];
                if (!IsStillIn(player))
                {
                    _ironHearts.Remove(player);
                    continue;
                }
                if (pending.ReturnTurn > Turn) continue;
                _roundStartSpots.TryGetValue(pending.StoneId, out var home);
                float radius = _settings.StoneRadius;
                bool found = StonePlacement.TryFindSpot(_settings, _stones.Values, home, radius, true, radius * 2f, out var spot)
                    || StonePlacement.TryFindSpot(_settings, _stones.Values, Vector2.Zero, radius, true, radius * 2f, out spot);
                if (!found) continue;
                _stones[pending.StoneId] = new StoneData(pending.StoneId, player, spot, Vector2.Zero, radius);
                pending.Instance.Consume();
                _ironHearts.Remove(player);
                _triggers.Add(new AugmentTrigger(player, pending.Instance.Def.Id));
            }
        }

        /// <summary>Stones a 철심 holder lost and is still waiting to get back (0 or 1).</summary>
        private int WaitingIronHearts(int player) => _ironHearts.ContainsKey(player) ? 1 : 0;

        /// <summary>Players still in who have no stones left lose together (a turn end with no shot to resolve).</summary>
        private TurnOutcome EliminateEmptied()
        {
            var eliminated = new List<int>();
            for (int player = 0; player < _settings.PlayerCount; player++)
            {
                if (IsStillIn(player) && AliveCount(player) == 0) eliminated.Add(player);
            }
            return eliminated.Count > 0 ? Eliminate(eliminated) : TurnOutcome.None;
        }

        private void ExpireEffects()
        {
            var ids = new List<int>(_stones.Keys);
            foreach (int id in ids)
            {
                var stone = _stones[id];
                if (stone.Effects.Count == 0) continue;
                var kept = new List<StoneEffect>();
                foreach (var effect in stone.Effects)
                {
                    if (effect.UntilTurn >= Turn) kept.Add(effect);
                }
                if (kept.Count != stone.Effects.Count) _stones[id] = stone.WithEffects(kept);
            }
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
