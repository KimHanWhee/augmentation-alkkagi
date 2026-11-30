using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Augments;
using UnityEngine;

namespace Alkkagi.Augments
{
    /// <summary>브레이크: stop the stone you just shot, mid-roll.</summary>
    [CreateAssetMenu(menuName = "Alkkagi/Augments/Brake", fileName = "Brake")]
    public sealed class BrakeAugment : ActiveAugment
    {
        public override void Apply(AugmentContext context, Stone target)
        {
            var shot = context.ShotStone;
            if (shot != null && !shot.IsOut) shot.Stop();
        }
    }
}
