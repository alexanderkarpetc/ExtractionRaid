using System.Collections.Generic;
using UnityEngine;
using static SceneBuilder.Editor.SceneKit;

namespace SceneBuilder.Editor
{
    // Environment-only look-dev level: a walled factory yard for team fights with three capture points.
    // Bases sit in opposite corners. Exits and points match under a half turn around (45, 33), so both teams walk
    // equal distances while every zone looks different. Everything is played on one level.
    internal static partial class ArenaBuilder
    {
        // b blue base, r red base, k container yard (point A), w workshop (B), p pump yard, u pump station (C), n lanes.
        // '.' has no floor: outside the fence, or the canal that splits off the pump yard.
        static readonly string[] Map =
        {
            "bbbbbbbbnnnn......nnn.pppppppp",
            "bbbbbbbbnnnn......nnn.pppppppp",
            "bbbbbbbbnnnnnnnnnnnnn.pppppppp",
            "bbbbbbbbnnnnnnnnnnnnn.pppppppp",
            "bbbbbbbbnnnnnnnnnnnnn.pppppppp",
            "kkkkkkkkknnnnnnnnnnnn.pppppppp",
            "kkkkkkkkknnnnnnnnnnnn.ppuuuupp",
            "kkkkkkkkknnnnnnnnnnnn.ppuuuupp",
            "kkkkkkkkknnwwwwwwwwnn.ppuuuupp",
            "kkkkkkkkknnwwwwwwwwnn.ppuuuupp",
            "kkkkkkkkknnwwwwwwwwnn.pppppppp",
            "kkkkkkkkknnwwwwwwwwnn.pppppppp",
            "kkkkkkkkknnwwwwwwwwnn.........",
            "kkkkkkkkknnwwwwwwwwnnnnnnnnnnn",
            "kkkkkkkkkknnnnnnnnnnnnnnnnnnnn",
            "kkkkkkkkkknnnnnnnnnnnnnnnnnnnn",
            "kkkkkkkkkknnnnnnnnnnnnnnnnnnnn",
            "kkkkkkkkkknnnnnnnnnnnnrrrrrrrr",
            "kkkkkkkkkknnnnnnnnnnnnrrrrrrrr",
            "....kkkkkknnnnnnnnnnnnrrrrrrrr",
            "....kkkkkknnnnnnnnnnnnrrrrrrrr",
            "....kkkkkknnnnnnnnnnnnrrrrrrrr",
        };

        static readonly HashSet<string> NoEdges = new HashSet<string>();

        internal static readonly SceneRecipe Recipe = new SceneRecipe
        {
            Name = "Factory Arena",
            Description = "Walled factory yard for team fights: two bases in opposite corners and three points - container maze, ruined " +
                          "workshop and pump station behind a canal. 90 x 66 m, environment only.",
            ScenePath = "Assets/Scenes/Concepts/FactoryArena_Environment.unity",
            RenderFolder = "LevelDesign/FactoryArena",
            Build = () => BuildScene(Recipe, Map, NoEdges, NoEdges, 67, Compose),
            Render = () => RenderShots(Recipe),
            Shots = new[]
            {
                new SceneShot("00_overview", 45f, 31f, 86f), new SceneShot("01_blue_base", 13f, 56f, 24f),
                new SceneShot("02_red_base", 77f, 9f, 24f), new SceneShot("03_containers_north", 14f, 38f, 25f),
                new SceneShot("04_point_a", 14f, 23f, 24f), new SceneShot("05_containers_south", 18f, 10f, 23f),
                new SceneShot("06_workshop", 45f, 32f, 27f), new SceneShot("07_point_b", 40.5f, 29.5f, 15f),
                new SceneShot("08_north_lane", 44f, 50f, 27f), new SceneShot("09_south_lane", 47f, 13f, 27f),
                new SceneShot("10_canal", 66f, 33f, 24f), new SceneShot("11_point_c", 78f, 41.5f, 20f),
                new SceneShot("12_tanks", 78f, 56f, 22f), new SceneShot("13_red_approach", 77f, 21f, 21f),
                new SceneShot("14_game_view", 31f, 33f, 14.6f),
            },
        };

        // Shared with ConstructionSiteBuilder, like the internal helpers below.
        internal static Material brick, mossyBrick, stone, steel, rust, darkRust, roofing, timber, bluePaint, redPaint, whitePaint, worn, grass, dirt,
            water, blueSteel, redSteel, yellowSteel;

        static void Compose()
        {
            CreateArenaMaterials();
            Atmosphere(new Vector3(31f, 0, 33f));
            Daylight();
            Floors(FloorKey);
            Perimeter();
            Surroundings();
            Canal();
            BlueBase();
            RedBase();
            ContainersNorth();
            ContainersSouth();
            WorkshopWalls();
            WorkshopHall();
            WorkshopRooms();
            NorthLane();
            SouthLane();
            SideLanes();
            PumpStation();
            PumpYard();
            RedApproach();
            Weathering();
            Litter(zone => zone == 'w' || zone == 'u' ? 0.4 : 0.15);
        }

