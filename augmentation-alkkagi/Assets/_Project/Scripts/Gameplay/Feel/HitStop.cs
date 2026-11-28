using UnityEngine;

namespace Alkkagi.Gameplay.Feel
{
    /// <summary>Freezes game time for a few real-time milliseconds to make hits feel heavy.</summary>
    public sealed class HitStop : MonoBehaviour
    {
        private bool _active;
        private float _resumeAt;
        private float _savedTimeScale;

        public void Trigger(float duration)
        {
            if (duration <= 0f) return;

            float resumeAt = Time.unscaledTime + duration;
            if (_active)
            {
                // Overlapping hits extend the freeze instead of stacking time scale changes.
                _resumeAt = Mathf.Max(_resumeAt, resumeAt);
                return;
            }

            _active = true;
            _resumeAt = resumeAt;
            _savedTimeScale = Time.timeScale;
            Time.timeScale = 0f;
        }

        private void Update()
        {
            if (_active && Time.unscaledTime >= _resumeAt) Resume();
        }

        private void OnDisable()
        {
            if (_active) Resume();
        }

        private void Resume()
        {
            _active = false;
            Time.timeScale = _savedTimeScale;
        }
    }
}
