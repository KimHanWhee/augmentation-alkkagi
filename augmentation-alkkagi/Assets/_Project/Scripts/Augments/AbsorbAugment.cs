using Alkkagi.Core.Augments;
using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Augments;
using UnityEngine;

namespace Alkkagi.Augments
{
    /// <summary>
    /// 흡수: an active aimed at an own stone, which the authority marks ("absorber") for the rest of the round
    /// (AugmentRule.Absorb). During the owner's shots the marked stone swallows every own stone it touches, without
    /// limit: here at the touch on the shooter's screen (Board.Swallow), and by the authority from the contacts at the
    /// commit. Each swallow multiplies its mass, shot power and size.
    /// </summary>
    [CreateAssetMenu(menuName = "Alkkagi/Augments/Absorb", fileName = "Absorb")]
    public sealed class AbsorbAugment : ActiveAugment
    {
        [Tooltip("Mass multiplier per swallowed stone, compounding (2 = x2, two swallows = x4).")]
        [SerializeField, Min(1f)] private float _massPerAbsorb = 2f;
        [Tooltip("Shot impulse multiplier per swallowed stone, compounding. Equal to the mass one = same launch speed, twice the push.")]
        [SerializeField, Min(1f)] private float _powerPerAbsorb = 2f;
        [Tooltip("Radius multiplier per swallowed stone, compounding (1.3 = x1.3, two swallows = x1.69).")]
        [SerializeField, Min(1f)] private float _sizePerAbsorb = 1.3f;

        [Header("Mark")]
        [Tooltip("White art spun under the marked stone, tinted with the color below. Empty draws a plain disc.")]
        [SerializeField] private Sprite _markSprite;
        [SerializeField] private Color _markColor = new Color(0.45f, 0.95f, 0.3f, 0.9f);
        [Tooltip("Mark width as a multiple of the stone's width.")]
        [SerializeField, Min(1f)] private float _markScale = 1.35f;
        [SerializeField] private float _markSpinDegreesPerSecond = 120f;

        protected override AugmentRule Rule => AugmentRule.Absorb;
        protected override float AbsorbGrowth => _sizePerAbsorb;
        protected override bool TargetEffectForRound => true;

        public override void OnGranted(AugmentContext context, int owner, bool localOwner) =>
            context.Board.SetAbsorberSpec(new Board.AbsorberSpec(_markSprite, _markColor, _markScale, _markSpinDegreesPerSecond));

        public override void Apply(AugmentContext context, Stone target)
        {
            if (target != null) context.Board.MarkAbsorber(target, true);
        }

        public override void OnOwnStoneHit(AugmentContext context, Stone own, Stone other, in CollisionInfo hit)
        {
            // Only during the owner's own shot, and only the owner's own stones.
            if (context.ShotStone == null || context.ShotStone.Owner != own.Owner || other.Owner != own.Owner) return;
            if (!context.Board.IsAbsorber(own)) return;
            // The name popup comes with the authority's AUGMENT_TRIGGERED at the turn end.
            context.Board.Swallow(own, other, _sizePerAbsorb);
        }

        public override void ModifyStats(ref StoneStats stats, in StatsContext context)
        {
            if (context.StoneAbsorbs <= 0) return;
            stats.Mass *= Mathf.Pow(_massPerAbsorb, context.StoneAbsorbs);
            stats.ImpulseMultiplier *= Mathf.Pow(_powerPerAbsorb, context.StoneAbsorbs);
        }
    }
}
