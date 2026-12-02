using Alkkagi.Gameplay.Config;

namespace Alkkagi.Gameplay.Augments
{
    /// <summary>What a stat hook may base its numbers on. Stats are recomputed at every turn start.</summary>
    public readonly struct StatsContext
    {
        /// <summary>The owner's stones still on the board.</summary>
        public int AliveStones { get; }

        public StatsContext(int aliveStones) => AliveStones = aliveStones;
    }

    /// <summary>Per-player physical stats of stones, after augments have modified the config baseline.</summary>
    public struct StoneStats
    {
        public float Mass;
        public float LinearDamping;
        public float Bounciness;
        /// <summary>Scales every shot impulse from this player's stones.</summary>
        public float ImpulseMultiplier;

        public static StoneStats FromConfig(PhysicsConfig config) => new StoneStats
        {
            Mass = config.StoneMass,
            LinearDamping = config.LinearDamping,
            Bounciness = config.Bounciness,
            ImpulseMultiplier = 1f,
        };
    }
}
