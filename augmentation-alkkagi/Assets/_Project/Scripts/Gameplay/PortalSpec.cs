using UnityEngine;

namespace Alkkagi.Gameplay
{
    /// <summary>
    /// How a portal pair behaves and is drawn (포탈). Comes from the augment asset; the shooter's board moves stones
    /// through portals while it simulates.
    /// </summary>
    public readonly struct PortalSpec
    {
        /// <summary>Portal art (light on transparent), tinted per owner; null draws a plain disc.</summary>
        public readonly Sprite Sprite;
        /// <summary>Tint per player; a missing entry falls back to the player's own color.</summary>
        public readonly Color[] Colors;
        public readonly float FillAlpha;
        public readonly float SpinDegreesPerSecond;
        public readonly float GrowSeconds;
        /// <summary>Seconds a stone that just came out can't go through any portal again.</summary>
        public readonly float CooldownSeconds;
        /// <summary>Slower stones (a resting stone a portal was put under) don't go through.</summary>
        public readonly float MinSpeed;
        /// <summary>Flash at both ends when a stone goes through, as a multiple of the portal's width.</summary>
        public readonly float FlashScale;
        public readonly float FlashSeconds;

        public PortalSpec(Sprite sprite, Color[] colors, float fillAlpha, float spinDegreesPerSecond, float growSeconds,
            float cooldownSeconds, float minSpeed, float flashScale, float flashSeconds)
        {
            Sprite = sprite;
            Colors = colors;
            FillAlpha = fillAlpha;
            SpinDegreesPerSecond = spinDegreesPerSecond;
            GrowSeconds = growSeconds;
            CooldownSeconds = cooldownSeconds;
            MinSpeed = minSpeed;
            FlashScale = flashScale;
            FlashSeconds = flashSeconds;
        }

        /// <summary>Drawn like a zone that does nothing to the stones inside it.</summary>
        public ZoneSpec Look => new ZoneSpec(1f, 1f, 1f, 1f, 1f, Sprite, FillAlpha, SpinDegreesPerSecond, GrowSeconds);
    }
}
