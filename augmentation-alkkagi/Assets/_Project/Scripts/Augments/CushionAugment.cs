using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Augments;
using UnityEngine;

namespace Alkkagi.Augments
{
    /// <summary>쿠션 벽: the owner's first stone to cross the edge each round bounces back in.</summary>
    [CreateAssetMenu(menuName = "Alkkagi/Augments/Cushion", fileName = "Cushion")]
    public sealed class CushionAugment : Augment
    {
        [Tooltip("Speed kept after bouncing off the edge.")]
        [SerializeField, Range(0f, 1f)] private float _restitution = 0.6f;

        public override bool TryRescueFromEdge(AugmentContext context, Stone own)
        {
            if (!context.HasCharge(own.Owner, this)) return false;

            float limit = context.Board.HalfSize - own.Radius;
            Vector2 position = own.Position;
            Vector2 velocity = own.Velocity;
            // Reflect only the axis that crossed, and pull the stone back inside so it isn't judged out again.
            if (Mathf.Abs(position.x) > limit)
            {
                position.x = Mathf.Sign(position.x) * limit;
                velocity.x = -velocity.x * _restitution;
            }
            if (Mathf.Abs(position.y) > limit)
            {
                position.y = Mathf.Sign(position.y) * limit;
                velocity.y = -velocity.y * _restitution;
            }

            own.Redirect(position, velocity);
            context.SpendCharge(own.Owner, this);
            context.ReportTriggered(this, own.Owner, position);
            return true;
        }
    }
}
