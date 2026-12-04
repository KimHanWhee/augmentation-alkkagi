using UnityEngine;

namespace Alkkagi.Gameplay
{
    /// <summary>How Board.PlayBeam draws a beam. The augment that fires it owns the values.</summary>
    public readonly struct BeamLook
    {
        public readonly float Width;
        public readonly Color GlowColor;
        public readonly Color CoreColor;
        /// <summary>Core width as a fraction of <see cref="Width"/>.</summary>
        public readonly float CoreWidthScale;
        public readonly float GrowSeconds;
        public readonly float FadeSeconds;
        /// <summary>How far the muzzle and impact rings grow, as a multiple of <see cref="Width"/>.</summary>
        public readonly float BurstScale;
        public readonly float BurstSeconds;
        public readonly float ShakeAmplitude;
        public readonly float ShakeSeconds;

        public BeamLook(float width, Color glowColor, Color coreColor, float coreWidthScale, float growSeconds,
            float fadeSeconds, float burstScale, float burstSeconds, float shakeAmplitude, float shakeSeconds)
        {
            Width = width;
            GlowColor = glowColor;
            CoreColor = coreColor;
            CoreWidthScale = coreWidthScale;
            GrowSeconds = growSeconds;
            FadeSeconds = fadeSeconds;
            BurstScale = burstScale;
            BurstSeconds = burstSeconds;
            ShakeAmplitude = shakeAmplitude;
            ShakeSeconds = shakeSeconds;
        }
    }
}
