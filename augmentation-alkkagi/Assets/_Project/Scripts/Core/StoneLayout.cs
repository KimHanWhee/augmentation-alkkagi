using System.Collections.Generic;
using System.Numerics;

namespace Alkkagi.Core
{
    public static class StoneLayout
    {
        /// <summary>
        /// One centered row per player: player 0 at the bottom, player 1 at the top.
        /// Ids run 0..N-1 in player order, so they are unique within a match.
        /// </summary>
        public static List<StoneData> CreateRows(in MatchSettings settings)
        {
            var stones = new List<StoneData>(settings.PlayerCount * settings.StonesPerPlayer);
            int perPlayer = settings.StonesPerPlayer;
            int id = 0;
            for (int player = 0; player < settings.PlayerCount; player++)
            {
                float y = player == 0 ? -settings.SpawnRowOffset : settings.SpawnRowOffset;
                for (int i = 0; i < perPlayer; i++)
                {
                    float x = (i - (perPlayer - 1) * 0.5f) * settings.SpawnSpacing;
                    stones.Add(new StoneData(id++, player, new Vector2(x, y), Vector2.Zero, settings.StoneRadius));
                }
            }
            return stones;
        }
    }
}
