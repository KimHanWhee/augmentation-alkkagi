namespace Alkkagi.Core
{
    /// <summary>A temporary status on a stone, e.g. frozen by an augment. Cleared at round start.</summary>
    public readonly struct StoneEffect
    {
        public string Id { get; }
        /// <summary>Last turn (MatchState.Turn) the effect is active; it is removed when that turn ends.</summary>
        public int UntilTurn { get; }

        public StoneEffect(string id, int untilTurn)
        {
            Id = id;
            UntilTurn = untilTurn;
        }
    }

    /// <summary>Effect ids with rule-level meaning. Physics behaviour of each lives in Gameplay.</summary>
    public static class StoneEffects
    {
        /// <summary>Owner cannot shoot it, and it does not move when hit.</summary>
        public const string Frozen = "frozen";

        /// <summary>존: can't be knocked out and isn't pushed by opponent stones; breaks (leaves the board) when it ends.</summary>
        public const string InTheZone = "in_the_zone";

        /// <summary>미스디렉션: moved in secret. Only how other players' screens draw it changes; rules treat it as any stone.</summary>
        public const string Misdirection = "misdirection";

        /// <summary>흡수: the stone swallows its owner's stones it touches during their shots, for the rest of the round.</summary>
        public const string Absorber = "absorber";

        public static bool PreventsShooting(string effectId) => effectId == Frozen;

        /// <summary>The stone leaves the board when the last turn of this effect ends, like any other lost stone.</summary>
        public static bool BreaksOnExpiry(string effectId) => effectId == InTheZone;
    }
}
