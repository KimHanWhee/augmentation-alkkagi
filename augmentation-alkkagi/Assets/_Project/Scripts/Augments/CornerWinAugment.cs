using Alkkagi.Core.Augments;
using Alkkagi.Gameplay.Augments;
using UnityEngine;

namespace Alkkagi.Augments
{
    /// <summary>
    /// 내가 만든 내 세상이야: the authority counts the owner's stones resting in a corner zone at each turn end and
    /// awards the round at the turn count (AugmentRule.CornerWin). This side only shows the zones to the owner.
    /// </summary>
    [CreateAssetMenu(menuName = "Alkkagi/Augments/Corner Win", fileName = "CornerWin")]
    public sealed class CornerWinAugment : Augment
    {
        [Tooltip("Side of the square zone in each board corner, in world units (board grid spacing is 0.6).")]
        [SerializeField, Min(0.1f)] private float _zoneSize = 1.2f;
        [Tooltip("Turn ends in a row a stone must rest in a zone. Both players' turns count.")]
        [SerializeField, Min(1)] private int _turnsToWin = 3;
        [SerializeField] private Color _zoneColor = new Color(1f, 0.55f, 0.15f, 0.35f);

        public override AugmentDef ToDef() =>
            new AugmentDef(Id, AugmentKind.Passive, chargesPerRound: ChargesPerRound, rule: AugmentRule.CornerWin,
                ruleZone: _zoneSize, ruleTurns: _turnsToWin);

        public override void OnGranted(AugmentContext context, int owner, bool localOwner)
        {
            if (localOwner) context.Board.ShowCornerZones(_zoneSize, _zoneColor);
        }
    }
}
