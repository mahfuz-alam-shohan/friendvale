using UnityEditor;
using UnityEngine;

namespace Friendvale.EditorTools
{
    /// <summary>Import rules for Art/Sound: short sounds lie ready in memory, so the first one doesn't stutter; long loops stay packed; music is streamed.</summary>
    public sealed class SoundImport : AssetPostprocessor
    {
        const string Folder = "Assets/_Friendvale/Art/Sound/Resources/Sound/", Music = "Assets/_Friendvale/Art/Sound/Resources/Music/", Say = "Assets/_Friendvale/Art/Sound/Resources/Say/";

        void OnPreprocessAudio()
        {
            var importer = (AudioImporter)assetImporter;
            if (assetPath.StartsWith(Music))
            {
                // Read from the app's file while it plays and opened beside the game: a song takes little memory and stops no picture.
                importer.forceToMono = false;
                importer.loadInBackground = true;
                var m = importer.defaultSampleSettings;
                m.loadType = AudioClipLoadType.Streaming;
                m.compressionFormat = AudioCompressionFormat.Vorbis;
                m.quality = 0.6f;       // about 100 kbit a second
                m.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                m.preloadAudioData = false;
                importer.defaultSampleSettings = m;
                return;
            }
            if (assetPath.StartsWith(Say))
            {
                // What people say: fetched one by one while playing, opened beside the game, never held ready.
                importer.forceToMono = true;
                importer.loadInBackground = true;
                var v = importer.defaultSampleSettings;
                v.loadType = AudioClipLoadType.CompressedInMemory;
                v.compressionFormat = AudioCompressionFormat.Vorbis;
                v.quality = 0.2f;       // about 32 kbit a second for one voice at 24 kHz
                v.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                v.preloadAudioData = true;      // with the clip, so its first word isn't late
                importer.defaultSampleSettings = v;
                return;
            }
            if (!assetPath.StartsWith(Folder)) return;
            string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            bool brief = name.StartsWith("step_") || name.StartsWith("door_") || name.StartsWith("tap_") || name.StartsWith("knock_") || name.StartsWith("crash_") || name.StartsWith("punch_") || name.StartsWith("mayo_");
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
