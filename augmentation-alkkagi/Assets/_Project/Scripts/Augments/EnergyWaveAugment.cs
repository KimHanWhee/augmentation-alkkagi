using Alkkagi.Core;
using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Augments;
using UnityEngine;

namespace Alkkagi.Augments
{
    /// <summary>
    /// 에네르기파: after using it, the shot fires a shockwave along the aim instead of moving the stone.
    /// The first stone in its path (as wide as the shooter) is pushed hard; the shooter stays where it is.
    /// </summary>
    [CreateAssetMenu(menuName = "Alkkagi/Augments/Energy Wave", fileName = "EnergyWave")]
    public sealed class EnergyWaveAugment : ActiveAugment
    {
        [Tooltip("Push on the stone hit, as a multiple of the shot's impulse at the same power.")]
        [SerializeField, Min(0f)] private float _impulseMultiplier = 2f;
        [Header("Look")]
        [Tooltip("Outer glow.")]
        [SerializeField] private Color _beamColor = new Color(0.45f, 0.85f, 1f, 0.9f);
        [Tooltip("Bright centre line.")]
        [SerializeField] private Color _coreColor = new Color(1f, 1f, 1f, 1f);
        [Tooltip("Beam width as a multiple of the stone's diameter.")]
        [SerializeField, Min(0.01f)] private float _beamWidthScale = 1f;
        [Tooltip("Core width as a fraction of the beam width.")]
        [SerializeField, Range(0.05f, 1f)] private float _coreWidthScale = 0.4f;
        [Tooltip("Time for the beam tip to reach the end.")]
        [SerializeField, Min(0f)] private float _growSeconds = 0.08f;
        [Tooltip("Time for the beam to thin and fade once it has reached the end.")]
        [SerializeField, Min(0.01f)] private float _beamSeconds = 0.4f;
        [Tooltip("How far the muzzle and impact rings grow, as a multiple of the beam width.")]
        [SerializeField, Min(1f)] private float _burstScale = 2.5f;
        [SerializeField, Min(0.01f)] private float _burstSeconds = 0.35f;
        [Tooltip("Camera shake on a hit (world units).")]
        [SerializeField, Min(0f)] private float _shakeAmplitude = 0.12f;
        [SerializeField, Min(0f)] private float _shakeSeconds = 0.18f;

        public override bool ReplacesShot => true;

        // Nothing happens at use; the next shot is what changes (TryReplaceShot).
        public override void Apply(AugmentContext context, Stone target) { }

        public override bool TryReplaceShot(AugmentContext context, Stone shooter, in Shot shot)
        {
            Vector2 direction = shot.Direction.ToUnity();
            var victim = FirstInPath(context.Board, shooter, direction, out float distance);
            if (victim != null && !victim.ResistsPushFrom(shooter.Owner)) victim.AddImpulse(direction * (shot.Impulse * _impulseMultiplier));

            // Without a hit, the beam runs off the board.
            float reach = victim != null ? distance : context.Board.HalfSize * 2f * Mathf.Sqrt(2f);
            context.FireBeam(this, shooter.Position, shooter.Position + direction * reach, victim != null);
            return true;
        }

        public override void ShowBeam(AugmentContext context, Vector2 from, Vector2 to, bool hit) =>
            context.Board.PlayBeam(from, to, hit, new BeamLook(context.Board.StoneRadius * 2f * _beamWidthScale,
                _beamColor, _coreColor, _coreWidthScale, _growSeconds, _beamSeconds, _burstScale, _burstSeconds,
                _shakeAmplitude, _shakeSeconds));

        /// <summary>The nearest live stone the beam (as wide as the shooter) touches, and how far along it is.</summary>
        private static Stone FirstInPath(Board board, Stone shooter, Vector2 direction, out float distance)
        {
            Stone best = null;
            distance = float.MaxValue;
            foreach (var stone in board.Stones)
            {
                if (stone == shooter || stone.IsOut) continue;
                Vector2 offset = stone.Position - shooter.Position;
                float along = Vector2.Dot(offset, direction);
                if (along <= 0f || along >= distance) continue;
                float across = Mathf.Abs(offset.x * direction.y - offset.y * direction.x);
                if (across > shooter.Radius + stone.Radius) continue;
                best = stone;
                distance = along;
            }
            return best;
        }
    }
}
