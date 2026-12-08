using UnityEngine;

namespace Alkkagi.Gameplay.Feel
{
    /// <summary>
    /// A glowing streak that follows a stone while it moves, then fades out and removes itself. Visual only; works on
    /// stones moved by snapshots too, since it follows the transform.
    /// </summary>
    public sealed class StoneTrail : MonoBehaviour
    {
        // Below this distance per second the stone counts as stopped, so the trail stops growing.
        private const float StoppedSpeed = 0.05f;
        // The first frames after attaching can read as still (snapshot stones move in steps), so don't stop that early.
        private const float MinSeconds = 0.1f;
        private const float MinVertexDistance = 0.03f;

        private TrailRenderer _trail;
        private Stone _stone;
        private float _maxSeconds;
        private float _age;
        private Vector3 _lastPosition;

        public static void Attach(Stone stone, Material material, Color color, float width, float fadeSeconds, float maxSeconds)
        {
            if (stone == null || stone.IsOut) return;
            var go = new GameObject("Trail");
            go.transform.SetParent(stone.transform, false);
            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = material;
            trail.time = fadeSeconds;
            trail.minVertexDistance = MinVertexDistance;
            trail.widthCurve = AnimationCurve.Linear(0f, width, 1f, 0f);
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
                new[] { new GradientAlphaKey(color.a, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = gradient;
            // Under the stone's own sprite, over the board.
            if (stone.TryGetComponent(out SpriteRenderer sprite)) trail.sortingOrder = sprite.sortingOrder - 1;

            var self = go.AddComponent<StoneTrail>();
            self._trail = trail;
            self._stone = stone;
            self._maxSeconds = maxSeconds;
            self._lastPosition = stone.transform.position;
        }

        private void Update()
        {
            _age += Time.deltaTime;
            Vector3 position = transform.position;
            float speed = Time.deltaTime > 0f ? (position - _lastPosition).magnitude / Time.deltaTime : 0f;
            _lastPosition = position;

            bool done = _age >= _maxSeconds || _stone == null || _stone.IsOut || (_age > MinSeconds && speed < StoppedSpeed);
            if (!done || !_trail.emitting) return;
            // Leave the drawn streak behind to fade on its own, then clean up.
            _trail.emitting = false;
            transform.SetParent(null, true);
            Destroy(gameObject, _trail.time);
        }
    }
}
