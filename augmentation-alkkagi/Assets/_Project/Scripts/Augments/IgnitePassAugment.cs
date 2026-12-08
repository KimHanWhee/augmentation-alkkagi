using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Augments;
using UnityEngine;

namespace Alkkagi.Augments
{
    /// <summary>
    /// 이그나이트 패스: on the shot's first hit on one of the owner's own stones, that stone holds its ground and the
    /// shot stone is sent at the nearest opponent stone, faster than it came in. The rest of the path plays out
    /// normally. Runs on the shooter's screen; watchers see it through the snapshots and the beam it fires.
    /// </summary>
    [CreateAssetMenu(menuName = "Alkkagi/Augments/Ignite Pass", fileName = "IgnitePass")]
    public sealed class IgnitePassAugment : ActiveAugment
    {
        [Tooltip("Speed after the pass, as a multiple of the speed just before the hit.")]
        [SerializeField, Min(0f)] private float _speedMultiplier = 2f;
        [Tooltip("Upper limit on the speed after the pass, in units per second (a full-power shot of a normal stone is about 18).")]
        [SerializeField, Min(0f)] private float _maxSpeed = 27f;

        [Header("Look")]
        [Tooltip("Streak along the new path: glow colour. The ring at the start is the palm-strike wave.")]
        [SerializeField] private Color _streakColor = new Color(0.45f, 0.8f, 1f, 0.85f);
        [SerializeField] private Color _coreColor = new Color(0.85f, 0.97f, 1f, 1f);
        [Tooltip("Streak width as a multiple of a stone's width.")]
        [SerializeField, Min(0.01f)] private float _widthScale = 0.6f;
        [SerializeField, Range(0.05f, 1f)] private float _coreWidthScale = 0.35f;
        [SerializeField, Min(0f)] private float _growSeconds = 0.06f;
        [SerializeField, Min(0.01f)] private float _fadeSeconds = 0.35f;
        [Tooltip("How far the wave at the struck stone grows, as a multiple of the streak width.")]
        [SerializeField, Min(1f)] private float _waveScale = 4f;
        [SerializeField, Min(0.01f)] private float _waveSeconds = 0.3f;
        [SerializeField, Min(0f)] private float _shakeAmplitude = 0.06f;
        [SerializeField, Min(0f)] private float _shakeSeconds = 0.12f;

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
            context.FireBeam(this, own.Position, target.Position, false);
        }

        public override void ShowBeam(AugmentContext context, Vector2 from, Vector2 to, bool hit) =>
            context.Board.PlayBeam(from, to, hit, new BeamLook(context.Board.StoneRadius * 2f * _widthScale,
                _streakColor, _coreColor, _coreWidthScale, _growSeconds, _fadeSeconds, _waveScale, _waveSeconds,
                _shakeAmplitude, _shakeSeconds));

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