        internal static void Daylight()
        {
            // Atmosphere() lights underground levels; the arena sits under a warm late sun.
            RenderSettings.ambientLight = new Color(0.5f, 0.52f, 0.58f);
            var sun = group.GetComponentInChildren<Light>();
            sun.name = "Sun";
            sun.transform.rotation = Quaternion.Euler(44f, -44f, 0f);
            sun.color = new Color(1f, 0.87f, 0.68f);
            sun.intensity = 1.8f;
        }

        static string FloorKey(char zone)
        {
            switch (zone)
            {
                case 'b': case 'r': return "asphalt/T_Asphalt14|6";
                case 'k': return "asphalt/T_Asphalt17|9";
                case 'p': return "asphalt/T_Asphalt10|9";
                case 'w': return "asphalt/T_Asphalt08|6";
                case 'u': return "T_Floor_05|3";
                default: return "T_Floor_01_04|6";
            }
        }

        // ---------------------------------------------------------------- shell

        static void Perimeter()
        {
            Group("Fence");
            Fence(0f, 66f, 36f, 66f, "");
            Fence(36f, 66f, 36f, 60f, "");
            Fence(36f, 60f, 54f, 60f, "gate 6 12");
            Fence(54f, 60f, 54f, 66f, "");
            Fence(54f, 66f, 90f, 66f, "");
            Fence(90f, 66f, 90f, 0f, "");
            Fence(12f, 0f, 90f, 0f, "gate 29 35");
            Fence(12f, 9f, 12f, 0f, "");
            Fence(0f, 9f, 12f, 9f, "");
            Fence(0f, 66f, 0f, 9f, "");
        }

        internal static Material Asphalt() =>
            SurfaceMaterial("Floor_asphalt_T_Asphalt14", Materials + "Props/Floor/M_Floor_Bunker.mat", "asphalt/T_Asphalt14", Color.white, -0.1f);

        static void Surroundings()
        {
            Group("Surroundings");
            var asphalt = Asphalt();
            // Strips around the fence leave the canal open.
            Ground(-50f, 66f, 140f, 110f, -0.04f, grass);
            Ground(-50f, -44f, 140f, 0f, -0.04f, grass);
            Ground(-50f, 0f, 0f, 66f, -0.04f, grass);
            Ground(90f, 0f, 140f, 66f, -0.04f, grass);
            Ground(0f, 0f, 12f, 9f, -0.04f, grass);
            Ground(36f, 60f, 54f, 66f, -0.04f, grass);
            Ground(-50f, 69f, 140f, 75f, -0.02f, asphalt);
            Ground(-50f, -9f, 140f, -3f, -0.02f, asphalt);
            Ground(42f, 60f, 48f, 69f, -0.015f, asphalt);
            Ground(41f, -3f, 47f, 0f, -0.015f, asphalt);
            for (int i = 0; i < 16; i++) Quad("Road Line", -22f + i * 9f, -0.005f, 72f, 3f, 0.16f, whitePaint);
            for (int i = 0; i < 16; i++) Quad("Road Line", -22f + i * 9f, -0.005f, -6f, 3f, 0.16f, whitePaint);

            Warehouse(16f, 82f, 26f, 11f, 6.5f);
            Warehouse(66f, 83f, 32f, 12f, 5.5f);
            Warehouse(-10f, 47f, 10f, 24f, 5.5f);
            Warehouse(101f, 24f, 12f, 26f, 5.5f);
            Tank(43f, 81f, 7f, 7f);
            Tank(99f, 55f, 7f, 5f);
            for (int i = 0; i < 4; i++) Tree(-8f - 3f * (i % 2), 4f + i * 9f, 0.75f);
            for (int i = 0; i < 4; i++) Tree(97f + 3f * (i % 2), 66f + i * 6f, 0.75f);
            for (int i = 0; i < 5; i++) Tree(-4f + i * 23f, 91f, 0.8f);
            Tree(5f, 4f, 0.6f);
            for (int i = 0; i < 8; i++) P("ER_Bush_03", 14f + i * 10.4f, -2f, i * 50, 0.45f);
            P("ER_Sedan_B_02", 22f, 70.6f, 2, 0.82f);
            P("ER_DeliveryVan_A", 62f, 73.2f, 180, 0.85f);
            for (int i = 0; i < 5; i++) P("ER_StreetLamp_A", 4f + i * 21f, 68.4f, 0, 1.2f);
        }

