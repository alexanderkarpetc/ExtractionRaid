using System;
using UnityEngine;

namespace View.Audio.Ambience
{
    /// <summary>
    /// Random one-shot ambience (stage 6). Positional events play only at Ambient Anchors: scene objects
    /// matched by <see cref="AnchorRule"/> (name prefix, component type or layer) plus hand-placed
    /// <see cref="AmbientAnchor"/> markers. Nothing is written into scenes, so re-collecting never
    /// duplicates and manual anchors stay. Tune in Resources/Configs/Audio/RandomAmbienceConfig.
    /// </summary>
    [CreateAssetMenu(menuName = "Raid/Audio/Random Ambience Config", fileName = "RandomAmbienceConfig")]
    public sealed class RandomAmbienceConfig : ScriptableObject
    {
        public const string ResourcesPath = "Configs/Audio/RandomAmbienceConfig";

        [Serializable]
        public sealed class AnchorRule
        {
            public string Category;
            [Tooltip("GameObject names starting with any of these become anchors.")]
            public string[] NamePrefixes = Array.Empty<string>();
            [Tooltip("Objects with a component of this type name become anchors.")]
            public string[] ComponentTypeNames = Array.Empty<string>();
            [Tooltip("Objects on these layers become anchors.")]
            public string[] LayerNames = Array.Empty<string>();
            public string[] ExcludeNameContains = Array.Empty<string>();
            public bool Enabled = true;
        }

        [Serializable]
        public sealed class EventRule
        {
            public string Id;
            public AudioClip[] Clips = Array.Empty<AudioClip>();
            [Tooltip("Resources folder or file paths used when Clips is empty; a folder loads every clip in it.")]
            public string[] ClipPaths = Array.Empty<string>();
            [Tooltip("Empty = non-positional (2D), e.g. a wind gust. Otherwise plays at an anchor of one of these categories.")]
            public string[] AnchorCategories = Array.Empty<string>();
            [Tooltip("Acoustic types where the event may play.")]
            public AcousticZoneType[] AllowedTypes = { AcousticZoneType.Outdoor };
            [Min(0f)] public float MinDistance = 8f;
            [Min(1f)] public float MaxDistance = 35f;
            [Min(1f)] public float IntervalMin = 30f;
            [Min(1f)] public float IntervalMax = 90f;
            [Range(0f, 1f)] public float VolumeMin = 0.25f;
            [Range(0f, 1f)] public float VolumeMax = 0.4f;
            [Range(0.5f, 1.5f)] public float PitchMin = 0.94f;
            [Range(0.5f, 1.5f)] public float PitchMax = 1.06f;
            [Tooltip("Positional falloff: full volume up to this distance from the listener.")]
            [Min(0.1f)] public float AudibleMinDistance = 4f;
            [Tooltip("Silent beyond this distance from the listener.")]
            [Min(1f)] public float AudibleMaxDistance = 55f;
            [Tooltip("Also triggered right after a wind gust with this chance.")]
            [Range(0f, 1f)] public float GustChance;
            [Tooltip("This event fires gusts: others with GustChance follow it.")]
            public bool IsGust;
            public bool Enabled = true;
        }

        [Range(0f, 1f)] public float Master = 1f;
        public string MixerGroup = "Environment/RandomEvents";
        [Range(1, 8)] public int MaxVoices = 4;
        [Tooltip("Followers of a gust start this many seconds after it.")]
        public Vector2 GustFollowDelay = new(0.4f, 2.5f);
        [Tooltip("Delay before the first events after a scene starts.")]
        [Min(0f)] public float StartDelaySeconds = 6f;
        [Tooltip("0 = collect anchors only when a scene loads.")]
        [Min(0f)] public float RecollectSeconds = 0f;

        public AnchorRule[] Anchors = DefaultAnchors();
        public EventRule[] Events = DefaultEvents();

        public static AnchorRule[] DefaultAnchors() => new[]
        {
            A("Tree", "ER_TreeMaple", "ER_TreePine", "SM_Env_Tree_Dead", "ER_Rad_Tree", "SM_Env_Tree_Cluster",
                "SM_Env_Tree_03", "SM_Env_Tree_Large",
                // Level_01 renames its instances.
                "TreeMaple", "Normal_Tree", "Rad_Tree", "OakPine"),
            Skip(A("Metal", "ER_ShippingContainer", "PF_ShippingContainer", "SeaContainer", "ER_SecureCargoContainer",
                "ER_Fence_Section", "SM_Prop_Car_Wrecked", "ER_MetalDrum", "SM_Bld_Pylon",
                "SM_Bld_WaterTower", "SM_Bld_RadioTower", "SM_Bld_IndustrialWalkway", "SM_Prop_Billboard_Roof",
                "ER_FuelStationCanopyRoof", "ER_MetalTrussFrame", "ER_MetalWallPanel"),
                "_Wheel_", "_Broken_Base_"),
            Skip(A("Electric", "ER_PowerTransformer", "PowerTransformer", "ER_PowerPole", "ER_ElectricalCabinet", "SM_Prop_Powerpole", "ER_PowerControlPanel",
                "SM_Prop_Light_Industrial_Wall", "SM_Prop_Wire", "ER_WarningWallLight"),
                "_Line_", "_Lines_"),
            A("Tent", "ER_MilitaryTent", "ER_CampingTent", "SM_Bld_Quarantine_Tent", "SM_Bld_Quarantine_DomeTent",
                "SM_Prop_Tent_Long", "SM_Bld_Tarp", "SM_Bld_Junk_Shelter_03_Tarp", "SM_Bld_Sunshade"),
            A("House", "SM_Bld_House", "SM_Bld_Motel", "SM_Bld_Diner_0", "SM_Bld_Shop", "SM_Bld_Trailer", "SM_Bld_Commercial",
                "SM_Bld_Market", "SM_Bld_Warehouse_Brick", "SM_Bld_AutoRepair", "SM_Bld_Industrial_Small"),
            A("Bunker", "ER_Wall_Bunker", "ER_Wall_Half_Bunker", "SM_Bld_Bunker_Wall", "SM_Bld_Bunker_PillarBlock",
                "ER_PipeBundle", "PipeBundle", "SM_Prop_Pipes"),
        };

