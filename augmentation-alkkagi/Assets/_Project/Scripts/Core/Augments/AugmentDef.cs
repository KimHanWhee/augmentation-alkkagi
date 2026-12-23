using System;
using System.Collections.Generic;

namespace Alkkagi.Core.Augments
{
    public enum AugmentKind
    {
        Passive,
        Active,
    }

    /// <summary>When an active augment may be used (docs/GDD.md §4.4).</summary>
    public enum AugmentWindow
    {
        None,
        Aim,
        Simulating,
        /// <summary>After the shooter's stones stop, sent with TURN_COMMIT (미스디렉션). Serialized: appended.</summary>
        TurnEnd,
    }

    /// <summary>Which stone an active augment is aimed at. Values are serialized in assets: only append.</summary>
    public enum AugmentTarget
    {
        None,
        OpponentStone,
        OwnStone,
        AnyStone,
        /// <summary>A spot on the board rather than a stone (e.g. a zone's center).</summary>
        Point,
        /// <summary>
        /// One of the user's own stones and where it goes. Used while aiming (메테오 잼) it is the turn's shot: the stone
        /// flies there without touching anything and the turn goes straight to Simulating. At the turn end (미스디렉션)
        /// the authority moves it there once the commit is applied.
        /// </summary>
        OwnStoneAndPoint,
        /// <summary>
        /// Two spots on the board, picked one after the other (포탈): a pair of portals of ZoneRadius that lasts the
        /// round. The rules only keep where they are; stones passing through them is physics on the shooter's client.
        /// </summary>
        TwoPoints,
    }

    /// <summary>
    /// What an active augment does to the board when the turn it was used in ends, decided by the authority.
    /// Values are serialized in assets: only append.
    /// </summary>
    public enum AugmentTurnEffect
    {
        None,
        /// <summary>Opponent stones the shooter's stones touched become the shooter's.</summary>
        ConvertHitStones,
        /// <summary>The first shooter-opponent touch copies the shooter's stone (and the opponent's if none went out).</summary>
        CopyOnFirstHit,
        /// <summary>Knock an opponent stone out this turn and place a stone of your own anywhere free; fail and lose the round.</summary>
        KnockoutOrLose,
    }

    /// <summary>A passive the authority itself applies, rather than the shooter's physics. Serialized: only append.</summary>
    public enum AugmentRule
    {
        None,
        /// <summary>One of the owner's stones ends RuleTurns turns in a row inside a corner zone: the owner wins the round.</summary>
        CornerWin,
        /// <summary>When the owner loses a stone, all their stones go back to where they were before the turn, and they move next.</summary>
        RewindOnLoss,
        /// <summary>
        /// While the owner has lost stones, every one of their turn starts adds a stack; each stack is RuleChance more
        /// chance to bring one stone back near the center (stacks then reset).
        /// </summary>
        ReturnChance,
        /// <summary>
        /// 철심: the owner's first stone lost in a round comes back RuleTurns turn ends later (the turn it was lost
        /// counts) at its round-start spot, or the nearest free one. That spends the round's charge.
        /// </summary>
        IronHeart,
        /// <summary>
        /// 나혼자만 레벨업: the stone the owner shot gains a level for every opponent stone knocked out that turn, up to
        /// MaxLevel. Levels live on the stone (StoneData.Level) and are gone next round.
        /// </summary>
        LevelUp,
        /// <summary>
        /// 왕의 귀환: each of the owner's shots that ends without their stones touching an opponent stone (or knocking
        /// one out) adds a stack, up to MaxStacks; a shot that does resets them. Stacks are gone next round.
        /// </summary>
        KingsReturn,
        /// <summary>
        /// 흡수 (an active, the one rule an active carries): the own stone it targets gets the TargetEffectId mark for
        /// the rest of the round. During the owner's shots, every own stone the marked stone touches is swallowed (touch
        /// order, no limit): it leaves the board and the marked stone grows by AbsorbGrowth. Absorbs live on the stone
        /// (StoneData.Absorbs) and are gone next round.
        /// </summary>
        Absorb,
    }

    public static class AugmentTargeting
    {
        /// <summary>The one rule for valid targets, shared by the authority and the client's click check.</summary>
        public static bool Allows(AugmentTarget target, int stoneOwner, int user)
        {
            switch (target)
            {
                case AugmentTarget.OpponentStone: return stoneOwner != user;
                case AugmentTarget.OwnStone:
                case AugmentTarget.OwnStoneAndPoint: return stoneOwner == user;
                case AugmentTarget.AnyStone: return true;
                default: return false;
            }
        }
    }

