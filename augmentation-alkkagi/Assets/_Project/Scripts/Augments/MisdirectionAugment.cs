using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Augments;
using UnityEngine;

namespace Alkkagi.Augments
{
    /// <summary>
    /// 미스디렉션: at the end of your turn, one of your stones moves in secret to a free spot nearby (the authority checks
    /// and moves it, and marks it hidden). Other players keep seeing it where it was, as an afterimage that touches
    /// nothing; the real stone collides as usual. It stays hidden until a stone passes over the afterimage, the hidden
    /// stone touches another, its owner shoots it, or the round ends. Display only: every device knows where it is.
    /// </summary>
    [CreateAssetMenu(menuName = "Alkkagi/Augments/Misdirection", fileName = "Misdirection")]
    public sealed class MisdirectionAugment : ActiveAugment
    {
        [Tooltip("Farthest new spot from the stone, in stone widths (center to center).")]
        [SerializeField, Min(0.5f)] private float _reachWidths = 5f;
        [Tooltip("Side of the no-move square in each board corner, world units (as 내가 만든 내 세상이야's zone).")]
        [SerializeField, Min(0f)] private float _cornerZone = 1.2f;

        [Header("Look")]
        [Tooltip("How visible the afterimage is on the owner's own screen (on others' it looks like the stone).")]
        [SerializeField, Range(0f, 1f)] private float _ownerGhostAlpha = 0.35f;
        [Tooltip("Reveal: time for the afterimage to scatter, how much it swells, and the smoke color it fades through.")]
        [SerializeField, Min(0.05f)] private float _revealSeconds = 0.5f;
        [SerializeField, Min(1f)] private float _revealScale = 1.8f;
        [SerializeField] private Color _smokeColor = new Color(0.75f, 0.75f, 0.75f, 0.8f);
        [Tooltip("A stone passing over the afterimage gives it away once they overlap this much (1 = just touching).")]
        [SerializeField, Range(0.1f, 1f)] private float _passThroughOverlap = 0.8f;

        public override float LaunchReachWidths => _reachWidths;
        public override float LaunchCornerZone => _cornerZone;
        protected override bool TargetEffectForRound => true;
        protected override bool TargetEffectEndsOnTouch => true;

        public override void Apply(AugmentContext context, Stone target)
        {
            if (target == null || context.GhostPoint == null) return;
            var look = new Board.MisdirectionLook(_ownerGhostAlpha, _revealSeconds, _revealScale, _smokeColor, _passThroughOverlap,
                $"{DisplayName}!");
            context.Board.Hide(target, context.GhostPoint.Value, context.IsLocalPlayer(target.Owner), look);
        }
    }
}
