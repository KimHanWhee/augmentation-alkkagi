using Alkkagi.Core.Augments;
using Alkkagi.Gameplay.Augments;
using UnityEngine;

namespace Alkkagi.Augments
{
    /// <summary>
    /// 왕의 귀환: decided by the authority (AugmentRule.KingsReturn). Every shot of the owner's that touches no opponent
    /// stone adds a stack, a shot that does resets them; here each stack makes all the owner's shots stronger.
    /// </summary>
    [CreateAssetMenu(menuName = "Alkkagi/Augments/Kings Return", fileName = "KingsReturn")]
    public sealed class KingsReturnAugment : Augment
    {
        [SerializeField, Min(1)] private int _maxStacks = 5;
        [Tooltip("Shot impulse added per stack. Mass stays, so 0.15 = shots 15% faster each (5 stacks = +75%).")]
        [SerializeField, Min(0f)] private float _powerPerStack = 0.15f;

        public override AugmentDef ToDef() =>
            new AugmentDef(Id, AugmentKind.Passive, rule: AugmentRule.KingsReturn, maxStacks: _maxStacks);

        public override void ModifyStats(ref StoneStats stats, in StatsContext context)
        {
            int stacks = context.Stacks(this);
            if (stacks > 0) stats.ImpulseMultiplier *= 1f + _powerPerStack * stacks;
        }
    }
}
