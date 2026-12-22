using System;
using UnityEngine;

namespace View.Audio.Ambience
{
    /// <summary>
    /// Stage 7: occlusion of ambient 3D sources (emitters, random events) and zone reverb.
    /// Occlusion: one ray per active source to the listener; each obstacle hit lowers volume and
    /// low-pass cutoff by its type. Reverb: one AudioReverbZone that follows the listener and
    /// takes the preset of the current acoustic type. Tune in Resources/Configs/Audio/AcousticsConfig.
    /// </summary>
    [CreateAssetMenu(menuName = "Raid/Audio/Acoustics Config", fileName = "AcousticsConfig")]
    public sealed class AcousticsConfig : ScriptableObject
    {
        public const string ResourcesPath = "Configs/Audio/AcousticsConfig";

        [Serializable]
        public sealed class ObstacleType
        {
            public string Id = "Wall";
            [Tooltip("Collider object names containing any of these use this type. Empty = default type.")]
            public string[] NameContains = Array.Empty<string>();
            [Tooltip("Colliders on these layers use this type.")]
            public string[] LayerNames = Array.Empty<string>();
            [Range(0f, 1f)] public float Gain = 0.55f;
            [Min(200f)] public float CutoffHz = 1500f;
        }

        [Serializable]
        public sealed class ReverbSettings
        {
            public AcousticZoneType Type;
            public bool Enabled;
            public AudioReverbPreset Preset = AudioReverbPreset.Room;
            [Tooltip("Added to the preset's Room level, in millibels. Negative = drier.")]
            [Range(-3000, 1000)] public int RoomOffsetMb;
        }

        [Header("Occlusion")]
        public bool OcclusionEnabled = true;
        [Tooltip("Root objects whose 3D AudioSources are occluded.")]
        public string[] SourceRoots = { "[AmbientEmitters]", "[RandomAmbience]", "[ReactiveAmbience]", "[BirdReaction]" };
        [Tooltip("Obstacle layers. Empty = the same mask gunshot occlusion uses.")]
        public string[] ObstacleLayers = Array.Empty<string>();
        [Tooltip("Ray height above the player's feet, for both ends.")]
        [Min(0f)] public float RayHeight = 1.2f;
        [Min(0.02f)] public float UpdateIntervalSeconds = 0.1f;
        [Tooltip("Seconds to move most of the way to a new occlusion value.")]
        [Min(0.01f)] public float SmoothSeconds = 0.2f;
        [Range(1, 4)] public int MaxObstacles = 3;
        [Tooltip("Never quieter than this, however many walls.")]
        [Range(0f, 1f)] public float MinGain = 0.2f;
        [Min(200f)] public float MinCutoffHz = 500f;
        public ObstacleType[] Obstacles = DefaultObstacles();

        [Header("Reverb")]
        public bool ReverbEnabled = true;
        [Min(0f)] public float ReverbCrossfadeSeconds = 1f;
        [Tooltip("Root objects whose sources never get zone reverb: stereo beds already carry their space, music and UI are not in the world.")]
        public string[] ReverbExcludedRoots = { "[Ambience]", "PauseMenuWindow", "SlotMachinePreview(Clone)" };
        public ReverbSettings[] Reverb = DefaultReverb();

        public static ObstacleType[] DefaultObstacles() => new[]
        {
            new ObstacleType { Id = "Foliage", Gain = 0.95f, CutoffHz = 12000f,
                NameContains = new[] { "Tree", "Bush", "Foliage", "Grass", "Hedge" } },
            new ObstacleType { Id = "Thin", Gain = 0.8f, CutoffHz = 5000f,
                NameContains = new[] { "Fence", "Tent", "Tarp", "Window", "Glass", "Curtain", "Plank" } },
            new ObstacleType { Id = "Thick", Gain = 0.4f, CutoffHz = 700f,
                NameContains = new[] { "Bunker", "Concrete", "Rock", "Cliff", "Terrain", "Ground" } },
            new ObstacleType { Id = "Wall", Gain = 0.55f, CutoffHz = 1500f },
        };

        public static ReverbSettings[] DefaultReverb() => new[]
        {
            new ReverbSettings { Type = AcousticZoneType.Outdoor, Enabled = false, Preset = AudioReverbPreset.Off },
            new ReverbSettings { Type = AcousticZoneType.IndoorSmall, Enabled = true, Preset = AudioReverbPreset.Room, RoomOffsetMb = -600 },
            new ReverbSettings { Type = AcousticZoneType.IndoorLarge, Enabled = true, Preset = AudioReverbPreset.Hangar, RoomOffsetMb = -1200 },
            new ReverbSettings { Type = AcousticZoneType.Underground, Enabled = true, Preset = AudioReverbPreset.Stoneroom, RoomOffsetMb = -900 },
        };

        public ReverbSettings ReverbFor(AcousticZoneType type)
        {
            if (Reverb != null)
                foreach (var r in Reverb)
                    if (r != null && r.Type == type) return r;
            return null;
        }

        public static AcousticsConfig LoadOrDefault()
        {
            var asset = Resources.Load<AcousticsConfig>(ResourcesPath);
            return asset != null ? asset : CreateInstance<AcousticsConfig>();
        }
    }
}
