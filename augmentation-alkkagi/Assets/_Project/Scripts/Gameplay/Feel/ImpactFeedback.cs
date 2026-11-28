using Alkkagi.Gameplay.Config;
using UnityEngine;

namespace Alkkagi.Gameplay.Feel
{
    /// <summary>Turns collision events into shake, hit stop, and sound scaled by impact strength.</summary>
    public sealed class ImpactFeedback : MonoBehaviour
    {
        [SerializeField] private GameConfig _gameConfig;
        [SerializeField] private CameraShake _cameraShake;
        [SerializeField] private HitStop _hitStop;
        [SerializeField] private ImpactSound _impactSound;

        private void OnEnable() => GameEvents.OnCollision += HandleCollision;

        private void OnDisable() => GameEvents.OnCollision -= HandleCollision;

        private void HandleCollision(CollisionInfo info)
        {
            var feel = _gameConfig.Feel;
            float intensity = feel.EvaluateIntensity(info.Impulse);
            if (intensity <= 0f) return;

            if (feel.ShakeEnabled) _cameraShake.Shake(feel.ShakeMaxAmplitude * intensity, feel.ShakeDuration);
            if (feel.HitStopEnabled && intensity >= feel.HitStopMinIntensity) _hitStop.Trigger(feel.HitStopMaxDuration * intensity);
            if (feel.SoundEnabled) _impactSound.Play(intensity, feel);
        }
    }
}
