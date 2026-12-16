using Alkkagi.Core.Augments;
using Alkkagi.Gameplay.Augments;
using UnityEngine;

namespace Alkkagi.Augments
{
    /// <summary>
    /// 흡수: decided by the authority (AugmentRule.Absorb). The stone the owner shot swallows the owner's stones it
    /// touched; the authority grows its radius, and here each swallow multiplies its mass and shot power.
    /// </summary>
    [CreateAssetMenu(menuName = "Alkkagi/Augments/Absorb", fileName = "Absorb")]
    public sealed class AbsorbAugment : Augment
    {
        [SerializeField, Min(1)] private int _maxAbsorbs = 2;
        [Tooltip("Mass multiplier per swallowed stone, compounding (2 = x2, two swallows = x4).")]
        [SerializeField, Min(1f)] private float _massPerAbsorb = 2f;
        [Tooltip("Shot impulse multiplier per swallowed stone, compounding. Equal to the mass one = same launch speed, twice the push.")]
        [SerializeField, Min(1f)] private float _powerPerAbsorb = 2f;
        [Tooltip("Radius multiplier per swallowed stone, compounding (1.3 = x1.3, two swallows = x1.69).")]
        [SerializeField, Min(1f)] private float _sizePerAbsorb = 1.3f;

        public override AugmentDef ToDef() =>
            new AugmentDef(Id, AugmentKind.Passive, rule: AugmentRule.Absorb, maxAbsorbs: _maxAbsorbs, absorbGrowth: _sizePerAbsorb);

        public override void ModifyStats(ref StoneStats stats, in StatsContext context)
        {
            if (context.StoneAbsorbs <= 0) return;
            stats.Mass *= Mathf.Pow(_massPerAbsorb, context.StoneAbsorbs);
            stats.ImpulseMultiplier *= Mathf.Pow(_powerPerAbsorb, context.StoneAbsorbs);
        }
    }
}