        static void Canal()
        {
            Group("Canal");
            Quad("Water", 64.5f, -0.8f, 46.5f, 3f, 39f, water);
            Quad("Water", 78f, -0.8f, 28.5f, 24f, 3f, water);
            Coping(63f, 27f, 63f, 66f);
            Coping(66f, 30f, 66f, 66f);
            Coping(63f, 27f, 90f, 27f);
            Coping(66f, 30f, 90f, 30f);
            // Railings stop at the bridges.
            Railing(63f, 27.2f, 63f, 35.9f); Railing(63f, 39.1f, 63f, 53.9f); Railing(63f, 57.1f, 63f, 65.6f);
            Railing(66f, 30.2f, 66f, 35.9f); Railing(66f, 39.1f, 66f, 53.9f); Railing(66f, 57.1f, 66f, 65.6f);
            Railing(63.2f, 27f, 70.9f, 27f); Railing(74.1f, 27f, 80.9f, 27f); Railing(84.1f, 27f, 89.6f, 27f);
            Railing(66.2f, 30f, 70.9f, 30f); Railing(74.1f, 30f, 80.9f, 30f); Railing(84.1f, 30f, 89.6f, 30f);
            CanalBlocker(64.5f, 31.5f, 3f, 8.8f); CanalBlocker(64.5f, 46.5f, 3f, 14.8f); CanalBlocker(64.5f, 61.5f, 3f, 8.8f);
            CanalBlocker(68.4f, 28.5f, 5f, 3f); CanalBlocker(77.5f, 28.5f, 6.8f, 3f); CanalBlocker(87f, 28.5f, 5.8f, 3f);
            Bridge(64.5f, 37.5f, 0f);
            Bridge(64.5f, 55.5f, 0f);
            Bridge(72.5f, 28.5f, 90f);
            Bridge(82.5f, 28.5f, 90f);
            Sluice(64.5f, 47.4f, 0f);
            Sluice(64.5f, 33f, 0f);
            Sluice(77.6f, 28.5f, 90f);
            // Outlets under the fence.
            Box("Outlet", 64.5f, -1.5f, 65.7f, 2.5f, 1.5f, 0.3f, black);
            Box("Outlet", 89.7f, -1.5f, 28.5f, 0.3f, 1.5f, 2.5f, black);
            P("ER_CarTire_Damaged_A", 64.6f, 43f, 20, 0.4f, -0.95f);
            P("ER_MetalDrum_B", 78.4f, 28.6f, 60, 0.9f, -1.3f);
            P("ER_WoodenPallet_A", 64.6f, 61f, 20, 0.7f, -0.9f);
        }

        // ---------------------------------------------------------------- bases

        static void BlueBase()
        {
            Group("Blue Base");
            Wall(0f, 50f, 24f, 50f, 2.4f, "door 6.5 9.5; door 18 21");
            Wall(24f, 50f, 24f, 66f, 2.4f, "door 5.5 9");
            PaintArea(11f, 56f, 17f, 8f, bluePaint);
            for (int i = 0; i < 5; i++) Quad("Bay Line", 4f + i * 3.6f, 0.016f, 57f, 0.12f, 5.4f, whitePaint);
            Quad("Bay Line", 11.2f, 0.016f, 54.3f, 14.5f, 0.12f, whitePaint);
            Shed(9.5f, 63.8f, 16f, 3.8f, 0f);
            P("ER_DeliveryVan_A", 3.9f, 62.4f, 90, 0.85f);
            P("ER_Sedan_B", 7.6f, 62.4f, 88, 0.85f);
            P("ER_WoodenBox_E", 13f, 64f, 8, 0.85f);
            P("ER_WoodenBox_B", 15.8f, 64.2f, 6, 0.85f);
            Container("Blue", 20.8f, 64.1f, 0, 0f);
            Banner(12f, 49.8f, 180f, blueSteel);
            Banner(3f, 49.8f, 180f, blueSteel);
            Banner(24.2f, 62.5f, 90f, blueSteel);
            P("ER_SandbagBarricade_A", 20.6f, 54.2f, 70, 0.95f);
            P("ER_SandbagBarricade_A", 4f, 52.6f, 10, 0.95f);
            P("ER_WeaponWorkbench_A", 23f, 60.6f, -90, 1.3f);
            P("ER_MCrate02", 13.6f, 51.4f, 4, 1f);
            P("ER_MCrate05", 15.4f, 51.3f, 20, 1f);
            P("ER_MobileGenerator_A", 1.6f, 58f, 90, 1.3f);
            P("ER_FuelDrum_A", 1.4f, 56f, 0, 1f);
            Point(8f, 2.6f, 60.4f, Cold, 5f, 8f);
            Point(15f, 2.6f, 60.4f, Warm, 5f, 8f);
            WallLight(6.1f, 49.75f, 180f); WallLight(21.4f, 49.75f, 180f);
        }

        static void RedBase()
        {
            Group("Red Base");
            Wall(66f, 16f, 90f, 16f, 2.4f, "door 3 6; door 14.5 17.5");
            Wall(66f, 0f, 66f, 16f, 2.4f, "door 7 10.5");
            PaintArea(76f, 8f, 15f, 10f, redPaint);
            for (int i = 0; i < 4; i++) Quad("Bay Line", 80f, 0.016f, 2.2f + i * 3.9f, 8f, 0.12f, whitePaint);
            Quad("Bay Line", 76f, 0.016f, 8f, 0.12f, 11.8f, whitePaint);
            Shed(88f, 7.6f, 14f, 3.6f, 90f);
            P("ER_FlatbedTruck_A", 82.8f, 4.1f, 180, 0.9f);
            P("ER_FlatbedTruck_A", 83f, 9.4f, 178, 0.9f);
            P("ER_WoodenBox_E", 88f, 13f, 12, 0.85f);
            P("ER_ToolCabinet_A", 88.6f, 1.6f, -90, 1.2f);
            Banner(78f, 15.8f, 180f, redSteel);
            Banner(88f, 15.8f, 180f, redSteel);
            Banner(65.8f, 3.5f, -90f, redSteel);
            P("ER_SandbagBarricade_A", 69.4f, 11.8f, 70, 0.95f);
            P("ER_SandbagBarricade_A", 86f, 13.8f, 10, 0.95f);
            Container("Red", 69.6f, 2f, 0, 0f);
            P("ER_FuelDrum_B", 67f, 4.4f, 60, 1f);
            P("ER_MCrate02", 75f, 14.6f, 4, 1f);
            P("ER_MCrate04", 76.8f, 14.6f, 20, 1f);
            P("ER_MechanicWorkbench_A", 75.6f, 1.3f, 0, 1.5f);
            P("ER_AirCompressor_A", 73.4f, 1.2f, 0, 1.1f);
            Tyres(77.6f, 1.2f, 2);
            Point(84f, 2.8f, 7f, Warm, 6f, 9f);
            Point(72f, 2.6f, 12f, Amber, 5f, 8f);
            WallLight(68.6f, 15.75f, 180f); WallLight(84.1f, 15.75f, 180f);
        }

