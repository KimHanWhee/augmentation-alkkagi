using System;

namespace Alkkagi.Core
{
    public readonly struct ShotSettings
    {
        public float MinDragDistance { get; }
        public float MaxDragDistance { get; }
        public float MaxImpulse { get; }
        public float PowerCurveExponent { get; }

        public ShotSettings(float minDragDistance, float maxDragDistance, float maxImpulse, float powerCurveExponent)
        {
            if (minDragDistance < 0f) throw new ArgumentOutOfRangeException(nameof(minDragDistance));
            if (maxDragDistance <= minDragDistance) throw new ArgumentOutOfRangeException(nameof(maxDragDistance), "must be greater than minDragDistance");
            if (maxImpulse <= 0f) throw new ArgumentOutOfRangeException(nameof(maxImpulse));
            if (powerCurveExponent <= 0f) throw new ArgumentOutOfRangeException(nameof(powerCurveExponent));

            MinDragDistance = minDragDistance;
            MaxDragDistance = maxDragDistance;
            MaxImpulse = maxImpulse;
            PowerCurveExponent = powerCurveExponent;
        }
    }
}
