using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Augments;
using UnityEngine;

namespace Alkkagi.Augments
{
    /// <summary>
    /// An active whose whole effect is decided by the authority when the turn ends (its turn effect, e.g.
    /// 알을 가져가, 돌이 복사가 된다고). Nothing changes on the board the moment it is used.
    /// </summary>
    [CreateAssetMenu(menuName = "Alkkagi/Augments/Turn Effect", fileName = "TurnEffect")]
    public sealed class TurnEffectAugment : ActiveAugment
    {
        public override void Apply(AugmentContext context, Stone target) { }
    }
}