        // ---------------------------------------------------------------- container yard, point A

        static void ContainersNorth()
        {
            Group("Container Yard North");
            // Tight rows act as walls: three corridors run south from the blue base to the point.
            Container("Rust", 8.4f, 43.2f, 90, 0f);
            Container("Gray", 11.2f, 43.2f, 90, 0f);
            OpenContainer(9.8f, 38.8f, 0f, rust);
            Container("Ochre", 8.4f, 34.5f, 90, 0f);
            Container("Rust", 11.2f, 34.5f, 90, 0f);
            Container("Olive", 18.4f, 43.2f, 90, 0f);
            Container("Rust", 21.2f, 43.2f, 90, 0f);
            Container("Gray", 18.4f, 37.7f, 90, 0f);
            Container("Ochre", 21.2f, 37.7f, 90, 0f);
            Container("Rust", 19.8f, 30.4f, 0, 0f);
            // East row faces the workshop.
            Container("Gray", 27.4f, 43.2f, 90, 0f);
            Container("Rust", 27.4f, 37.7f, 90, 0f);
            Container("Olive", 27.4f, 32.2f, 90, 0f);
            Container("Ochre", 27.5f, 37.4f, 93, 2.75f);
            // Stack against the fence narrows the west corridor.
            Container("Olive", 1.8f, 36.6f, 90, 0f);
            Container("Rust", 1.9f, 36.3f, 87, 2.75f);
            // Crate heaps sit against the rows and leave the corridors clear.
            P("ER_WoodenBox_E", 1.6f, 45.4f, 4, 0.9f);
            P("ER_WoodenBox_B", 1.6f, 45.4f, 14, 0.85f, 1.13f);
            P("ER_WoodenBox_B", 1.6f, 43.6f, -6, 0.9f);
            P("ER_MetalDrum_A", 3.1f, 44.4f, 0, 1f);
            P("ER_WoodenPallet_A", 13.9f, 36.6f, 88, 0.9f);
            P("ER_ShippingBox_A", 13.9f, 36.6f, 70, 0.8f, 0.27f);
            P("ER_MetalDrum_A", 13.3f, 34.9f, 0, 1f);
            P("ER_SandbagBarricade_A", 15.2f, 41.6f, 6, 0.95f);
            P("ER_WoodenBox_E", 24.6f, 33f, 88, 0.85f);
            P("ER_MetalDrum_A", 23.3f, 41.2f, 0, 1f);
            P("ER_MetalDrum_A", 23.4f, 40.2f, 40, 1f);
            WallLight(0.3f, 47.8f, 90f);
            Point(14.8f, 3f, 39f, Warm, 4f, 8f);
        }

        static void ContainersSouth()
        {
            Group("Container Yard South");
            Capture("A", 12f, 24f);
            // The southern rows are shifted half a corridor, so no corridor can be seen through end to end.
            Container("Gray", 4.6f, 17.2f, 0, 0f);
            Container("Rust", 11.9f, 15.7f, 90, 0f);
            Container("Olive", 14.7f, 15.7f, 90, 0f);
            Container("Ochre", 23.4f, 22.8f, 90, 0f);
            Container("Rust", 22.8f, 16.4f, 0, 0f);
            Container("Gray", 22.8f, 8.6f, 0, 0f);
            Container("Rust", 22.8f, 5.8f, 0, 0f);
            OpenContainer(14f, 7.2f, 90f, darkRust);
            Container("Rust", 27.4f, 23f, 90, 0f);
            Container("Olive", 27.4f, 13.4f, 90, 0f);
            Container("Gray", 1.8f, 24f, 90, 0f);
            Container("Ochre", 1.9f, 23.8f, 92, 2.75f);
            // Two pieces of cover per side of the point.
            P("ER_SandbagBarricade_A", 8.6f, 26.4f, 60, 0.95f);
            P("ER_SandbagBarricade_A", 15.4f, 21.4f, 60, 0.95f);
            P("ER_WoodenBox_E", 16.6f, 27f, 8, 0.9f);
            P("ER_MetalDrum_A", 18.2f, 27.4f, 0, 1f);
            P("ER_WoodenBox_B", 7.4f, 20.8f, 10, 0.9f);
            P("ER_FuelDrum_A", 5.9f, 20.5f, 0, 1f);
            // Heaps in the corners.
            P("ER_WoodenBox_E", 1.6f, 10.6f, 4, 0.9f);
            P("ER_WoodenBox_B", 1.6f, 10.6f, 14, 0.85f, 1.13f);
            P("ER_WoodenPallet_A", 3.8f, 10.5f, 8, 0.9f);
            P("ER_MetalDrum_A", 5.4f, 10f, 0, 1f);
            P("ER_Forklift_A", 18f, 2.6f, 80, 0.75f);
            P("ER_WoodenPallet_A", 21.4f, 2f, 4, 0.9f);
            P("ER_WoodenBox_B", 21.4f, 2f, 10, 0.8f, 0.27f);
            P("ER_ScrapMetalPile_A", 13.4f, 1.4f, 20, 1.2f);
            Point(12f, 3f, 24f, Warm, 6f, 9f);
            Point(18.4f, 3f, 12f, Amber, 4f, 8f);
        }

