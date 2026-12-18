using System.Collections.Generic;
using Alkkagi.Core;
using UnityEngine;

namespace Alkkagi.Gameplay.Augments
{
    /// <summary>What augment hooks may touch while they run.</summary>
    public sealed class AugmentContext
    {
        private readonly AugmentRuntime _runtime;

        public Board Board { get; }
        /// <summary>Stone shot this turn, or null before the shot.</summary>
        public Stone ShotStone { get; internal set; }
        /// <summary>Who had the active being applied approved (set just before ActiveAugment.Apply).</summary>
        public int User { get; internal set; }
        /// <summary>The spot the active being applied was aimed at, or null (set just before ActiveAugment.Apply).</summary>
        public Vector2? TargetPoint { get; internal set; }
        /// <summary>미스디렉션: where the moved stone was (its afterimage), or null.</summary>
        public Vector2? GhostPoint { get; internal set; }

        /// <summary>The player plays on this device (their own view of hidden things).</summary>
        public bool IsLocalPlayer(int player) => _runtime.IsLocalPlayer != null && _runtime.IsLocalPlayer(player);

        internal AugmentContext(AugmentRuntime runtime, Board board)
        {
            _runtime = runtime;
            Board = board;
        }

        public bool HasCharge(int owner, Augment augment) => _runtime.HasCharge(owner, augment.Id);

        /// <summary>Spend one charge of a round-limited passive; it is reported to the authority with the turn.</summary>
        public void SpendCharge(int owner, Augment augment) => _runtime.SpendLocally(owner, augment.Id);

        /// <summary>The owner had this active approved (AUGMENT_USED) during the current turn.</summary>
        public bool UsedThisTurn(int owner, Augment augment) => _runtime.UsedThisTurn(owner, augment);

        /// <summary>The stone touched any other stone since the shot began.</summary>
        public bool HasHitStone(Stone stone) => _runtime.HitThisShot(stone);

        /// <summary>A per-shot counter owned by the augment (e.g. bounce stacks); resets every shot.</summary>
        public int ShotCounter(Augment augment) => _runtime.ShotCounter(augment);

        public void BumpShotCounter(Augment augment) => _runtime.BumpShotCounter(augment);

        /// <summary>Draw this augment's beam here and send it to the watchers with the next snapshot.</summary>
        public void FireBeam(Augment augment, Vector2 from, Vector2 to, bool hit) => _runtime.FireBeam(augment, from, to, hit);

        /// <summary>A passive visibly fired (for the popup). Repeats within one shot are dropped so hits don't spam it.</summary>
        public void ReportTriggered(Augment augment, int owner, Vector2 at) => _runtime.ReportTriggered(augment, owner, at);

        /// <summary>Switch off everyone else's passives for the rest of this turn; TURN_START then keeps it in step.</summary>
        public void SwitchOffOpponentPassives(int user) => _runtime.SwitchOffOpponentPassives(user);
    }

