using Alkkagi.Core;
using Alkkagi.Gameplay.Settings;
using UnityEngine;

namespace Alkkagi.Gameplay.Audio
{
    /// <summary>
    /// One BGM player for the whole session, kept across scene loads so the title track doesn't restart
    /// on the way into a match. Looping tracks crossfade; a jingle cuts the loop and plays once.
    /// </summary>
    public sealed class MusicPlayer : MonoBehaviour
    {
        private static MusicPlayer _instance;

        private MusicLibrary _library;
        private AudioSource _loopA;
        private AudioSource _loopB;
        private AudioSource _jingle;
        private AudioSource _activeLoop;
        private MusicCue _cue = MusicCue.None;
        private float _trackVolume;

        public static MusicPlayer Ensure(MusicLibrary library)
        {
            if (_instance == null)
            {
                var go = new GameObject(nameof(MusicPlayer));
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<MusicPlayer>();
            }
            if (library != null) _instance._library = library;
            return _instance;
        }

        public void Play(MusicCue cue)
        {
            if (cue == _cue) return;
            _cue = cue;

            if (cue == MusicCue.None || _library == null || !_library.TryGet(cue, out var track))
            {
                _activeLoop = null;
                _jingle.Stop();
                return;
            }

            _trackVolume = track.Volume;
            if (MusicCueRules.Loops(cue))
            {
                _jingle.Stop();
                // The idle source takes the new track; the old one fades out in Update.
                var next = _activeLoop == _loopA ? _loopB : _loopA;
                next.clip = track.Clip;
                next.volume = 0f;
                next.Play();
                _activeLoop = next;
            }
            else
            {
                _activeLoop = null;
                _loopA.Stop();
                _loopB.Stop();
                _jingle.clip = track.Clip;
                _jingle.volume = Volume;
                _jingle.Play();
            }
        }

        private float Volume => _trackVolume * GameSettings.BgmVolume;

        private void Awake()
        {
            _loopA = CreateSource(loop: true);
            _loopB = CreateSource(loop: true);
            _jingle = CreateSource(loop: false);
            GameSettings.Changed += ApplyVolume;
        }

        private void OnDestroy()
        {
            GameSettings.Changed -= ApplyVolume;
            if (_instance == this) _instance = null;
        }

        private AudioSource CreateSource(bool loop)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.loop = loop;
            source.playOnAwake = false;
            return source;
        }

        private void ApplyVolume()
        {
            if (_jingle.isPlaying) _jingle.volume = Volume;
        }

        private void Update()
        {
            // Unscaled: hit-stop slows time, and the music shouldn't stall with it.
            float fade = _library != null ? _library.FadeSeconds : 0f;
            float step = fade > 0f ? Time.unscaledDeltaTime / fade : 1f;
            FadeToward(_loopA, _activeLoop == _loopA ? Volume : 0f, step);
            FadeToward(_loopB, _activeLoop == _loopB ? Volume : 0f, step);
        }

        private static void FadeToward(AudioSource source, float target, float step)
        {
            if (!source.isPlaying) return;
            source.volume = Mathf.MoveTowards(source.volume, target, step);
            if (target <= 0f && source.volume <= 0f) source.Stop();
        }

        // Domain reload may be off in the editor; drop the reference to last session's destroyed player.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetInstance() => _instance = null;
    }
}
