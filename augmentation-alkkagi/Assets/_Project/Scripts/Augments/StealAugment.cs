using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Augments;
using UnityEngine;

namespace Alkkagi.Augments
{
    /// <summary>
    /// 알을 가져가: the authority converts the hit stones when the turn ends (turn effect ConvertHitStones).
    /// Here only the look changes, the moment a hit is seen, so the steal reads at impact on every screen.
    /// </summary>
    [CreateAssetMenu(menuName = "Alkkagi/Augments/Steal", fileName = "Steal")]
    public sealed class StealAugment : ActiveAugment
    {
        public override void Apply(AugmentContext context, Stone target) { }

        public override void OnHitSeen(AugmentContext context, Stone own, Stone other)
        {
            // Same rule as the authority: only stones its owner held before the shot count as "mine".
            if (other.Owner == own.Owner || !context.UsedThisTurn(own.Owner, this)) return;
            context.Board.PreviewOwner(other, own.Owner);
        }
    }
}
