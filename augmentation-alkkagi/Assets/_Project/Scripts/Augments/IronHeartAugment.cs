using Alkkagi.Core.Augments;
using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Augments;
using UnityEngine;

namespace Alkkagi.Augments
{
    /// <summary>
    /// 철심: decided by the authority (AugmentRule.IronHeart). The owner's first stone lost in a round comes back three
    /// turn ends later at its start spot; that spends the round's charge, and from then on, for the rest of the round,
    /// all the owner's stones are heavier and shoot harder. Here: the boost, the golden flames, and the pillar of fire
    /// the stone comes back in.
    /// </summary>
    [CreateAssetMenu(menuName = "Alkkagi/Augments/Iron Heart", fileName = "IronHeart")]
    public sealed class IronHeartAugment : Augment
    {
        [Tooltip("Turn ends until the lost stone comes back, the turn it was lost included (2 players: me, them, me).")]
        [SerializeField, Min(1)] private int _returnTurns = 3;
        [Tooltip("Weight of the owner's stones once it came back. 1.3 = +30%.")]
        [SerializeField, Min(0.01f)] private float _massMultiplier = 1.3f;
        [Tooltip("Shot impulse scale once it came back. Speed = impulse / mass, so with mass x1.3 this is 1.3 x 1.15 for shots 15% faster.")]
        [SerializeField, Min(0.01f)] private float _impulseMultiplier = 1.495f;

        [Header("Look")]
        [Tooltip("Golden flames on all the owner's stones once it came back.")]
        [SerializeField] private Material _auraMaterial;
        [Tooltip("The returned stone arrives with the TURN_RESULT just after the trigger; wait this long before looking for it.")]
        [SerializeField, Min(0f)] private float _pillarDelay = 0.25f;
        [Tooltip("Pillar of fire the stone comes back in: height, and width as a multiple of a stone's width.")]
        [SerializeField, Min(0.1f)] private float _pillarHeight = 2.5f;
        [SerializeField, Min(0.1f)] private float _pillarWidthScale = 1.4f;
        [SerializeField] private Color _pillarGlow = new Color(1f, 0.72f, 0.15f, 0.8f);
        [SerializeField] private Color _pillarCore = new Color(1f, 0.95f, 0.6f, 1f);
        [SerializeField, Range(0.05f, 1f)] private float _pillarCoreWidthScale = 0.4f;
        [SerializeField, Min(0.01f)] private float _pillarRiseSeconds = 0.12f;
        [SerializeField, Min(0.01f)] private float _pillarFadeSeconds = 0.6f;
        [Tooltip("Ring at the stone's feet, as a multiple of the pillar width.")]
        [SerializeField, Min(1f)] private float _ringScale = 2.5f;
        [SerializeField, Min(0.01f)] private float _ringSeconds = 0.45f;

        public override bool ShowsOwnRuleTrigger => true;

        public override AugmentDef ToDef() =>
            new AugmentDef(Id, AugmentKind.Passive, chargesPerRound: ChargesPerRound, rule: AugmentRule.IronHeart, ruleTurns: _returnTurns);

        // The charge is spent exactly when the stone comes back, so no charges left = the boost is on.
        private bool CameBack(in StatsContext context) => context.ChargesLeft(this) == 0;

        public override void ModifyStats(ref StoneStats stats, in StatsContext context)
        {
            if (!CameBack(context)) return;
            stats.Mass *= _massMultiplier;
            stats.ImpulseMultiplier *= _impulseMultiplier;
        }

        public override Material AuraFor(in StatsContext context) => CameBack(context) ? _auraMaterial : null;

        public override void OnRuleTriggered(AugmentContext context, int owner, bool failed)
        {
            if (failed) return;
            var board = context.Board;
            board.RunAfter(_pillarDelay, () =>
            {
                var stone = Returned(board, owner);
                if (stone == null) return;
                float width = stone.Radius * 2f * _pillarWidthScale;
                // Rises from the stone: the beam's start ring is the burst at its feet.
                Vector2 top = stone.Position + Vector2.up * _pillarHeight;
                board.PlayBeam(stone.Position, top, false, new BeamLook(width, _pillarGlow, _pillarCore, _pillarCoreWidthScale,
                    _pillarRiseSeconds, _pillarFadeSeconds, _ringScale, _ringSeconds, 0f, 0f));
                board.RefreshStats();
            });
        }

        private static Stone Returned(Board board, int owner)
        {
            foreach (var stone in board.LastAppeared)
            {
                if (stone != null && !stone.IsOut && stone.Owner == owner) return stone;
            }
            return null;
        }
    }
}
