using System.Collections.Generic;
using UnityEngine;
using static SceneBuilder.Editor.ArenaBuilder;
using static SceneBuilder.Editor.SceneKit;

namespace SceneBuilder.Editor
{
    // Environment-only boss arena: an abandoned building site, 39 x 36 m, meant to be dropped into a bigger level.
    // The fight circles a foundation pit that can be shot over but not entered; a concrete slab across it is the shortcut.
    // The unfinished building on the north side is the close-range half. Everything is played on one level.
    internal static partial class ConstructionSiteBuilder
    {
        // f unfinished building, d bare ground, '.' the foundation pit.
        static readonly string[] Map =
        {
            "fffffffffdddd",
            "fffffffffdddd",
            "fffffffffdddd",
            "fffffffffdddd",
            "ddddddddddddd",
            "ddddddddddddd",
            "ddddd....dddd",
            "ddddd....dddd",
            "ddddd....dddd",
            "ddddddddddddd",
            "ddddddddddddd",
            "ddddddddddddd",
        };

        static readonly HashSet<string> NoEdges = new HashSet<string>();

        internal static readonly SceneRecipe Recipe = new SceneRecipe
        {
            Name = "Construction Site",
            Description = "Boss arena: abandoned building site with a foundation pit to circle, an unfinished concrete frame, a tower " +
                          "crane and an excavator. Three ways in. 39 x 36 m, environment only.",
            ScenePath = "Assets/Scenes/Concepts/ConstructionSite_Environment.unity",
            RenderFolder = "LevelDesign/ConstructionSite",
            Build = () => BuildScene(Recipe, Map, NoEdges, NoEdges, 23, Compose),
            Render = () => RenderShots(Recipe),
            Shots = new[]
            {
                new SceneShot("00_overview", 19.5f, 17f, 50f), new SceneShot("01_pit", 21f, 13.5f, 20f),
                new SceneShot("02_building_west", 7f, 29f, 19f), new SceneShot("03_building_east", 20.5f, 29f, 19f),
                new SceneShot("04_crane_yard", 33f, 28f, 19f), new SceneShot("05_excavator", 33f, 11f, 18f),
                new SceneShot("06_south_gate", 10f, 5f, 18f), new SceneShot("07_west_side", 7f, 16f, 18f),
                new SceneShot("08_game_view", 21f, 21f, 14.6f),
            },
        };

        static Material ground, slab, earth, sand, block, wet, cabinBlue;

        static void Compose()
        {
            CreateArenaMaterials();
            CreateSiteMaterials();
            Atmosphere(new Vector3(21f, 0, 21f));
            Daylight();
            GroundAndRoad();
            Perimeter();
            Pit();
            Frame();
            FrameWalls();
            FrameProps();
            Yard();
            CraneYard();
            Surroundings();
            FightSetup();
            Weathering();
            Litter(zone => zone == 'f' ? 0.35 : 0.12);
        }

        static void CreateSiteMaterials()
        {
            const string source = Materials + "Props/Floor/M_Floor_Bunker.mat";
            ground = SurfaceMaterial("Site_Ground", source, "asphalt/T_Asphalt17", new Color(0.86f, 0.68f, 0.5f), 0f);
            slab = SurfaceMaterial("Site_Slab", source, "T_Floor_01_04", new Color(0.86f, 0.86f, 0.86f), -0.2f);
            earth = SurfaceMaterial("Site_Earth", source, "asphalt/T_Asphalt17", new Color(0.52f, 0.37f, 0.25f), 0f);
            sand = SurfaceMaterial("Site_Sand", source, "asphalt/T_Asphalt17", new Color(1f, 0.85f, 0.58f), 0f);
            block = Lit("Site_Block", new Color(0.58f, 0.57f, 0.55f), 0f, 0.1f);
            wet = Lit("Site_Wet", new Color(0.09f, 0.08f, 0.07f, 0.62f), 0f, 0.92f, default, true);
            cabinBlue = Lit("Site_Cabin", new Color(0.26f, 0.42f, 0.5f), 0f, 0.25f);
        }

        // ---------------------------------------------------------------- shell

