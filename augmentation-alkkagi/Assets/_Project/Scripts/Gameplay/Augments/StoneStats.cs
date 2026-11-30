using Alkkagi.Gameplay.Config;

namespace Alkkagi.Gameplay.Augments
{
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
