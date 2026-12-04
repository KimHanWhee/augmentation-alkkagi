using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Augments;
using UnityEngine;

namespace Alkkagi.Augments
{
    /// <summary>
    /// 영역전개: a circle on the chosen spot. Opponent stones inside it slow down much faster, so they barely move.
    /// The authority keeps where it is and how long it lasts; the board applies the slow-down while simulating.
    /// </summary>
    [CreateAssetMenu(menuName = "Alkkagi/Augments/Domain", fileName = "Domain")]
    public sealed class DomainAugment : ActiveAugment
    {
        [Tooltip("Slow-down of opponent stones inside, as a multiple of normal. 3 = three times the friction.")]
        [SerializeField, Min(1f)] private float _dampingScale = 3f;
        [SerializeField] private Color _color = new Color(0.45f, 0.2f, 0.75f, 0.3f);

        public override float ZoneDampingScale => _dampingScale;
        public override Color ZoneColor => _color;

        // The zone itself arrives with AUGMENT_USED (a point, not a stone), so there is nothing to do to a target.
        public override void Apply(AugmentContext context, Stone target) { }
    }
}