        static void GroundAndRoad()
        {
            Group("Ground");
            Floor(0f, 0f, 39f, 9f, ground);
            Floor(0f, 9f, 15f, 18f, ground);
            Floor(27f, 9f, 39f, 18f, ground);
            Floor(0f, 18f, 39f, 24f, ground);
            Floor(27f, 24f, 39f, 36f, ground);
            Floor(0f, 24f, 27f, 36f, slab);
            // Edge of the poured floor.
            Box("Slab Edge", 13.5f, -0.1f, 24f, 27f, 0.13f, 0.3f, stone);
            Box("Slab Edge", 27f, -0.1f, 30f, 0.3f, 0.13f, 12f, stone);
        }

        static void Perimeter()
        {
            Group("Fence");
            // Precast panels. Gaps: south gate x 6.5-13, north x 13-19.5, east z 18-24.
            for (int i = 0; i < 6; i++) if (i != 2) P("ER_ConcreteWall_A", 3.25f + i * 6.5f, 36f, 0, 0.65f);
            for (int i = 0; i < 6; i++) if (i != 1) P("ER_ConcreteWall_A", 3.25f + i * 6.5f, 0f, 0, 0.65f);
            for (int i = 0; i < 6; i++) P("ER_ConcreteWall_A", 0f, 3f + i * 6f, 90, 0.6f);
            for (int i = 0; i < 6; i++) if (i != 3) P("ER_ConcreteWall_A", 39f, 3f + i * 6f, 90, 0.6f);
            // The gaps are half closed, so each one reads as a way in and not as a missing wall.
            P("ER_BarrierGate_A", 12f, 1.4f, 90, 0.9f);
            P("ER_WoodenBarricade_A", 18.4f, 35.6f, 4, 1.1f);
            P("ER_ConcreteWallDebris_A", 16.9f, 35.8f, 8, 1.1f);
            P("ER_WoodenBarricade_C", 38.7f, 19.2f, 82, 0.9f);
        }

        static void Pit()
        {
            Group("Foundation Pit");
            const float Deep = -2.6f;
            Ground(15f, 9f, 27f, 18f, Deep, earth);
            Patch(18f, 12.4f, 2.2f, wet, Deep + 0.02f);
            Patch(24.6f, 14.8f, 1.7f, wet, Deep + 0.02f);
            Shoring(15f, 18f, 27f, 18f); Shoring(15f, 9f, 27f, 9f);
            Shoring(15f, 9f, 15f, 18f); Shoring(27f, 9f, 27f, 18f);
            // The kerb leaves the bridge free.
            Kerb(15f, 9f, 15f, 18f); Kerb(27f, 9f, 27f, 18f);
            foreach (float z in new[] { 9f, 18f }) { Kerb(15f, z, 19.5f, z); Kerb(22.5f, z, 27f, z); }
            // Footings with column starters.
            Box("Footing", 17.6f, Deep, 15.8f, 4.4f, 0.6f, 0.7f, stone);
            Box("Footing", 24.6f, Deep, 15.8f, 4f, 0.6f, 0.7f, stone);
            Box("Footing", 24.6f, Deep, 11.6f, 4f, 0.6f, 0.7f, stone);
            Starter(16.4f, 15.8f, Deep + 0.6f); Starter(18.8f, 15.8f, Deep + 0.6f);
            Starter(23.6f, 15.8f, Deep + 0.6f); Starter(25.8f, 15.8f, Deep + 0.6f);
            Starter(23.6f, 11.6f, Deep + 0.6f); Starter(25.8f, 11.6f, Deep + 0.6f);
            P("ER_WoodPlankPile_A", 17f, 13.2f, 70, 0.8f, Deep);
            P("ER_ConcreteBlockPile_B", 25.4f, 13.4f, 20, 0.8f, Deep);
            Ladder(26f, 17.7f, Deep, 3.4f);
            // Slab thrown across as a bridge. The NavMesh agent climbs only 5 cm, so the walkable
            // part is a flat collider level with the ground and the slab itself has none.
            Blocker("Bridge Floor", 21f, -0.1f, 13.5f, 2.6f, 0.2f, 9f);
            var bridge = new MeshSketch();
            foreach (float side in new[] { -0.67f, 0.67f }) bridge.Box(side, -0.26f, 0, 1.3f, 0.28f, 10.2f, stone);
            foreach (float side in new[] { -0.9f, 0.9f }) bridge.Box(side, -0.52f, 0, 0.24f, 0.28f, 8.8f, steel);
            foreach (float side in new[] { -1.28f, 1.28f })
                for (int i = 0; i < 12; i++) bridge.Box(side, 0.02f, -4.4f + i * 0.8f, 0.1f, 0.1f, 0.78f, i % 2 == 0 ? yellowSteel : black);
            bridge.ToObject("Pit Bridge").transform.position = new Vector3(21f, 0f, 13.5f);
            PitBlocker(17.35f, 13.5f, 4.7f, 9.2f);
            PitBlocker(24.65f, 13.5f, 4.7f, 9.2f);
            Guard(14.8f, 8.8f, 14.8f, 18.2f); Guard(27.2f, 8.8f, 27.2f, 18.2f);
            Guard(14.8f, 18.2f, 19.6f, 18.2f); Guard(22.4f, 18.2f, 27.2f, 18.2f);
            Guard(14.8f, 8.8f, 19.6f, 8.8f); Guard(22.4f, 8.8f, 27.2f, 8.8f);
        }

