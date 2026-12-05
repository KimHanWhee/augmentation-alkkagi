using Alkkagi.Core.Augments;
using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Augments;
using UnityEngine;

namespace Alkkagi.Augments
{
    /// <summary>
    /// 대화가 된다 대화가 돼: pick one of an opponent's actives and use it as your own, once a round. The borrowed
    /// augment brings its own window, target and effect (MatchState.UseAugment borrowId); this one only pays the charge.
    /// </summary>
    [CreateAssetMenu(menuName = "Alkkagi/Augments/Borrow", fileName = "Borrow")]
    public sealed class BorrowAugment : ActiveAugment
    {
        public override bool BorrowsActive => true;

        public override AugmentDef ToDef() => new AugmentDef(Id, AugmentKind.Active, Window, ChargesPerRound, borrowsActive: true);

        // The borrowed active's own Apply runs instead (AugmentRuntime.ApplyBorrowed).
        public override void Apply(AugmentContext context, Stone target) { }
    }
}
