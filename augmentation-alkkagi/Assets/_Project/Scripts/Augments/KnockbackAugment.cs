using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Augments;
using UnityEngine;

namespace Alkkagi.Augments
{
    /// <summary>철권: opponent stones hit by the owner's stones get pushed harder.</summary>
    [CreateAssetMenu(menuName = "Alkkagi/Augments/Knockback", fileName = "Knockback")]
    public sealed class KnockbackAugment : Augment
    {
        [Tooltip("Extra push as a fraction of the collision impulse. 0.4 = knockback x1.4.")]
        [SerializeField, Min(0f)] private float _bonusFraction = 0.4f;

        public override void OnOwnStoneHit(AugmentContext context, Stone own, Stone other, in CollisionInfo hit)
        {
            if (other.Owner == own.Owner) return;
            Vector2 away = other.Position - own.Position;
            if (away.sqrMagnitude <= 0f) return;
            if (other.ResistsPushFrom(own.Owner)) return;
            other.AddImpulse(away.normalized * (hit.Impulse * _bonusFraction));
            context.ReportTriggered(this, own.Owner, hit.Point);
        }
    }
}
