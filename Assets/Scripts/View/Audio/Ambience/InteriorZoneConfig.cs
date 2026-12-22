using System;
using UnityEngine;

namespace View.Audio.Ambience
{
    /// <summary>
    /// Building interiors without touching the scene: at level load, buildings are found by name and a
    /// Generated <see cref="AmbienceZone"/> is created at runtime over each one's footprint. Manual zones
    /// placed in a scene still win. Tune in Resources/Configs/Audio/InteriorZoneConfig.
    /// </summary>
    [CreateAssetMenu(menuName = "Raid/Audio/Interior Zone Config", fileName = "InteriorZoneConfig")]
    public sealed class InteriorZoneConfig : ScriptableObject
    {
        public const string ResourcesPath = "Configs/Audio/InteriorZoneConfig";

        [Serializable]
        public sealed class Rule
        {
            public string Id;
            public AcousticZoneType Type = AcousticZoneType.IndoorSmall;
            [Tooltip("An object whose name contains any of these is a building of this rule.")]
            public string[] NameContains = Array.Empty<string>();
            [Tooltip("Same-origin overlap tie-break: higher wins.")]
            public int Priority;
            [Tooltip("Modular buildings: merge all matching pieces under the same parent into one zone (e.g. floor tiles).")]
            public bool GroupByParent;
            [Tooltip("Footprint inset for this rule; negative uses the global InsetMeters.")]
            public float InsetOverride = -1f;
            [Tooltip("Zone is at least this tall (for flat pieces such as floor tiles).")]
            [Min(0f)] public float MinHeightMeters;
        }

        public bool Enabled = true;

        public Rule[] Rules =
        {
            new()
            {
                Id = "SmallBuildings", Type = AcousticZoneType.IndoorSmall,
                NameContains = new[]
                {
                    "SM_Bld_House_0", "SM_Bld_Shop_Small", "SM_Bld_Shop_Medium", "SM_Bld_Diner_0", "SM_Bld_Motel",
                    "SM_Bld_Commercial_Medium", "SM_Bld_Trailer_0", "SM_Bld_Industrial_Small", "SM_Bld_AutoRepair",
                    "SM_Bld_Junk_Shelter", "ER_FuelStationKiosk", "ER_FuelStationStore", "ER_Townhouse",
                    "SM_Bld_Trailer_Damaged", "SM_Veh_Caravan",
                },
            },
            new()
            {
                Id = "LargeBuildings", Type = AcousticZoneType.IndoorLarge, Priority = 1,
                NameContains = new[] { "SM_Bld_Warehouse", "SM_Bld_Market_" },
            },
            new()
            {
                // The camping bunker is built from floor tiles and wall pieces with no single root:
                // its floor tiles, merged per parent, give the interior footprint exactly.
                // SM_Bld_Bunker_Concrete_Floor is left out: on the map it is an open-air slab in the tower yard.
                Id = "ModularBunker", Type = AcousticZoneType.Underground, Priority = 2,
                NameContains = new[] { "SM_Bld_Bunker_Floor" },
                GroupByParent = true, InsetOverride = 0f, MinHeightMeters = 3.5f,
            },
        };

        [Tooltip("Rooms authored for roof fading (BunkerRoofView zones, e.g. the rock bunker) become zones of this type.")]
        public bool UseRoofViewRooms = true;
        public AcousticZoneType RoofViewRoomType = AcousticZoneType.Underground;
        [Min(0)] public int RoofViewRoomPriority = 3;

        [Tooltip("Never a building: signs, furniture, open or ruined shells.")]
        public string[] ExcludeNameContains =
        {
            "Text", "Booth", "Table", "Seat", "Sign", "Burnt", "Destroyed", "Collapsed", "Sunshade", "Tarp",
        };

        [Tooltip("Child meshes ignored when measuring a footprint (they stick out of the walls).")]
        public string[] IgnoreMeshNameContains =
        {
            "Overgrowth", "Ladder", "Attachments", "Barricade", "Skirt", "Sign", "Text", "Antenna", "Sunshade", "Awning",
        };

        [Tooltip("Shrink the footprint by this much on each side, so porches and wall thickness stay outdoor.")]
        [Min(0f)] public float InsetMeters = 0.6f;
        [Tooltip("Footprints smaller than this on either side are ignored.")]
        [Min(0.5f)] public float MinSideMeters = 2.5f;
        [Tooltip("Footprints larger than this on either side are ignored (a whole level part, not a building).")]
        [Min(5f)] public float MaxSideMeters = 80f;
        [Tooltip("Zone height is capped so upper floors and tall roofs don't matter for a top-down listener.")]
        [Min(1f)] public float MaxHeightMeters = 6f;
        [Tooltip("The zone starts this far below the building's lowest point, so the player's feet are inside.")]
        [Min(0f)] public float FloorPadMeters = 0.5f;
        public bool LogSummary = true;

        public static InteriorZoneConfig LoadOrDefault()
        {
            var asset = Resources.Load<InteriorZoneConfig>(ResourcesPath);
            return asset != null ? asset : CreateInstance<InteriorZoneConfig>();
        }
    }
}
