using System;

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
    }

    /// <summary>Which stone an active augment is aimed at. Values are serialized in assets: only append.</summary>
    public enum AugmentTarget
    {
        None,
        OpponentStone,
        OwnStone,
        AnyStone,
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
    }

    public static class AugmentTargeting
    {
        /// <summary>The one rule for valid targets, shared by the authority and the client's click check.</summary>
        public static bool Allows(AugmentTarget target, int stoneOwner, int user)
        {
            switch (target)
            {
                case AugmentTarget.OpponentStone: return stoneOwner != user;
                case AugmentTarget.OwnStone: return stoneOwner == user;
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
        /// <summary>Applied by the authority when the turn this augment was used in is committed.</summary>
        public AugmentTurnEffect TurnEffect { get; }

        public AugmentDef(string id, AugmentKind kind, AugmentWindow window = AugmentWindow.None, int chargesPerRound = 0,
            AugmentTarget target = AugmentTarget.None, string targetEffectId = null, int targetEffectTurns = 0,
            AugmentTurnEffect turnEffect = AugmentTurnEffect.None)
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
            if (kind == AugmentKind.Passive && turnEffect != AugmentTurnEffect.None)
                throw new ArgumentException($"Passive augment '{id}' cannot have a turn effect.", nameof(turnEffect));

            Id = id;
            Kind = kind;
            Window = window;
            ChargesPerRound = chargesPerRound;
            Target = target;
            TargetEffectId = targetEffectId;
            TargetEffectTurns = targetEffectTurns;
            TurnEffect = turnEffect;
        }

        public bool NeedsTarget => Target != AugmentTarget.None;
    }
}