        // ---------------------------------------------------------------- workshop, point B

        static void WorkshopWalls()
        {
            Group("Workshop Walls");
            // Six ways in; the shell is nearly whole so the hall reads as a building.
            const float Decay = 0.3f;
            Wall(33f, 24f, 57f, 24f, 2.7f, "door 5 8; window 10.5 13; door 18.5 20.5", Decay);
            Wall(33f, 24f, 33f, 42f, 2.7f, "door 3.5 6; window 8 10.5; window 13.6 15.6", Decay);
            Wall(33f, 42f, 57f, 42f, 2.7f, "window 2.2 4.6; door 9.5 11.5; breach 17.5 20", Decay);
            Wall(57f, 24f, 57f, 42f, 2.7f, "window 2 4.4; window 6 8; door 11.6 13.8", Decay);
            Wall(33f, 36f, 48f, 36f, 2.7f, "door 1.4 3.4; door 11.8 13.8", Decay);
            Wall(40f, 36f, 40f, 42f, 2.7f, "door 3.4 5.2", Decay);
            Wall(48f, 24f, 48f, 42f, 2.7f, "breach 6.2 8.4; door 14.8 16.6", Decay);
            Wall(48f, 33f, 57f, 33f, 2.7f, "door 1.6 3.6", Decay);
        }

        static void WorkshopHall()
        {
            Group("Workshop Hall");
            Capture("B", 41f, 30f);
            Lathe(36f, 34.2f, 0f);
            Lathe(42.4f, 34.2f, 0f);
            Press(46.6f, 27f, -90f);
            Press(35f, 25.6f, 90f);
            Conveyor(43.6f, 26f, 0f);
            P("ER_WoodenBox_E", 37.4f, 31.6f, 20, 0.9f);
            P("ER_MetalDrum_A", 46.8f, 33.6f, 0, 1f);
            P("ER_MetalDrum_A", 46.9f, 34.6f, 30, 1f);
            P("ER_Workbench_A", 46.8f, 29.2f, -90, 1.2f);
            P("ER_SandbagBarricade_A", 38f, 28f, 120, 0.95f);
            P("ER_SandbagBarricade_A", 44.4f, 31.4f, 110, 0.95f);
            P("ER_PipeBundle_Separatle_A", 39.6f, 35.2f, 0, 0.9f);
            Point(37f, 2.8f, 31f, Warm, 7f, 9f);
            Point(45f, 2.8f, 30f, Amber, 6f, 9f);
        }

        static void WorkshopRooms()
        {
            Group("Workshop Rooms");
            // North-west: boiler room and changing room.
            Boiler(35.2f, 40.4f);
            P("ER_ElectricalCabinet_D", 37.5f, 41.2f, 180, 0.8f);
            P("ER_MetalDrum_A", 39.2f, 37.2f, 0, 0.95f);
            for (int i = 0; i < 4; i++) P("ER_MetalLocker_A", 45.4f + i * 0.62f, 41.3f, 180, 1.8f);
            P("ER_WoodenChair_A", 43.8f, 38.8f, 70, 1f);
            P("ER_FurnitureDebrisPile_A", 42.4f, 37.4f, 20, 0.9f);
            // North-east: stores.
            P("ER_StoreShelf_SingleSided_A", 56.2f, 40.2f, -90, 1f);
            P("ER_WoodenBox_E", 54.7f, 34.1f, 10, 0.9f);
            P("ER_WoodenBox_B", 52.9f, 34.2f, 24, 0.9f);
            P("ER_MCrate01", 50f, 41.2f, 90, 1f);
            P("ER_WoodenPallet_A", 50f, 36.4f, 12, 0.9f);
            P("ER_ShippingBox_A", 50f, 36.4f, 30, 0.8f, 0.27f);
            P("ER_ShippingBox_D", 49.4f, 35f, 60, 0.8f);
            P("ER_Debris_Paper_3D_05", 52.6f, 37f, 30, 1.5f);
            // South-east: foreman's office.
            P("ER_WoodenTable_A", 54.8f, 31.2f, 4, 0.9f);
            P("ER_WoodenChair_A", 54.6f, 30.2f, 10, 1f);
            P("ER_FilingCabinet_A", 56.3f, 29.3f, -90, 1.2f);
            P("ER_Sofa_A", 49.8f, 25.7f, 0, 0.8f);
            P("ER_WoodenCabinet_A", 49f, 28.2f, 90, 0.9f);
            P("ER_ElectricalCabinet_A", 55f, 25.2f, 0, 0.8f);
            Point(36.5f, 2.6f, 38.6f, Amber, 6f, 7f);
            Point(44f, 2.6f, 39f, Cool, 5f, 7f);
            Point(52.5f, 2.6f, 37.6f, Warm, 6f, 8f);
            Point(52.5f, 2.6f, 28.4f, Warm, 6f, 8f);
        }

