using System;

namespace Alkkagi.Core
{
    public readonly struct MatchSettings
    {
        /// <summary>Only 1v1 is supported until M6 (2v2 / free-for-all).</summary>
        public const int SupportedPlayerCount = 2;

        public int PlayerCount => SupportedPlayerCount;
        public int StonesPerPlayer { get; }
        public int RoundsToWin { get; }
        public float SpawnRowOffset { get; }
        public float SpawnSpacing { get; }
        public float StoneRadius { get; }
        /// <summary>Where stones may be placed by rules (e.g. copies). 0 = unknown, only overlaps are checked.</summary>
        public float BoardHalfSize { get; }

        public MatchSettings(int stonesPerPlayer, int roundsToWin, float spawnRowOffset, float spawnSpacing, float stoneRadius,
            float boardHalfSize = 0f)
        {
            if (stonesPerPlayer < 1) throw new ArgumentOutOfRangeException(nameof(stonesPerPlayer));
            if (roundsToWin < 1) throw new ArgumentOutOfRangeException(nameof(roundsToWin));
            if (spawnSpacing < 0f) throw new ArgumentOutOfRangeException(nameof(spawnSpacing));
            if (stoneRadius <= 0f) throw new ArgumentOutOfRangeException(nameof(stoneRadius));
            if (boardHalfSize < 0f) throw new ArgumentOutOfRangeException(nameof(boardHalfSize));

            StonesPerPlayer = stonesPerPlayer;
            RoundsToWin = roundsToWin;
            SpawnRowOffset = spawnRowOffset;
            SpawnSpacing = spawnSpacing;
            StoneRadius = stoneRadius;
            BoardHalfSize = boardHalfSize;
        }
    }
}
