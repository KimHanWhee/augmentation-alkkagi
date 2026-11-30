using System;

namespace Alkkagi.Core.Bot
{
    public enum BotDifficulty
    {
        Easy,
        Normal,
        Hard,
    }

    /// <summary>How well a bot plays. Values come from GameConfig; defaults are tuning starting points.</summary>
    public readonly struct BotProfile
    {
        /// <summary>Aim is rotated by a uniform random angle in [-this, +this] degrees.</summary>
        public float AimErrorDegrees { get; }
        /// <summary>Power is scaled by a uniform random factor in [1 - this, 1 + this].</summary>
        public float PowerError { get; }
        /// <summary>Chance (0-1) of taking the best target instead of a random one.</summary>
        public float TargetSkill { get; }
        /// <summary>Power used for the shortest shots; grows with distance up to full power.</summary>
        public float BasePower { get; }
        /// <summary>Extra power per Unity unit the shot and the push have to cover.</summary>
        public float PowerPerUnit { get; }

        public BotProfile(float aimErrorDegrees, float powerError, float targetSkill, float basePower, float powerPerUnit)
        {
            if (aimErrorDegrees < 0f) throw new ArgumentOutOfRangeException(nameof(aimErrorDegrees));
            if (powerError < 0f || powerError > 1f) throw new ArgumentOutOfRangeException(nameof(powerError));
            if (targetSkill < 0f || targetSkill > 1f) throw new ArgumentOutOfRangeException(nameof(targetSkill));
            if (basePower <= 0f || basePower > 1f) throw new ArgumentOutOfRangeException(nameof(basePower));
            if (powerPerUnit < 0f) throw new ArgumentOutOfRangeException(nameof(powerPerUnit));

            AimErrorDegrees = aimErrorDegrees;
            PowerError = powerError;
            TargetSkill = targetSkill;
            BasePower = basePower;
            PowerPerUnit = powerPerUnit;
        }
    }
}
