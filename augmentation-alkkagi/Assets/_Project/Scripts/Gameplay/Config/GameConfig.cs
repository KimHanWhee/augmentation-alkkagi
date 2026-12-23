using System.Collections.Generic;
using Alkkagi.Core;
using Alkkagi.Core.Augments;
using UnityEngine;

namespace Alkkagi.Gameplay.Config
{
    [CreateAssetMenu(menuName = "Alkkagi/Game Config", fileName = "GameConfig")]
    public sealed class GameConfig : ScriptableObject
    {
        [Header("Board")]
        [Tooltip("Half the side length of the square board, in Unity units.")]
        [SerializeField, Min(0.5f)] private float _boardHalfSize = 4f;
        [SerializeField, Min(1)] private int _stonesPerPlayer = 5;

        [Header("Match")]
        [SerializeField, Min(1)] private int _roundsToWin = 3;

        [Header("Augments (docs/GDD.md §4.1-4.2)")]
        [SerializeField, Min(1)] private int _augmentOptions = 3;
        [Tooltip("Options for the previous round's loser.")]
        [SerializeField, Min(1)] private int _comebackOptions = 4;
        [SerializeField, Min(0)] private int _comebackRerolls = 1;
        [SerializeField, Min(0)] private int _maxActiveAugments = 5;

        [Header("Spawn layout")]
        [Tooltip("Distance from the board center to each player's starting row.")]
        [SerializeField, Min(0f)] private float _spawnRowOffset = 2.4f;
        [Tooltip("Horizontal distance between stones in a row.")]
        [SerializeField, Min(0f)] private float _spawnSpacing = 1.2f;
        [Tooltip("Per seat: white, black, red, blue (matches the stone art). Turn badge and placeholder stones use these.")]
        [SerializeField] private Color[] _playerColors =
        {
            new Color(0.95f, 0.95f, 0.92f), new Color(0.15f, 0.15f, 0.18f),
            new Color(0.93f, 0.27f, 0.2f), new Color(0.2f, 0.56f, 0.95f),
        };

        [Header("View")]
        [Tooltip("Extra space around the board in the camera view, in Unity units.")]
        [SerializeField, Min(0f)] private float _cameraPadding = 1f;

        [Tooltip("미스디렉션 (reserved during the turn): seconds to pick the stone and spot once the stones stop; then the turn ends without it.")]
        [SerializeField, Min(1f)] private float _turnEndPickSeconds = 8f;

        [Header("Online (docs/NETWORK.md)")]
        [Tooltip("SNAPSHOT messages per second the shooter sends while stones move.")]
        [SerializeField, Min(1f)] private float _snapshotRate = 20f;
        [Tooltip("How fast remote stones close the gap to the latest snapshot (1/s). Higher = snappier, lower = smoother.")]
        [SerializeField, Min(0.1f)] private float _remoteSmoothing = 15f;
        [Tooltip("Longest a remote stone keeps moving on its last known velocity while waiting for the next snapshot, in seconds.")]
        [SerializeField, Min(0f)] private float _maxExtrapolation = 0.1f;
        [Tooltip("A remote stone whose new snapshot is this far (world units) from where it was heading jumps there instead of sliding (it went through a portal).")]
        [SerializeField, Min(0.1f)] private float _remoteJumpDistance = 1.2f;

