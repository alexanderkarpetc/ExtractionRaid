using System;
using UnityEditor;
using UnityEngine;

namespace Editor.Audio
{
    /// <summary>
    /// Import defaults for Assets/Resources/Audio/Environment. Stereo beds and loops stay stereo
    /// and stream from disk (30 s files, several playing at once). Short one-shots added in later
    /// batches are forced to mono for 3D positioning and decompressed on load. Emitter loops are mono
    /// and stay compressed in memory: several short copies play at once from random start points.
    /// Only applied on first import, so manual overrides in the Inspector are kept.
    /// </summary>
    sealed class EnvironmentAudioImportProcessor : AssetPostprocessor
    {
        const string Root = "Assets/Resources/Audio/Environment/";

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(Root, StringComparison.Ordinal)) return;
            if (!assetImporter.importSettingsMissing) return;

            var importer = (AudioImporter)assetImporter;
            if (assetPath.Contains("/Emitters/", StringComparison.Ordinal))
            {
                importer.forceToMono = true;
                importer.loadInBackground = false;
                var emitter = importer.defaultSampleSettings;
                emitter.compressionFormat = AudioCompressionFormat.Vorbis;
                emitter.quality = 0.7f;
                emitter.loadType = AudioClipLoadType.CompressedInMemory;
                emitter.preloadAudioData = true;
                emitter.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                importer.defaultSampleSettings = emitter;
                return;
            }

            bool loop = assetPath.Contains("_loop", StringComparison.OrdinalIgnoreCase);
            importer.forceToMono = !loop;
            importer.loadInBackground = loop;

            var settings = importer.defaultSampleSettings;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = loop ? 0.6f : 0.8f;
            settings.loadType = loop ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            settings.preloadAudioData = !loop;
            importer.defaultSampleSettings = settings;
        }
    }
}