        // ---------------------------------------------------------------- lanes

        static void NorthLane()
        {
            Group("North Lane");
            // Open ground for long shots. The truck in the middle is the landmark; everything else is waist high.
            Ground(41.6f, 48.6f, 48.4f, 60f, 0.006f, Asphalt());
            P("ER_FlatbedTruck_A", 45.6f, 52.4f, 166, 1f);
            P("ER_WoodenBox_E", 49f, 50.4f, 10, 0.85f);
            P("ER_MetalDrum_A", 41.2f, 50f, 0, 1f);
            // Broken walls screen the base exit and the bridge.
            Ruin(29f, 53.6f, 29f, 60.4f, 1.8f);
            Ruin(58.6f, 52.6f, 58.6f, 58.6f, -1.8f);
            // West cover.
            P("ER_ConcreteBarrier_Damaged_A", 34.4f, 54.4f, 4, 0.95f);
            P("ER_ConcreteBarrier_Damaged_A", 34.6f, 51.8f, -4, 0.95f);
            P("ER_SandbagBarricade_A", 36.6f, 46.4f, 4, 0.95f);
            P("ER_SandbagBarricade_A", 39.4f, 57.4f, 84, 0.95f);
            // East cover.
            P("ER_ConcreteBarrier_Damaged_A", 54f, 55.4f, 4, 0.95f);
            P("ER_ConcreteBarrier_Damaged_A", 54.2f, 52.8f, -4, 0.95f);
            P("ER_SandbagBarricade_A", 51.8f, 46.2f, 4, 0.95f);
            P("ER_SandbagBarricade_A", 50.8f, 57.6f, 96, 0.95f);
            // Stores in the two recesses beside the gate.
            P("ER_WoodenBox_E", 26f, 64.2f, 4, 0.9f);
            P("ER_WoodenBox_B", 26f, 64.2f, 14, 0.85f, 1.13f);
            P("ER_WoodenBox_B", 28f, 64.4f, -5, 0.9f);
            P("ER_PipeBundle_A", 33.6f, 64.2f, 0, 0.9f);
            P("ER_MetalDrum_A", 34.9f, 61.8f, 0, 1f);
            P("ER_MetalDrum_A", 34.9f, 60.8f, 30, 1f);
            P("ER_Dumpster_A", 56.4f, 64f, 0, 0.7f);
            P("ER_WoodenBox_E", 60f, 64.4f, 6, 0.9f);
            P("ER_FuelDrum_A", 61.8f, 64.6f, 0, 1f);
            P("ER_FuelDrum_A", 61.9f, 63.5f, 40, 1f);
            P("ER_Sedan_Wrecked_A", 60f, 45f, 82, 0.85f);
            WallLight(41.2f, 59.7f, 180f); WallLight(48.8f, 59.7f, 180f);
        }

        static void SouthLane()
        {
            Group("South Lane");
            // Loading yard: a marked bay with the army truck, and three solid groups of cover around it.
            Ground(41f, 0f, 47f, 8f, 0.006f, Asphalt());
            Ground(38f, 8f, 54f, 18.6f, 0.006f, Asphalt());
            Quad("Bay Line", 46f, 0.016f, 16.8f, 12f, 0.14f, whitePaint);
            Quad("Bay Line", 46f, 0.016f, 10f, 12f, 0.14f, whitePaint);
            for (int i = 0; i < 4; i++) Stripe(40.4f + i * 3.7f, 8.9f, 2.6f, 0.3f);
            P("ER_MilitaryTruck_A", 46f, 13.4f, 86, 1f);
            P("ER_WoodenPallet_A", 40.6f, 14.8f, 4, 0.9f);
            P("ER_WoodenBox_B", 40.6f, 14.8f, 8, 0.85f, 0.27f);
            Ruin(61f, 5.4f, 61f, 12f, -2f);
            // West group.
            P("ER_WoodenBox_E", 34.6f, 13.4f, 4, 1f);
            P("ER_WoodenBox_E", 34.6f, 11.6f, -3, 1f);
            P("ER_WoodenBox_B", 34.6f, 12.5f, 92, 0.95f, 1.26f);
            P("ER_ConcreteBarrier_Damaged_A", 36.8f, 8.8f, 4, 0.95f);
            P("ER_MetalDrum_A", 33.8f, 9.8f, 0, 1f);
            // East group.
            P("ER_WoodenBox_E", 55.6f, 16.6f, 4, 1f);
            P("ER_WoodenBox_E", 55.6f, 14.8f, -3, 1f);
            P("ER_WoodenBox_B", 55.6f, 15.7f, 92, 0.95f, 1.26f);
            P("ER_ConcreteBarrier_Damaged_A", 55f, 10.6f, 4, 0.95f);
            P("ER_MetalDrum_A", 57.4f, 16.6f, 0, 1f);
            // South group by the gate.
            P("ER_ConcreteBarrier_Damaged_A", 42.6f, 4.4f, 90, 0.95f);
            P("ER_ConcreteBarrier_Damaged_A", 45.2f, 4.4f, 86, 0.95f);
            P("ER_SandbagBarricade_A", 49.4f, 5f, 90, 0.95f);
            P("ER_SandbagBarricade_A", 38.6f, 20.6f, 2, 0.95f);
            P("ER_SandbagBarricade_A", 50.2f, 20.6f, -2, 0.95f);
            // Stores along the fence.
            P("ER_PipeBundle_B", 53.4f, 1.8f, 0, 0.9f);
            P("ER_BrickPile_A", 56.2f, 1.8f, 0, 1f);
            P("ER_WoodenBox_E", 62.8f, 1.8f, 4, 0.9f);
            P("ER_WoodenBox_B", 60.6f, 1.8f, 5, 0.9f);
            P("ER_ConstructionDebrisPile_B", 32.4f, 2f, 20, 0.9f);
            P("ER_TrafficCone_A", 40f, 17.6f, 0, 1.3f);
            P("ER_TrafficCone_A", 52f, 9.4f, 0, 1.3f);
            Point(46f, 3.4f, 9f, Warm, 5f, 10f);
        }