        [Header("Online waiting room (docs/GDD.md §2.2)")]
        [Tooltip("Turn limits the host can choose, in seconds. 0 = no limit.")]
        [SerializeField] private int[] _turnSecondOptions = { 0, 15, 30, 60 };
        [Tooltip("Turn limit a new room starts with. Must be one of the options.")]
        [SerializeField, Min(0)] private int _defaultTurnSeconds = 30;
        [Tooltip("Augment pick limits the host can choose, in seconds. 0 = no limit.")]
        [SerializeField] private int[] _pickSecondOptions = { 0, 10, 15, 30 };
        [Tooltip("Pick limit a new room starts with. Must be one of the options.")]
        [SerializeField, Min(0)] private int _defaultPickSeconds = 15;
        [Tooltip("At this many seconds left the countdown turns red, the turn pill bumps every second and the shooter's screen edges flash.")]
        [SerializeField, Min(0)] private int _turnWarningSeconds = 10;
        [Tooltip("Seconds an end-match vote stays open before it lapses.")]
        [SerializeField, Min(1f)] private float _endVoteSeconds = 20f;
        [Header("가위바위보 결판")]
        [Tooltip("Turns (both players' shots together) the last two may play on one stone each before the vote opens. 0 = off.")]
        [SerializeField, Min(0)] private int _standoffTurns = 5;
        [Tooltip("Seconds to answer the vote; no answer counts as no.")]
        [SerializeField, Min(0f)] private float _standoffVoteSeconds = 10f;
        [Tooltip("Seconds to pick rock, paper or scissors; no pick gets a random hand.")]
        [SerializeField, Min(0f)] private float _rpsPickSeconds = 10f;
        [Tooltip("Online: a player's emotes closer together than this are dropped by the host.")]
        [SerializeField, Min(0f)] private float _emoteCooldownSeconds = 1.5f;
        [Tooltip("The host cannot switch off augments below this many.")]
        [SerializeField, Min(0)] private int _minEnabledAugments = 5;
        [Tooltip("Target scores the host can pick besides 자동 (rounds to win x (players - 1)).")]
        [SerializeField] private int[] _targetScoreOptions = { 3, 4, 5, 6, 7, 8, 9, 10, 12, 15, 20, 25, 30 };
        [Header("Board sizes (waiting room)")]
        [Tooltip("Half sizes the host can pick, smallest first: 작게, 보통, 크게, 아주 크게. Board art exists for each (tools/art/make_board.py).")]
        [SerializeField] private float[] _boardSizes = { 4f, 5f, 6f, 7f };
        [Tooltip("1-based option used automatically for 2 players / for 3-4 players.")]
        [SerializeField, Min(1)] private int _autoBoardSizeTwo = 2;
        [SerializeField, Min(1)] private int _autoBoardSizeMore = 3;
        [Tooltip("Stone rows sit at this share of the half size, snapped to the grid spacing.")]
        [SerializeField, Range(0.2f, 0.9f)] private float _spawnRowRatio = 0.6f;
        [SerializeField, Min(0.1f)] private float _gridSpacing = 0.6f;
        [Tooltip("With 3-4 players rows stay at least this far out, so rows on adjacent sides don't touch at the corners.")]
        [SerializeField, Min(0f)] private float _crowdedMinRowOffset = 3f;

        [Header("Feel")]
        [SerializeField] private FeelSettings _feel = new FeelSettings();

        [Header("Bot")]
        [SerializeField] private BotSettings _bots = new BotSettings();

        public float BoardHalfSize => _boardHalfSize;
        public float CameraPadding => _cameraPadding;
        public FeelSettings Feel => _feel;
        public BotSettings Bots => _bots;
        public float SnapshotInterval => 1f / _snapshotRate;
        public float TurnEndPickSeconds => _turnEndPickSeconds;
        public float RemoteSmoothing => _remoteSmoothing;
        public float MaxExtrapolation => _maxExtrapolation;
        public float RemoteJumpDistance => _remoteJumpDistance;
        public System.Collections.Generic.IReadOnlyList<int> TurnSecondOptions => _turnSecondOptions;
        public System.Collections.Generic.IReadOnlyList<int> PickSecondOptions => _pickSecondOptions;
        public int MinEnabledAugments => _minEnabledAugments;
        public int TurnWarningSeconds => _turnWarningSeconds;
        public int RoundsToWin => _roundsToWin;

        public Color GetPlayerColor(int player) => _playerColors[Mathf.Clamp(player, 0, _playerColors.Length - 1)];

        public BoardRules CreateBoardRules() => new BoardRules(_boardHalfSize);

        public AugmentRules ToAugmentRules() =>
            new AugmentRules(_augmentOptions, _comebackOptions, _comebackRerolls, _maxActiveAugments);

        public RoomRules ToRoomRules() =>
            new RoomRules(_turnSecondOptions, _pickSecondOptions, _minEnabledAugments, _endVoteSeconds, ToBoardSizing(), _targetScoreOptions,
                _emoteCooldownSeconds);

        public IReadOnlyList<int> TargetScoreOptions => _targetScoreOptions;

        public BoardSizing ToBoardSizing() =>
            new BoardSizing(_boardSizes, _autoBoardSizeTwo, _autoBoardSizeMore, _spawnRowRatio, _gridSpacing, _crowdedMinRowOffset);

        public IReadOnlyList<float> BoardSizes => _boardSizes;

        /// <summary>Camera half height per unit of board half size: keeps the board the same size on screen at any board size.</summary>
        public float CameraScale => (_boardHalfSize + _cameraPadding) / _boardHalfSize;

        /// <summary>Settings a freshly created online room starts with: default timers, every augment on.</summary>
        public RoomSettings DefaultRoomSettings() => new RoomSettings(_defaultTurnSeconds, _defaultPickSeconds, null);

        public MatchSettings ToMatchSettings(float stoneRadius) =>
            new MatchSettings(_stonesPerPlayer, _roundsToWin, _spawnRowOffset, _spawnSpacing, stoneRadius, _boardHalfSize);

        /// <summary>가위바위보 결판 rules, or null when switched off. Untimed on one device, where people answer in turn.</summary>
        public StandoffRules ToStandoffRules(bool timed = true) =>
            _standoffTurns <= 0 ? null
            : timed ? new StandoffRules(_standoffTurns, _standoffVoteSeconds, _rpsPickSeconds)
            : new StandoffRules(_standoffTurns, 0f, 0f);
    }
}