        // ---------------------------------------------------------------- unfinished building

        static void Frame()
        {
            Group("Concrete Frame");
            for (int i = 0; i < 6; i++) Column(1.8f + i * 4.8f, 34.2f, 3f);
            for (int i = 0; i < 6; i++) Column(1.8f + i * 4.8f, 29.4f, i == 3 ? 1.5f : 3f);
            for (int i = 0; i < 6; i++) Column(1.8f + i * 4.8f, 24.6f, i == 2 ? 1.9f : 3f);
            // First floor only got poured along the back, shallow enough to see everyone under it. The middle bay fell down.
            UpperSlab(0.6f, 15.6f);
            UpperSlab(21.6f, 27f);
            P("ER_ConstructionDebrisPile_B", 20f, 32.6f, 30, 1f);
            Assemble("Fallen Slab", 19.1f, 34.3f, 0f, s =>
                s.Box(new Vector3(0, 0.95f, 0), new Vector3(3f, 0.25f, 2.2f), stone, Quaternion.Euler(0, 6f, 34f)));
        }

        static void FrameWalls()
        {
            Group("Block Walls");
            BlockWall(2.1f, 24.6f, 6.3f, 24.6f, 2.1f);
            BlockWall(6.9f, 29.4f, 11.1f, 29.4f, 2.4f);
            BlockWall(11.4f, 29.7f, 11.4f, 31.6f, 2.4f);
            BlockWall(16.5f, 24.6f, 20.7f, 24.6f, 1.2f);
            BlockWall(21f, 26.6f, 21f, 29.1f, 2.4f);
            BlockWall(21.3f, 29.4f, 23.7f, 29.4f, 2.4f);
        }

        static void FrameProps()
        {
            Group("Building Props");
            P("ER_WoodPlankPile_A", 3.2f, 32f, 86, 0.95f);
            P("ER_WoodenPallet_A", 8.6f, 27.9f, 4, 0.9f);
            P("ER_BrickPile_A", 8.6f, 27.9f, 10, 0.8f, 0.27f);
            BlockPallet(14f, 32.4f, 3f);
            P("ER_ConstructionDebrisPile_C", 25f, 32f, 40, 0.8f);
            P("ER_ConcreteBlockPile_A", 22.4f, 28.4f, 20, 1f);
            P("ER_WoodScrapPile_A", 5f, 28.6f, 40, 1.2f);
            P("ER_SandContainer_A", 1.6f, 27.4f, 90, 0.9f);
            P("ER_ToolCabinet_A", 9.4f, 30.2f, 0, 1.2f);
            Mixer(24.6f, 26.6f, -30f);
            // Workers' fire.
            P("ER_MetalDrum_A", 13.6f, 27.4f, 0, 0.9f);
            Point(13.6f, 1.6f, 27.4f, Amber, 7f, 8f);
            P("ER_WorkshopStool_A", 12.6f, 26.6f, 40, 0.7f);
            P("ER_WoodenBox_B", 14.7f, 28.3f, 30, 0.6f);
            Point(5f, 2.5f, 33f, Warm, 4f, 8f);
            Point(24f, 2.5f, 33f, Warm, 4f, 8f);
        }

