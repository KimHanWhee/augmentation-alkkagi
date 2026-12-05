using UnityEngine;

namespace Alkkagi.Gameplay
{
    /// <summary>A zone on the board: a faint disc in the owner's color under a slowly turning circle that pops in.</summary>
    public sealed class ZoneMark : MonoBehaviour
    {
        private Transform _ring;
        private float _spin;
        private float _grow;
        private float _age;
        private float _diameter;

        public void Init(Transform ring, float diameter, float spinDegreesPerSecond, float growSeconds)
        {
            _ring = ring;
            _diameter = diameter;
            _spin = spinDegreesPerSecond;
            _grow = growSeconds;
            Apply();
        }

        private void Update()
        {
            _age += Time.deltaTime;
            Apply();
        }

        private void Apply()
        {
            if (_ring != null) _ring.localRotation = Quaternion.Euler(0f, 0f, -_spin * _age);
            transform.localScale = Vector3.one * (_diameter * EaseOutBack(_grow > 0f ? Mathf.Clamp01(_age / _grow) : 1f));
        }

        // Overshoots a little before settling, so the zone "lands" instead of just appearing.
        private static float EaseOutBack(float t)
        {
            const float overshoot = 1.70158f;
            float u = t - 1f;
            return 1f + (overshoot + 1f) * u * u * u + overshoot * u * u;
        }
    }
}
