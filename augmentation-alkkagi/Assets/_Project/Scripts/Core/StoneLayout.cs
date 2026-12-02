using System.Collections.Generic;
using System.Numerics;

namespace Alkkagi.Core
{
    public static class StoneLayout
    {
        // Which board side each seat starts on, by player count: 0 bottom, 1 left, 2 top, 3 right (clockwise).
        private static readonly int[][] SidesByCount =
        {
            null, null,
            new[] { 0, 2 },
            new[] { 0, 1, 3 },
            new[] { 0, 1, 2, 3 },
        };

        /// <summary>
        /// One centered row per player on its own side of the board, seats going clockwise from the bottom
        /// (2: bottom/top, 3: bottom/left/right, 4: all sides). Ids run 0..N-1 in seat order, unique within a match.
        /// </summary>
        public static List<StoneData> CreateRows(in MatchSettings settings)
        {
            var stones = new List<StoneData>(settings.PlayerCount * settings.StonesPerPlayer);
            int perPlayer = settings.StonesPerPlayer;
            var sides = SidesByCount[settings.PlayerCount];
            int id = 0;
            for (int player = 0; player < settings.PlayerCount; player++)
            {
                for (int i = 0; i < perPlayer; i++)
                {
                    float along = (i - (perPlayer - 1) * 0.5f) * settings.SpawnSpacing;
                    stones.Add(new StoneData(id++, player, OnSide(sides[player], along, settings.SpawnRowOffset), Vector2.Zero, settings.StoneRadius));
                }
            }
            return stones;
        }

        public static int SideOf(int player, int playerCount) => SidesByCount[playerCount][player];

        private static Vector2 OnSide(int side, float along, float offset)
        {
            switch (side)
            {
                case 1: return new Vector2(-offset, along);
                case 2: return new Vector2(along, offset);
                case 3: return new Vector2(offset, along);
                default: return new Vector2(along, -offset);
            }
        }
    }
}
