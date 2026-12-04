using System.Numerics;

namespace Alkkagi.Core
{
    /// <summary>
    /// A circle an augment left on the board (e.g. 영역전개). The rules only track where and until when;
    /// what it does to stones inside is physics, decided by the Gameplay augment with the same id.
    /// </summary>
    public readonly struct BoardZone
    {
        public int Owner { get; }
        public string AugmentId { get; }
        public Vector2 Center { get; }
        public float Radius { get; }
        /// <summary>Last turn (MatchState.Turn) the zone is active; it is removed when that turn ends.</summary>
        public int UntilTurn { get; }

        public BoardZone(int owner, string augmentId, Vector2 center, float radius, int untilTurn)
        {
            Owner = owner;
            AugmentId = augmentId;
            Center = center;
            Radius = radius;
            UntilTurn = untilTurn;
        }
    }
}
