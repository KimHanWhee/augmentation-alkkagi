using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Augments;
using UnityEngine;

namespace Alkkagi.Augments
{
    /// <summary>
    /// 로프 반동: the stone the owner just shot bounces off the board edge instead of going out, as long as it
    /// hasn't touched any other stone this shot. Each bounce speeds it up, up to a few stacks, and from the first
    /// bounce it glides without slowing down until it hits a stone: a charged ricochet that sends its target flying.
    /// </summary>
    [CreateAssetMenu(menuName = "Alkkagi/Augments/Rope", fileName = "Rope")]
    public sealed class RopeAugment : Augment
    {
        [Tooltip("Speed gained per edge bounce. 0.3 = +30%.")]
        [SerializeField, Min(0f)] private float _boostPerBounce = 0.3f;
        [Tooltip("Bounces that add speed; later bounces still keep the stone in, without more speed.")]
        [SerializeField, Min(0)] private int _maxStacks = 3;
        [Tooltip("Slow-down after the first bounce until the stone hits another, as a fraction of normal. 0 = keeps all its speed.")]
        [SerializeField, Min(0f)] private float _glideDampingScale = 0f;
        [Tooltip("After this many edge bounces without hitting anything the glide ends, so a miss still comes to rest.")]
        [SerializeField, Min(1)] private int _maxGlideBounces = 3;

        // Free, so it should save the stone before a charge-spending rescue like cushion.
        public override int EdgeRescuePriority => 10;

        public override bool TryRescueFromEdge(AugmentContext context, Stone own)
        {
            if (own != context.ShotStone || context.HasHitStone(own)) return false;

            int bounces = context.ShotCounter(this);
            float boost = bounces < _maxStacks ? 1f + _boostPerBounce : 1f;
            context.BumpShotCounter(this);
            EdgeBounce.Reflect(context.Board, own, 1f, boost);
            own.SetDampingScale(bounces + 1 < _maxGlideBounces ? _glideDampingScale : 1f);
            context.ReportTriggered(this, own.Owner, own.Position);
            return true;
        }

        public override void OnOwnStoneHit(AugmentContext context, Stone own, Stone other, in CollisionInfo hit)
        {
            // The charged stone spent itself on the hit: back to normal friction (turn start re-applies stats anyway).
            if (own == context.ShotStone && context.ShotCounter(this) > 0) own.SetDampingScale(1f);
        }
    }
}
