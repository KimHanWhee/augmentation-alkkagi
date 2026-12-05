using System;
using System.Collections.Generic;
using System.Linq;
using Alkkagi.Core.Augments;

namespace Alkkagi.Core
{
    /// <summary>Options the host picks in the waiting room (docs/GDD.md §2.2). 0 seconds means no limit.</summary>
    public sealed class RoomSettings
    {
        private static readonly string[] None = Array.Empty<string>();

        /// <summary>Same device and bot matches: no timers, every augment on.</summary>
        public static readonly RoomSettings NoLimits = new RoomSettings(0, 0, None);

        public int TurnSeconds { get; }
        public int PickSeconds { get; }
        /// <summary>Augment ids left out of this room's pool, sorted and distinct.</summary>
        public IReadOnlyList<string> DisabledAugments { get; }
        /// <summary>
        /// Players can't see each other's augments in their panels (activation popups still show). Display only:
        /// the shooter still needs everyone's augments to simulate, so the data keeps flowing.
        /// </summary>
        public bool HideAugments { get; }
        /// <summary>0 = automatic by player count, otherwise a 1-based index into RoomRules.BoardHalfSizes.</summary>
        public int BoardSize { get; }
        /// <summary>Points that win the match. 0 = automatic: rounds to win x (players - 1), see MatchSettings.PointsToWin.</summary>
        public int TargetScore { get; }

        public const int AutoBoardSize = 0;
        public const int AutoTargetScore = 0;

        public RoomSettings(int turnSeconds, int pickSeconds, IEnumerable<string> disabledAugments, bool hideAugments = false,
            int boardSize = AutoBoardSize, int targetScore = AutoTargetScore)
        {
            TurnSeconds = turnSeconds;
            PickSeconds = pickSeconds;
            HideAugments = hideAugments;
            BoardSize = boardSize;
            TargetScore = targetScore;
            DisabledAugments = (disabledAugments ?? None).Distinct().OrderBy(id => id, StringComparer.Ordinal).ToArray();
        }

        public bool IsDisabled(string augmentId) => DisabledAugments.Contains(augmentId);

        public RoomSettings WithTurnSeconds(int value) => new RoomSettings(value, PickSeconds, DisabledAugments, HideAugments, BoardSize, TargetScore);
        public RoomSettings WithPickSeconds(int value) => new RoomSettings(TurnSeconds, value, DisabledAugments, HideAugments, BoardSize, TargetScore);
        public RoomSettings WithDisabledAugments(IEnumerable<string> value) => new RoomSettings(TurnSeconds, PickSeconds, value, HideAugments, BoardSize, TargetScore);
        public RoomSettings WithHideAugments(bool value) => new RoomSettings(TurnSeconds, PickSeconds, DisabledAugments, value, BoardSize, TargetScore);
        public RoomSettings WithBoardSize(int value) => new RoomSettings(TurnSeconds, PickSeconds, DisabledAugments, HideAugments, value, TargetScore);
        public RoomSettings WithTargetScore(int value) => new RoomSettings(TurnSeconds, PickSeconds, DisabledAugments, HideAugments, BoardSize, value);
    }

    /// <summary>What the host is allowed to choose. Values come from GameConfig.</summary>
    public sealed class RoomRules
    {
        public IReadOnlyList<int> TurnSecondOptions { get; }
        public IReadOnlyList<int> PickSecondOptions { get; }
        /// <summary>The pool may never shrink below this many augments (fewer if the catalog itself is smaller).</summary>
        public int MinEnabledAugments { get; }
        /// <summary>How long an end-match vote stays open before it lapses.</summary>
        public float EndVoteSeconds { get; }
        /// <summary>Board half sizes the host can pick from, smallest first (RoomSettings.BoardSize 1..N).</summary>
        public IReadOnlyList<float> BoardHalfSizes { get; }
        public BoardSizing Sizing { get; }
        /// <summary>Target scores the host can pick besides automatic (RoomSettings.AutoTargetScore).</summary>
        public IReadOnlyList<int> TargetScoreOptions { get; }
        /// <summary>A player's emotes closer together than this are dropped (spam guard).</summary>
        public float EmoteCooldownSeconds { get; }

        public const float DefaultEndVoteSeconds = 20f;
        public const float DefaultEmoteCooldownSeconds = 1.5f;

