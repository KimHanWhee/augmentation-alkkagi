using Alkkagi.Core.Augments;
using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Augments;
using UnityEngine;

namespace Alkkagi.Augments
{
    /// <summary>
    /// 깨져라, 경화수월: decided entirely by the authority (AugmentRule.RewindOnLoss). When the owner loses a stone, their
    /// stones return to where they were before the turn and they take the next turn; clients see it in TURN_RESULT.
    /// </summary>
    [CreateAssetMenu(menuName = "Alkkagi/Augments/Rewind", fileName = "Rewind")]
    public sealed class RewindAugment : Augment
    {
        [Tooltip("Crack drawn over the screen as it breaks.")]
        [SerializeField] private Sprite _crack;

        // AUGMENT_TRIGGERED comes before the rewound TURN_RESULT, so the screen breaks over the board with the stones gone.
        public override void OnRuleTriggered(AugmentContext context, int owner, bool failed) => GameEvents.RaiseScreenShatter(_crack);

        public override AugmentDef ToDef() =>
            new AugmentDef(Id, AugmentKind.Passive, chargesPerRound: ChargesPerRound, rule: AugmentRule.RewindOnLoss);
    }
}
