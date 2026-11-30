using System;
using System.Collections.Generic;
using System.Numerics;

namespace Alkkagi.Core.Bot
{
    public readonly struct BotDecision
    {
        public int StoneId { get; }
        public Shot Shot { get; }
        /// <summary>Stone the bot meant to hit (before aim error).</summary>
        public int TargetStoneId { get; }

        public BotDecision(int stoneId, Shot shot, int targetStoneId)
        {
            StoneId = stoneId;
            Shot = shot;
            TargetStoneId = targetStoneId;
        }
    }

    /// <summary>
    /// Heuristic shot picker: hit an opponent stone straight on, preferring targets close to the edge
    /// along the shot line, with nothing in the way. No physics prediction.
    /// </summary>
    public sealed class BotBrain
    {
        // How much a longer approach (less accurate in practice) counts against a target, per unit.
        private const float ApproachPenaltyPerUnit = 0.3f;

        private readonly BotProfile _profile;
        private readonly ShotSettings _shotSettings;
        private readonly BoardRules _board;
        private readonly Random _random;
        private readonly List<Candidate> _candidates = new List<Candidate>();

        private struct Candidate
        {
            public StoneData Shooter;
            public StoneData Target;
            public Vector2 Direction;
            public float Approach;
            public float PushToEdge;
            public bool Blocked;
            public float Score;
        }

        public BotBrain(BotProfile profile, ShotSettings shotSettings, BoardRules board, Random random)
        {
            _profile = profile;
            _shotSettings = shotSettings;
            _board = board;
            _random = random ?? throw new ArgumentNullException(nameof(random));
        }

        public BotDecision Decide(IReadOnlyCollection<StoneData> stones, int botPlayer)
        {
            BuildCandidates(stones, botPlayer);
            if (_candidates.Count == 0)
                throw new InvalidOperationException("Bot has no stone to shoot or no opponent stone to aim at.");

            var choice = Choose();
            float power01 = Math.Clamp(_profile.BasePower + _profile.PowerPerUnit * (choice.Approach + choice.PushToEdge), 0f, 1f);

            var direction = Rotate(choice.Direction, RandomRange(-_profile.AimErrorDegrees, _profile.AimErrorDegrees) * (MathF.PI / 180f));
            power01 = Math.Clamp(power01 * (1f + RandomRange(-_profile.PowerError, _profile.PowerError)), 0f, 1f);

            var shot = new Shot(direction, power01, power01 * _shotSettings.MaxImpulse);
            return new BotDecision(choice.Shooter.Id, shot, choice.Target.Id);
        }

        private void BuildCandidates(IReadOnlyCollection<StoneData> stones, int botPlayer)
        {
            _candidates.Clear();
            foreach (var shooter in stones)
            {
                if (shooter.Owner != botPlayer || !shooter.CanBeShot) continue;
                foreach (var target in stones)
                {
                    if (target.Owner == botPlayer) continue;

                    var delta = target.Position - shooter.Position;
                    float approach = delta.Length();
                    if (approach <= 0f) continue;
                    var direction = delta / approach;

                    float push = DistanceToEdge(target.Position, direction);
                    bool blocked = IsBlocked(stones, shooter, target);
                    _candidates.Add(new Candidate
                    {
                        Shooter = shooter,
                        Target = target,
                        Direction = direction,
                        Approach = approach,
                        PushToEdge = push,
                        Blocked = blocked,
                        Score = -push - ApproachPenaltyPerUnit * approach,
                    });
                }
            }
        }

        private Candidate Choose()
        {
            // Clear shots first; only fall back to blocked ones when nothing is open.
            _candidates.Sort((a, b) =>
            {
                if (a.Blocked != b.Blocked) return a.Blocked ? 1 : -1;
                return b.Score.CompareTo(a.Score);
            });

            if (_random.NextDouble() < _profile.TargetSkill) return _candidates[0];

            int open = 0;
            while (open < _candidates.Count && !_candidates[open].Blocked) open++;
            int pool = open > 0 ? open : _candidates.Count;
            return _candidates[_random.Next(pool)];
        }

        /// <summary>Distance a stone at <paramref name="position"/> travels along <paramref name="direction"/> before crossing the edge.</summary>
        private float DistanceToEdge(Vector2 position, Vector2 direction)
        {
            float half = _board.HalfSize;
            float tx = direction.X > 0f ? (half - position.X) / direction.X
                     : direction.X < 0f ? (-half - position.X) / direction.X
                     : float.PositiveInfinity;
            float ty = direction.Y > 0f ? (half - position.Y) / direction.Y
                     : direction.Y < 0f ? (-half - position.Y) / direction.Y
                     : float.PositiveInfinity;
            return MathF.Max(0f, MathF.Min(tx, ty));
        }

        private static bool IsBlocked(IReadOnlyCollection<StoneData> stones, StoneData shooter, StoneData target)
        {
            var from = shooter.Position;
            var to = target.Position;
            foreach (var other in stones)
            {
                if (other.Id == shooter.Id || other.Id == target.Id) continue;
                float clearance = shooter.Radius + other.Radius;
                if (DistanceToSegment(other.Position, from, to) < clearance) return true;
            }
            return false;
        }

        private static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float lengthSq = ab.LengthSquared();
            float t = lengthSq > 0f ? Math.Clamp(Vector2.Dot(point - a, ab) / lengthSq, 0f, 1f) : 0f;
            return Vector2.Distance(point, a + ab * t);
        }

        private static Vector2 Rotate(Vector2 v, float radians)
        {
            float cos = MathF.Cos(radians);
            float sin = MathF.Sin(radians);
            return new Vector2(v.X * cos - v.Y * sin, v.X * sin + v.Y * cos);
        }

        private float RandomRange(float min, float max) => min + (float)_random.NextDouble() * (max - min);
    }
}
