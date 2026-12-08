using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Augments;
using Alkkagi.Gameplay.Feel;
using UnityEngine;

namespace Alkkagi.Augments
{
    /// <summary>
    /// 이그나이트 패스: on the shot's first hit on one of the owner's own stones, that stone holds its ground and the
    /// shot stone is sent at the nearest opponent stone, faster than it came in. The rest of the path plays out
    /// normally. Runs on the shooter's screen; watchers see it through the snapshots, and the trail through the beam record it sends.
    /// </summary>
    [CreateAssetMenu(menuName = "Alkkagi/Augments/Ignite Pass", fileName = "IgnitePass")]
    public sealed class IgnitePassAugment : ActiveAugment
    {
        [Tooltip("Speed after the pass, as a multiple of the speed just before the hit.")]
        [SerializeField, Min(0f)] private float _speedMultiplier = 2f;
        [Tooltip("Upper limit on the speed after the pass, in units per second (a full-power shot of a normal stone is about 18).")]
        [SerializeField, Min(0f)] private float _maxSpeed = 27f;

        [Header("Look")]
        [Tooltip("Plain white material the trail is drawn with (tinted below).")]
        [SerializeField] private Material _trailMaterial;
        [Tooltip("Blue afterimage that follows the passed stone.")]
        [SerializeField] private Color _trailColor = new Color(0.45f, 0.8f, 1f, 0.85f);
        [Tooltip("Trail width at the stone, as a multiple of a stone's width; it tapers to nothing behind.")]
        [SerializeField, Min(0.01f)] private float _trailWidthScale = 0.9f;
        [Tooltip("How long each bit of the trail takes to fade.")]
        [SerializeField, Min(0.01f)] private float _trailFadeSeconds = 0.35f;
        [Tooltip("The trail stops growing when the stone stops, or after this long at most.")]
        [SerializeField, Min(0.01f)] private float _trailMaxSeconds = 1.5f;
        [Tooltip("Palm-strike wave on the stone that held its ground.")]
        [SerializeField] private Color _waveColor = new Color(0.3f, 0.6f, 1f, 0.9f);
        [Tooltip("Wave size at the end, as a multiple of a stone's width.")]
        [SerializeField, Min(1f)] private float _waveScale = 2.5f;
        [SerializeField, Min(0.01f)] private float _waveSeconds = 0.3f;

        // Nothing happens at use; the shot's first hit on an own stone is what changes (OnOwnStoneHit).
        public override void Apply(AugmentContext context, Stone target) { }

        public override void OnOwnStoneHit(AugmentContext context, Stone own, Stone other, in CollisionInfo hit)
        {
            // Both stones are the owner's, so this runs twice per hit: only the shot stone's side acts.
            if (own != context.ShotStone || other.Owner != own.Owner) return;
            if (!context.UsedThisTurn(own.Owner, this) || context.ShotCounter(this) > 0) return;
            context.BumpShotCounter(this);

            // The callback comes after the physics step, so the struck stone already took the push and moved one step
            // with it: undo both so it holds exactly where it was hit.
            other.Redirect(other.Position - other.Velocity * Time.fixedDeltaTime, Vector2.zero);

            var target = NearestOpponent(context.Board, own, hit.Point);
            if (target == null) return;
            Vector2 direction = (target.Position - own.Position).normalized;
            float speed = Mathf.Min(hit.RelativeSpeed * _speedMultiplier, _maxSpeed);
            own.IgnoreUntilApart(other);
            own.Redirect(own.Position, direction * speed);
            // Not drawn as a beam: the "beam" only carries which stone passed (from) and which held (to) to every screen.
            context.FireBeam(this, own.Position, other.Position, false);
        }

        public override void ShowBeam(AugmentContext context, Vector2 from, Vector2 to, bool hit)
        {
            var board = context.Board;
            float width = board.StoneRadius * 2f;
            // The held stone sits exactly at "to". The passed one has already moved on from "from" by the time a
            // watcher's snapshot brings this, possibly past the held one, so leave the held one out of that search.
            var held = StoneNear(board, to, null);
            board.PlayRing(to, width, width * _waveScale, _waveSeconds, _waveColor);
            StoneTrail.Attach(StoneNear(board, from, held), _trailMaterial, _trailColor, width * _trailWidthScale,
                _trailFadeSeconds, _trailMaxSeconds);
        }

        private static Stone StoneNear(Board board, Vector2 point, Stone except)
        {
            Stone best = null;
            float bestSqr = float.MaxValue;
            foreach (var stone in board.Stones)
            {
                if (stone.IsOut || stone == except) continue;
                float sqr = (stone.Position - point).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = stone;
                }
            }
            return best;
        }

        private static Stone NearestOpponent(Board board, Stone shooter, Vector2 from)
        {
            Stone best = null;
            float bestSqr = float.MaxValue;
            foreach (var stone in board.Stones)
            {
                if (stone.IsOut || stone.Owner == shooter.Owner) continue;
                float sqr = (stone.Position - from).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = stone;
                }
            }
            return best;
        }
    }
}
