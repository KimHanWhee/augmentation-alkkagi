using System.Collections;
using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Augments;
using UnityEngine;

namespace Alkkagi.Augments
{
    /// <summary>
    /// 메테오 잼: instead of shooting, one of your stones flies up and slams down on a free spot nearby (the authority
    /// checks the spot). Nothing is touched in the air; on landing a shockwave pushes every stone around, harder the
    /// closer it is, your own too. The landed stone itself stays put.
    /// The shooter's client flies the stone and pushes; the others draw the lift and shadow from AUGMENT_USED and
    /// the bang from the landing beam.
    /// </summary>
    [CreateAssetMenu(menuName = "Alkkagi/Augments/Meteor Jam", fileName = "MeteorJam")]
    public sealed class MeteorJamAugment : ActiveAugment
    {
        [Tooltip("Farthest landing spot from the stone, in stone widths (center to center).")]
        [SerializeField, Min(0.5f)] private float _reachWidths = 6f;
        [Tooltip("Side of the no-landing square in each board corner, world units (as 내가 만든 내 세상이야's zone).")]
        [SerializeField, Min(0f)] private float _cornerZone = 1.2f;
        [Tooltip("Shockwave radius in stone widths, from the landing spot to a stone's center.")]
        [SerializeField, Min(0.1f)] private float _shockRadiusWidths = 5f;
        [Tooltip("Push on a stone right at the landing spot; it falls off linearly to 0 at the shockwave's edge. Shot impulse at full power is 18.")]
        [SerializeField, Min(0f)] private float _shockImpulse = 14f;

        [Header("Look")]
        [Tooltip("Time in the air (seconds).")]
        [SerializeField, Min(0.05f)] private float _flightSeconds = 0.7f;
        [Tooltip("Stone size at the top of the flight (1 = on the ground).")]
        [SerializeField, Min(1f)] private float _liftScale = 1.8f;
        [Tooltip("Shadow on the landing spot: darkest alpha when the stone comes down, and its starting size (fraction of a stone).")]
        [SerializeField, Range(0f, 1f)] private float _shadowAlpha = 0.45f;
        [SerializeField, Range(0.05f, 1f)] private float _shadowStartScale = 0.3f;
        [Tooltip("Shockwave ring: color and time to reach the shockwave's edge.")]
        [SerializeField] private Color _ringColor = new Color(1f, 0.6f, 0.25f, 0.9f);
        [Tooltip("Preview, while picking the spot: how far the shockwave from there would reach.")]
        [SerializeField] private Color _landingAreaColor = new Color(0.95f, 0.22f, 0.18f, 1f);
        [SerializeField, Min(0.01f)] private float _ringSeconds = 0.4f;
        [Tooltip("Camera shake on landing (world units).")]
        [SerializeField, Min(0f)] private float _shakeAmplitude = 0.2f;
        [SerializeField, Min(0f)] private float _shakeSeconds = 0.25f;

        public override bool ReplacesShot => true;
        public override float LaunchReachWidths => _reachWidths;
        public override float LaunchCornerZone => _cornerZone;
        public override float LandingAreaWidths => _shockRadiusWidths;
        public override Color LandingAreaColor => _landingAreaColor;

        public override void Apply(AugmentContext context, Stone target)
        {
            if (target == null || target.IsOut || context.TargetPoint == null) return;
            // Only the client simulating the turn moves stones; watchers follow its snapshots.
            context.Board.Play(Fly(context, target, context.TargetPoint.Value, !target.IsRemote));
        }

        private IEnumerator Fly(AugmentContext context, Stone stone, Vector2 to, bool simulate)
        {
            var board = context.Board;
            Vector2 from = stone.Position;
            if (simulate) stone.SetAirborne(true);
            var shadow = CreateShadow(board, to, stone.GroundSortingOrder - 2);
            float size = stone.Radius * 2f;
            var wait = new WaitForFixedUpdate();
            for (float t = 0f; t < _flightSeconds; t += Time.fixedDeltaTime)
            {
                if (stone == null || stone.IsOut) break;
                float k = t / _flightSeconds;
                // Eases in and out over the ground, with the height on a sine arc.
                if (simulate) stone.FlyTo(Vector2.Lerp(from, to, Mathf.SmoothStep(0f, 1f, k)));
                stone.SetLift(1f + (_liftScale - 1f) * Mathf.Sin(k * Mathf.PI));
                // The shadow gathers as the stone comes down.
                shadow.transform.localScale = Vector3.one * (size * Mathf.Lerp(_shadowStartScale, 1f, k));
                shadow.color = new Color(0f, 0f, 0f, _shadowAlpha * k);
                yield return wait;
            }
            Object.Destroy(shadow.gameObject);
            if (stone == null || stone.IsOut) yield break;
            stone.SetLift(1f);
            if (!simulate) yield break;

            stone.SetAirborne(false);
            stone.Place(to);
            Shockwave(board, stone, to);
            context.FireBeam(this, to, to, true);
            board.BeginSettling();
        }

        private void Shockwave(Board board, Stone landed, Vector2 at)
        {
            float radius = _shockRadiusWidths * board.StoneRadius * 2f;
            foreach (var stone in board.Stones)
            {
                if (stone == landed || stone.IsOut || stone.ResistsPushFrom(landed.Owner)) continue;
                Vector2 away = stone.Position - at;
                float distance = away.magnitude;
                if (distance >= radius || distance < 1e-4f) continue;
                stone.AddImpulse(away / distance * (_shockImpulse * (1f - distance / radius)));
            }
        }

        public override void ShowBeam(AugmentContext context, Vector2 from, Vector2 to, bool hit)
        {
            var board = context.Board;
            float radius = _shockRadiusWidths * board.StoneRadius * 2f;
            board.PlayRing(to, board.StoneRadius * 2f, radius * 2f, _ringSeconds, _ringColor);
            board.Shake(_shakeAmplitude, _shakeSeconds);
        }

        private static SpriteRenderer CreateShadow(Board board, Vector2 at, int sortingOrder)
        {
            var go = new GameObject("MeteorShadow");
            go.transform.SetParent(board.transform, false);
            go.transform.position = at;
            var shadow = go.AddComponent<SpriteRenderer>();
            shadow.sprite = PlaceholderSprites.Circle;
            shadow.color = Color.clear;
            // Under the stones (and their auras), over the board.
            shadow.sortingOrder = sortingOrder;
            return shadow;
        }
    }
}
