using Alkkagi.Core.Augments;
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
        public override AugmentDef ToDef() =>
            new AugmentDef(Id, AugmentKind.Passive, chargesPerRound: ChargesPerRound, rule: AugmentRule.RewindOnLoss);
    }
}
