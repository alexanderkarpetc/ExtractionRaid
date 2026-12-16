using System;
using System.Collections.Generic;
using UnityEngine;
using static SceneBuilder.Editor.SceneKit;

namespace SceneBuilder.Editor
{
    // Environment-only look-dev level: a single-storey, typical Soviet school. Wings form a ring around an inner yard:
    // classrooms along one-sided corridors, a glazed lobby to the south, gym, assembly hall and canteen to the west.
    internal static partial class SchoolBuilder
    {
        // '.' grass, y asphalt, k inner yard, p covered driveway into the yard.
        // h corridors, f lobby, J cloakroom, 1-8 classrooms, w workshop, L library, E staff room, S secretary, R headmaster,
        // M nurse, T/t/u toilets, D canteen, N kitchen, A assembly hall, s stage, G gym, X changing room, Z gym store.
        static readonly string[] Map =
        {
            "..............................",
            "yyyyyyyyyyyyyyyyyyyyyyyyyyyyy.",
            "..111222333wwwwpppLLLL4444.yy.",
            "..111222333wwwwpppLLLL4444.yy.",
            "..hhhhhhhhhhhhhppphhhhh555.yy.",
            "........TThkkkkkkkkkkkh555.yy.",
            "........TThkkkkkkkkkkkh666.yy.",
            "..NNDDDDDDhkkkkkkkkkkkh666.yy.",
            "..NNDDDDDDhkkk.....kkkh777.yy.",
            "..NNDDDDDDhkkk.....khhh777.yy.",
            "..NNDDDDDDhkkk.....khhhttt.yy.",
            "..ssAAAAAAhkkk.....khhhuuu.yy.",
            "..ssAAAAAAhkkkkkkkkkkkh888.yy.",
            "..ssAAAAAAhkkkkkkkkkkkh888.yy.",
            "..ssAAAAAAhkJJJkkkkkkkhEEE.yy.",
            "..GGGGGGXXhkJJJkkkkkkkhEEE.yy.",
            "..GGGGGGXXhfffffffffffhSRR.yy.",
            "..GGGGGGhhhfffffffffffhSRR.yy.",
            "..GGGGGGZZ.yyyyyyyyyyyhMMM.yy.",
            "..GGGGGGZZ.yyyyyyyyyyyhMMM.yy.",
            "...........yyyyyyyyyyy.....yy.",
            "yyyyyyyyyyyyyyyyyyyyyyyyyyyyy.",
        };

        static readonly HashSet<string> Doors = new HashSet<string>
        {
            "3,3,S", "3,6,S", "3,9,S", "3,12,S", "3,20,S", "3,22,S", "5,22,E", "6,22,E", "8,22,E", "10,22,E", "11,22,E", "13,22,E",
            "14,22,E", "16,22,E", "17,23,E", "18,22,E", "19,22,S", "6,9,E", "4,1,E", "8,3,E", "9,1,E", "16,9,E", "15,7,E", "18,7,E",
            "6,10,E", "13,10,E",
        };

        static readonly HashSet<string> WideDoors = new HashSet<string>
        {
            "4,14,E", "4,17,E", "3,14,E", "8,9,E", "10,9,E", "12,9,E", "14,9,E", "17,7,E", "17,15,S", "17,16,S", "15,17,S", "10,19,E",
        };

        static readonly HashSet<string> Openings = new HashSet<string>
        {
            "11,3,E", "12,3,E", "13,3,E", "14,3,E", "16,10,E", "17,10,E", "16,21,E", "17,21,E", "15,13,S",
        };

        static readonly HashSet<string> Hatches = new HashSet<string> { "9,3,E", "15,12,S", "15,14,S" };

        // No windows behind the stage and the blackboard of class 1.
        static readonly HashSet<string> Blank = new HashSet<string> { "2,1,E", "3,1,E", "11,1,E", "12,1,E", "13,1,E", "14,1,E" };

        internal static readonly SceneRecipe Recipe = new SceneRecipe
        {
            Name = "School",
            Description = "Abandoned single-storey Soviet school: wings around an inner yard, corridors with classrooms, gym, assembly hall, " +
                          "canteen, library and headmaster's office. 90 x 66 m, environment only.",
            ScenePath = "Assets/Scenes/Concepts/School_Environment.unity",
            RenderFolder = "LevelDesign/School",
            Build = () => BuildScene(Recipe, Map, AllDoors(), Openings, 41, Compose),
            Render = () => RenderShots(Recipe),
            Shots = new[]
            {
                new SceneShot("00_overview", 43f, 31f, 86f), new SceneShot("01_entrance", 48f, 9.5f, 24f),
                new SceneShot("02_gym", 15f, 13.5f, 22f), new SceneShot("03_assembly_hall", 18f, 27f, 23f),
                new SceneShot("04_canteen", 19f, 39f, 21f), new SceneShot("05_classrooms_north", 19.5f, 55.5f, 22f),
                new SceneShot("06_workshop", 40f, 55.5f, 19f), new SceneShot("07_library", 60f, 55.5f, 17f),
                new SceneShot("08_computer_class", 72f, 56f, 17f), new SceneShot("09_classrooms_east", 72f, 45f, 23f),
                new SceneShot("10_classrooms_east_2", 72f, 30f, 21f), new SceneShot("11_offices", 72f, 15.5f, 21f),
                new SceneShot("12_lobby", 47f, 16.5f, 22f), new SceneShot("13_yard", 49.5f, 34.5f, 34f),
                new SceneShot("14_game_view", 69.5f, 38f, 14.6f),
            },
        };

        static HashSet<string> AllDoors()
        {
            var all = new HashSet<string>(Doors);
            all.UnionWith(WideDoors);
            return all;
        }

        static Material white, plaster, plinth, wood, darkWood, green, red, blue, yellow, orange, cream, leather, boardGreen, grass, pane;
        static Material[] bookColours;

