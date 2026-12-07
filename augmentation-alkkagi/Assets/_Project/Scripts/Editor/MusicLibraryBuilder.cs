using Alkkagi.Core;
using Alkkagi.Gameplay.Audio;
using UnityEditor;
using UnityEngine;

namespace Alkkagi.Editor
{
    /// <summary>Creates the MusicLibrary asset from the tracks in Audio/BGM (docs/BGM.md). An existing asset is left alone so mix tuning survives.</summary>
    public static class MusicLibraryBuilder
    {
        private const string LibraryPath = "Assets/_Project/Data/Config/MusicLibrary.asset";
        private const string BgmFolder = "Assets/_Project/Audio/BGM/";

        // Starting mix only; tune by ear in the asset. The victory jingle came out about 5 dB quieter than the rest.
        private const float DefaultVolume = 0.6f;
        private const float VictoryVolume = 1f;

        private static readonly (MusicCue cue, string file, float volume)[] Tracks =
        {
            (MusicCue.Title, "title.ogg", DefaultVolume),
            (MusicCue.InGame, "ingame.ogg", DefaultVolume),
            (MusicCue.InGameTense, "ingame_tense.ogg", DefaultVolume),
            (MusicCue.Victory, "victory.ogg", VictoryVolume),
            (MusicCue.Defeat, "defeat.ogg", DefaultVolume),
        };

        [MenuItem("Alkkagi/Build Music Library")]
        public static void BuildMenu() => LoadOrCreate();

        public static MusicLibrary LoadOrCreate()
        {
            var library = AssetDatabase.LoadAssetAtPath<MusicLibrary>(LibraryPath);
            if (library != null) return library;

            library = ScriptableObject.CreateInstance<MusicLibrary>();
            AssetDatabase.CreateAsset(library, LibraryPath);

            var so = new SerializedObject(library);
            var tracks = so.FindProperty("_tracks");
            tracks.arraySize = Tracks.Length;
            for (int i = 0; i < Tracks.Length; i++)
            {
                var (cue, file, volume) = Tracks[i];
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(BgmFolder + file);
                if (clip == null) Debug.LogWarning($"[MusicLibraryBuilder] Missing {BgmFolder}{file}");
                var element = tracks.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("Cue").enumValueIndex = (int)cue;
                element.FindPropertyRelative("Clip").objectReferenceValue = clip;
                element.FindPropertyRelative("Volume").floatValue = volume;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            Debug.Log($"[MusicLibraryBuilder] Created {LibraryPath}.");
            return library;
        }
    }
}
