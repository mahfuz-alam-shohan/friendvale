using UnityEditor;
using UnityEngine;

namespace Friendvale.EditorTools
{
    /// <summary>Import rules for Art/Sound: short sounds lie ready in memory, so the first one doesn't stutter; long loops stay packed.</summary>
    public sealed class SoundImport : AssetPostprocessor
    {
        const string Folder = "Assets/_Friendvale/Art/Sound/Resources/Sound/";

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var importer = (AudioImporter)assetImporter;
            string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            bool brief = name.StartsWith("step_") || name.StartsWith("door_") || name.StartsWith("tap_");
            // The engine's loops are played at changing speeds and must join without a gap, so they stay plain (ADPCM) as well.
            bool ready = brief || name.StartsWith("engine_") || name == "horn";
            importer.forceToMono = true;
            importer.loadInBackground = !ready;
            importer.ambisonic = false;
            var s = importer.defaultSampleSettings;
            s.loadType = ready ? AudioClipLoadType.DecompressOnLoad : AudioClipLoadType.CompressedInMemory;
            s.compressionFormat = ready ? AudioCompressionFormat.ADPCM : AudioCompressionFormat.Vorbis;
            s.quality = 0.45f;
            s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            s.preloadAudioData = true;
            importer.defaultSampleSettings = s;
        }
    }
}