        static void Compose()
        {
            pieces.Clear();
            const string floorSource = Materials + "Props/Floor/M_Floor_Bunker.mat";
            white = Lit("School_WhitePaint", new Color(0.82f, 0.82f, 0.78f), 0f, 0.3f);
            plaster = Lit("School_Plaster", new Color(0.72f, 0.7f, 0.65f), 0f, 0.1f);
            plinth = Lit("School_Plinth", new Color(0.42f, 0.42f, 0.42f), 0f, 0.1f);
            wood = SurfaceMaterial("School_Wood", floorSource, "T_Wall_Floor12", new Color(1f, 0.72f, 0.45f), 0.1f);
            darkWood = SurfaceMaterial("School_DarkWood", floorSource, "T_Wall_Floor12", new Color(0.56f, 0.34f, 0.22f), 0.1f);
            green = Lit("School_Green", new Color(0.3f, 0.5f, 0.38f), 0f, 0.3f);
            red = Lit("School_Red", new Color(0.55f, 0.08f, 0.07f), 0f, 0.15f);
            blue = Lit("School_Blue", new Color(0.2f, 0.36f, 0.56f), 0f, 0.3f);
            yellow = Lit("School_Yellow", new Color(0.8f, 0.6f, 0.16f), 0f, 0.3f);
            orange = Lit("School_Orange", new Color(0.75f, 0.33f, 0.12f), 0f, 0.3f);
            cream = Lit("School_Cream", new Color(0.8f, 0.74f, 0.6f), 0f, 0.2f);
            leather = Lit("School_Leather", new Color(0.3f, 0.16f, 0.09f), 0f, 0.35f);
            boardGreen = Lit("School_Blackboard", new Color(0.07f, 0.2f, 0.14f), 0f, 0.2f);
            pane = Lit("School_WindowGlass", new Color(0.65f, 0.82f, 0.9f, 0.2f), 0f, 0.9f, default, true);
            grass = Lit("School_Grass", new Color(0.62f, 0.66f, 0.56f), 0f, 0.05f);
            grass.SetTexture("_BaseMap",
                UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Environment/FullOpaqueGrass/Textures/T_Grass_Color.png"));
            grass.SetTextureScale("_BaseMap", new Vector2(40f, 34f));
            bookColours = new[] { red, blue, green, yellow, cream, leather };

            Atmosphere(new Vector3(69.5f, 0, 38f));
            Daylight();
            Floors(FloorKey);
            new WindowWalls
            {
                Doors = Doors, WideDoors = WideDoors, Openings = Openings, Hatches = Hatches, Blank = Blank,
                IsOutdoor = IsOutdoor, IsHallway = room => room == 'h' || room == 'f', Look = WallLook, WindowOf = WindowOf,
                Trim = white, Cap = plaster, Plinth = plinth, Leaf = wood, Glass = pane, Board = darkWood, Curb = plinth,
            }.Build();

            Surroundings();
            Entrance();
            Yard();
            Driveway();
            Lobby();
            CorridorNorth();
            CorridorWest();
            CorridorEast();
            MathClass();
            HistoryClass();
            PrimaryClass();
            Workshop();
            Library();
            ComputerClass();
            PhysicsClass();
            ChemistryClass();
            GeographyClass();
            WreckedClass();
            Toilets();
            StaffRoom();
            Offices();
            NurseRoom();
            Kitchen();
            Canteen();
            AssemblyHall();
            Gym();
            GymRooms();
            Litter(room => IsOutdoor(room) ? 0.3 : room == 'G' || room == 'R' ? 0.2 : 0.5);
        }

        static bool IsOutdoor(char room) => ".ykp".IndexOf(room) >= 0;

        static void Daylight()
        {
            // Atmosphere() lights underground levels; this one sits under a low daytime sun.
            RenderSettings.ambientLight = new Color(0.5f, 0.53f, 0.58f);
            var sun = group.GetComponentInChildren<Light>();
            sun.name = "Sun";
            sun.transform.rotation = Quaternion.Euler(48f, -38f, 0f);
            sun.color = new Color(1f, 0.9f, 0.74f);
            sun.intensity = 1.6f;
        }

        static string FloorKey(char room)
        {
            double roll = random.NextDouble();
            switch (room)
            {
                case 'y': case 'p': return "asphalt/T_Asphalt14|6";
                case 'k': return "asphalt/T_Asphalt10|9";
                case 'D': return "T_Floor_03|3";
                case 'T': case 't': case 'u': case 'N': return roll < 0.6 ? "T_Floor_02|3" : roll < 0.9 ? "T_Floor_02_B|3" : "T_Floor_02_C|3";
                case 'h': case 'f': case 'J': case 'M': return roll < 0.85 ? "T_Floor_02|3" : "T_Floor_02_B|3";
                case 'w': case 'Z': return roll < 0.7 ? "T_Floor_01|3" : "T_Floor_01_03|3";
                default: return "T_Wall_Floor12|3";
            }
        }

        static Material WallLook(char room)
        {
            const string source = Materials + "Props/Floor/M_Floor_Bunker.mat";
            Material Painted(string name, string texture, Color tint, float saturation) =>
                SurfaceMaterial("SchoolWall_" + name, source, texture, tint, saturation);
            switch (room)
            {
                case '.': case 'y': case 'k': case 'p': return Painted("Facade", "T_Wall_03", new Color(1f, 0.95f, 0.86f), 0f);
                case 'h': case 'f': case 'J': return Painted("Green", "T_Wall_05", new Color(1f, 1f, 0.97f), 0.3f);
                case '2': case '5': case '8': case 'L': case 'E': return Painted("Olive", "T_Wall_01", Color.white, 0.2f);
                case 'S': case 'R': case 'A': case 's': return Painted("Warm", "T_Wall_01", new Color(1f, 0.86f, 0.68f), 0.3f);
                default: return Painted("Blue", "T_Wall_02", Color.white, 0.25f);
            }
        }

        static WindowWalls.Window WindowOf(char room)
        {
            switch (room)
            {
                case 'G': return new WindowWalls.Window(2.5f, 1.3f, 2.4f, false);
                case 'f': return new WindowWalls.Window(2.7f, 0.35f, 2.35f, false);
                case 'T': case 't': case 'u': case 'X': case 'Z': return new WindowWalls.Window(1.1f, 1.5f, 2.2f, false);
                case 'N': return new WindowWalls.Window(2f, 1.1f, 2.25f, false);
                default: return new WindowWalls.Window(2.1f, 0.85f, 2.25f, true);
            }
        }

        // ---------------------------------------------------------------- outdoors

        static void Surroundings()
        {
            Group("Surroundings");
            Quad("Grass", 45f, -0.03f, 33f, 160f, 136f, grass);
            // Roads continue past the map.
            var roads = new MeshSketch();
            var road = SurfaceMaterial("Floor_asphalt_T_Asphalt14", Materials + "Props/Floor/M_Floor_Bunker.mat", "asphalt/T_Asphalt14", Color.white, -0.1f);
            roads.Face(new Vector3(-35, 0, 0), Vector3.right * 35, Vector3.forward * 3, Vector3.up, road, Vector2.zero, new Vector2(35 / 6f, 0), new Vector2(0, 0.5f));
            roads.Face(new Vector3(-35, 0, 60), Vector3.right * 35, Vector3.forward * 3, Vector3.up, road, Vector2.zero, new Vector2(35 / 6f, 0), new Vector2(0, 0.5f));
            roads.Face(new Vector3(87, 0, 0), Vector3.right * 38, Vector3.forward * 3, Vector3.up, road, Vector2.zero, new Vector2(38 / 6f, 0), new Vector2(0, 0.5f));
            roads.ToObject("Roads");

            for (int i = 0; i < 9; i++) Tree(-4f + i * 11f, 68.5f + 2f * (i % 2), 0.85f);
            for (int i = 0; i < 5; i++) Tree(-5f - 2f * (i % 2), 8f + i * 12f, 0.9f);
            for (int i = 0; i < 6; i++) Tree(92f + 2f * (i % 2), 6f + i * 10.5f, 0.85f);
            Tree(15f, 48.4f, 0.7f);
            Tree(8f, 48f, 0.6f);
            for (int i = 0; i < 6; i++) P("ER_Bush_01_", 8f + i * 4.2f, 4.1f, i * 40, 0.5f);
            for (int i = 0; i < 4; i++) P("ER_Bush_03", 71f + i * 2.6f, 4.3f, i * 70, 0.5f);
            for (int i = 0; i < 9; i++) P("ER_Bush_03", 79.5f, 9f + i * 5.4f, i * 50, 0.4f);
            for (int i = 0; i < 5; i++) P("ER_StreetLamp_A", 80.2f, 5.5f + i * 12.5f, 0, 1.1f);
            for (int i = 0; i < 4; i++) P("ER_StreetLamp_A", 5f + i * 22f, 64.2f, 0, 1.1f);

            P("ER_Dumpster_A", 3.2f, 43f, 90, 0.7f);
            P("ER_Dumpster_A", 3.2f, 39.8f, 90, 0.7f);
            P("ER_ShippingBox_A", 4.6f, 34.6f, 20, 0.7f);
            P("ER_WoodenPallet_A", 3.4f, 34.8f, 80, 0.8f);
            P("ER_Sedan_B", 82.6f, 22f, 92, 0.82f);
            P("ER_Sedan_B_02", 85.2f, 40f, 88, 0.82f);
            P("ER_Sedan_Wrecked_A", 82.8f, 47f, 70, 0.8f);
            P("ER_DeliveryVan_A", 12f, 61.6f, 2, 0.85f);
            P("ER_BusStop_A", 74f, 65.4f, 180, 0.55f);
        }

        static void Entrance()
        {
            Group("Entrance");
            // Parking bays along the forecourt.
            for (int i = 0; i < 5; i++) Quad("Parking Line", 34.6f + i * 2.6f, 0.013f, 4f, 0.1f, 4.4f, white);
            for (int i = 0; i < 6; i++) Quad("Crosswalk", 45.6f + i * 0.95f, 0.013f, 1.5f, 0.5f, 2.6f, white);
            Puddle(52.6f, 7.4f, 3f, 1);
            Puddle(43.8f, 2.6f, 2.4f, 3);
            P("ER_TrafficCone_A", 55f, 4.2f, 0, 1.3f);
            P("ER_TrafficCone_A", 56f, 9.6f, 30, 1.3f);
            P("ER_ShippingBox_B", 50.8f, 6.2f, 30, 0.7f);
            P("ER_SandbagBarricade_A", 40.6f, 8.4f, 10, 0.8f);
            P("ER_FurnitureDebrisPile_A", 54.4f, 8.4f, 50, 0.8f);
            // Porch: a low slab, steps and columns. No roof, it would hide the doors.
            Box("Porch", 48f, 0f, 10.4f, 9f, 0.12f, 3f, plinth);
            Box("Porch Step", 48f, 0f, 8.75f, 9.6f, 0.06f, 0.5f, plinth);
            foreach (float x in new[] { 44.2f, 46.7f, 49.3f, 51.8f }) Box("Porch Column", x, 0.1f, 9.3f, 0.36f, 2.7f, 0.36f, plaster);
            Box("Porch Beam", 48f, 2.8f, 9.3f, 8.2f, 0.3f, 0.5f, plaster);
            Sign(44.9f, 12f, 2.68f);
            Planter(42.4f, 10.4f, 2.2f);
            Planter(53.6f, 10.4f, 2.2f);
            for (int i = 0; i < 2; i++) ParkBench(39f + i * 18.6f, 10.8f, 180);
            Cylinder("Flagpole", 38.2f, 0f, 7f, 0.1f, 6f, white);
            Cylinder("Flagpole Base", 38.2f, 0f, 7f, 0.9f, 0.2f, plinth);
            P("ER_SchoolBus_A", 59.4f, 6.6f, 68, 0.95f);
            P("ER_Sedan_B_03", 36.6f, 3.8f, 12, 0.82f);
            P("ER_WoodenBarricade_B", 52.4f, 5.4f, 20, 1.2f);
            P("ER_ConcreteBarrier_Damaged_A", 42f, 4.6f, 80, 0.9f);
            P("ER_ConcreteBarrier_Damaged_A", 45.4f, 4.2f, 96, 0.9f);
            P("ER_Debris_Paper_3D_05", 47f, 7f, 30, 1.5f);
        }

        static void Yard()
        {
            Group("Inner Yard");
            Puddle(58.4f, 40.6f, 3.2f, 5);
            Puddle(41f, 34.8f, 2.6f, 6);
            Puddle(46f, 21.4f, 2.8f, 2);
            P("ER_TreeStump_A", 35.4f, 49f, 30, 0.5f);
            P("ER_WoodenPallet_A", 57f, 49.4f, 10, 0.8f);
            P("ER_ShippingBox_A", 57f, 49.4f, 25, 0.7f, 0.24f);
            P("ER_WoodenPallet_A", 55f, 49.5f, 80, 0.8f);
            P("ER_ShoppingCart_A", 44f, 47.2f, 130, 1f);
            Desk(36.2f, 24.6f, 40);
            FallenDesk(57.2f, 28.6f, 120);
            P("ER_MetalChair_A", 35.4f, 23.4f, 160, 0.85f);
            P("ER_MetalChair_A", 48f, 45.6f, 70, 0.85f);
            // Paved cross through the lawn.
            Box("Path", 49.5f, 0f, 36f, 14.7f, 0.03f, 1.6f, plinth);
            Box("Path", 49.5f, 0f, 36f, 1.6f, 0.034f, 11.7f, plinth);
            Cylinder("Flowerbed", 49.5f, 0f, 36f, 4.2f, 0.28f, plinth);
            Cylinder("Flowerbed Soil", 49.5f, 0.2f, 36f, 3.8f, 0.1f, darkWood);
            P("ER_Bush_01_", 49.5f, 36f, 0, 0.8f, 0.25f);
            Tree(45f, 40f, 0.55f);
            Tree(54.2f, 39.8f, 0.6f);
            Tree(45f, 32f, 0.5f);
            P("ER_Bush_03", 54f, 32.4f, 30, 0.6f);
            foreach (float x in new[] { 46.4f, 52.6f }) ParkBench(x, 37.4f, 180);
            foreach (float x in new[] { 46.4f, 52.6f }) ParkBench(x, 34.6f, 0);
            // Painted tyres dug in as a border, a school yard classic.
            for (int i = 0; i < 6; i++) PaintedTyre(43.4f + i * 2.4f, 43.1f, i);
            // Playground.
            Climber(37.4f, 44.6f);
            Swing(38f, 38.4f);
            Bars(36.4f, 32.4f);
            Sandbox(39f, 29.4f);
            Hopscotch(60.4f, 47.6f);
            // Assembly line markings.
            foreach (float z in new[] { 26.2f, 24.4f }) Quad("Line", 55f, 0.013f, z, 14f, 0.1f, white);
            foreach (float x in new[] { 49f, 52f, 55f, 58f, 61f }) Quad("Line", x, 0.013f, 25.3f, 0.1f, 1.8f, white);
            P("ER_Sedan_Wrecked_A", 60.8f, 22.2f, 20, 0.8f);
            P("ER_FurnitureDebrisPile_A", 35f, 27f, 10, 1f);
            P("ER_FurnitureDebrisPile_A", 56.4f, 45.8f, 70, 0.9f);
            P("ER_MetalDrum_A", 63.4f, 43.6f, 0, 0.9f);
            P("ER_Debris_Paper_3D_09", 47f, 29f, 60, 1.5f);
            foreach (float x in new[] { 34.2f, 64.8f }) P("ER_Bush_01_", x, 41.8f, 40, 0.4f);
        }

        static void Driveway()
        {
            Group("Covered Driveway");
            foreach (float x in new[] { 45.5f, 49.5f, 53.5f })
            {
                Box("Column", x, 0f, 59.7f, 0.5f, 2.55f, 0.5f, plaster);
                Box("Column", x, 0f, 51.3f, 0.5f, 2.55f, 0.5f, plaster);
            }
            Box("Beam", 49.5f, 2.55f, 59.7f, 9f, 0.35f, 0.5f, plaster);
            Box("Beam", 49.5f, 2.55f, 51.3f, 9f, 0.35f, 0.5f, plaster);
            P("ER_FlatbedTruck_A", 51.6f, 55.4f, 94, 0.8f);
            P("ER_ShippingBox_B", 46f, 57.8f, 10, 0.8f);
            P("ER_WoodPlankPile_A", 48.2f, 57.6f, 0, 0.6f);
        }

        // ---------------------------------------------------------------- lobby and corridors

        static void Lobby()
        {
            Group("Lobby");
            foreach (float x in new[] { 39f, 45f, 51f, 57f }) Box("Column", x, 0f, 15f, 0.45f, 2.55f, 0.45f, plaster);
            // Guard desk next to the entrance.
            TeacherDesk(53f, 14.2f, -90);
            P("ER_WoodenChair_A", 54f, 14.2f, -90, 0.95f);
            P("ER_PortableRadio_A", 53f, 14.5f, -90, 0.4f, 0.77f);
            P("ER_Television_A", 55.6f, 17.4f, 180, 0.8f);
            Bench(57.6f, 17.4f, 180);
            Bench(61.6f, 17.4f, 180);
            Bench(35f, 12.9f, 0);
            Plant(34f, 17.3f);
            Plant(63.7f, 17.3f);
            Plant(43.6f, 12.8f);
            Plant(59.8f, 12.8f);
            P("ER_RedCarpet_A", 48f, 14.4f, 0, 0.85f, 0.012f);
            Desk(60f, 14.2f, 30);
            FallenDesk(61.8f, 13.6f, 70);
            P("ER_MetalChair_A", 58.6f, 13.4f, 200, 0.95f);
            P("ER_FurnitureDebrisPile_A", 36.4f, 16.6f, 20, 1f);
            foreach (float z in new[] { 19.6f, 21.2f, 22.8f }) CoatRack(40.5f, z);
            CoatRack(37.6f, 22.8f);
            P("ER_WoodenChair_A", 37.2f, 19.8f, 90, 0.95f);
            Point(48f, 2.4f, 15f, Warm, 4f, 8f);
            Point(40.5f, 2.3f, 20.6f, Warm, 4f, 7f);
        }

        static void CorridorNorth()
        {
            Group("Corridor North");
            NoticeBoard(14.6f, 53.8f, 180, 1);
            NoticeBoard(23.6f, 53.8f, 180, 4);
            NoticeBoard(32.6f, 53.8f, 180, 3);
            Bench(15f, 51.5f, 0);
            Bench(39f, 51.5f, 0);
            Plant(12.8f, 51.6f);
            Plant(42.4f, 51.6f);
            // Barricade made of school desks.
            Desk(24.8f, 53.2f, 84);
            FallenDesk(26.2f, 53.4f, 6);
            P("ER_MetalChair_A", 24f, 53.2f, 40, 0.95f);
            P("ER_FurnitureDebrisPile_A", 34.4f, 51.75f, 90, 0.65f);
            P("ER_MetalChair_A", 18.6f, 52.2f, 130, 0.95f);
            // North-east corridor next to the library.
            NoticeBoard(57f, 53.8f, 180, 2);
            Bench(58f, 51.5f, 0);
            Plant(64.6f, 51.7f);
            P("ER_BookPile_A", 63.2f, 52.4f, 20, 0.8f);
            Point(12f, 2.4f, 52.5f, Cool, 3f, 7f);
            Point(36f, 2.4f, 52.5f, Cool, 3f, 7f);
            Point(60f, 2.4f, 52.5f, Warm, 3f, 7f);
        }

        static void CorridorWest()
        {
            Group("Corridor West");
            NoticeBoard(30.2f, 37.5f, 90, 3);
            NoticeBoard(30.2f, 25.5f, 90, 5);
            Bench(30.6f, 25.5f, 90);
            Bench(30.6f, 43.6f, 90);
            Plant(32.5f, 20.8f);
            Plant(30.6f, 18.6f);
            P("ER_FurnitureDebrisPile_A", 32.1f, 34.4f, 70, 0.9f);
            P("ER_MetalChair_A", 31.6f, 46.8f, 200, 0.95f);
            P("ER_ShippingBox_B", 32.2f, 29.6f, 10, 0.7f);
            P("ER_VendingMachine_Broken_A", 30.7f, 31.9f, 90, 1.7f);
            Point(31.5f, 2.4f, 40f, Cool, 3f, 7f);
            Point(31.5f, 2.4f, 25f, Warm, 3f, 7f);
        }

        static void CorridorEast()
        {
            Group("Corridor East");
            NoticeBoard(68.8f, 43.6f, -90, 4);
            NoticeBoard(68.8f, 37.6f, -90, 1);
            NoticeBoard(68.8f, 28.4f, -90, 5);
            NoticeBoard(68.8f, 18.4f, -90, 2);
            Bench(68.5f, 37.6f, 90);
            Bench(68.5f, 28.4f, 90);
            // Desk barricades break up the long corridor.
            Desk(67.1f, 45.6f, 96);
            FallenDesk(67.2f, 44.6f, 80);
            P("ER_WoodenShelf_A", 66.95f, 20.4f, 4, 0.9f);
            FallenDesk(66.9f, 21.3f, 94);
            P("ER_MetalChair_A", 67.4f, 41f, 100, 0.95f);
            P("ER_MetalChair_A", 67f, 25.4f, 20, 0.95f);
            P("ER_FurnitureDebrisPile_A", 67f, 9.2f, 60, 0.9f);
            // Recreation area.
            P("ER_Sofa_A", 63.4f, 38.4f, 180, 0.55f);
            P("ER_Armchair_A", 61.2f, 38.2f, -30, 0.9f);
            P("ER_WoodenTable_B", 63.4f, 36.8f, 0, 0.8f);
            P("ER_RedCarpet_B", 63.2f, 35.8f, 0, 0.7f, 0.012f);
            PingPong(63.4f, 32.6f);
            Plant(60.6f, 30.7f);
            Plant(65.4f, 30.7f);
            Plant(60.6f, 36.6f);
            P("ER_Television_B", 65.4f, 38.4f, 200, 0.9f);
            Point(67.5f, 2.4f, 48f, Cool, 3f, 7f);
            Point(63.5f, 2.4f, 35f, Warm, 4.5f, 8f);
            Point(67.5f, 2.4f, 24f, Cool, 3f, 7f);
            Point(67.5f, 2.4f, 11f, Warm, 3f, 7f);
        }

        // ---------------------------------------------------------------- classrooms

        static void MathClass()
        {
            Group("Class 1 Mathematics");
            Blackboard(6.2f, 57f, 90, "2x + 5 = 11\nx = 3");
            TeacherDesk(8f, 58.3f, 90);
            P("ER_WoodenChair_A", 7.1f, 58.3f, 90, 0.95f);
            for (int i = 0; i < 4; i++)
            {
                DeskSet(9.9f + i * 1.35f, 58.6f, -90);
                DeskSet(9.9f + i * 1.35f, 56.1f, -90);
            }
            Bookcase(13.3f, 54.35f, 0);
            Portraits(9f, 59.84f, 0);
            Plant(6.7f, 54.7f);
            Globe(8f, 57.8f, 0.77f);
            Point(10.5f, 2.4f, 57f, Cool, 3f, 8f);
        }

        static void HistoryClass()
        {
            Group("Class 2 History");
            Blackboard(23.8f, 57f, -90, "1812\n1905\n1961");
            TeacherDesk(22f, 58.3f, -90);
            P("ER_WoodenChair_A", 22.9f, 58.3f, -90, 0.95f);
            for (int i = 0; i < 4; i++) DeskSet(20f - i * 1.35f, 58.6f, 90);
            DeskSet(20f, 56f, 84);
            DeskSet(18.4f, 56.2f, 100);
            FallenDesk(16.8f, 56f, 20);
            P("ER_MetalChair_A", 17.2f, 55f, 250, 0.95f);
            Bookcase(15.25f, 55.4f, 90);
            MapPanel(17.6f, 54.2f, 0);
            Plant(23.3f, 54.7f);
            Point(19.5f, 2.4f, 57f, Cool, 3f, 8f);
        }

        static void PrimaryClass()
        {
            Group("Class 3 Primary");
            Blackboard(24.2f, 57f, 90, "A B C D\n2 + 2 = 4");
            TeacherDesk(26f, 58.5f, 90);
            P("ER_WoodenChair_A", 25.1f, 58.5f, 90, 0.95f);
            P("ER_RedCarpet_B", 30.6f, 56.3f, 0, 0.55f, 0.012f);
            for (int i = 0; i < 3; i++) DeskSet(27.8f + i * 1.5f, 58.5f, -90);
            DeskSet(27.6f, 55.9f, -100);
            for (int i = 0; i < 9; i++) ToyBlock(30.6f, 56.3f, i);
            Bookcase(32.75f, 58f, -90);
            Bookcase(32.75f, 56.1f, -90);
            P("ER_WoodenStorageChest_A", 32.4f, 54.7f, -90, 0.9f);
            Globe(26f, 58.1f, 0.77f);
            Plant(24.7f, 54.7f);
            Point(28.5f, 2.4f, 57f, Warm, 3f, 8f);
        }

        static void Workshop()
        {
            Group("Workshop");
            for (int i = 0; i < 3; i++)
            {
                P("ER_Workbench_A", 36f + i * 2.6f, 58.4f, 180, 1.2f);
                P("ER_WorkshopStool_A", 36f + i * 2.6f, 57.2f, 0, 0.6f);
                P("ER_Workbench_A", 36f + i * 2.6f, 55.9f, 180, 1.2f);
            }
            P("ER_MechanicWorkbench_A", 43.6f, 59.3f, 180, 1.6f);
            P("ER_ToolPegboard_A", 33.3f, 57.4f, 90, 1.5f, 1f);
            P("ER_ToolPegboard_A", 33.3f, 58.7f, 90, 1.5f, 1f);
            P("ER_ToolCabinet_A", 33.8f, 55.4f, 90, 1.2f);
            P("ER_WoodPlankPile_A", 43.8f, 57.4f, 90, 0.6f);
            P("ER_AirCompressor_A", 41f, 54.9f, 0, 0.8f);
            P("ER_WoodScrapPile_A", 39.4f, 54.8f, 0, 0.9f);
            Point(39f, 2.4f, 57f, Warm, 5f, 9f);
        }

        static void Library()
        {
            Group("Library");
            foreach (float x in new[] { 55.4f, 57.2f, 59f })
            foreach (float z in new[] { 58.6f, 56.7f })
            {
                Bookcase(x - 0.21f, z, -90);
                Bookcase(x + 0.21f, z, 90);
            }
            for (int i = 0; i < 2; i++)
            {
                P("ER_WoodenTable_A", 63.4f, 58.4f - i * 2.2f, 0, 0.7f);
                for (int j = 0; j < 2; j++) P("ER_WoodenChair_A", 62.8f + j * 1.1f, 57.5f - i * 2.2f, 0, 0.95f);
            }
            P("ER_BookPile_A", 63.2f, 58.4f, 20, 0.6f, 0.71f);
            P("ER_BookPile_A", 64f, 56.2f, 70, 0.6f, 0.71f);
            P("ER_BookPile_A", 58.1f, 57.4f, 120, 0.8f);
            P("ER_BookPile_A", 56.3f, 58.9f, 50, 0.8f);
            P("ER_BookPile_A", 60.4f, 56.2f, 10, 0.7f);
            TeacherDesk(59.4f, 54.9f, 90);
            P("ER_WoodenChair_A", 58.4f, 54.9f, 90, 0.95f);
            P("ER_FloorLamp_A", 65.4f, 59.2f, 0, 0.9f);
            Portraits(60f, 59.84f, 1);
            Point(57.6f, 2.5f, 57.6f, Warm, 4f, 8f);
            Point(63.4f, 2.3f, 57f, Warm, 5f, 7f);
        }

        static void ComputerClass()
        {
            Group("Class 4 Computers");
            for (int i = 0; i < 4; i++)
            {
                ComputerDesk(69.4f + i * 1.9f, 58.6f, 180);
                ComputerDesk(69.4f + i * 1.9f, 55.9f, 180);
            }
            Blackboard(66.2f, 57.4f, 90, "10 PRINT X\n20 GOTO 10");
            TeacherDesk(67.4f, 58.6f, 90);
            P("ER_ElectricalCabinet_C", 77.3f, 54.8f, -90, 1.2f);
            P("ER_FilingCabinet_A", 70.4f, 54.6f, 0, 0.8f);
            P("ER_UtilityCabinet_A", 74f, 54.4f, 0, 1.5f);
            Plant(66.7f, 55.6f);
            Point(70f, 2.4f, 57.3f, Cool, 4f, 8f);
            Point(75f, 2.4f, 57.3f, Cool, 4f, 8f);
        }

        static void PhysicsClass()
        {
            Group("Class 5 Physics");
            Blackboard(73.5f, 53.8f, 180, "F = m a\nE = m c c");
            TeacherDesk(74.6f, 52.3f, 180);
            P("ER_WoodenChair_A", 74.6f, 53.2f, 180, 0.95f);
            P("ER_CarBattery_A", 74.3f, 52.3f, 10, 0.45f, 0.77f);
            foreach (float x in new[] { 71.6f, 73.8f, 76f })
            foreach (float z in new[] { 50.9f, 49.4f }) DeskSet(x, z, 0);
            P("ER_WoodenCabinet_A", 70f, 53.5f, 180, 0.9f);
            Globe(70f, 53.4f, 1.8f);
            Portraits(76.4f, 53.84f, 1);
            Plant(77.5f, 53.3f);
            Point(73.5f, 2.4f, 51f, Cool, 3.5f, 8f);
        }

        static void ChemistryClass()
        {
            Group("Class 6 Chemistry");
            Blackboard(73.5f, 47.8f, 180, "2H2 + O2 = 2H2O");
            PeriodicTable(76.6f, 47.8f, 180);
            // Demonstration bench with lab glass.
            LabBench(73.6f, 46.2f, 180);
            P("ER_MedicalLabTray_A", 73f, 46.2f, 180, 0.6f, 0.9f);
            Flasks(74.3f, 46.2f, 0.9f);
            foreach (float x in new[] { 72f, 75f })
            foreach (float z in new[] { 44.7f, 43.1f })
            {
                LabBench(x, z, 0);
                Flasks(x + 0.5f, z, 0.9f);
                P("ER_WorkshopStool_A", x - 0.5f, z - 0.75f, 0, 0.6f);
            }
            P("ER_MedicineCabinet_A", 70f, 47.5f, 180, 1f);
            P("ER_MedicineCabinet_A", 71f, 47.5f, 180, 1f);
            P("ER_PedestalSink_A", 69.6f, 43.4f, 90, 0.8f);
            Fluid(77f, 43.2f, 0.9f, 0.6f);
            Point(73.5f, 2.4f, 45f, Cool, 3.5f, 8f);
        }

        static void GeographyClass()
        {
            Group("Class 7 Geography");
            Blackboard(72.4f, 41.8f, 180, "NORTH\nSOUTH");
            MapPanel(75.8f, 41.8f, 180);
            TeacherDesk(74.6f, 40.4f, 180);
            P("ER_WoodenChair_A", 74.6f, 41.2f, 180, 0.95f);
            Globe(75f, 40.4f, 0.77f);
            foreach (float x in new[] { 71.6f, 73.8f, 76f }) DeskSet(x, 38.9f, 0);
            DeskSet(71.6f, 37.4f, 8);
            DeskSet(76f, 37.4f, -5);
            FallenDesk(73.8f, 37.3f, 30);
            P("ER_MetalChair_A", 72.8f, 36.8f, 130, 0.95f);
            Bookcase(69.35f, 37.6f, 90);
            Plant(77.5f, 41.3f);
            Point(73.5f, 2.4f, 39f, Cool, 3.5f, 8f);
        }

        static void WreckedClass()
        {
            // Someone lived here for a while.
            Group("Class 8 Shelter");
            Blackboard(73.5f, 29.8f, 180, "DAY 27\nSTAY INSIDE");
            FallenDesk(71f, 27.4f, 90);
            FallenDesk(71.2f, 28.6f, 75);
            Desk(70.8f, 27.9f, 92);
            P("ER_FurnitureDebrisPile_A", 70.4f, 29.1f, 0, 0.8f);
            P("ER_Mattress_A", 76.6f, 28.8f, 90, 1.1f);
            P("ER_SleepingBag_Open_A", 76.4f, 27.2f, 180, 0.9f);
            P("ER_CampingTent_A", 75.8f, 25.2f, -90, 0.8f);
            Desk(73.6f, 28.4f, 180);
            P("ER_PortableRadio_A", 73.6f, 28.4f, 180, 0.4f, 0.77f);
            P("ER_FoodCanCluster_A", 73f, 26.8f, 30, 0.5f);
            P("ER_MetalDrum_B", 72.6f, 25.6f, 0, 0.8f);
            Sphere("Embers", 72.6f, 0.77f, 25.6f, new Vector3(0.45f, 0.08f, 0.45f), ledAmber);
            P("ER_MetalChair_A", 71.7f, 25.2f, 90, 0.95f);
            P("ER_JerryCan_A", 77.4f, 29.5f, 60, 0.5f);
            P("ER_ShippingBox_C", 74.8f, 29.3f, 15, 0.7f);
            Point(72.6f, 1.4f, 25.6f, Amber, 8f, 7f, true);
        }

        // ---------------------------------------------------------------- services

        static void Toilets()
        {
            Group("Toilets");
            for (int i = 0; i < 4; i++) Stall(24.9f, 50.3f - i * 1.15f, 90);
            foreach (float x in new[] { 27f, 28f, 29f }) P("ER_PedestalSink_A", x, 50.5f, 180, 0.8f);
            Puddle(27.2f, 47.4f, 1.8f, 2);
            for (int i = 0; i < 5; i++)
            {
                Stall(72.6f + i * 1.1f, 35.2f, 180);
                Stall(72.6f + i * 1.1f, 32.2f, 180);
            }
            foreach (float x in new[] { 70.4f, 71.4f })
            {
                P("ER_PedestalSink_A", x, 35.5f, 180, 0.8f);
                P("ER_PedestalSink_A", x, 32.5f, 180, 0.8f);
            }
            P("ER_BathroomDebrisPile_A", 76.8f, 33.7f, 20, 0.5f);
            Puddle(74f, 30.9f, 1.6f, 4);
            Point(27f, 2.3f, 48f, Cool, 3.5f, 6f);
            Point(73.5f, 2.3f, 34.2f, Cool, 3.5f, 6f);
            Point(73.5f, 2.3f, 31.2f, Cool, 3.5f, 6f);
        }

        static void StaffRoom()
        {
            Group("Staff Room");
            P("ER_WoodenTable_A", 73.6f, 20.6f, 0, 0.85f);
            foreach (float x in new[] { 72.8f, 74.4f })
            {
                P("ER_WoodenChair_A", x, 21.8f, 180, 0.95f);
                P("ER_WoodenChair_A", x, 19.5f, 0, 0.95f);
            }
            P("ER_BookPile_A", 73.2f, 20.6f, 10, 0.6f, 0.86f);
            P("ER_CoffeeStation_A", 74.3f, 20.7f, 180, 0.5f, 0.86f);
            P("ER_WoodenCabinet_A", 71.4f, 23.4f, 180, 0.9f);
            Bookcase(73.4f, 23.65f, 180);
            Bookcase(75.3f, 23.65f, 180);
            P("ER_Sofa_A", 76.9f, 20.8f, -90, 0.6f);
            P("ER_Refrigerator_A", 69.8f, 18.8f, 90, 1f);
            CoatRack(71.4f, 18.7f);
            Plant(77.3f, 23.3f);
            NoticeBoard(76.8f, 18.2f, 0, 4);
            Point(73.6f, 2.4f, 21f, Warm, 5f, 8f);
        }

        static void Offices()
        {
            Group("Offices");
            // Secretary.
            TeacherDesk(70.1f, 13.8f, 0);
            P("ER_WoodenChair_A", 70.1f, 12.9f, 0, 0.95f);
            P("ER_ComputerTerminal_A", 70.4f, 13.8f, 0, 0.5f, 0.77f);
            P("ER_FilingCabinet_A", 71.4f, 17.3f, 180, 0.9f);
            P("ER_FilingCabinet_A", 70.5f, 17.3f, 180, 0.9f);
            // Headmaster.
            P("ER_RedCarpet_A", 75f, 14.9f, 0, 0.85f, 0.012f);
            HeadmasterDesk(75.4f, 15.6f, 180);
            P("ER_Armchair_A", 75.4f, 16.8f, 0, 0.95f);
            foreach (float x in new[] { 74.6f, 76.2f }) P("ER_WoodenChair_A", x, 14.2f, 0, 0.95f);
            Bookcase(73.4f, 17.65f, 180);
            Bookcase(76.9f, 17.65f, 180);
            Cylinder("Flag Pole", 74.95f, 0f, 17.5f, 0.05f, 2.3f, yellow);
            Box("Flag", 75.15f, 1.3f, 17.5f, 0.4f, 0.95f, 0.06f, red);
            P("ER_SecureCargoContainer_A", 72.7f, 15.4f, 90, 0.35f);
            P("ER_Sofa_A", 75.2f, 12.8f, 0, 0.5f);
            P("ER_FloorLamp_A", 77.3f, 12.8f, 0, 0.85f);
            Globe(76f, 15.6f, 0.8f);
            Plant(77.4f, 14.3f);
            Point(70.5f, 2.4f, 15f, Warm, 3.5f, 6f);
            Point(75.2f, 2.4f, 15.2f, Warm, 5.5f, 8f);
        }

        static void NurseRoom()
        {
            Group("Nurse");
            for (int i = 0; i < 2; i++)
            {
                P("ER_MetalBed_A", 74.2f + i * 2.6f, 10.6f, 180, 0.95f);
                P("ER_MedicalPrivacyScreen_A", 75.5f, 10.8f - i * 1.4f, 90, 1.5f);
            }
            TeacherDesk(71f, 7.6f, 0);
            P("ER_WoodenChair_A", 71f, 6.7f, 0, 0.95f);
            P("ER_MedicineCabinet_A", 71f, 11.5f, 180, 1f);
            P("ER_MedicineCabinet_A", 72f, 11.5f, 180, 1f);
            P("ER_InstrumentCart_A", 73.2f, 8.4f, 20, 0.9f);
            P("ER_PedestalSink_A", 77.3f, 7.4f, -90, 0.8f);
            Point(73.5f, 2.4f, 9f, Cool, 5f, 8f);
        }

        static void Kitchen()
        {
            Group("Kitchen");
            for (int i = 0; i < 2; i++)
            {
                P("ER_KitchenStove_A", 8.2f + i * 1.5f, 40.6f, 180, 0.75f);
                P("ER_KitchenStove_A", 8.2f + i * 1.5f, 39.2f, 0, 0.75f);
                P("ER_Refrigerator_B", 7f + i * 1.1f, 44.2f, 180, 0.95f);
            }
            P("ER_KitchenSinkCabinet_A", 10.2f, 44.2f, 180, 0.8f);
            foreach (float z in new[] { 34.8f, 36.75f }) P("ER_KitchenBaseCabinet_A", 11.3f, z, -90, 0.95f);
            P("ER_StoreShelf_SingleSided_A", 8f, 33.7f, 0, 0.9f);
            P("ER_StoreShelf_SingleSided_A", 9.8f, 33.7f, 0, 0.9f);
            P("ER_FoodCanCluster_A", 11.3f, 35.2f, 20, 0.5f, 0.58f);
            P("ER_WoodenBox_C", 6.9f, 34.8f, 10, 0.8f);
            P("ER_ShippingBox_A", 6.9f, 42.2f, 30, 0.7f);
            P("ER_BrokenTilePile_A", 9f, 36.6f, 10, 0.6f);
            Point(9f, 2.4f, 41.6f, Cool, 4f, 7f);
            Point(9f, 2.4f, 36f, Cool, 4f, 7f);
        }

        static void Canteen()
        {
            Group("Canteen");
            // Serving line in front of the kitchen hatch.
            for (int i = 0; i < 4; i++) ServingCounter(13.6f, 35.2f + i * 1.42f, 90);
            foreach (float x in new[] { 17.2f, 20.4f, 23.6f, 26.8f })
            foreach (float z in new[] { 42.7f, 39f, 35.4f }) CanteenTable(x, z);
            P("ER_FoodCanCluster_A", 17.4f, 42.7f, 20, 0.4f, 0.75f);
            P("ER_FoodCanCluster_A", 23.4f, 39f, 80, 0.4f, 0.75f);
            NoticeBoard(25.8f, 44.8f, 180, 5);
            P("ER_Refrigerator_A", 13.2f, 44.2f, 180, 1.1f);
            P("ER_VendingMachine_A", 28.6f, 44.3f, 180, 1.4f);
            Plant(29.3f, 37.6f);
            Plant(14.6f, 33.7f);
            foreach (float x in new[] { 18.8f, 25.2f }) Box("Column", x, 0f, 37.2f, 0.4f, 2.55f, 0.4f, plaster);
            Point(16.6f, 2.5f, 39f, Warm, 5f, 9f);
            Point(25.2f, 2.5f, 39.4f, Warm, 5f, 9f);
        }

        static void AssemblyHall()
        {
            Group("Assembly Hall");
            Box("Stage", 9f, 0f, 27f, 5.7f, 0.6f, 11.7f, wood);
            Box("Stage Front", 11.9f, 0f, 27f, 0.1f, 0.62f, 11.7f, darkWood);
            foreach (float z in new[] { 22.2f, 31.8f })
            {
                Box("Stage Step", 12.2f, 0f, z, 0.5f, 0.4f, 1.4f, darkWood);
                Box("Stage Step", 12.7f, 0f, z, 0.5f, 0.2f, 1.4f, darkWood);
            }
            // Folded curtains on both sides and a backdrop.
            for (int i = 0; i < 7; i++)
            {
                Cylinder("Curtain", 11.5f + 0.1f * (i % 2), 0.6f, 21.4f + i * 0.24f, 0.3f, 2.3f, red);
                Cylinder("Curtain", 11.5f + 0.1f * (i % 2), 0.6f, 32.6f - i * 0.24f, 0.3f, 2.3f, red);
            }
            for (int i = 0; i < 34; i++) Cylinder("Backdrop", 6.4f + 0.08f * (i % 2), 0.6f, 21.4f + i * 0.34f, 0.36f, 2f, red);
            Box("Curtain Rail", 11.55f, 2.88f, 27f, 0.05f, 0.05f, 11.7f, metal);
            Piano(8.2f, 30.6f, 120);
            Lectern(10.6f, 24.4f, 90);
            P("ER_WoodenChair_A", 9.2f, 29.8f, -60, 0.95f, 0.6f);
            for (int i = 0; i < 3; i++) P("ER_WoodenChair_A", 8f, 25.4f + i * 0.9f, 90, 0.95f, 0.6f);

            for (int i = 0; i < 12; i++)
            {
                SeatRow(15f + i * 1.12f, 22.9f);
                SeatRow(15f + i * 1.12f, 25.1f);
                SeatRow(15f + i * 1.12f, 28.9f);
                SeatRow(15f + i * 1.12f, 31.1f);
            }
            Point(10f, 2.6f, 27f, Warm, 9f, 8f, true);
            Point(17f, 2.5f, 27f, Warm, 4f, 8f);
            Point(25f, 2.5f, 27f, Warm, 4f, 8f);
        }

        static void Gym()
        {
            Group("Gym");
            CourtLines(15f, 13.2f, 16f, 11.6f);
            Hoop(6.2f, 13.2f, 90);
            Hoop(23.8f, 13.2f, -90);
            for (int i = 0; i < 6; i++) WallBars(8.4f + i * 1.05f, 20.75f, 180);
            GymHorse(16.6f, 19.6f, 90);
            for (int i = 0; i < 2; i++) Box("Mat", 18.6f + i * 2.1f, 0f, 19.8f, 2f, 0.12f, 1.2f, i == 0 ? blue : green);
            for (int i = 0; i < 3; i++) GymBench(9.6f + i * 3.4f, 6.9f, 0);
            foreach (float z in new[] { 8.6f, 17.6f }) Cylinder("Net Post", 15f, 0f, z, 0.1f, 2.3f, metal);
            VolleyballNet(15f, 13.1f);
            Ball(11.4f, 10.2f); Ball(18.8f, 16.4f); Ball(21.8f, 8.2f); Ball(20.6f, 18.4f);
            // Evacuation camp leftovers in the corner.
            P("ER_MetalBed_A", 7.6f, 9.4f, 0, 0.95f);
            P("ER_Mattress_A", 9.4f, 9f, 0, 1.1f);
            P("ER_MetalBed_A", 7.6f, 12.2f, 0, 0.95f);
            P("ER_Mattress_A", 9.5f, 11.4f, 12, 1.1f);
            P("ER_SleepingBag_Open_A", 11.6f, 8.8f, 90, 0.9f);
            P("ER_SleepingBag_A", 11.4f, 10.6f, 70, 0.8f);
            P("ER_FoodCanCluster_A", 10.4f, 10.2f, 10, 0.5f);
            P("ER_WoodenCrate_A", 7.1f, 14.4f, 80, 0.8f);
            P("ER_JerryCan_A", 12.8f, 7.8f, 30, 0.5f);
            Scoreboard(19.8f, 20.82f, 180);
            Ball(17.2f, 8.4f); Ball(13.4f, 17.2f);
            P("ER_MetalChair_A", 21.8f, 19.4f, 200, 0.85f);
            P("ER_FurnitureDebrisPile_A", 22.4f, 7.4f, 30, 0.9f);
            P("ER_ShippingBox_A", 7f, 7.2f, 20, 0.7f);
            Point(10.5f, 2.6f, 13.5f, Warm, 5f, 10f);
            Point(19.5f, 2.6f, 13.5f, Warm, 5f, 10f);
        }

        static void GymRooms()
        {
            Group("Changing Room and Gym Store");
            for (int i = 0; i < 6; i++) P("ER_MetalLocker_A", 25f + i * 0.74f, 20.5f, 180, 1.8f);
            GymBench(27.2f, 18.2f, 0);
            for (int i = 0; i < 3; i++) P("ER_MetalLocker_A", 26.4f + i * 0.74f, 15.5f, 0, 1.8f);
            P("ER_MetalLocker_A", 24.7f, 16.6f, 90, 1.8f);
            GymHorse(28.6f, 10.8f, 0);
            for (int i = 0; i < 5; i++) Box("Mat", 26.4f, i * 0.13f, 7.2f, 2f, 0.12f, 1.2f, i % 2 == 0 ? blue : green);
            P("ER_StoreShelf_SingleSided_A", 29.4f, 7.6f, -90, 0.9f);
            for (int i = 0; i < 5; i++) Ball(27.2f + (i % 3) * 0.32f, 10.9f + (i / 3) * 0.32f);
            GymBench(25.8f, 11.5f, 0);
            Point(27f, 2.3f, 18f, Cool, 4f, 7f);
            Point(27f, 2.3f, 9f, Warm, 4f, 7f);
        }
    }
}
