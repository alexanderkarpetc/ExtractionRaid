using System;
using UnityEngine;

namespace View.Audio.Ambience
{
    /// <summary>
    /// Positional ambience loops (campfire, radio, AC unit, vending machine...). Every value is tuned in
    /// Resources/Configs/Audio/AmbientEmitterConfig (Raid > Audio > Create Ambient Emitter Config).
    /// A rule matches scene objects by name prefix or component type, so emitters appear on existing
    /// prefabs without editing scenes; an AmbientEmitter marker places one by hand.
    /// </summary>
    [CreateAssetMenu(menuName = "Raid/Audio/Ambient Emitter Config", fileName = "AmbientEmitterConfig")]
    public sealed class AmbientEmitterConfig : ScriptableObject
    {
        public const string ResourcesPath = "Configs/Audio/AmbientEmitterConfig";

        [Serializable]
        public sealed class Rule
        {
            [Tooltip("Id used by AmbientEmitter markers.")]
            public string Id;
            public AudioClip[] Clips = Array.Empty<AudioClip>();
            [Tooltip("Resources paths used when Clips is empty.")]
            public string[] ClipPaths = Array.Empty<string>();
            [Tooltip("GameObject names starting with any of these get this emitter (\" (1)\" and \"(Clone)\" suffixes are fine).")]
            public string[] NamePrefixes = Array.Empty<string>();
            [Tooltip("Names containing any of these are skipped, e.g. \"Broken\".")]
            public string[] ExcludeNameContains = Array.Empty<string>();
            [Tooltip("Objects with a component of this type name get this emitter.")]
            public string[] ComponentTypeNames = Array.Empty<string>();
            [Range(0f, 1f)] public float Volume = 0.5f;
            [Min(0.1f)] public float MinDistance = 1.5f;
            [Min(1f)] public float MaxDistance = 14f;
            [Range(0.5f, 1.5f)] public float PitchMin = 0.97f;
            [Range(0.5f, 1.5f)] public float PitchMax = 1.03f;
            public bool Enabled = true;
        }

        [Range(0f, 1f)] public float Master = 1f;
        public string MixerGroup = "Environment/Emitters";
        [Tooltip("Emitters audible at once; the nearest win.")]
        [Range(1, 32)] public int MaxVoices = 8;
        [Min(0.05f)] public float SelectIntervalSeconds = 0.2f;
        [Min(0.01f)] public float FadeSeconds = 0.6f;
        [Tooltip("An audible emitter keeps its voice until this factor x MaxDistance, so the edge does not flicker.")]
        [Range(1f, 1.5f)] public float KeepDistanceFactor = 1.1f;
        [Tooltip("0 = scan only when a scene loads.")]
        [Min(0f)] public float RescanSeconds = 0f;
        public AudioRolloffMode Rolloff = AudioRolloffMode.Linear;

        public Rule[] Rules = DefaultRules();

        public Rule Find(string id)
        {
            if (string.IsNullOrEmpty(id) || Rules == null) return null;
            foreach (var r in Rules)
                if (r != null && r.Id == id) return r;
            return null;
        }

        public static Rule[] DefaultRules() => new[]
        {
            R("Campfire", "Audio/Environment/Emitters/campfire_loop", .55f, 1.5f, 14f, new[] { "FX_Fire_01" }),
            R("Radio", "Audio/Environment/Emitters/radio_static_loop", .2f, 1f, 5f, new[] { "ER_PortableRadio_A" }),
            R("AirConditioner", "Audio/Environment/Emitters/ac_compressor_loop", .45f, 1.5f, 13f, new[] { "ER_AirConditioner_Outdoor_A" }),
            R("Vending", "Audio/Environment/Emitters/vending_hum_loop", .35f, 1f, 8f,
                new[] { "ER_VendingMachine_A", "ER_DrinkVendingMachine_A" }, "Broken"),
            // No fitting prefab yet: placed with AmbientEmitter markers only.
            R("Fluorescent", "Audio/Environment/Emitters/fluorescent_hum_loop", .25f, .8f, 6f, Array.Empty<string>()),
            R("PipeWater", "Audio/Environment/Emitters/pipe_water_loop", .3f, 1f, 8f, Array.Empty<string>()),
        };

        static Rule R(string id, string path, float volume, float min, float max, string[] prefixes, params string[] exclude) => new()
        {
            Id = id, ClipPaths = new[] { path }, NamePrefixes = prefixes, ExcludeNameContains = exclude,
            Volume = volume, MinDistance = min, MaxDistance = max,
        };

        public static AmbientEmitterConfig LoadOrDefault()
        {
            var asset = Resources.Load<AmbientEmitterConfig>(ResourcesPath);
            return asset != null ? asset : CreateInstance<AmbientEmitterConfig>();
        }
    }
}