        public RoomRules(IReadOnlyList<int> turnSecondOptions, IReadOnlyList<int> pickSecondOptions, int minEnabledAugments,
            float endVoteSeconds = DefaultEndVoteSeconds, BoardSizing sizing = null, IReadOnlyList<int> targetScoreOptions = null,
            float emoteCooldownSeconds = DefaultEmoteCooldownSeconds)
        {
            if (emoteCooldownSeconds < 0f) throw new ArgumentOutOfRangeException(nameof(emoteCooldownSeconds));
            EmoteCooldownSeconds = emoteCooldownSeconds;
            TargetScoreOptions = (targetScoreOptions ?? Array.Empty<int>()).ToArray();
            if (TargetScoreOptions.Any(score => score < 1)) throw new ArgumentOutOfRangeException(nameof(targetScoreOptions));
            Sizing = sizing ?? BoardSizing.Fixed;
            BoardHalfSizes = Sizing.HalfSizes;
            if (endVoteSeconds <= 0f) throw new ArgumentOutOfRangeException(nameof(endVoteSeconds));
            EndVoteSeconds = endVoteSeconds;
            if (turnSecondOptions == null || turnSecondOptions.Count == 0) throw new ArgumentException("Need at least one turn option.", nameof(turnSecondOptions));
            if (pickSecondOptions == null || pickSecondOptions.Count == 0) throw new ArgumentException("Need at least one pick option.", nameof(pickSecondOptions));
            if (minEnabledAugments < 0) throw new ArgumentOutOfRangeException(nameof(minEnabledAugments));
            TurnSecondOptions = turnSecondOptions.ToArray();
            PickSecondOptions = pickSecondOptions.ToArray();
            MinEnabledAugments = minEnabledAugments;
        }

        /// <summary>Checks the settings against the allowed values and the catalog. Null catalog means no augments.</summary>
        public bool IsValid(RoomSettings settings, AugmentCatalog catalog, out string reason)
        {
            if (settings.BoardSize < 0 || settings.BoardSize > BoardHalfSizes.Count)
            {
                reason = $"Board size {settings.BoardSize} is not an option.";
                return false;
            }
            if (settings.TargetScore != RoomSettings.AutoTargetScore && !TargetScoreOptions.Contains(settings.TargetScore))
            {
                reason = $"Target score {settings.TargetScore} is not an option.";
                return false;
            }
            if (!TurnSecondOptions.Contains(settings.TurnSeconds))
            {
                reason = $"Turn limit {settings.TurnSeconds}s is not an allowed option.";
                return false;
            }
            if (!PickSecondOptions.Contains(settings.PickSeconds))
            {
                reason = $"Pick limit {settings.PickSeconds}s is not an allowed option.";
                return false;
            }

            int total = catalog?.All.Count ?? 0;
            foreach (var id in settings.DisabledAugments)
            {
                if (catalog == null || !catalog.TryGet(id, out _))
                {
                    reason = $"Unknown augment '{id}'.";
                    return false;
                }
            }
            int enabled = total - settings.DisabledAugments.Count;
            if (settings.DisabledAugments.Count > 0 && enabled < Math.Min(MinEnabledAugments, total))
            {
                reason = $"At least {MinEnabledAugments} augments must stay enabled.";
                return false;
            }

            reason = null;
            return true;
        }
    }

    /// <summary>
    /// Board sizes a room can use and where the stone rows go on each (docs/GDD.md §3). Rows sit on the grid at a fixed
    /// share of the half size; with 3+ players they stay far enough out that rows on adjacent sides don't touch.
    /// </summary>
    public sealed class BoardSizing
    {
        public IReadOnlyList<float> HalfSizes { get; }
        public int AutoForTwo { get; }
        public int AutoForMore { get; }
        public float RowRatio { get; }
        public float GridSpacing { get; }
        public float CrowdedMinRowOffset { get; }

        /// <summary>No size choice: the match settings' own board is used as is.</summary>
        public static readonly BoardSizing Fixed = new BoardSizing(Array.Empty<float>(), 0, 0, 0f, 0f, 0f);

        public BoardSizing(IReadOnlyList<float> halfSizes, int autoForTwo, int autoForMore, float rowRatio, float gridSpacing, float crowdedMinRowOffset)
        {
            HalfSizes = halfSizes.ToArray();
            if (HalfSizes.Count > 0 && (autoForTwo < 1 || autoForTwo > HalfSizes.Count || autoForMore < 1 || autoForMore > HalfSizes.Count))
                throw new ArgumentOutOfRangeException(nameof(autoForTwo), "Automatic sizes must be valid options.");
            AutoForTwo = autoForTwo;
            AutoForMore = autoForMore;
            RowRatio = rowRatio;
            GridSpacing = gridSpacing;
            CrowdedMinRowOffset = crowdedMinRowOffset;
        }

        /// <summary>The size option a room ends up with: its own choice, or the automatic one for this many players.</summary>
        public int Resolve(int boardSize, int playerCount) =>
            boardSize != RoomSettings.AutoBoardSize ? boardSize : playerCount > MatchSettings.MinPlayerCount ? AutoForMore : AutoForTwo;

        public MatchSettings Apply(MatchSettings settings, int boardSize)
        {
            if (HalfSizes.Count == 0) return settings;
            float half = HalfSizes[Resolve(boardSize, settings.PlayerCount) - 1];
            float offset = MathF.Round(half * RowRatio / GridSpacing) * GridSpacing;
            if (settings.PlayerCount > MatchSettings.MinPlayerCount) offset = MathF.Max(offset, CrowdedMinRowOffset);
            return settings.WithBoard(half, offset);
        }
    }
}
