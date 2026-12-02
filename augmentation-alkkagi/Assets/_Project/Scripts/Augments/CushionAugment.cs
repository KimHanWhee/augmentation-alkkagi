using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Augments;
using UnityEngine;

namespace Alkkagi.Augments
{
    /// <summary>쿠션: the owner's first stone to cross the edge each round bounces back in.</summary>
    [CreateAssetMenu(menuName = "Alkkagi/Augments/Cushion", fileName = "Cushion")]
    public sealed class CushionAugment : Augment
    {
        [Tooltip("Speed kept after bouncing off the edge.")]
        [SerializeField, Range(0f, 1f)] private float _restitution = 0.6f;

        public override bool TryRescueFromEdge(AugmentContext context, Stone own)
        {
            if (!context.HasCharge(own.Owner, this)) return false;

            EdgeBounce.Reflect(context.Board, own, _restitution, 1f);
            context.SpendCharge(own.Owner, this);
            context.ReportTriggered(this, own.Owner, own.Position);
            return true;
        }
    }
}
