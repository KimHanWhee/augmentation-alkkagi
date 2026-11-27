using System;

namespace Alkkagi.Core
{
    public readonly struct SettleSettings
    {
        public float SpeedThreshold { get; }
        public float HoldSeconds { get; }
        public float MaxSimulationSeconds { get; }

        public SettleSettings(float speedThreshold, float holdSeconds, float maxSimulationSeconds)
        {
            if (speedThreshold <= 0f) throw new ArgumentOutOfRangeException(nameof(speedThreshold));
            if (holdSeconds < 0f) throw new ArgumentOutOfRangeException(nameof(holdSeconds));
            if (maxSimulationSeconds <= holdSeconds) throw new ArgumentOutOfRangeException(nameof(maxSimulationSeconds), "must be greater than holdSeconds");

            SpeedThreshold = speedThreshold;
            HoldSeconds = holdSeconds;
            MaxSimulationSeconds = maxSimulationSeconds;
        }
    }
}
