using System.Numerics;

namespace Alkkagi.Core
{
    /// <summary>Authoritative state of one stone. Mirrors the "stone" object in NETWORK.md.</summary>
    public readonly struct StoneData
    {
        public int Id { get; }
        /// <summary>Player index (0-based).</summary>
        public int Owner { get; }
        public Vector2 Position { get; }
        public Vector2 Velocity { get; }
        public float Radius { get; }

        public StoneData(int id, int owner, Vector2 position, Vector2 velocity, float radius)
        {
            Id = id;
            Owner = owner;
            Position = position;
            Velocity = velocity;
            Radius = radius;
        }

        public StoneData WithMotion(Vector2 position, Vector2 velocity) =>
            new StoneData(Id, Owner, position, velocity, Radius);
    }
}
