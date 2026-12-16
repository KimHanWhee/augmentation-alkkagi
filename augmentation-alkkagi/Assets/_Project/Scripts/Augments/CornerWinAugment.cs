using System;
using System.Linq;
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
        [Serializable]
        private struct ZoneForBoard
        {
            [Tooltip("Board half size (GameConfig board sizes: 4 작게, 5 보통, 6 크게, 7 아주 크게).")]
            public float BoardHalfSize;
            [Tooltip("Side of each corner zone on that board, in world units (grid spacing is 0.6).")]
            public float ZoneSize;
        }

        [Tooltip("Side of the square zone in each board corner, in world units, on boards the table below misses.")]
        [SerializeField, Min(0.1f)] private float _zoneSize = 1.8f;
        [Tooltip("Zone side by board size, smallest board first. A board between entries uses the smaller board's zone.")]
        [SerializeField] private ZoneForBoard[] _zoneByBoard =
        {
            new ZoneForBoard { BoardHalfSize = 4f, ZoneSize = 1.8f },
            new ZoneForBoard { BoardHalfSize = 5f, ZoneSize = 2.4f },
            new ZoneForBoard { BoardHalfSize = 6f, ZoneSize = 2.4f },
            new ZoneForBoard { BoardHalfSize = 7f, ZoneSize = 3.0f },
        };
        [Tooltip("Turn ends in a row a stone must rest in a zone. Both players' turns count.")]
        [SerializeField, Min(1)] private int _turnsToWin = 3;
        [SerializeField] private Color _zoneColor = new Color(1f, 0.55f, 0.15f, 0.35f);

        public override AugmentDef ToDef() =>
            new AugmentDef(Id, AugmentKind.Passive, chargesPerRound: ChargesPerRound, rule: AugmentRule.CornerWin,
                ruleZone: _zoneSize, ruleTurns: _turnsToWin,
                ruleZoneByBoard: (_zoneByBoard ?? Array.Empty<ZoneForBoard>()).Select(z => (z.BoardHalfSize, z.ZoneSize)).ToArray());

        public override void OnGranted(AugmentContext context, int owner, bool localOwner)
        {
            // Same size the authority counts with on this board.
            if (localOwner) context.Board.ShowCornerZones(ToDef().RuleZoneFor(context.Board.HalfSize), _zoneColor);
        }
    }
}
