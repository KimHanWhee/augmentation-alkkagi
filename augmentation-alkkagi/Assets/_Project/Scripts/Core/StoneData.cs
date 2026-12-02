using System;
using System.Collections.Generic;
using System.Numerics;

namespace Alkkagi.Core
{
    /// <summary>Authoritative state of one stone. Mirrors the "stone" object in NETWORK.md.</summary>
    public readonly struct StoneData
    {
        private static readonly StoneEffect[] NoEffects = Array.Empty<StoneEffect>();
        private readonly IReadOnlyList<StoneEffect> _effects;

        public int Id { get; }
        /// <summary>Player index (0-based).</summary>
        public int Owner { get; }
        public Vector2 Position { get; }
        public Vector2 Velocity { get; }
        public float Radius { get; }
        public IReadOnlyList<StoneEffect> Effects => _effects ?? NoEffects;

        public StoneData(int id, int owner, Vector2 position, Vector2 velocity, float radius,
            IReadOnlyList<StoneEffect> effects = null)
        {
            Id = id;
            Owner = owner;
            Position = position;
            Velocity = velocity;
            Radius = radius;
            _effects = effects;
        }

        public StoneData WithMotion(Vector2 position, Vector2 velocity) =>
            new StoneData(Id, Owner, position, velocity, Radius, _effects);

        public StoneData WithOwner(int owner) =>
            new StoneData(Id, owner, Position, Velocity, Radius, _effects);

        public StoneData WithEffects(IReadOnlyList<StoneEffect> effects) =>
            new StoneData(Id, Owner, Position, Velocity, Radius, effects);

        public bool HasEffect(string effectId)
        {
            foreach (var effect in Effects)
            {
                if (effect.Id == effectId) return true;
            }
            return false;
        }

        public bool CanBeShot
        {
            get
            {
                foreach (var effect in Effects)
                {
                    if (StoneEffects.PreventsShooting(effect.Id)) return false;
                }
                return true;
            }
        }
    }
}
