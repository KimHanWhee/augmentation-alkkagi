using Alkkagi.Gameplay.Config;

namespace Alkkagi.Gameplay.Augments
{
    /// <summary>What a stat hook may base its numbers on. Stats are recomputed at every turn start.</summary>
    public readonly struct StatsContext
    {
        /// <summary>The owner's stones still on the board.</summary>
        public int AliveStones { get; }
        /// <summary>나혼자만 레벨업 level of the stone the stats are for (0 when asked for the player as a whole).</summary>
        public int StoneLevel { get; }
        /// <summary>흡수: stones the stone the stats are for has swallowed (0 when asked for the player as a whole).</summary>
        public int StoneAbsorbs { get; }
        private readonly AugmentRuntime _runtime;
        private readonly int _player;

        public StatsContext(int aliveStones, AugmentRuntime runtime = null, int player = -1, int stoneLevel = 0, int stoneAbsorbs = 0)
        {
            AliveStones = aliveStones;
            _runtime = runtime;
            _player = player;
            StoneLevel = stoneLevel;
            StoneAbsorbs = stoneAbsorbs;
        }

        /// <summary>The owner's charges left this round for a round-limited augment (e.g. 철심 is on once it spent it).</summary>
        public int ChargesLeft(Augment augment) =>
            _runtime == null ? AugmentRuntime.Untracked : _runtime.ChargesLeft(_player, augment.Id);

        /// <summary>The owner's stacks of this augment, as the authority last reported them (e.g. 왕의 귀환).</summary>
        public int Stacks(Augment augment) => _runtime == null ? 0 : _runtime.Stacks(_player, augment.Id);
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
