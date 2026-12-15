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
        /// <summary>나혼자만 레벨업: levels this stone gained this round (0 = none). Stones start every round at 0.</summary>
        public int Level { get; }

        public StoneData(int id, int owner, Vector2 position, Vector2 velocity, float radius,
            IReadOnlyList<StoneEffect> effects = null, int level = 0)
        {
            Id = id;
            Owner = owner;
            Position = position;
            Velocity = velocity;
            Radius = radius;
            _effects = effects;
            Level = level;
        }

        public StoneData WithMotion(Vector2 position, Vector2 velocity) =>
            new StoneData(Id, Owner, position, velocity, Radius, _effects, Level);

        public StoneData WithOwner(int owner) =>
            new StoneData(Id, owner, Position, Velocity, Radius, _effects, Level);

        public StoneData WithEffects(IReadOnlyList<StoneEffect> effects) =>
            new StoneData(Id, Owner, Position, Velocity, Radius, effects, Level);

        public StoneData WithLevel(int level) =>
            new StoneData(Id, Owner, Position, Velocity, Radius, _effects, level);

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