    /// <summary>
    /// Rule-level description of an augment: what the authority needs to offer, validate, and charge it.
    /// Physics behaviour lives in the Gameplay ScriptableObject that shares this Id.
    /// </summary>
    public sealed class AugmentDef
    {
        public string Id { get; }
        public AugmentKind Kind { get; }
        public AugmentWindow Window { get; }
        /// <summary>Uses per round. 0 means unlimited (no charge tracking).</summary>
        public int ChargesPerRound { get; }
        public AugmentTarget Target { get; }
        /// <summary>Effect put on the target stone when used, or null.</summary>
        public string TargetEffectId { get; }
        /// <summary>How many more turn ends the target effect survives after the current turn.</summary>
        public int TargetEffectTurns { get; }
        /// <summary>The target effect lasts until the round ends (TargetEffectTurns is then ignored).</summary>
        public bool TargetEffectForRound { get; }
        /// <summary>
        /// The target effect also ends the moment its stone is disturbed: it touches another stone, its owner shoots it,
        /// or the shooter reports it given away (미스디렉션's afterimage passed over).
        /// </summary>
        public bool TargetEffectEndsOnTouch { get; }
        /// <summary>Applied by the authority when the turn this augment was used in is committed.</summary>
        public AugmentTurnEffect TurnEffect { get; }
        public AugmentRule Rule { get; }
        /// <summary>CornerWin: side of the square zone in each board corner, in world units (boards the table misses).</summary>
        public float RuleZone { get; }
        /// <summary>CornerWin: zone side by board half size, smallest board first. Empty uses <see cref="RuleZone"/>.</summary>
        public IReadOnlyList<(float BoardHalfSize, float ZoneSize)> RuleZoneByBoard { get; }
        /// <summary>CornerWin: consecutive turn ends needed in a zone.</summary>
        public int RuleTurns { get; }
        /// <summary>ReturnChance: chance (0-1) added per stack.</summary>
        public float RuleChance { get; }
        /// <summary>
        /// 대화가 된다: used together with one of an opponent's actives, which then acts as the user's for this use
        /// (its window, target and effect). Only this augment's own charge is spent.
        /// </summary>
        public bool BorrowsActive { get; }
        /// <summary>Point target: radius of the zone left on the board, in world units.</summary>
        public float ZoneRadius { get; }
        /// <summary>Point target: how many more turn ends the zone survives after the current turn.</summary>
        public int ZoneTurns { get; }
        /// <summary>On use: how many more turn ends every other player's passives stay off after the current turn. 0 = none.</summary>
        public int SuppressPassiveTurns { get; }
        /// <summary>Takes the place of this turn's shot (에네르기파, 메테오 잼): only one such augment per turn.</summary>
        public bool ReplacesShot { get; }
        /// <summary>OwnStoneAndPoint: farthest landing spot from the stone, in stone widths (diameters), center to center.</summary>
        public float LaunchReachWidths { get; }
        /// <summary>OwnStoneAndPoint: side of the square in each board corner it may not land in, in world units.</summary>
        public float LaunchCornerZone { get; }
        /// <summary>LevelUp: highest level a stone can reach.</summary>
        public int MaxLevel { get; }
        /// <summary>KingsReturn: most stacks the owner can hold.</summary>
        public int MaxStacks { get; }
        /// <summary>Absorb: the swallower's radius is multiplied by this for every stone it swallows.</summary>
        public float AbsorbGrowth { get; }
        /// <summary>
        /// 늦게 내는 권리: using it ends the user's turn without a shot. Every other player's turn until the user's next
        /// one is reserving: their shot is stored, not played, and runs in order right after the user's next turn.
        /// </summary>
        public bool DefersShots { get; }
        /// <summary>DefersShots: power range (0-1) of the random shot reserved for a player whose reserving turn timed out.</summary>
        public float RandomShotMinPower { get; }
        public float RandomShotMaxPower { get; }