        // ---------------------------------------------------------------- open yard

        static void Yard()
        {
            Group("Yard");
            // Six solid pieces of cover sit on the ring around the pit; every one can be circled.
            P("ER_FlatbedTruck_A", 4.4f, 15.2f, 86, 0.95f);
            ConcreteRings(10f, 13.8f);
            BlockPallet(9.4f, 20.8f, 4f); BlockPallet(11.2f, 21f, -3f);
            P("ER_ConcreteBlockPile_B", 18.4f, 21.2f, 20, 1f);
            BlockPallet(16.2f, 5.2f, 3f); BlockPallet(16.4f, 3.6f, -4f);
            SlabStack(31.4f, 20.6f, 82f);
            Excavator(33.8f, 11.4f, -68f);
            P("ER_ConcreteBarrier_Damaged_A", 28.6f, 6f, 70, 0.95f);
            P("ER_ConcreteBarrier_Damaged_A", 12.6f, 9.4f, 84, 0.95f);
            // Against the fence.
            Cabin(24f, 1.9f, 0f);
            P("ER_MobileGenerator_A", 28.4f, 1.5f, 0, 1.4f);
            Heap(35.6f, 4f, 2.7f, 1.8f, earth);
            Heap(31.4f, 3.2f, 1.6f, 0.9f, earth);
            P("ER_PipeBundle_A", 2f, 22.2f, 90, 0.9f);
            P("ER_WoodPlankPile_A", 2.2f, 8.4f, 4, 0.9f);
            P("ER_ConstructionDebrisPile_A", 3f, 3.2f, 20, 0.8f);
            P("ER_PipeBundle_B", 37.4f, 16f, 90, 0.9f);
            P("ER_TrafficCone_A", 14f, 7.6f, 0, 1.2f);
            P("ER_TrafficCone_A", 28f, 8.2f, 20, 1.2f);
            P("ER_TrafficCone_A", 7.4f, 1.6f, 40, 1.2f);
            P("ER_FuelDrum_A", 36.6f, 8.6f, 0, 0.95f);
            P("ER_FuelDrum_A", 37.2f, 7.8f, 40, 0.95f);
            Point(24f, 2.8f, 4.6f, Warm, 5f, 8f);
        }

        static void CraneYard()
        {
            Group("Crane Yard");
            Crane(33.6f, 29.4f, -112f);
            Heap(29.4f, 25.6f, 1.6f, 1f, sand);
            RebarBundle(37.2f, 27f, 90f);
            BlockPallet(29f, 34f, 2f); BlockPallet(30.8f, 34.2f, -3f);
            Toilet(37.7f, 34.4f);
            P("ER_WoodenPallet_A", 34.6f, 25.2f, 8, 0.9f);
            P("ER_TrafficCone_A", 31.2f, 27f, 0, 1.2f);
            P("ER_TrafficCone_A", 36f, 31.8f, 0, 1.2f);
            Point(35.6f, 2.8f, 33f, Cool, 4f, 8f);
        }

        // ---------------------------------------------------------------- outside and wear

