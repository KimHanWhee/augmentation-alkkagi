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

        public static bool PreventsShooting(string effectId) => effectId == Frozen;
    }
}