    public readonly struct FiredBeam
    {
        public readonly string AugmentId;
        public readonly Vector2 From;
        public readonly Vector2 To;
        public readonly bool Hit;

        public FiredBeam(string augmentId, Vector2 from, Vector2 to, bool hit)
        {
            Hit = hit;
            AugmentId = augmentId;
            From = from;
            To = to;
        }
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
        private readonly List<FiredBeam> _pendingBeams = new List<FiredBeam>();
        private readonly HashSet<(int, string)> _reportedThisShot = new HashSet<(int, string)>();
        // Per-shot runtime state for augment hooks (rule 3: never on the ScriptableObjects).
        private readonly HashSet<Stone> _hitThisShot = new HashSet<Stone>();
        private readonly Dictionary<string, int> _shotCounters = new Dictionary<string, int>();
        private readonly List<Augment> _rescueOrder = new List<Augment>();
        // Actives approved this turn, for hooks that react to them later in the turn (e.g. steal's color preview).
        private readonly HashSet<(int, string)> _usedThisTurn = new HashSet<(int, string)>();
        // 대화가 된다: opponents' actives a player borrowed this turn; their hooks run as that player's until the turn ends.
        private readonly List<(int player, Augment augment)> _borrowedThisTurn = new List<(int, Augment)>();
        // 샷이 맛있어야지: whose passives are switched off right now. Actives keep working.
        private readonly bool[] _passivesOff;
        // Stack counts per player and augment id, as the authority last reported them.
        private readonly Dictionary<string, int>[] _stacks;
        private readonly AugmentContext _context;

        public AugmentLibrary Library => _library;
        public AugmentContext Context => _context;

        public AugmentRuntime(AugmentLibrary library, Board board, int playerCount)
        {
            _library = library;
            _owned = new List<Augment>[playerCount];
            _charges = new Dictionary<string, int>[playerCount];
            _passivesOff = new bool[playerCount];
            _stacks = new Dictionary<string, int>[playerCount];
            for (int i = 0; i < playerCount; i++) _stacks[i] = new Dictionary<string, int>();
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
            System.Array.Clear(_passivesOff, 0, _passivesOff.Length);
            foreach (var stacks in _stacks) stacks.Clear();
            _context.Board.ClearAugmentMarks();
        }

        public void Grant(int player, string augmentId, bool localOwner = false)
        {
            var augment = _library.Find(augmentId);
            if (augment == null || _owned[player].Contains(augment)) return;
            _owned[player].Add(augment);
            augment.OnGranted(_context, player, localOwner);
        }

        /// <summary>Overwrite local charges with the authority's numbers.</summary>
        public void SetCharges(int player, IReadOnlyDictionary<string, int> charges)
        {
            _charges[player].Clear();
            foreach (var pair in charges) _charges[player][pair.Key] = pair.Value;
        }

        public void SetCharge(int player, string augmentId, int chargesLeft) => _charges[player][augmentId] = chargesLeft;

        public bool PassivesOff(int player) => _passivesOff[player];

        public void SetPassivesOff(int player, bool off) => _passivesOff[player] = off;

        /// <summary>Stacks the authority last reported for the player's augment (TURN_START); 0 if none.</summary>
        public int Stacks(int player, string augmentId) => _stacks[player].TryGetValue(augmentId, out int count) ? count : 0;

        /// <summary>Replaces every player's stacks with the authority's list (counts above 0 only).</summary>
        public void SetStacks(IEnumerable<(int player, string augmentId, int count)> stacks)
        {
            foreach (var list in _stacks) list.Clear();
            foreach (var (player, augmentId, count) in stacks)
            {
                if (player >= 0 && player < _stacks.Length) _stacks[player][augmentId] = count;
            }
        }

        internal void SwitchOffOpponentPassives(int user)
        {
            for (int player = 0; player < _passivesOff.Length; player++)
            {
                if (player != user) _passivesOff[player] = true;
            }
            _context.Board.RefreshStats();
        }

        /// <summary>Whether this augment's hooks run for the player now: switched-off passives stay silent.</summary>
        private bool Works(int player, Augment augment) => !_passivesOff[player] || augment is ActiveAugment;

        /// <summary>
        /// The player's augments whose hooks run now, borrowed ones included. A fresh list: a hook may knock a stone
        /// out and start another round of hooks while this one is still being walked.
        /// </summary>
        private List<Augment> Hooks(int player)
        {
            var hooks = new List<Augment>(_owned[player].Count + _borrowedThisTurn.Count);
            foreach (var augment in _owned[player])
            {
                if (Works(player, augment)) hooks.Add(augment);
            }
            foreach (var (borrower, augment) in _borrowedThisTurn)
            {
                if (borrower == player && !hooks.Contains(augment)) hooks.Add(augment);
            }
            return hooks;
        }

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

        internal void FireBeam(Augment augment, Vector2 from, Vector2 to, bool hit)
        {
            augment.ShowBeam(_context, from, to, hit);
            _pendingBeams.Add(new FiredBeam(augment.Id, from, to, hit));
        }

        /// <summary>Beams fired here since the last call, for the next SNAPSHOT.</summary>
        public void TakePendingBeams(List<FiredBeam> into)
        {
            into.AddRange(_pendingBeams);
            _pendingBeams.Clear();
        }

        public bool HasPendingBeams => _pendingBeams.Count > 0;

        /// <summary>A beam the shooter fired, replayed on this watcher's screen.</summary>
        public void HandleBeamSeen(string augmentId, Vector2 from, Vector2 to, bool hit)
        {
            var augment = _library.Find(augmentId);
            if (augment != null) augment.ShowBeam(_context, from, to, hit);
        }

        internal void ReportTriggered(Augment augment, int owner, Vector2 at)
        {
            if (_reportedThisShot.Add((owner, augment.Id))) GameEvents.RaiseAugmentTriggered(augment, owner, at);
        }

        public void BeginShot(Stone shotStone)
        {
            _pendingUses.Clear();
            _reportedThisShot.Clear();
            _hitThisShot.Clear();
            _shotCounters.Clear();
            _context.ShotStone = shotStone;
        }

        public void EndTurn()
        {
            _context.ShotStone = null;
            _reportedThisShot.Clear();
            _hitThisShot.Clear();
            _shotCounters.Clear();
            _usedThisTurn.Clear();
            _borrowedThisTurn.Clear();
            _pendingBeams.Clear();
        }

        /// <summary>Round-limited passives that fired since the shot, for TURN_COMMIT.chargeUses.</summary>
        public IReadOnlyList<ChargeUse> PendingUses => _pendingUses;

        /// <param name="stoneLevel">The stone's 나혼자만 레벨업 level: stats are per stone once levels differ.</param>
        /// <param name="stoneAbsorbs">Stones this stone swallowed (흡수).</param>
        public StoneStats StatsFor(int player, StoneStats baseline, int stoneLevel = 0, int stoneAbsorbs = 0)
        {
            var stats = baseline;
            var context = new StatsContext(AliveStones(player), this, player, stoneLevel, stoneAbsorbs);
            foreach (var augment in _owned[player])
            {
                if (Works(player, augment)) augment.ModifyStats(ref stats, context);
            }
            return stats;
        }

        /// <summary>The first aura any of the player's augments wants right now, or null.</summary>
        public Material AuraFor(int player)
        {
            var context = new StatsContext(AliveStones(player), this, player);
            foreach (var augment in _owned[player])
            {
                if (!Works(player, augment)) continue;
                var aura = augment.AuraFor(context);
                if (aura != null) return aura;
            }
            return null;
        }

        private int AliveStones(int player)
        {
            int count = 0;
            foreach (var stone in _context.Board.Stones)
            {
                if (stone.Owner == player && !stone.IsOut) count++;
            }
            return count;
        }

        public bool TryRescue(Stone stone)
        {
            // Free rescues (rope) before ones that spend a charge (cushion).
            _rescueOrder.Clear();
            _rescueOrder.AddRange(_owned[stone.Owner]);
            _rescueOrder.Sort((a, b) => b.EdgeRescuePriority.CompareTo(a.EdgeRescuePriority));
            foreach (var augment in _rescueOrder)
            {
                if (Works(stone.Owner, augment) && augment.TryRescueFromEdge(_context, stone)) return true;
            }
            return false;
        }

        internal bool HitThisShot(Stone stone) => _hitThisShot.Contains(stone);

        internal bool UsedThisTurn(int owner, Augment augment) => _usedThisTurn.Contains((owner, augment.Id));

        public void HandleRuleTriggered(Augment augment, int owner, bool failed) => augment.OnRuleTriggered(_context, owner, failed);

        /// <summary>A hit this screen saw (simulated or replayed): visual-only hooks.</summary>
        public void HandleHitSeen(in CollisionInfo hit)
        {
            if (hit.A == null || hit.B == null) return;
            foreach (var augment in Hooks(hit.A.Owner)) augment.OnHitSeen(_context, hit.A, hit.B);
            foreach (var augment in Hooks(hit.B.Owner)) augment.OnHitSeen(_context, hit.B, hit.A);
        }

        internal int ShotCounter(Augment augment) => _shotCounters.TryGetValue(augment.Id, out int n) ? n : 0;

        internal void BumpShotCounter(Augment augment) => _shotCounters[augment.Id] = ShotCounter(augment) + 1;

        public void HandleCollision(in CollisionInfo hit)
        {
            if (hit.A == null || hit.B == null) return;
            _hitThisShot.Add(hit.A);
            _hitThisShot.Add(hit.B);
            foreach (var augment in Hooks(hit.A.Owner)) augment.OnOwnStoneHit(_context, hit.A, hit.B, hit);
            foreach (var augment in Hooks(hit.B.Owner)) augment.OnOwnStoneHit(_context, hit.B, hit.A, hit);
        }

        /// <summary>An active used this turn may take the place of the shot (e.g. 에네르기파).</summary>
        public bool TryReplaceShot(int player, Stone shooter, in Shot shot)
        {
            foreach (var augment in Hooks(player))
            {
                if (UsedThisTurn(player, augment) && augment.TryReplaceShot(_context, shooter, shot)) return true;
            }
            return false;
        }

        /// <summary>대화가 된다: an opponent's active acts as the player's for this turn (hooks included).</summary>
        public void ApplyBorrowed(int player, string borrowedId, Stone target, Vector2? point = null)
        {
            var borrowed = _library.Find(borrowedId);
            if (borrowed == null) return;
            _borrowedThisTurn.Add((player, borrowed));
            ApplyActive(player, borrowedId, target, point);
        }

        /// <summary>Which players play on this device; set by the match.</summary>
        public System.Func<int, bool> IsLocalPlayer { get; set; }

        public void ApplyActive(int player, string augmentId, Stone target, Vector2? point = null, Vector2? ghost = null)
        {
            if (!(_library.Find(augmentId) is ActiveAugment active)) return;
            _usedThisTurn.Add((player, augmentId));
            _context.User = player;
            _context.TargetPoint = point;
            _context.GhostPoint = ghost;
            active.Apply(_context, target);
        }
    }
}
