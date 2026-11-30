using System;
using System.Collections.Generic;
using Alkkagi.Core;
using Alkkagi.Net;
using UnityEngine;

namespace Alkkagi.Gameplay
{
    public enum MatchView
    {
        Connecting,
        Lobby,
        Aiming,
        Simulating,
        WaitingForResult,
        RoundOver,
        MatchOver,
    }

    /// <summary>
    /// Client side of a match: turns authority messages into board state and local shots into
    /// requests. Knows only IGameNetwork, never a concrete transport (CLAUDE.md rule 5).
    /// </summary>
    public sealed class MatchController : MonoBehaviour
    {
        [SerializeField] private Board _board;
        [SerializeField] private ShootController _shooter;

        private readonly List<string> _playerIds = new List<string>();
        private readonly List<StoneData> _liveBuffer = new List<StoneData>();
        private readonly List<int> _outBuffer = new List<int>();
        private IGameNetwork _net;
        private int _lastSeq;

        public event Action StateChanged;

        public MatchView View { get; private set; } = MatchView.Connecting;
        public int Round { get; private set; }
        public int CurrentPlayer { get; private set; } = MatchState.NoPlayer;
        /// <summary>Last round winner index, or NoPlayer for a draw.</summary>
        public int RoundWinner { get; private set; } = MatchState.NoPlayer;
        public int MatchWinner { get; private set; } = MatchState.NoPlayer;
        public IReadOnlyList<string> PlayerIds => _playerIds;
        public IReadOnlyDictionary<string, int> Score { get; private set; } = new Dictionary<string, int>();

        public bool IsLocalTurn => CurrentPlayer >= 0 && _net != null && Contains(_net.LocalPlayerIds, _playerIds[CurrentPlayer]);
        public bool IsBotTurn => CurrentPlayer >= 0 && _botPlayerIds.Contains(_playerIds[CurrentPlayer]);
        /// <summary>A person on this device should act now (not a bot, not a remote player).</summary>
        public bool IsHumanTurn => IsLocalTurn && !IsBotTurn;

        private readonly HashSet<string> _botPlayerIds = new HashSet<string>();
        private readonly Dictionary<string, string> _labels = new Dictionary<string, string>();

        /// <summary>Players driven by a bot on this device; human input is blocked on their turns.</summary>
        public void SetBotPlayers(IEnumerable<string> playerIds)
        {
            _botPlayerIds.Clear();
            foreach (var id in playerIds) _botPlayerIds.Add(id);
        }

        /// <summary>Display names per player id, e.g. "나" / "봇".</summary>
        public void SetPlayerLabel(string playerId, string label) => _labels[playerId] = label;

        public string GetPlayerLabel(int playerIndex)
        {
            if (playerIndex < 0 || playerIndex >= _playerIds.Count) return string.Empty;
            return _labels.TryGetValue(_playerIds[playerIndex], out var label) ? label : $"P{playerIndex + 1}";
        }

        /// <summary>Called once by the bootstrap before Start.</summary>
        public void Bind(IGameNetwork net)
        {
            _net = net;
            _net.OnRoomState += HandleRoomState;
            _net.OnRoundStart += HandleRoundStart;
            _net.OnTurnStart += HandleTurnStart;
            _net.OnTurnResult += HandleTurnResult;
            _net.OnRoundEnd += HandleRoundEnd;
            _net.OnMatchEnd += HandleMatchEnd;
            _net.OnError += HandleError;
        }

        /// <summary>Lobby: start. Round over: next round. Match over: rematch.</summary>
        public void Ready() => _net.SendReady();

        private void Awake()
        {
            _shooter.SelectionFilter = CanSelect;
        }

        private void OnEnable()
        {
            GameEvents.OnShoot += HandleLocalShot;
            GameEvents.OnSettled += HandleSettled;
        }

        private void OnDisable()
        {
            GameEvents.OnShoot -= HandleLocalShot;
            GameEvents.OnSettled -= HandleSettled;
        }

        private void OnDestroy()
        {
            if (_net == null) return;
            _net.OnRoomState -= HandleRoomState;
            _net.OnRoundStart -= HandleRoundStart;
            _net.OnTurnStart -= HandleTurnStart;
            _net.OnTurnResult -= HandleTurnResult;
            _net.OnRoundEnd -= HandleRoundEnd;
            _net.OnMatchEnd -= HandleMatchEnd;
            _net.OnError -= HandleError;
        }

        private bool CanSelect(Stone stone) =>
            View == MatchView.Aiming && IsHumanTurn && stone.Owner == CurrentPlayer;

        // ---- Local events -> requests ----

        private void HandleLocalShot(Stone stone, Shot shot)
        {
            if (View != MatchView.Aiming) return;
            _net.SendShoot(new ShootMsg
            {
                stoneId = stone.Id,
                dirX = shot.Direction.X,
                dirY = shot.Direction.Y,
                power = shot.Power01,
            });
            SetView(MatchView.Simulating);
        }

        private void HandleSettled(SettleState state)
        {
            if (View != MatchView.Simulating) return;

            _board.CollectTurnState(_liveBuffer, _outBuffer);
            var msg = new TurnCommitMsg();
            foreach (var s in _liveBuffer) msg.stones.Add(ToDto(s));
            msg.outStoneIds.AddRange(_outBuffer);

            // Set before sending: a local authority may answer synchronously inside SendTurnCommit.
            SetView(MatchView.WaitingForResult);
            _net.SendTurnCommit(msg);
        }

        // ---- Authority messages -> state ----

        private bool Accept(AuthorityMessage msg)
        {
            // NETWORK.md: drop anything whose seq goes backwards.
            if (msg.seq <= _lastSeq) return false;
            _lastSeq = msg.seq;
            return true;
        }

        private void HandleRoomState(RoomStateMsg msg)
        {
            if (!Accept(msg)) return;
            _playerIds.Clear();
            foreach (var p in msg.players) _playerIds.Add(p.playerId);
            if (View == MatchView.Connecting) SetView(MatchView.Lobby);
            else StateChanged?.Invoke();
        }

        private void HandleRoundStart(RoundStartMsg msg)
        {
            if (!Accept(msg)) return;
            Round = msg.round;
            RoundWinner = MatchState.NoPlayer;
            MatchWinner = MatchState.NoPlayer;
            var stones = new List<StoneData>(msg.stones.Count);
            foreach (var dto in msg.stones) stones.Add(FromDto(dto));
            _board.Spawn(stones);
        }

        private void HandleTurnStart(TurnStartMsg msg)
        {
            if (!Accept(msg)) return;
            CurrentPlayer = _playerIds.IndexOf(msg.playerId);
            SetView(MatchView.Aiming);
        }

        private void HandleTurnResult(TurnResultMsg msg)
        {
            if (!Accept(msg)) return;
            var stones = new List<StoneData>(msg.stones.Count);
            foreach (var dto in msg.stones) stones.Add(FromDto(dto));
            _board.ApplyConfirmedState(stones);
        }

        private void HandleRoundEnd(RoundEndMsg msg)
        {
            if (!Accept(msg)) return;
            RoundWinner = msg.winnerId == null ? MatchState.NoPlayer : _playerIds.IndexOf(msg.winnerId);
            Score = msg.score;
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
        };

        private StoneData FromDto(StoneDto d) =>
            new StoneData(d.id, _playerIds.IndexOf(d.owner),
                new System.Numerics.Vector2(d.x, d.y), new System.Numerics.Vector2(d.vx, d.vy), d.radius);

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
