using Alkkagi.Core.Augments;
using UnityEngine;

namespace Alkkagi.Gameplay.Augments
{
    /// <summary>An augment the player triggers with a button (docs/GDD.md §4.4).</summary>
    public abstract class ActiveAugment : Augment
    {
        [SerializeField] private AugmentWindow _window = AugmentWindow.Aim;
        [SerializeField] private AugmentTarget _target = AugmentTarget.None;
        [Tooltip("Stone effect put on the target by the authority, e.g. \"frozen\". Empty for none.")]
        [SerializeField] private string _targetEffectId;
        [Tooltip("Turn ends the target effect survives after the current turn.")]
        [SerializeField, Min(0)] private int _targetEffectTurns;
        [Tooltip("What the authority does to the board when the turn it was used in ends.")]
        [SerializeField] private AugmentTurnEffect _turnEffect = AugmentTurnEffect.None;
        [Tooltip("Point target: radius of the zone it leaves on the board, in world units.")]
        [SerializeField, Min(0f)] private float _zoneRadius;
        [Tooltip("Point target: turn ends the zone survives after the current turn.")]
        [SerializeField, Min(0)] private int _zoneTurns;
        [Tooltip("Turn ends every opponent's passives stay off after the current turn (샷이 맛있어야지). 0 = none.")]
        [SerializeField, Min(0)] private int _suppressPassiveTurns;

        public AugmentWindow Window => _window;
        public bool NeedsTarget => _target != AugmentTarget.None;
        public AugmentTarget Target => _target;
        public float ZoneRadius => _zoneRadius;
        /// <summary>대화가 된다: pressing it first asks which opponent active to borrow (MatchController.BorrowOptions).</summary>
        public virtual bool BorrowsActive => false;

        /// <summary>
        /// Whether 대화가 된다 can stand in for it. Not another borrower, and not a turn-end one: that rides on the
        /// commit, which a borrow can't.
        /// </summary>
        public bool Borrowable => !BorrowsActive && !UsedAtTurnEnd;
        /// <summary>Takes the place of this turn's shot (에네르기파, 메테오 잼): the authority allows one per turn.</summary>
        public virtual bool ReplacesShot => false;
        /// <summary>OwnStoneAndPoint: farthest landing spot from the stone, in stone widths.</summary>
        public virtual float LaunchReachWidths => 0f;
        /// <summary>OwnStoneAndPoint: side of the no-landing square in each board corner, world units.</summary>
        public virtual float LaunchCornerZone => 0f;
        /// <summary>OwnStoneAndPoint: radius around the landing spot the move affects (메테오 잼's shockwave), stone widths; 0 = none.</summary>
        public virtual float LandingAreaWidths => 0f;
        public virtual Color LandingAreaColor => Color.white;
        /// <summary>늦게 내는 권리: using it passes the turn and makes the next turns store their shots for later.</summary>
        public virtual bool DefersShots => false;
        /// <summary>DefersShots: power range of the random shot stored when a reserving turn times out.</summary>
        public virtual float RandomShotMinPower => 0f;
        public virtual float RandomShotMaxPower => 0f;
        /// <summary>흡수: the one rule an active carries (the authority swallows for the marked stone).</summary>
        protected virtual AugmentRule Rule => AugmentRule.None;
        /// <summary>흡수: the marked stone's radius multiplier per swallowed stone.</summary>
        protected virtual float AbsorbGrowth => 1f;
        /// <summary>The target effect lasts until the round ends instead of a number of turns.</summary>
        protected virtual bool TargetEffectForRound => false;
        protected virtual bool TargetEffectEndsOnTouch => false;
        /// <summary>Using it is the turn's shot (메테오 잼): the shooter's client simulates from the approval on.</summary>
        public bool LaunchesStone => _target == AugmentTarget.OwnStoneAndPoint && _window == AugmentWindow.Aim;
        /// <summary>Picked after the shooter's stones stop and sent with TURN_COMMIT (미스디렉션); pressing it only reserves it.</summary>
        public bool UsedAtTurnEnd => _window == AugmentWindow.TurnEnd;

        public override AugmentDef ToDef() => new AugmentDef(Id, AugmentKind.Active, _window, ChargesPerRound, _target,
            string.IsNullOrEmpty(_targetEffectId) ? null : _targetEffectId, _targetEffectTurns, _turnEffect,
            zoneRadius: _zoneRadius, zoneTurns: _zoneTurns, suppressPassiveTurns: _suppressPassiveTurns,
            replacesShot: ReplacesShot, launchReachWidths: LaunchReachWidths, launchCornerZone: LaunchCornerZone,
            defersShots: DefersShots, randomShotMinPower: RandomShotMinPower, randomShotMaxPower: RandomShotMaxPower,
            rule: Rule, absorbGrowth: AbsorbGrowth, targetEffectForRound: TargetEffectForRound,
                targetEffectEndsOnTouch: TargetEffectEndsOnTouch);

        /// <summary>Called after the authority approved the use (AUGMENT_USED). Target is null when not needed.</summary>
        public abstract void Apply(AugmentContext context, Stone target);
    }
}