        static void SideLanes()
        {
            Group("Side Lanes");
            // Between the container yard and the workshop. The two walls close the cross streets that run the whole map.
            Ruin(30f, 46.2f, 30f, 50.6f, 0f);
            Ruin(31f, 17.4f, 31f, 21.4f, 1.6f);
            // Staggered stubs turn the straight alley into a zigzag.
            Ruin(28.8f, 35.4f, 31f, 35.4f, 0f);
            Ruin(30.8f, 30.9f, 33f, 30.9f, 0f);
            P("ER_WoodenBox_E", 31.6f, 24.6f, 88, 0.9f);
            // Between the workshop and the canal: a ruined wall splits the lane.
            Ruin(59f, 31.6f, 62.6f, 31.6f, 0f);
            P("ER_WoodenBox_E", 58.6f, 40.4f, 4, 0.9f);
            P("ER_WoodenBox_B", 58.6f, 40.4f, 14, 0.85f, 1.13f);
            P("ER_MetalDrum_A", 58f, 38.7f, 0, 1f);
            P("ER_ConcreteBarrier_Damaged_A", 60.6f, 23.2f, 86, 0.95f);
            Ruin(59.6f, 17f, 59.6f, 21f, 1.6f);
            Ruin(61.4f, 47.8f, 61.4f, 51.6f, 0f);
        }

        // ---------------------------------------------------------------- pump yard, point C

        static void PumpStation()
        {
            Group("Pump Station");
            Wall(72f, 36f, 84f, 36f, 2.5f, "window 1.4 3.4; door 5 7.4; window 9 11");
            Wall(72f, 36f, 72f, 48f, 2.5f, "door 4.8 7; window 8.6 10.6");
            Wall(72f, 48f, 84f, 48f, 2.5f, "window 1.2 3.2; breach 5.4 7.8");
            Wall(84f, 36f, 84f, 48f, 2.5f, "breach 1.4 3.6; window 6 8.2");
            Capture("C", 78f, 42f);
            Pump(74.2f, 46.2f, 0f);
            Pump(81.8f, 46.2f, 0f);
            Pump(81.8f, 42.4f, 0f);
            Pump(74f, 38f, 0f);
            P("ER_ElectricalCabinet_D", 82.6f, 37.2f, 0, 0.8f);
            P("ER_SandbagBarricade_A", 76f, 44.6f, 30, 0.95f);
            P("ER_SandbagBarricade_A", 80.2f, 39.4f, 30, 0.95f);
            P("ER_MetalDrum_A", 73f, 43.6f, 0, 0.95f);
            Point(75.4f, 2.8f, 43f, Warm, 7f, 9f);
            Point(81f, 2.8f, 41f, Amber, 6f, 8f);
        }

        static void PumpYard()
        {
            Group("Pump Yard");
            Tank(72f, 58f, 5.6f, 3.6f);
            Tank(80.4f, 60.4f, 5f, 3.2f);
            Tank(87f, 51.6f, 3.6f, 3f);
            BigPipe(74.8f, 58f, 77.9f, 59.6f, 0.75f);
            BigPipe(80.4f, 57.9f, 80.4f, 53f, 0.75f);
            BigPipe(80.4f, 53f, 76f, 53f, 0.75f);
            BigPipe(87f, 49.8f, 87f, 42.6f, 0.75f);
            BigPipe(87f, 42.6f, 84.2f, 42.6f, 0.75f);
            BigPipe(69.2f, 45.4f, 69.2f, 50.4f, 0.75f);
            BigPipe(69.2f, 45.4f, 71.8f, 45.4f, 0.75f);
            P("ER_PowerTransformer_A", 87.2f, 34f, 90, 0.75f);
            Container("Ochre", 69.6f, 33.2f, 4, 0f);
            P("ER_PipeBundle_B", 74.4f, 64.7f, 0, 0.9f);
            P("ER_SandbagBarricade_A", 69.4f, 53.4f, 80, 0.95f);
            P("ER_SandbagBarricade_A", 78f, 33f, 10, 0.95f);
            P("ER_ConcreteBarrier_Damaged_A", 69.4f, 40f, 10, 0.95f);
            P("ER_ConcreteBarrier_Damaged_A", 82.4f, 33f, 90, 0.95f);
            P("ER_WoodenBox_E", 74.8f, 52.4f, 20, 0.9f);
            P("ER_WoodenBox_E", 71.2f, 51.6f, 12, 0.95f);
            P("ER_WoodenBox_B", 71.2f, 51.6f, 30, 0.9f, 1.2f);
            P("ER_WoodenBox_B", 84.6f, 55.8f, 30, 0.9f);
            P("ER_MetalDrum_A", 67.2f, 64.9f, 0, 1f);
            P("ER_MetalDrum_A", 68.3f, 65f, 30, 1f);
            P("ER_MetalDrum_A", 67.3f, 63.8f, 60, 1f);
            Container("Gray", 86.8f, 62.6f, 84, 0f);
            P("ER_ScrapMetalPile_A", 74.6f, 33f, 0, 1.3f);
            P("ER_Bush_01_", 67.8f, 59f, 30, 0.45f);
            P("ER_Bush_03", 88.4f, 57.6f, 30, 0.5f);
            WallLight(75f, 65.7f, 180f); WallLight(89.7f, 38.6f, -90f);
        }

