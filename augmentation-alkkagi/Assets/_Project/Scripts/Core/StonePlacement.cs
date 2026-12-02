using System;
using System.Collections.Generic;
using System.Numerics;

namespace Alkkagi.Core
{
    /// <summary>Finds a spot for a stone that rules put on the board (copies, rewinds) without overlapping or leaving it.</summary>
    public static class StonePlacement
    {
        // Enough angles per ring to find a gap in a crowded corner, and a few rings before giving up.
        private const int Angles = 12;
        private const int Rings = 3;

        /// <param name="around">Where the stone wants to be.</param>
        /// <param name="tryAroundFirst">Use <paramref name="around"/> itself if it is free (rewind); a copy never sits on its source.</param>
        /// <param name="step">Distance between rings.</param>
        internal static bool TryFindSpot(MatchSettings settings, IEnumerable<StoneData> others, Vector2 around, float radius,
            bool tryAroundFirst, float step, out Vector2 spot)
        {
            spot = around;
            if (tryAroundFirst && IsFree(settings, others, around, radius)) return true;

            // Start toward the board center: more room there, and it keeps stones away from the edge.
            float baseAngle = around.LengthSquared() > 1e-6f ? MathF.Atan2(-around.Y, -around.X) : 0f;
            for (int ring = 1; ring <= Rings; ring++)
            {
                for (int i = 0; i < Angles; i++)
                {
                    // Alternate around the center-facing direction: 0, +30°, -30°, +60°, ...
                    int turn = (i + 1) / 2 * (i % 2 == 0 ? -1 : 1);
                    float angle = baseAngle + turn * (2f * MathF.PI / Angles);
                    var candidate = around + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (step * ring);
                    if (!IsFree(settings, others, candidate, radius)) continue;
                    spot = candidate;
                    return true;
                }
            }
            return false;
        }

        // Exactly touching is fine; float error on "touching" must not count as overlap.
        private const float TouchTolerance = 1e-4f;

        /// <summary>Inside the board and touching nothing. Shared by the authority and the client's placement preview.</summary>
        public static bool IsFree(MatchSettings settings, IEnumerable<StoneData> others, Vector2 spot, float radius)
        {
            if (settings.BoardHalfSize > 0f)
            {
                float limit = settings.BoardHalfSize - radius;
                if (MathF.Abs(spot.X) > limit || MathF.Abs(spot.Y) > limit) return false;
            }
            foreach (var other in others)
            {
                float minDistance = radius + other.Radius - TouchTolerance;
                if (Vector2.DistanceSquared(spot, other.Position) < minDistance * minDistance) return false;
            }
            return true;
        }
    }
}
