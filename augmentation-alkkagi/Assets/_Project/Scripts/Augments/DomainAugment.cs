using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Augments;
using UnityEngine;

namespace Alkkagi.Augments
{
    /// <summary>
    /// 영역전개: a circle on the chosen spot where the owner is much stronger and opponents much weaker. The owner's
    /// stones inside shoot harder and are heavier; opponent stones inside are lighter, shoot weaker, and slow down
    /// while an opponent is shooting.
    /// The authority keeps where it is and how long it lasts; the shooter's board applies it while simulating.
    /// </summary>
    [CreateAssetMenu(menuName = "Alkkagi/Augments/Domain", fileName = "Domain")]
    public sealed class DomainAugment : ActiveAugment
    {
        [Tooltip("Shot power when the owner shoots a stone inside, as a multiple of normal.")]
        [SerializeField, Min(1f)] private float _ownShotScale = 1.6f;
        [Tooltip("Mass of the owner's stones inside, as a multiple: they hit harder and are pushed less.")]
        [SerializeField, Min(1f)] private float _ownMassScale = 2.5f;
        [Tooltip("Slow-down of opponent stones inside while an opponent shoots, as a multiple of normal friction.")]
        [SerializeField, Min(1f)] private float _enemyDampingScale = 4f;
        [Tooltip("Mass of opponent stones inside, as a multiple: below 1 they fly further when hit and push less.")]
        [SerializeField, Range(0.05f, 1f)] private float _enemyMassScale = 0.5f;
        [Tooltip("Shot power when an opponent shoots a stone inside, as a multiple of normal.")]
        [SerializeField, Range(0.05f, 1f)] private float _enemyShotScale = 0.6f;

        [Header("Look")]
        [Tooltip("White circle art, tinted with the owner's stone color.")]
        [SerializeField] private Sprite _circle;
        [Tooltip("Opacity of the disc in the owner's color under the circle.")]
        [SerializeField, Range(0f, 1f)] private float _fillAlpha = 0.18f;
        [SerializeField] private float _spinDegreesPerSecond = 12f;
        [Tooltip("Seconds the circle takes to pop in when placed.")]
        [SerializeField, Min(0f)] private float _growSeconds = 0.35f;

        public override ZoneSpec Zone => new ZoneSpec(_enemyDampingScale, _enemyMassScale, _enemyShotScale, _ownMassScale, _ownShotScale, _circle, _fillAlpha,
            _spinDegreesPerSecond, _growSeconds);

        // The zone itself arrives with AUGMENT_USED (a point, not a stone), so there is nothing to do to a target.
        public override void Apply(AugmentContext context, Stone target) { }
    }
}
