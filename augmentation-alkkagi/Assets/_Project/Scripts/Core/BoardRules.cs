using System;
using System.Numerics;

namespace Alkkagi.Core
{
    /// <summary>Square board centered at the origin.</summary>
    public sealed class BoardRules
    {
        public float HalfSize { get; }

        public BoardRules(float halfSize)
        {
            if (halfSize <= 0f) throw new ArgumentOutOfRangeException(nameof(halfSize));
            HalfSize = halfSize;
        }

        /// <summary>A stone is out once its center crosses the edge.</summary>
        public bool IsOut(Vector2 stoneCenter)
        {
            return MathF.Abs(stoneCenter.X) > HalfSize || MathF.Abs(stoneCenter.Y) > HalfSize;
        }
    }
}
