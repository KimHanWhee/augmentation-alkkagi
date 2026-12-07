using System;
using Alkkagi.Core;
using UnityEngine;

namespace Alkkagi.Gameplay.Audio
{
    /// <summary>The BGM tracks and their mix. Per-track volume evens out tracks that came out louder or quieter (docs/BGM.md).</summary>
    [CreateAssetMenu(menuName = "Alkkagi/Music Library", fileName = "MusicLibrary")]
    public sealed class MusicLibrary : ScriptableObject
    {
        [Serializable]
        public struct Track
        {
            public MusicCue Cue;
            public AudioClip Clip;
            [Range(0f, 1f)] public float Volume;
        }

        [SerializeField] private Track[] _tracks = Array.Empty<Track>();
        [Tooltip("Crossfade between looping tracks, in seconds.")]
        [SerializeField, Min(0f)] private float _fadeSeconds = 0.8f;

        public float FadeSeconds => _fadeSeconds;

        public bool TryGet(MusicCue cue, out Track track)
        {
            foreach (var t in _tracks)
            {
                if (t.Cue != cue || t.Clip == null) continue;
                track = t;
                return true;
            }
            track = default;
            return false;
        }
    }
}
