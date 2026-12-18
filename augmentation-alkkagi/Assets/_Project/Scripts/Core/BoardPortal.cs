using System.Collections.Generic;
using System.Numerics;

namespace Alkkagi.Core
{
    /// <summary>
    /// A pair of linked portals an augment left on the board (포탈), there until the round ends. The rules only track
    /// where they are; a stone moving into one end coming out of the other is physics on the shooter's client.
    /// </summary>
    public readonly struct BoardPortal
    {
        public int Owner { get; }
        public string AugmentId { get; }
        public Vector2 A { get; }
        public Vector2 B { get; }
        public float Radius { get; }

        public BoardPortal(int owner, string augmentId, Vector2 a, Vector2 b, float radius)
        {
            Owner = owner;
            AugmentId = augmentId;
            A = a;
            B = b;
            Radius = radius;
        }
    }

    /// <summary>Where a portal pair may go: the same check for the authority and the picking client.</summary>
    public static class PortalPlacement
    {
        /// <summary>A portal end may sit here: wholly on the board and clear of every end already placed.</summary>
        public static bool IsValidEnd(float boardHalfSize, float radius, Vector2 point, IEnumerable<BoardPortal> existing)
        {
            float limit = boardHalfSize - radius;
            if (System.Math.Abs(point.X) > limit || System.Math.Abs(point.Y) > limit) return false;
            float apart = radius * 2f;
            foreach (var portal in existing)
            {
                if (Vector2.DistanceSquared(point, portal.A) < apart * apart) return false;
                if (Vector2.DistanceSquared(point, portal.B) < apart * apart) return false;
            }
            return true;
        }

        /// <summary>Both ends are valid and the two don't overlap each other.</summary>
        public static bool IsValid(float boardHalfSize, float radius, Vector2 a, Vector2 b, IEnumerable<BoardPortal> existing)
        {
            float apart = radius * 2f;
            return IsValidEnd(boardHalfSize, radius, a, existing) && IsValidEnd(boardHalfSize, radius, b, existing)
                && Vector2.DistanceSquared(a, b) >= apart * apart;
        }
    }
}
