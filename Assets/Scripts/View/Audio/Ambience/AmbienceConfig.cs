using System;
using UnityEngine;

namespace View.Audio.Ambience
{
    /// <summary>
    /// Every tunable of the environment ambience. Edit the asset at
    /// Resources/Configs/Audio/AmbienceConfig (menu Raid → Audio → Create Ambience Config);
    /// when the asset is missing the built-in defaults below are used.
    /// </summary>
    [CreateAssetMenu(menuName = "Raid/Audio/Ambience Config", fileName = "AmbienceConfig")]
    public sealed class AmbienceConfig : ScriptableObject
    {
        public const string ResourcesPath = "Configs/Audio/AmbienceConfig";

        [Serializable]
        public sealed class Layer
        {
            public string Id;
            [Tooltip("Takes of the same loop. With two or more, the layer alternates between them.")]
            public AudioClip[] Clips = Array.Empty<AudioClip>();
            [Tooltip("Fallback Resources paths, used only when Clips is empty.")]
            public string[] ClipPaths = Array.Empty<string>();
            [Tooltip("Mixer group path under Master, e.g. Environment/Ambience/Wind.")]
            public string MixerGroup = "Environment/Ambience";
            [Tooltip("Outdoor layer: muffled by the low-pass of the current acoustic type when indoors.")]
            public bool Muffled = true;
            [Range(0f, 1f)] public float Outdoor;
            [Range(0f, 1f)] public float IndoorSmall;
            [Range(0f, 1f)] public float IndoorLarge;
            [Range(0f, 1f)] public float Underground;

            public float VolumeFor(AcousticZoneType type) => type switch
            {
                AcousticZoneType.IndoorSmall => IndoorSmall,
                AcousticZoneType.IndoorLarge => IndoorLarge,
                AcousticZoneType.Underground => Underground,
                _ => Outdoor,
            };
        }

        [Serializable]
        public sealed class TypeSettings
        {
            public AcousticZoneType Type;
            [Tooltip("Low-pass cutoff applied to Muffled layers in this space.")]
            [Range(200f, 22000f)] public float MuffleCutoffHz = 22000f;
            [Tooltip("Mixer snapshot to transition to; empty = none.")]
            public string Snapshot;
        }

        [Header("Global")]
        [Range(0f, 1f)] public float Master = 1f;
        [Tooltip("Seconds to move between acoustic types (volumes, filters, snapshots).")]
        [Min(0.05f)] public float ZoneCrossfadeSeconds = 2.5f;
        [Tooltip("Fade in on raid/hideout start and fade out when leaving.")]
        [Min(0.05f)] public float SceneFadeSeconds = 2f;

        [Header("Take alternation")]
        [Min(5f)] public float TakeSwitchMinSeconds = 45f;
        [Min(5f)] public float TakeSwitchMaxSeconds = 90f;
        [Min(0.1f)] public float TakeCrossfadeSeconds = 6f;

        [Header("Zone detection")]
        public AcousticZoneType RaidDefault = AcousticZoneType.Outdoor;
        public AcousticZoneType HideoutDefault = AcousticZoneType.Underground;
        [Tooltip("Fallback when no zone contains the listener: a roof hit on these layers counts as indoors.")]
        public string[] RoofLayers = { "Roof", "Bunker_Ceiling" };
        public AcousticZoneType RoofType = AcousticZoneType.IndoorSmall;
        [Min(0.5f)] public float RoofRayLength = 12f;
        [Tooltip("A new acoustic type must hold this long before the mix switches (edge-of-roof debounce).")]
        [Min(0f)] public float SwitchHoldSeconds = 0.5f;
        [Min(0.02f)] public float ProbeIntervalSeconds = 0.1f;
        [Min(0.5f)] public float ZoneRescanSeconds = 3f;

        [Header("Listener")]
        [Tooltip("Place the AudioListener above the player (at camera height) instead of on the camera.")]
        public bool ListenerFollowsPlayer = true;

        public TypeSettings[] Types =
        {
            new() { Type = AcousticZoneType.Outdoor, MuffleCutoffHz = 22000f, Snapshot = "Outdoor" },
            new() { Type = AcousticZoneType.IndoorSmall, MuffleCutoffHz = 1400f, Snapshot = "IndoorSmall" },
            new() { Type = AcousticZoneType.IndoorLarge, MuffleCutoffHz = 2200f, Snapshot = "IndoorLarge" },
            new() { Type = AcousticZoneType.Underground, MuffleCutoffHz = 500f, Snapshot = "Underground" },
        };

        public Layer[] Layers = DefaultLayers();

        public TypeSettings SettingsFor(AcousticZoneType type)
        {
            if (Types != null)
                foreach (var t in Types)
                    if (t != null && t.Type == type) return t;
            return new TypeSettings { Type = type };
        }

        public static Layer[] DefaultLayers() => new[]
        {
            L("Wind", "Environment/Ambience/Wind", true, .32f, .10f, .10f, 0f,
                "Audio/Environment/Wind/wind_light_loop_a", "Audio/Environment/Wind/wind_light_loop_b"),
            L("Canopy", "Environment/Ambience/Outdoor", true, .26f, .04f, .03f, 0f,
                "Audio/Environment/Foliage/canopy_rustle_loop_a", "Audio/Environment/Foliage/canopy_rustle_loop_b"),
            L("Birds", "Environment/Ambience/Wildlife", true, .24f, .06f, .04f, 0f,
                "Audio/Environment/Wildlife/birds_sparse_loop_a", "Audio/Environment/Wildlife/birds_sparse_loop_b"),
            L("Insects", "Environment/Ambience/Wildlife", true, .16f, .03f, 0f, 0f,
                "Audio/Environment/Ambience/Forest/insects_day_loop_a", "Audio/Environment/Ambience/Forest/insects_day_loop_b"),
            L("IndustrialHum", "Environment/Ambience/Outdoor", true, .06f, .04f, .18f, 0f,
                "Audio/Environment/Ambience/Industrial/industrial_hum_loop_a", "Audio/Environment/Ambience/Industrial/industrial_hum_loop_b"),
            L("HouseTone", "Environment/Ambience/Indoor", false, 0f, .40f, 0f, 0f,
                "Audio/Environment/Ambience/Urban/house_roomtone_loop"),
            L("WarehouseTone", "Environment/Ambience/Indoor", false, 0f, 0f, .40f, 0f,
                "Audio/Environment/Ambience/Industrial/warehouse_roomtone_loop"),
            L("BunkerTone", "Environment/Ambience/Indoor", false, 0f, 0f, 0f, .45f,
                "Audio/Environment/Ambience/Underground/bunker_roomtone_loop"),
        };

        static Layer L(string id, string group, bool muffled, float outdoor, float small, float large, float underground,
            params string[] paths) => new()
        {
            Id = id, MixerGroup = group, Muffled = muffled, ClipPaths = paths,
            Outdoor = outdoor, IndoorSmall = small, IndoorLarge = large, Underground = underground,
        };

        public static AmbienceConfig LoadOrDefault()
        {
            var asset = Resources.Load<AmbienceConfig>(ResourcesPath);
            return asset != null ? asset : CreateInstance<AmbienceConfig>();
        }
    }
}
