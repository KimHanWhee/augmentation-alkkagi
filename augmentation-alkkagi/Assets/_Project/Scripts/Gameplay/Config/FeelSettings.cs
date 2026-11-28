using System;
using UnityEngine;

namespace Alkkagi.Gameplay.Config
{
    /// <summary>Impact feedback tuning, embedded in GameConfig. Defaults are starting points only.</summary>
    [Serializable]
    public sealed class FeelSettings
    {
        [Header("Impact strength mapping")]
        [Tooltip("Collision impulse at or below this produces no feedback.")]
        [SerializeField, Min(0f)] private float _impactMinImpulse = 0.3f;
        [Tooltip("Collision impulse that gives full-strength feedback.")]
        [SerializeField, Min(0.01f)] private float _impactMaxImpulse = 6f;

        [Header("Camera shake")]
        [SerializeField] private bool _shakeEnabled = true;
        [Tooltip("Shake offset at full strength, in Unity units.")]
        [SerializeField, Min(0f)] private float _shakeMaxAmplitude = 0.15f;
        [SerializeField, Min(0.01f)] private float _shakeDuration = 0.15f;

        [Header("Hit stop")]
        [SerializeField] private bool _hitStopEnabled = true;
        [Tooltip("Only hits at least this strong (0-1) freeze time.")]
        [SerializeField, Range(0f, 1f)] private float _hitStopMinIntensity = 0.5f;
        [Tooltip("Freeze length at full strength, in real seconds.")]
        [SerializeField, Min(0f)] private float _hitStopMaxDuration = 0.06f;

        [Header("Impact sound")]
        [SerializeField] private bool _soundEnabled = true;
        [SerializeField, Range(0f, 1f)] private float _soundMinVolume = 0.15f;
        [SerializeField, Range(0f, 1f)] private float _soundMaxVolume = 1f;
        [Tooltip("Pitch for the weakest hit.")]
        [SerializeField, Min(0.1f)] private float _soundPitchSoft = 1.15f;
        [Tooltip("Pitch for the strongest hit.")]
        [SerializeField, Min(0.1f)] private float _soundPitchHard = 0.9f;
        [Tooltip("Random pitch variation so repeated hits do not sound identical.")]
        [SerializeField, Min(0f)] private float _soundPitchJitter = 0.04f;

        public bool ShakeEnabled => _shakeEnabled;
        public float ShakeMaxAmplitude => _shakeMaxAmplitude;
        public float ShakeDuration => _shakeDuration;

        public bool HitStopEnabled => _hitStopEnabled;
        public float HitStopMinIntensity => _hitStopMinIntensity;
        public float HitStopMaxDuration => _hitStopMaxDuration;

        public bool SoundEnabled => _soundEnabled;
        public float SoundMinVolume => _soundMinVolume;
        public float SoundMaxVolume => _soundMaxVolume;
        public float SoundPitchSoft => _soundPitchSoft;
        public float SoundPitchHard => _soundPitchHard;
        public float SoundPitchJitter => _soundPitchJitter;

        /// <summary>Maps a collision impulse to 0-1 feedback strength.</summary>
        public float EvaluateIntensity(float impulse)
        {
            if (impulse <= _impactMinImpulse) return 0f;
            return Mathf.InverseLerp(_impactMinImpulse, _impactMaxImpulse, impulse);
        }
    }
}
