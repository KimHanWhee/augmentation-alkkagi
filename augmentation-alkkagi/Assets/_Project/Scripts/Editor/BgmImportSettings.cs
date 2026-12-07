using UnityEditor;
using UnityEngine;

namespace Alkkagi.Editor
{
    /// <summary>
    /// BGM tracks are long, so they stream instead of being decoded into memory up front.
    /// Applied on import so a fresh clone or a re-import keeps the setting without hand-editing .meta files.
    /// </summary>
    public sealed class BgmImportSettings : AssetPostprocessor
    {
        private const string BgmFolder = "Assets/_Project/Audio/BGM/";

        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(BgmFolder)) return;

            var importer = (AudioImporter)assetImporter;
            var settings = importer.defaultSampleSettings;
            if (settings.loadType == AudioClipLoadType.Streaming) return;

            settings.loadType = AudioClipLoadType.Streaming;
            importer.defaultSampleSettings = settings;
        }
    }
}