        static void Surroundings()
        {
            Group("Surroundings");
            Ground(-45f, 36f, 84f, 80f, -0.04f, grass);
            Ground(-45f, -40f, 84f, 0f, -0.04f, grass);
            Ground(-45f, 0f, 0f, 36f, -0.04f, grass);
            Ground(39f, 0f, 84f, 36f, -0.04f, grass);
            var asphalt = Asphalt();
            Ground(-45f, -10f, 84f, -4f, -0.02f, asphalt);
            for (int i = 0; i < 14; i++) Quad("Road Line", -40f + i * 9f, -0.005f, -7f, 3f, 0.16f, whitePaint);
            // Trodden ways through the three gaps.
            Ground(7f, -4f, 12.4f, 0f, -0.015f, ground);
            Ground(13.4f, 36f, 16.6f, 42f, -0.015f, ground);
            Ground(39f, 20f, 46f, 23.6f, -0.015f, ground);
            Warehouse(8f, 51f, 22f, 10f, 5.5f);
            Warehouse(-13f, 18f, 9f, 22f, 5.5f);
            for (int i = 0; i < 4; i++) Tree(26f + i * 7f, 41f + 2f * (i % 2), 0.75f);
            for (int i = 0; i < 4; i++) Tree(44f + 2f * (i % 2), 2f + i * 11f, 0.75f);
            for (int i = 0; i < 4; i++) P("ER_Bush_03", 17f + i * 6f, -1.8f, i * 50, 0.45f);
        }

        // Only for fighting on this map by itself. Delete the group when the site goes into a level.
        static void FightSetup()
        {
            Group("Fight Setup");
            // The ground outside has no colliders: make the road by the south gate walkable and close the edges.
            Blocker("Road Collider", 11f, -0.5f, -5f, 22f, 1f, 10f);
            Blocker("Edge", 0f, 1.5f, -5f, 0.5f, 3f, 10f);
            Blocker("Edge", 22f, 1.5f, -5f, 0.5f, 3f, 10f);
            Blocker("Edge", 11f, 1.5f, -10f, 22f, 3f, 0.5f);
            Blocker("Edge", 39.7f, 1.5f, 21f, 0.5f, 3f, 7f);
            Blocker("Edge", 16.25f, 1.5f, 36.7f, 7.5f, 3f, 0.5f);
            Marker("PlayerSpawn", 9f, -6f);
            Marker("BossSpawn", 23f, 21f);
        }

        static void Weathering()
        {
            Group("Weathering");
            (float x, float z, float size)[] weeds =
            {
                (1.2f, 11.4f, 1.3f), (37.8f, 7.8f, 1.2f), (20f, 1.2f, 1.1f), (37.6f, 30.6f, 1.2f), (28.2f, 30.8f, 1f), (1.2f, 19.6f, 1f),
                (33f, 0.9f, 1.1f), (13.8f, 1.1f, 0.9f), (5f, 1f, 1.1f),
            };
            foreach (var weed in weeds)
            {
                Patch(weed.x, weed.z, weed.size, grass, 0.011f);
                P("ER_Bush_0" + (random.Next(2) == 0 ? "3" : "1_"), weed.x + 0.3f, weed.z + 0.2f, random.Next(360), 0.14f + 0.08f * (float)random.NextDouble());
            }
            // Mud where people and machines went round the pit, cement dust in the building.
            (float x, float z, float size)[] mud =
            {
                (9.6f, 2.4f, 2f), (10.4f, 6.4f, 2.2f), (12.6f, 10.6f, 1.6f), (12.8f, 17f, 1.7f), (15.4f, 20.6f, 1.8f), (23f, 20.6f, 1.9f), (29.2f, 12.6f, 1.8f),
                (29.4f, 17.6f, 1.6f), (21f, 6.8f, 1.8f), (35.6f, 21.2f, 1.9f), (30.6f, 30.4f, 1.6f),
            };
            foreach (var spot in mud) Patch(spot.x, spot.z, spot.size, dirt, 0.01f);
            foreach (var spot in new[] { new Vector2(9f, 26f), new Vector2(17.6f, 30.8f), new Vector2(4.4f, 30.6f), new Vector2(23.6f, 25.6f) })
                Patch(spot.x, spot.y, 1.1f, dirt, 0.01f);
            // Own puddles: the shared puddle material pulls in a texture from an excluded pack.
            Patch(12.4f, 8.2f, 1f, wet, 0.014f);
            Patch(25f, 6.6f, 1.2f, wet, 0.014f);
            Patch(34.6f, 24f, 1.1f, wet, 0.014f);
            Patch(6.8f, 18.4f, 0.9f, wet, 0.014f);
        }
    }
}
