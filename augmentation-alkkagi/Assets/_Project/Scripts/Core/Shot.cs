using System.Numerics;

namespace Alkkagi.Core
{
    public readonly struct Shot
    {
        public static readonly Shot None = default;

        public bool IsValid { get; }
        public Vector2 Direction { get; }
        public float Power01 { get; }
        public float Impulse { get; }

        public Shot(Vector2 direction, float power01, float impulse)
        {
            IsValid = true;
            Direction = direction;
            Power01 = power01;
            Impulse = impulse;
        }
    }
}