        public static EventRule[] DefaultEvents()
        {
            var outdoor = new[] { AcousticZoneType.Outdoor };
            var indoor = new[] { AcousticZoneType.IndoorSmall, AcousticZoneType.IndoorLarge };
            var aboveGround = new[] { AcousticZoneType.Outdoor, AcousticZoneType.IndoorSmall, AcousticZoneType.IndoorLarge };
            var any = new[] { AcousticZoneType.Outdoor, AcousticZoneType.IndoorSmall, AcousticZoneType.IndoorLarge, AcousticZoneType.Underground };
            const string R = "Audio/Environment/";
            return new[]
            {
                E("WindGust", R + "Wind/Gusts", null, outdoor, 0, 0, 25, 60, .22f, .38f, gust: true, pitchMin: .9f, pitchMax: 1.08f),
                E("Songbird", R + "Wildlife/Songbird", new[] { "Tree" }, outdoor, 10, 35, 12, 30, .22f, .36f),
                E("Crow", R + "Wildlife/Crow", new[] { "Tree" }, outdoor, 20, 45, 45, 100, .22f, .32f),
                E("TreeCreak", R + "RandomEvents/Wood/TreeCreak", new[] { "Tree" }, outdoor, 6, 25, 35, 80, .2f, .32f, gustChance: .25f),
                E("MetalCreak", R + "RandomEvents/Metal/MetalCreak", new[] { "Metal" }, outdoor, 12, 40, 45, 100, .2f, .32f),
                E("MetalSheetRattle", R + "RandomEvents/Metal/SheetRattle", new[] { "Metal" }, outdoor, 8, 30, 70, 150, .2f, .3f, gustChance: .35f),
                E("TarpFlap", R + "RandomEvents/Cloth/TarpFlap", new[] { "Tent" }, outdoor, 5, 25, 50, 120, .2f, .3f, gustChance: .4f),
                E("WindowRattle", R + "RandomEvents/Urban/WindowRattle", new[] { "House" }, any, 5, 20, 70, 150, .18f, .28f, gustChance: .3f),
                E("ElectricCrackle", R + "RandomEvents/Electric/Crackle", new[] { "Electric" }, aboveGround, 4, 18, 35, 90, .18f, .28f),
                E("HouseSettle", R + "RandomEvents/Wood/HouseSettle", new[] { "House" }, indoor, 3, 15, 45, 110, .2f, .3f),
                E("DripIndoor", R + "RandomEvents/Water/DripIndoor", new[] { "House" }, indoor, 3, 10, 40, 90, .18f, .26f),
                E("DripConcrete", R + "RandomEvents/Water/DripConcrete", new[] { "Bunker" }, new[] { AcousticZoneType.Underground }, 3, 14, 12, 35, .16f, .26f),
            };
        }

        static AnchorRule A(string category, params string[] prefixes) => new() { Category = category, NamePrefixes = prefixes };

        static AnchorRule Skip(AnchorRule rule, params string[] nameParts)
        {
            rule.ExcludeNameContains = nameParts;
            return rule;
        }

        static EventRule E(string id, string folder, string[] categories, AcousticZoneType[] types, float min, float max,
            float intervalMin, float intervalMax, float volumeMin, float volumeMax,
            float gustChance = 0f, bool gust = false, float pitchMin = .94f, float pitchMax = 1.06f) => new()
        {
            Id = id, ClipPaths = new[] { folder }, AnchorCategories = categories ?? Array.Empty<string>(), AllowedTypes = types,
            MinDistance = min, MaxDistance = Mathf.Max(1f, max), IntervalMin = intervalMin, IntervalMax = intervalMax,
            VolumeMin = volumeMin, VolumeMax = volumeMax, GustChance = gustChance, IsGust = gust,
            PitchMin = pitchMin, PitchMax = pitchMax,
        };

        public static RandomAmbienceConfig LoadOrDefault()
        {
            var asset = Resources.Load<RandomAmbienceConfig>(ResourcesPath);
            return asset != null ? asset : CreateInstance<RandomAmbienceConfig>();
        }
    }
}
