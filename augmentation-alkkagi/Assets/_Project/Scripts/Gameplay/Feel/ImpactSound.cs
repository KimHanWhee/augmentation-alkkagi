using Alkkagi.Gameplay.Config;
using UnityEngine;

namespace Alkkagi.Gameplay.Feel
{
    public sealed class ImpactSound : MonoBehaviour
    {
        [Tooltip("Leave empty to use a generated placeholder click.")]
        [SerializeField] private AudioClip _clip;
        [Tooltip("Simultaneous hits that can play without cutting each other off.")]
        [SerializeField, Min(1)] private int _voices = 4;

        private AudioSource[] _sources;
        private int _next;

        private void Awake()
        {
            if (_clip == null) _clip = PlaceholderAudio.CreateClick();

            _sources = new AudioSource[_voices];
            for (int i = 0; i < _voices; i++)
            {
                var source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.clip = _clip;
                _sources[i] = source;
            }
        }

        /// <param name="masterVolume">Player's SFX volume setting, 0-1.</param>
        public void Play(float intensity, FeelSettings feel, float masterVolume)
        {
            var source = _sources[_next];
            _next = (_next + 1) % _sources.Length;

            source.volume = Mathf.Lerp(feel.SoundMinVolume, feel.SoundMaxVolume, intensity) * masterVolume;
            source.pitch = Mathf.Lerp(feel.SoundPitchSoft, feel.SoundPitchHard, intensity)
                + Random.Range(-feel.SoundPitchJitter, feel.SoundPitchJitter);
            source.Play();
        }
    }
}
