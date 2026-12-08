using System;
using System.Collections.Generic;
using System.Numerics;

namespace Alkkagi.Core.Augments
{
    /// <summary>
    /// Where a launched stone (메테오 잼) may land. One rule shared by the authority and the client's click check.
    /// </summary>
    public static class LaunchLanding
    {
        /// <param name="boardHalfSize">0 for an unbounded board (tests): no edge or corner checks.</param>
        /// <param name="reach">Farthest spot from the stone's center, world units.</param>
        /// <param name="cornerZone">Side of each corner's no-landing square, world units.</param>
        public static bool IsValid(float boardHalfSize, IEnumerable<StoneData> stones, StoneData launched, Vector2 spot,
            float reach, float cornerZone)
        {
            if (Vector2.Distance(launched.Position, spot) > reach) return false;
            if (boardHalfSize > 0f)
            {
                // The whole stone on the board, not just its center.
                float limit = boardHalfSize - launched.Radius;
                if (MathF.Abs(spot.X) > limit || MathF.Abs(spot.Y) > limit) return false;
                // Same corner squares as 내가 만든 내 세상이야.
                float inner = boardHalfSize - cornerZone;
                if (cornerZone > 0f && MathF.Abs(spot.X) >= inner && MathF.Abs(spot.Y) >= inner) return false;
            }
            foreach (var other in stones)
            {
                if (other.Id == launched.Id) continue;
                float apart = other.Radius + launched.Radius;
                if (Vector2.DistanceSquared(other.Position, spot) < apart * apart) return false;
            }
            return true;
        }
    }
}
