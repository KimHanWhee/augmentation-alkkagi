using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Augments;
using UnityEngine;

namespace Alkkagi.Augments
{
    /// <summary>
    /// 그건 증강이 맛있는 거잖아! 샷이 맛있어야지!!!: every opponent's passives go quiet for a couple of turns.
    /// The authority keeps the real count (ActiveAugment._suppressPassiveTurns, TURN_START.passivesOff); this only
    /// switches them off on every screen right away so the shot already played this turn feels it.
    /// </summary>
    [CreateAssetMenu(menuName = "Alkkagi/Augments/Passive Block", fileName = "PassiveBlock")]
    public sealed class PassiveBlockAugment : ActiveAugment
    {
        public override void Apply(AugmentContext context, Stone target) => context.SwitchOffOpponentPassives(context.User);
    }
}