        static void RedApproach()
        {
            Group("Red Approach");
            // Ruined walls cover the way from the red base to the bridges.
            Ruin(67.4f, 21f, 73.6f, 21f, -1.8f);
            Ruin(79f, 22f, 85f, 22f, -1.8f);
            P("ER_SandbagBarricade_A", 76.4f, 24.4f, 2, 0.95f);
            P("ER_WoodenBox_E", 77f, 18f, 4, 0.9f);
            P("ER_FuelDrum_B", 75.3f, 17.4f, 0, 1f);
            P("ER_WoodenBox_E", 88.2f, 24.6f, 88, 0.9f);
            P("ER_WoodenBox_B", 88.2f, 24.6f, 76, 0.85f, 1.13f);
            P("ER_ConcreteBarrier_Damaged_A", 64.6f, 23.6f, 4, 0.95f);
        }

        // ---------------------------------------------------------------- surface dressing

        static void Weathering()
        {
            Group("Weathering");
            // Grass creeps in from the fence and the walls.
            (float x, float z, float size)[] weeds =
            {
                (1.4f, 33f, 1.6f), (9.6f, 47.6f, 1.4f), (27f, 61f, 2f), (35f, 44f, 1.5f), (55.6f, 44.2f, 1.7f), (61.4f, 63.6f, 1.7f), (46.6f, 46f, 1.1f),
                (31.4f, 41f, 1.2f), (31.6f, 25.6f, 1f), (58.6f, 27f, 1.1f), (47f, 22.8f, 1.5f), (36f, 22.6f, 1.2f), (64.6f, 18.4f, 1.4f), (30f, 1.6f, 1.8f),
                (49f, 1.4f, 1.8f), (64.4f, 1.6f, 1.5f), (6.4f, 18.6f, 1.2f), (13.4f, 6.4f, 1.6f), (70f, 36f, 1.6f), (67.6f, 48f, 1.5f), (85.8f, 38.6f, 1.5f),
                (84.6f, 64f, 2.2f), (75.4f, 62.4f, 1.8f), (88.4f, 54.8f, 1.8f), (70f, 65f, 1.8f), (77.4f, 50f, 1.3f), (88.6f, 31.8f, 1.3f), (70f, 17.4f, 1.2f),
                (89f, 17.6f, 1.4f), (80.6f, 25.4f, 1.2f), (61f, 46.6f, 1.2f), (52.6f, 58.6f, 1.6f), (36.8f, 58.8f, 1.5f), (25.4f, 48.6f, 1.2f),
            };
            foreach (var weed in weeds)
            {
                Patch(weed.x, weed.z, weed.size, grass, 0.011f);
                P("ER_Bush_0" + (random.Next(2) == 0 ? "3" : "1_"), weed.x + 0.4f, weed.z + 0.2f, random.Next(360), 0.16f + 0.1f * (float)random.NextDouble());
            }
            (float x, float z, float size)[] stains =
            {
                (10f, 40f, 1.8f), (19f, 29.6f, 2f), (26f, 12.4f, 1.8f), (11.6f, 18f, 1.5f), (35f, 51f, 2f), (47.6f, 51f, 1.8f), (54f, 56f, 1.6f), (44f, 10f, 2f),
                (55.6f, 7f, 1.8f), (61.6f, 18.6f, 1.6f), (72f, 52f, 2.1f), (83.6f, 52f, 1.7f), (74f, 31.8f, 1.5f), (84f, 25f, 1.5f), (37f, 27f, 1.3f), (44f, 32.6f, 1.2f),
            };
            foreach (var stain in stains) Patch(stain.x, stain.z, stain.size, dirt, 0.01f);
            Puddle(26.6f, 55.4f, 3f, 1);
            Puddle(40.4f, 50.4f, 3.2f, 2);
            Puddle(18.8f, 20.8f, 2.4f, 3);
            Puddle(8.6f, 30.6f, 2.6f, 5);
            Puddle(48.4f, 9.4f, 3.2f, 6);
            Puddle(35.4f, 13.2f, 2.8f, 1);
            Puddle(70.4f, 25f, 2.6f, 2);
            Puddle(83.6f, 57.6f, 2.8f, 3);
            Puddle(75f, 34.4f, 2.4f, 5);
        }
    }
}
