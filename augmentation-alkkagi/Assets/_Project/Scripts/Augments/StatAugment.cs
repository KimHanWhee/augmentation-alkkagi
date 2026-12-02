using Alkkagi.Gameplay.Augments;
using UnityEngine;

namespace Alkkagi.Augments
{
    /// <summary>Passive that only scales stone stats. Used by heavy (mass) and power_up (shot impulse).</summary>
    [CreateAssetMenu(menuName = "Alkkagi/Augments/Stat Augment", fileName = "StatAugment")]
    public sealed class StatAugment : Augment
    {
        [SerializeField, Min(0.01f)] private float _massMultiplier = 1f;
        [SerializeField, Min(0.01f)] private float _dampingMultiplier = 1f;
        [Tooltip("Added to bounciness, then clamped to 0-1.")]
        [SerializeField] private float _bouncinessBonus;
        [SerializeField, Min(0.01f)] private float _impulseMultiplier = 1f;

        public override void ModifyStats(ref StoneStats stats, in StatsContext context)
        {
            stats.Mass *= _massMultiplier;
            stats.LinearDamping *= _dampingMultiplier;
            stats.Bounciness = Mathf.Clamp01(stats.Bounciness + _bouncinessBonus);
            stats.ImpulseMultiplier *= _impulseMultiplier;
        }
    }
}
