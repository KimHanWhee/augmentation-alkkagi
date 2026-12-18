using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Augments;
using UnityEngine;

namespace Alkkagi.Augments
{
    /// <summary>
    /// 포탈: two linked portals on the spots picked one after the other, until the round ends. Any stone moving into one
    /// comes out of the other at the same spot relative to it, with the same velocity.
    /// The authority keeps where they are; the shooter's board moves stones through them while simulating.
    /// </summary>
    [CreateAssetMenu(menuName = "Alkkagi/Augments/Portal", fileName = "Portal")]
    public sealed class PortalAugment : ActiveAugment
    {
        [Tooltip("Seconds a stone that just came out can't go through any portal again.")]
        [SerializeField, Min(0f)] private float _cooldownSeconds = 0.25f;
        [Tooltip("Stones slower than this (world units/s) don't go through.")]
        [SerializeField, Min(0f)] private float _minSpeed = 0.05f;

        [Header("Look")]
        [Tooltip("Portal art, light on transparent, tinted per owner.")]
        [SerializeField] private Sprite _sprite;
        [Tooltip("Portal tint per player seat; a missing entry uses the player's color.")]
        [SerializeField] private Color[] _colors =
        {
            new Color(1f, 0.6f, 0.15f), new Color(0.25f, 0.6f, 1f), new Color(0.35f, 0.85f, 0.4f), new Color(0.75f, 0.4f, 1f),
        };
        [SerializeField, Range(0f, 1f)] private float _fillAlpha = 0.25f;
        [SerializeField] private float _spinDegreesPerSecond = 90f;
        [SerializeField, Min(0f)] private float _growSeconds = 0.35f;
        [Tooltip("Flash at both ends when a stone goes through, as a multiple of the portal's width.")]
        [SerializeField, Min(0f)] private float _flashScale = 1.6f;
        [SerializeField, Min(0f)] private float _flashSeconds = 0.3f;

        public override PortalSpec Portal => new PortalSpec(_sprite, _colors, _fillAlpha, _spinDegreesPerSecond, _growSeconds,
            _cooldownSeconds, _minSpeed, _flashScale, _flashSeconds);

        // The portals arrive with AUGMENT_USED (two points, not a stone), so there is nothing to do to a target.
        public override void Apply(AugmentContext context, Stone target) { }
    }
}
