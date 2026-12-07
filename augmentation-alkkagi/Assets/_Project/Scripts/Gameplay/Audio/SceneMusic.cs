using Alkkagi.Core;
using UnityEngine;

namespace Alkkagi.Gameplay.Audio
{
    /// <summary>Plays one fixed track while this scene is open (e.g. the title track on the main menu).</summary>
    public sealed class SceneMusic : MonoBehaviour
    {
        [SerializeField] private MusicLibrary _library;
        [SerializeField] private MusicCue _cue = MusicCue.Title;

        private void Start()
        {
            MusicPlayer.Ensure(_library).Play(_cue);
        }
    }
}
