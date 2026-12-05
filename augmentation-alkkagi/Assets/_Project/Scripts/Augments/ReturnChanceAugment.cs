using Alkkagi.Core.Augments;
using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Augments;
using UnityEngine;

namespace Alkkagi.Augments
{
    /// <summary>
    /// 돌바오 돌아오는 주파수: decided by the authority (AugmentRule.ReturnChance). Every turn of the owner's while they are
    /// missing stones is a roll that gets likelier each time; a hit brings one stone back near the center.
    /// Here only the lines over the stone are shown, on every screen.
    /// </summary>
    [CreateAssetMenu(menuName = "Alkkagi/Augments/Return Chance", fileName = "ReturnChance")]
    public sealed class ReturnChanceAugment : Augment
    {
        [Tooltip("Chance (0-1) added per stack.")]
        [SerializeField, Range(0.01f, 1f)] private float _chancePerStack = 0.075f;
        [Tooltip("Over one of the owner's stones when the roll misses.")]
        [SerializeField] private string _missText = "효과가 없었나봐요…";
        [Tooltip("Over the returned stone.")]
        [SerializeField] private string _returnText = "말 함부로 하지 마세요!!";
        [Tooltip("The returned stone arrives with the TURN_RESULT just after the trigger; wait this long before looking for it.")]
        [SerializeField, Min(0f)] private float _returnTextDelay = 0.25f;

        public override bool ShowsOwnRuleTrigger => true;

        public override AugmentDef ToDef() =>
            new AugmentDef(Id, AugmentKind.Passive, rule: AugmentRule.ReturnChance, ruleChance: _chancePerStack);

        public override void OnRuleTriggered(AugmentContext context, int owner, bool failed)
        {
            var board = context.Board;
            if (failed)
            {
                Say(board, owner, _missText);
                return;
            }
            board.RunAfter(_returnTextDelay, () => Say(board, owner, _returnText));
        }

        // The stone nearest the center: a returned one lands there, so it is the one that "came back".
        private static void Say(Board board, int owner, string text)
        {
            Stone best = null;
            foreach (var stone in board.Stones)
            {
                if (stone.IsOut || stone.Owner != owner) continue;
                if (best == null || stone.Position.sqrMagnitude < best.Position.sqrMagnitude) best = stone;
            }
            if (best != null) GameEvents.RaiseFloatingText(text, best.Position);
        }
    }
}
