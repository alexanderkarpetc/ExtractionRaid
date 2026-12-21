using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace View.Audio
{
    /// <summary>
    /// Optional routing into Resources/Audio/Mixer/GameMixer (menu Raid → Audio → Build Game Mixer).
    /// Without the asset every lookup returns null and sources play straight to the listener,
    /// exactly as before the mixer existed.
    /// </summary>
    public static class GameAudioMixer
    {
        public const string ResourcesPath = "Audio/Mixer/GameMixer";

        static bool _loaded;
        static AudioMixer _mixer;
        static readonly Dictionary<string, AudioMixerGroup> Groups = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _loaded = false;
            _mixer = null;
            Groups.Clear();
        }

        public static AudioMixer Mixer
        {
            get
            {
                if (!_loaded)
                {
                    _loaded = true;
                    _mixer = Resources.Load<AudioMixer>(ResourcesPath);
                }
                return _mixer;
            }
        }

        /// <summary>Group by path under Master, e.g. "SFX" or "Environment/Ambience/Wind".</summary>
        public static AudioMixerGroup FindGroup(string path)
        {
            if (string.IsNullOrEmpty(path) || Mixer == null) return null;
            if (Groups.TryGetValue(path, out var cached)) return cached;
            var matches = Mixer.FindMatchingGroups("Master/" + path);
            AudioMixerGroup group = null;
            string leaf = path.Substring(path.LastIndexOf('/') + 1);
            foreach (var m in matches)
                if (m.name == leaf) { group = m; break; }
            Groups[path] = group;
            return group;
        }

        public static void TransitionTo(string snapshotName, float seconds)
        {
            if (string.IsNullOrEmpty(snapshotName) || Mixer == null) return;
            var snapshot = Mixer.FindSnapshot(snapshotName);
            if (snapshot != null) snapshot.TransitionTo(seconds);
        }
    }
}