        public AugmentDef(string id, AugmentKind kind, AugmentWindow window = AugmentWindow.None, int chargesPerRound = 0,
            AugmentTarget target = AugmentTarget.None, string targetEffectId = null, int targetEffectTurns = 0,
            AugmentTurnEffect turnEffect = AugmentTurnEffect.None, AugmentRule rule = AugmentRule.None,
            float ruleZone = 0f, int ruleTurns = 0, float zoneRadius = 0f, int zoneTurns = 0, int suppressPassiveTurns = 0, float ruleChance = 0f, bool borrowsActive = false,
            bool replacesShot = false, float launchReachWidths = 0f, float launchCornerZone = 0f, int maxLevel = 0,
            bool defersShots = false, float randomShotMinPower = 0f, float randomShotMaxPower = 0f,
            IReadOnlyList<(float BoardHalfSize, float ZoneSize)> ruleZoneByBoard = null, int maxStacks = 0,
            float absorbGrowth = 1f, bool targetEffectForRound = false, bool targetEffectEndsOnTouch = false)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Augment id is required.", nameof(id));
            if (chargesPerRound < 0) throw new ArgumentOutOfRangeException(nameof(chargesPerRound));
            if (kind == AugmentKind.Active && window == AugmentWindow.None)
                throw new ArgumentException($"Active augment '{id}' needs a use window.", nameof(window));
            if (kind == AugmentKind.Active && chargesPerRound == 0)
                throw new ArgumentException($"Active augment '{id}' needs charges per round.", nameof(chargesPerRound));
            if (kind == AugmentKind.Passive && (window != AugmentWindow.None || target != AugmentTarget.None))
                throw new ArgumentException($"Passive augment '{id}' cannot have a window or target.");
            if (targetEffectId != null && target == AugmentTarget.None)
                throw new ArgumentException($"Augment '{id}' has a target effect but no target.", nameof(targetEffectId));
            if (targetEffectTurns < 0) throw new ArgumentOutOfRangeException(nameof(targetEffectTurns));
            if (kind == AugmentKind.Active && rule != AugmentRule.None && rule != AugmentRule.Absorb)
                throw new ArgumentException($"Active augment '{id}' cannot have a passive rule.", nameof(rule));
            if (targetEffectForRound && targetEffectId == null)
                throw new ArgumentException($"Augment '{id}' keeps a target effect for the round but has none.", nameof(targetEffectForRound));
            if (targetEffectEndsOnTouch && targetEffectId == null)
                throw new ArgumentException($"Augment '{id}' ends a target effect on touch but has none.", nameof(targetEffectEndsOnTouch));
            if (rule == AugmentRule.CornerWin && (ruleZone <= 0f || ruleTurns < 1))
                throw new ArgumentException($"Augment '{id}' needs a corner zone size and turn count.");
            ruleZoneByBoard = ruleZoneByBoard ?? Array.Empty<(float, float)>();
            for (int i = 0; i < ruleZoneByBoard.Count; i++)
            {
                if (ruleZoneByBoard[i].ZoneSize <= 0f || ruleZoneByBoard[i].BoardHalfSize <= 0f
                    || (i > 0 && ruleZoneByBoard[i].BoardHalfSize <= ruleZoneByBoard[i - 1].BoardHalfSize))
                    throw new ArgumentException($"Augment '{id}' needs positive zone sizes for boards in growing order.", nameof(ruleZoneByBoard));
            }
            if (borrowsActive && (kind != AugmentKind.Active || target != AugmentTarget.None || turnEffect != AugmentTurnEffect.None))
                throw new ArgumentException($"Borrowing augment '{id}' must be a plain active: the borrowed one brings the effect.");
            if (rule == AugmentRule.IronHeart && (ruleTurns < 1 || chargesPerRound < 1))
                throw new ArgumentException($"Augment '{id}' needs a turn count and a charge per round.");
            if (rule == AugmentRule.ReturnChance && (ruleChance <= 0f || ruleChance > 1f))
                throw new ArgumentException($"Augment '{id}' needs a chance per stack in (0, 1].", nameof(ruleChance));
            if (kind == AugmentKind.Passive && turnEffect != AugmentTurnEffect.None)
                throw new ArgumentException($"Passive augment '{id}' cannot have a turn effect.", nameof(turnEffect));
            if (target == AugmentTarget.Point && zoneRadius <= 0f)
                throw new ArgumentException($"Augment '{id}' targets a point but leaves no zone.", nameof(zoneRadius));
            if (target == AugmentTarget.TwoPoints && (zoneRadius <= 0f || window != AugmentWindow.Aim))
                throw new ArgumentException($"Augment '{id}' places a portal pair: it needs a radius and is used while aiming.", nameof(zoneRadius));
            if (zoneTurns < 0) throw new ArgumentOutOfRangeException(nameof(zoneTurns));
            if (suppressPassiveTurns < 0) throw new ArgumentOutOfRangeException(nameof(suppressPassiveTurns));
            if (kind == AugmentKind.Passive && suppressPassiveTurns > 0)
                throw new ArgumentException($"Passive augment '{id}' cannot switch off passives.", nameof(suppressPassiveTurns));
            if (replacesShot && (kind != AugmentKind.Active || window != AugmentWindow.Aim))
                throw new ArgumentException($"Augment '{id}' replaces the shot, so it must be an active used while aiming.");
            if (target == AugmentTarget.OwnStoneAndPoint && (launchReachWidths <= 0f || launchCornerZone < 0f))
                throw new ArgumentException($"Augment '{id}' moves a stone to a spot: it needs a reach.");
            if (target == AugmentTarget.OwnStoneAndPoint && window == AugmentWindow.Aim && !replacesShot)
                throw new ArgumentException($"Augment '{id}' launches a stone while aiming, so it replaces the shot.");
            if (rule == AugmentRule.LevelUp && maxLevel < 1)
                throw new ArgumentException($"Augment '{id}' levels stones up: it needs a top level.", nameof(maxLevel));
            if (maxLevel < 0) throw new ArgumentOutOfRangeException(nameof(maxLevel));
            if (rule == AugmentRule.KingsReturn && maxStacks < 1)
                throw new ArgumentException($"Augment '{id}' builds stacks: it needs a top count.", nameof(maxStacks));
            if (maxStacks < 0) throw new ArgumentOutOfRangeException(nameof(maxStacks));
            if (rule == AugmentRule.Absorb && (kind != AugmentKind.Active || target != AugmentTarget.OwnStone || targetEffectId == null))
                throw new ArgumentException($"Augment '{id}' marks the stone that swallows: it must be an active aimed at an own stone, with a mark effect.");
            if (absorbGrowth < 1f) throw new ArgumentOutOfRangeException(nameof(absorbGrowth), "A stone that swallows another can't shrink.");
            if (defersShots && (kind != AugmentKind.Active || window != AugmentWindow.Aim || target != AugmentTarget.None))
                throw new ArgumentException($"Augment '{id}' passes the turn, so it must be an untargeted active used while aiming.");
            if (defersShots && (randomShotMinPower < 0f || randomShotMaxPower > 1f || randomShotMinPower > randomShotMaxPower))
                throw new ArgumentException($"Augment '{id}' needs a random shot power range inside [0, 1].");
            if (window == AugmentWindow.TurnEnd && target != AugmentTarget.OwnStoneAndPoint)
                throw new ArgumentException($"Turn-end augment '{id}' must move one of the user's stones to a spot.");

