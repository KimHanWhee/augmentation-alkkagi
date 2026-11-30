using System.Collections.Generic;
using Alkkagi.Core;

namespace Alkkagi.Gameplay.Augments
{
    /// <summary>What augment hooks may touch while they run.</summary>
    public sealed class AugmentContext
    {
        private readonly AugmentRuntime _runtime;

        public Board Board { get; }
        /// <summary>Stone shot this turn, or null before the shot.</summary>
        public Stone ShotStone { get; internal set; }

        internal AugmentContext(AugmentRuntime runtime, Board board)
        {
            _runtime = runtime;
            Board = board;
        }

        public bool HasCharge(int owner, Augment augment) => _runtime.HasCharge(owner, augment.Id);

        /// <summary>Spend one charge of a round-limited passive; it is reported to the authority with the turn.</summary>
        public void SpendCharge(int owner, Augment augment) => _runtime.SpendLocally(owner, augment.Id);
    }

    /// <summary>
    /// Client-side view of who owns which augment and how many charges remain, plus the single place that
    /// calls augment hooks. Authoritative charge counts arrive from the authority and overwrite local ones.
    /// </summary>
    public sealed class AugmentRuntime
    {
        public const int Untracked = -1;

        private readonly AugmentLibrary _library;
        private readonly List<Augment>[] _owned;
        private readonly Dictionary<string, int>[] _charges;
        private readonly List<ChargeUse> _pendingUses = new List<ChargeUse>();
        private readonly AugmentContext _context;

        public AugmentLibrary Library => _library;
        public AugmentContext Context => _context;

        public AugmentRuntime(AugmentLibrary library, Board board, int playerCount)
        {
            _library = library;
            _owned = new List<Augment>[playerCount];
            _charges = new Dictionary<string, int>[playerCount];
            for (int i = 0; i < playerCount; i++)
            {
                _owned[i] = new List<Augment>();
                _charges[i] = new Dictionary<string, int>();
            }
            _context = new AugmentContext(this, board);
        }

        public IReadOnlyList<Augment> Owned(int player) => _owned[player];

        public void ResetMatch()
        {
            foreach (var list in _owned) list.Clear();
            foreach (var charges in _charges) charges.Clear();
            _pendingUses.Clear();
        }

        public void Grant(int player, string augmentId)
        {
            var augment = _library.Find(augmentId);
            if (augment != null && !_owned[player].Contains(augment)) _owned[player].Add(augment);
        }

        /// <summary>Overwrite local charges with the authority's numbers.</summary>
        public void SetCharges(int player, IReadOnlyDictionary<string, int> charges)
        {
            _charges[player].Clear();
            foreach (var pair in charges) _charges[player][pair.Key] = pair.Value;
        }

        public void SetCharge(int player, string augmentId, int chargesLeft) => _charges[player][augmentId] = chargesLeft;

        public int ChargesLeft(int player, string augmentId) =>
            _charges[player].TryGetValue(augmentId, out int left) ? left : Untracked;

        public bool HasCharge(int player, string augmentId)
        {
            int left = ChargesLeft(player, augmentId);
            return left == Untracked || left > 0;
        }

        internal void SpendLocally(int player, string augmentId)
        {
            if (_charges[player].TryGetValue(augmentId, out int left)) _charges[player][augmentId] = left - 1;
            _pendingUses.Add(new ChargeUse(player, augmentId));
        }

        public void BeginShot(Stone shotStone)
        {
            _pendingUses.Clear();
            _context.ShotStone = shotStone;
        }

        public void EndTurn() => _context.ShotStone = null;

        /// <summary>Round-limited passives that fired since the shot, for TURN_COMMIT.chargeUses.</summary>
        public IReadOnlyList<ChargeUse> PendingUses => _pendingUses;

        public StoneStats StatsFor(int player, StoneStats baseline)
        {
            var stats = baseline;
            foreach (var augment in _owned[player]) augment.ModifyStats(ref stats);
            return stats;
        }

        public bool TryRescue(Stone stone)
        {
            foreach (var augment in _owned[stone.Owner])
            {
                if (augment.TryRescueFromEdge(_context, stone)) return true;
            }
            return false;
        }

        public void HandleCollision(in CollisionInfo hit)
        {
            if (hit.A == null || hit.B == null) return;
            foreach (var augment in _owned[hit.A.Owner]) augment.OnOwnStoneHit(_context, hit.A, hit.B, hit);
            foreach (var augment in _owned[hit.B.Owner]) augment.OnOwnStoneHit(_context, hit.B, hit.A, hit);
        }

        public void ApplyActive(int player, string augmentId, Stone target)
        {
            if (_library.Find(augmentId) is ActiveAugment active) active.Apply(_context, target);
        }
    }
}
