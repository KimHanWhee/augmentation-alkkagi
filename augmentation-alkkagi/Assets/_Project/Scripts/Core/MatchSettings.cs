using System;

namespace Alkkagi.Core
{
    public readonly struct MatchSettings
    {
        /// <summary>Free-for-all for 2 to 4 players (docs/GDD.md §3.1).</summary>
        public const int MinPlayerCount = 2;
        public const int MaxPlayerCount = 4;

        public int PlayerCount { get; }
        public int StonesPerPlayer { get; }
        /// <summary>Round wins' worth of points needed; see PointsToWin.</summary>
        public int RoundsToWin { get; }
        public float SpawnRowOffset { get; }
        public float SpawnSpacing { get; }
        public float StoneRadius { get; }
        /// <summary>Where stones may be placed by rules (e.g. copies). 0 = unknown, only overlaps are checked.</summary>
        public float BoardHalfSize { get; }
        /// <summary>Points that win the match as the host set it; 0 = automatic (see PointsToWin).</summary>
        public int TargetScore { get; }
        /// <summary>가위바위보 결판 rules, or null when the mode doesn't use it (e.g. against a bot).</summary>
        public StandoffRules Standoff { get; }

        /// <summary>
        /// Rank points: 1st gets PlayerCount-1, last gets 0. Unless the room set a target, it is RoundsToWin first
        /// places' worth, so a 1v1 still needs RoundsToWin round wins and bigger rooms scale with it.
        /// </summary>
        public int PointsToWin => TargetScore > 0 ? TargetScore : AutoPointsToWin(RoundsToWin, PlayerCount);

        public static int AutoPointsToWin(int roundsToWin, int playerCount) => roundsToWin * (playerCount - 1);

        public MatchSettings(int stonesPerPlayer, int roundsToWin, float spawnRowOffset, float spawnSpacing, float stoneRadius,
            float boardHalfSize = 0f, int playerCount = MinPlayerCount, int targetScore = 0, StandoffRules standoff = null)
        {
            if (targetScore < 0) throw new ArgumentOutOfRangeException(nameof(targetScore));
            TargetScore = targetScore;
            if (stonesPerPlayer < 1) throw new ArgumentOutOfRangeException(nameof(stonesPerPlayer));
            if (roundsToWin < 1) throw new ArgumentOutOfRangeException(nameof(roundsToWin));
            if (spawnSpacing < 0f) throw new ArgumentOutOfRangeException(nameof(spawnSpacing));
            if (stoneRadius <= 0f) throw new ArgumentOutOfRangeException(nameof(stoneRadius));
            if (boardHalfSize < 0f) throw new ArgumentOutOfRangeException(nameof(boardHalfSize));
            if (playerCount < MinPlayerCount || playerCount > MaxPlayerCount) throw new ArgumentOutOfRangeException(nameof(playerCount));

            StonesPerPlayer = stonesPerPlayer;
            RoundsToWin = roundsToWin;
            SpawnRowOffset = spawnRowOffset;
            SpawnSpacing = spawnSpacing;
            StoneRadius = stoneRadius;
            BoardHalfSize = boardHalfSize;
            PlayerCount = playerCount;
            Standoff = standoff;
        }

        public MatchSettings WithPlayerCount(int playerCount) =>
            new MatchSettings(StonesPerPlayer, RoundsToWin, SpawnRowOffset, SpawnSpacing, StoneRadius, BoardHalfSize, playerCount, TargetScore, Standoff);

        public MatchSettings WithBoard(float boardHalfSize, float spawnRowOffset) =>
            new MatchSettings(StonesPerPlayer, RoundsToWin, spawnRowOffset, SpawnSpacing, StoneRadius, boardHalfSize, PlayerCount, TargetScore, Standoff);

        public MatchSettings WithStandoff(StandoffRules standoff) =>
            new MatchSettings(StonesPerPlayer, RoundsToWin, SpawnRowOffset, SpawnSpacing, StoneRadius, BoardHalfSize, PlayerCount, TargetScore, standoff);

        public MatchSettings WithTargetScore(int targetScore) =>
            new MatchSettings(StonesPerPlayer, RoundsToWin, SpawnRowOffset, SpawnSpacing, StoneRadius, BoardHalfSize, PlayerCount, targetScore, Standoff);
    }
}