            Id = id;
            Kind = kind;
            Window = window;
            ChargesPerRound = chargesPerRound;
            Target = target;
            TargetEffectId = targetEffectId;
            TargetEffectTurns = targetEffectTurns;
            TargetEffectForRound = targetEffectForRound;
            TargetEffectEndsOnTouch = targetEffectEndsOnTouch;
            TurnEffect = turnEffect;
            Rule = rule;
            RuleZone = ruleZone;
            RuleZoneByBoard = ruleZoneByBoard;
            RuleTurns = ruleTurns;
            RuleChance = ruleChance;
            BorrowsActive = borrowsActive;
            ZoneRadius = zoneRadius;
            ZoneTurns = zoneTurns;
            SuppressPassiveTurns = suppressPassiveTurns;
            ReplacesShot = replacesShot;
            LaunchReachWidths = launchReachWidths;
            LaunchCornerZone = launchCornerZone;
            MaxLevel = maxLevel;
            MaxStacks = maxStacks;
            AbsorbGrowth = absorbGrowth;
            DefersShots = defersShots;
            RandomShotMinPower = randomShotMinPower;
            RandomShotMaxPower = randomShotMaxPower;
        }

        public bool NeedsTarget => Target != AugmentTarget.None;
        public bool TargetsPoint => Target == AugmentTarget.Point;
        public bool TargetsTwoPoints => Target == AugmentTarget.TwoPoints;
        public bool LaunchesStone => Target == AugmentTarget.OwnStoneAndPoint && Window == AugmentWindow.Aim;
        public bool UsedAtTurnEnd => Window == AugmentWindow.TurnEnd;

        /// <summary>
        /// CornerWin zone side on a board of this half size: the entry for the largest board not bigger than it
        /// (the smallest entry below the table), or <see cref="RuleZone"/> without a table.
        /// </summary>
        public float RuleZoneFor(float boardHalfSize)
        {
            if (RuleZoneByBoard.Count == 0) return RuleZone;
            float size = RuleZoneByBoard[0].ZoneSize;
            foreach (var entry in RuleZoneByBoard)
            {
                // A small tolerance: board sizes come from config floats.
                if (entry.BoardHalfSize <= boardHalfSize + 0.001f) size = entry.ZoneSize;
            }
            return size;
        }
    }
}
