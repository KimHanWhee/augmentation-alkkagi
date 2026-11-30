using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Augments;
using UnityEngine;

namespace Alkkagi.Augments
{
    /// <summary>
    /// 동결: the chosen opponent stone becomes an immovable obstacle. The authority tracks the duration
    /// as a "frozen" stone effect; this only applies it locally the moment the use is approved.
    /// </summary>
    [CreateAssetMenu(menuName = "Alkkagi/Augments/Freeze", fileName = "Freeze")]
    public sealed class FreezeAugment : ActiveAugment
    {
        public override void Apply(AugmentContext context, Stone target)
        {
            if (target != null) context.Board.Freeze(target);
        }
    }
}
