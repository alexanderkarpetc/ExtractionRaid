using System;
using UnityEngine;

namespace View.Audio.Ambience
{
    /// <summary>
    /// Stage 8: sounds the environment makes only in reaction to something real. The player pushing
    /// through a bush, a twig snapping under the player's sprint in the forest, debris after an explosion
    /// or a bullet hit on masonry. Never random, never from bots, never heard by AI.
    /// Tune in Resources/Configs/Audio/ReactiveAmbienceConfig.
    /// </summary>
    [CreateAssetMenu(menuName = "Raid/Audio/Reactive Ambience Config", fileName = "ReactiveAmbienceConfig")]
    public sealed class ReactiveAmbienceConfig : ScriptableObject
    {
        public const string ResourcesPath = "Configs/Audio/ReactiveAmbienceConfig";
        const string R = "Audio/Environment/";

        [Serializable]
        public sealed class Sound
        {
            public AudioClip[] Clips = Array.Empty<AudioClip>();
            [Tooltip("Resources folder used when Clips is empty.")]
            public string ClipFolder;
            [Range(0f, 1f)] public float VolumeMin = 0.4f;
            [Range(0f, 1f)] public float VolumeMax = 0.55f;
            [Range(0.5f, 1.5f)] public float PitchMin = 0.95f;
            [Range(0.5f, 1.5f)] public float PitchMax = 1.05f;
            [Min(1f)] public float MaxDistance = 20f;
            public bool Enabled = true;
        }

        [Range(0f, 1f)] public float Master = 1f;
        public string MixerGroup = "Environment/Reactive";
        [Range(1, 8)] public int MaxVoices = 4;

        [Header("Bush rustle (player only)")]
        [Tooltip("Objects whose name contains any of these are bushes.")]
        public string[] BushNameContains = { "Bush", "Shrub", "Hedge" };
        public string[] BushExcludeNameContains = { "Dead_Branch" };
        [Tooltip("Ground-plane radius of a bush around its pivot.")]
        [Min(0.2f)] public float BushRadius = 1.3f;
        [Tooltip("Below this speed (m/s) the player is standing still: no rustle.")]
        [Min(0f)] public float RustleMinSpeed = 0.8f;
        [Tooltip("Inside a bush, another rustle after this many metres of movement.")]
        [Min(0.2f)] public float RustleEveryMeters = 1.4f;
        [Tooltip("Rustle volume multiplier while sprinting (walking = 1).")]
        [Range(0.5f, 2f)] public float SprintRustleBoost = 1.35f;
        public Sound BushRustle = new()
        {
            ClipFolder = R + "Foliage/Bush", VolumeMin = 0.19f, VolumeMax = 0.26f, MaxDistance = 18f,
        };

        [Header("Tall grass rustle (player only, terrain detail grass)")]
        [Tooltip("Terrain detail layers whose prototype name contains any of these are tall grass.")]
        public string[] GrassPrototypeNameContains = { "Grass" };
        [Tooltip("Detail density at the player's sample that counts as being in grass.")]
        [Min(1)] public int GrassMinDensity = 1;
        [Tooltip("Inside grass, another rustle after this many metres of movement.")]
        [Min(0.2f)] public float GrassRustleEveryMeters = 1.1f;
        public Sound GrassRustle = new()
        {
            ClipFolder = R + "Foliage/Grass", VolumeMin = 0.18f, VolumeMax = 0.25f, MaxDistance = 14f,
        };

        [Header("Branch snap (player sprinting in forest)")]
        [Tooltip("At least this many Tree anchors within ForestRadius make the ground a forest floor.")]
        [Min(1)] public int ForestMinTrees = 3;
        [Min(1f)] public float ForestRadius = 8f;
        [Tooltip("Chance per SnapEveryMeters of sprinting in the forest.")]
        [Range(0f, 1f)] public float SnapChance = 0.12f;
        [Min(0.5f)] public float SnapEveryMeters = 2.5f;
        [Min(0f)] public float SnapCooldownSeconds = 4f;
        public Sound BranchSnap = new()
        {
            ClipFolder = R + "Foliage/BranchSnap", VolumeMin = 0.35f, VolumeMax = 0.5f, MaxDistance = 22f,
        };

        [Header("Debris (explosions and hits on masonry)")]
        [Tooltip("Bullet hits on these audio surfaces may shake loose debris.")]
        public string[] DebrisSurfaces = { "concrete", "brick", "stone", "plaster", "ceramic" };
        [Range(0f, 1f)] public float DebrisHitChance = 0.2f;
        [Min(0f)] public float DebrisHitCooldownSeconds = 1.5f;
        [Tooltip("Hits farther than this from the player are ignored.")]
        [Min(1f)] public float DebrisHitMaxDistance = 30f;
        [Tooltip("Delay after an explosion before debris starts falling.")]
        public Vector2 DebrisExplosionDelay = new(0.25f, 0.6f);
        public Sound Debris = new()
        {
            ClipFolder = R + "RandomEvents/Debris", VolumeMin = 0.35f, VolumeMax = 0.5f, MaxDistance = 30f,
        };

        public static ReactiveAmbienceConfig LoadOrDefault()
        {
            var asset = Resources.Load<ReactiveAmbienceConfig>(ResourcesPath);
            return asset != null ? asset : CreateInstance<ReactiveAmbienceConfig>();
        }
    }
}
