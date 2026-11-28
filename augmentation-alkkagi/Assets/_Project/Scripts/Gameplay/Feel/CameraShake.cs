using UnityEngine;

namespace Alkkagi.Gameplay.Feel
{
    /// <summary>Decaying random offset around the camera's rest position.</summary>
    public sealed class CameraShake : MonoBehaviour
    {
        private Vector3 _restPosition;
        private float _amplitude;
        private float _duration;
        private float _remaining;

        private float CurrentAmplitude => _remaining > 0f ? _amplitude * (_remaining / _duration) : 0f;

        private void Awake()
        {
            _restPosition = transform.localPosition;
        }

        public void Shake(float amplitude, float duration)
        {
            if (duration <= 0f || amplitude <= CurrentAmplitude) return;
            _amplitude = amplitude;
            _duration = duration;
            _remaining = duration;
        }

        private void LateUpdate()
        {
            if (_remaining <= 0f)
            {
                transform.localPosition = _restPosition;
                return;
            }

            // Unscaled so the shake keeps going while hit stop has time frozen.
            _remaining -= Time.unscaledDeltaTime;
            Vector2 offset = Random.insideUnitCircle * CurrentAmplitude;
            transform.localPosition = _restPosition + (Vector3)offset;
        }

        private void OnDisable()
        {
            _remaining = 0f;
            transform.localPosition = _restPosition;
        }
    }
}
