using System.Collections.Generic;
using UnityEngine;
using static SceneBuilder.Editor.SceneKit;

namespace SceneBuilder.Editor
{
    // Environment-only look-dev level: an underground motor pool built around one vehicle route.
    // Ramp -> winding drive lane -> wide gates -> big halls with vehicles parked nose to the gate.
    // Vehicles, containers and the offset lane partitions keep the sight lines short.
    internal static class MilitaryGarageBuilder
    {
        // U ramp to the surface, a/b/d drive lane, A/B/C parking halls, W repair hall, T parts store,
        // F fuel point, K guard room, Q crew room.
        static readonly string[] Map =
        {
            "........UUU........",
            "........UUU..TTTTTT",
            "AAAAAAA.UUU..TTTTTT",
            "AAAAAAAaaaaaWWWWWWW",
            "AAAAAAAaaaaaWWWWWWW",
            "AAAAAAAaaaaaWWWWWWW",
            ".BBBBBBaaaaaWWWWWWW",
            ".BBBBBBaaaaaWWWWWWW",
            ".BBBBBBbbbbbFFFFFF.",
            ".BBBBBBbbbbbFFFFFF.",
            ".BBBBBBbbbbbFFFFFF.",
            "CCCCCCCbbbbbFFFFFF.",
            "CCCCCCCdddddKKKQQQQ",
            "CCCCCCCdddddKKKQQQQ",
            "CCCCCCCdddddKKKQQQQ",
            "CCCCCCCddddd.......",
        };

        static readonly HashSet<string> Doors = new HashSet<string>
        {
            "10,3,S", "2,15,S", "7,14,S", "13,11,E", "13,14,E", "11,16,S",
        };

        // Every vehicle gate is two or three cells wide.
        static readonly HashSet<string> Openings = new HashSet<string>
        {
            "2,8,S", "2,9,S", "2,10,S", "3,6,E", "4,6,E", "5,6,E", "6,6,E", "7,6,E", "9,6,E", "10,6,E", "13,6,E", "14,6,E",
            "4,11,E", "5,11,E", "9,11,E", "10,11,E", "7,10,S", "7,11,S", "11,7,S", "11,8,S", "5,2,S",
        };

        internal static readonly SceneRecipe Recipe = new SceneRecipe
        {
            Name = "Military Garage",
            Description = "Underground motor pool: a surface ramp, a winding drive lane and cluttered halls with vehicles parked nose to " +
                          "the gates. 57 x 48 m, environment only.",
            ScenePath = "Assets/Scenes/Concepts/MilitaryGarage_Environment.unity",
            RenderFolder = "LevelDesign/MilitaryGarage",
            Build = () => BuildScene(Recipe, Map, Doors, Openings, 21, Compose),
            Render = () => RenderShots(Recipe),
            Shots = new[]
            {
                new SceneShot("00_overview", 28f, 22f, 66f), new SceneShot("01_ramp", 28.5f, 40f, 22f),
                new SceneShot("02_hall_a", 10.5f, 35.5f, 21f), new SceneShot("03_hall_b", 12f, 22f, 23f),
                new SceneShot("04_hall_c", 10.5f, 7.5f, 23f), new SceneShot("05_lane_north", 28.5f, 31f, 20f),
                new SceneShot("06_lane_middle", 28.5f, 18f, 19f), new SceneShot("07_lane_south", 28.5f, 6f, 19f),
                new SceneShot("08_repair", 46.5f, 31.5f, 22f), new SceneShot("09_parts", 48f, 42f, 16f),
                new SceneShot("10_fuel", 45f, 18f, 19f), new SceneShot("11_crew", 46.5f, 7.5f, 18f),
                new SceneShot("12_game_view", 19f, 25.5f, 14.6f),
            },
        };

        static Material paint, tyreTrack, oil;

        static void Compose()
        {
            paint = Lit("FloorPaint", new Color(0.62f, 0.6f, 0.54f), 0f, 0.15f);
            tyreTrack = Lit("TyreTrack", new Color(0.05f, 0.04f, 0.03f, 0.3f), 0f, 0.1f, default, true);
            oil = Lit("OilStain", new Color(0.02f, 0.02f, 0.025f, 0.6f), 0f, 0.4f, default, true);

            Atmosphere(new Vector3(19f, 0, 25.5f));
            Floors(FloorKey);
            Walls(new Dictionary<char, Material>
            {
                ['U'] = Wall("Garage"), ['a'] = Wall("Garage"), ['b'] = Wall("Garage"), ['d'] = Wall("Garage"),
                ['A'] = Wall("Garage"), ['B'] = Wall("Garage"), ['C'] = Wall("Garage"), ['F'] = Wall("Garage"),
                ['W'] = Wall("Garage"), ['T'] = Wall("Military"), ['K'] = Wall("Military"), ['Q'] = Wall("Military"),
            }, "KQTWABCFUabd.");
            RockShell();
            Ramp();
            HallA();
            HallB();
            HallC();
            LaneNorth();
            LaneMiddle();
            LaneSouth();
            Repair();
            Parts();
            FuelPoint();
            GuardRoom();
            CrewRoom();
            Routes();
            Debris();
            Litter(room => room == 'U' ? 0 : room == 'A' || room == 'B' || room == 'C' ? 0.9 : 0.5);
        }

        static string FloorKey(char room)
        {
            double roll = random.NextDouble();
            switch (room)
            {
                case 'A': case 'B': case 'C': return "asphalt/T_Asphalt01|6";
                case 'W': return "T_Floor_05|3";
                case 'T': case 'K': return "T_Floor_01_04|3";
                case 'Q': return "T_Wall_Floor12|3";
                default: return roll < 0.75 ? "T_Floor_01_04|3" : roll < 0.9 ? "T_Floor_01_03|3" : "T_Floor_01_05|3";
            }
        }

        // ---------------------------------------------------------------- vehicle route

        static void Ramp()
        {
            Group("Ramp");
            RampSlab("Ramp", 28.5f, 8.7f, 0f, concrete);
            RampSlab("Ramp Edge", 24.6f, 0.3f, 0.02f, hazard);
            RampSlab("Ramp Edge", 32.4f, 0.3f, 0.02f, hazard);
            RampSlab("Ramp Wheel Track", 27.65f, 0.4f, 0.012f, tyreTrack);
            RampSlab("Ramp Wheel Track", 29.35f, 0.4f, 0.012f, tyreTrack);
            // Daylight falls in around the closed surface gate at the top.
            P("ER_MilitaryGate_A", 28.5f, 47.1f, 0, 0.84f, 2.1f);
            Point(28.5f, 5.2f, 45.6f, Cold, 14f, 11f, true);
            Point(28.5f, 3.2f, 41.5f, Cold, 6f, 8f);
            Warning(24.3f, 40.2f, 90, Amber); Warning(32.7f, 40.2f, -90, Amber);
        }

        static void Routes()
        {
            Group("Tyre Tracks");
            Track(28.5f, 39.3f, 28.4f, 36.6f, 26f, 34.6f, 21.6f, 34.2f, 20.2f, 34.2f);
            Track(28.5f, 39.3f, 28.8f, 36.8f, 31f, 34.8f, 35.4f, 34.6f, 37f, 34.8f);
            Track(28.5f, 39.3f, 28.3f, 36f, 26f, 32.6f, 25.8f, 29.6f, 28.4f, 27.4f, 31.6f, 25.6f, 32.6f, 22.5f, 32.4f, 18.5f,
                31f, 15.6f, 27.6f, 14f, 24.8f, 12.2f, 24f, 9f, 22.6f, 6.6f, 20.2f, 6f);
            Track(26f, 31.6f, 25.6f, 29.2f, 24f, 27.7f, 20.4f, 27.2f);
            Track(32.6f, 22.4f, 33f, 19.8f, 34.8f, 18.3f, 37f, 18f);
            Track(31f, 15.8f, 27.4f, 14.5f, 24f, 15.8f, 20.4f, 17.4f);
            VehicleGate(21f, 34.5f, 9f);
            VehicleGate(21f, 27f, 6f);
            VehicleGate(21f, 18f, 6f);
            VehicleGate(21f, 6f, 6f);
            VehicleGate(36f, 33f, 6f);
            VehicleGate(36f, 18f, 6f);
        }

        static void LaneNorth()
        {
            Group("Drive Lane North");
            Junk(22.6f, 37.9f, 0.8f);
            Junk(34.9f, 24.9f, 0.5f);
            P("ER_TrafficCone_A", 33.6f, 36.6f, 20, 1.3f);
            P("ER_TrafficCone_A", 27.2f, 31f, 0, 1.3f);
            P("ER_TrafficCone_A", 35f, 28.4f, 0, 1.3f);
            // A truck jack-knifed right after the ramp and closed the view between the gates.
            P("ER_MilitaryTruck_A", 31.2f, 30.6f, 125, 0.9f);
            P("ER_ShippingContainer_Gray_A", 26.2f, 25.5f, 0, 0.9f);
            Cargo(22.7f, 30.3f, 8f);
            P("ER_BarrierGate_A", 24.6f, 37.2f, 90, 1f);
            P("ER_SandbagBarricade_A", 33f, 38f, 8, 0.85f);
            P("ER_ConcreteBarrier_Damaged_A", 29.3f, 25.2f, 0, 0.8f);
            P("ER_WoodenPallet_A", 34.6f, 26.6f, 10, 0.9f);
            P("ER_ShippingBox_A", 34.4f, 26.6f, 25, 0.9f, 0.27f);
            P("ER_ShippingBox_D", 34.5f, 26.5f, 60, 0.8f, 1.17f);
            Tyres(35.2f, 38.1f, 4);
            P("ER_MetalDrum_A", 23.3f, 24.8f, 0, 0.95f);
            P("ER_JerryCan_A", 27.6f, 33.4f, 50, 0.55f);
            Column(24.4f, 33.4f);
            Column(31.4f, 36.9f);
            Label("SLOW", 28.5f, 36.4f, 10f);
            Oil(26.2f, 33.6f, 2.4f);
            Lamp(25.5f, 24.2f, 0);
            Point(24.4f, 3.2f, 34.4f, Warm, 8f, 8f);
            Point(29.6f, 3.4f, 26.6f, Warm, 9f, 9f, true);
            Point(25f, 2.9f, 28.2f, Amber, 6f, 7f);
        }

        static void LaneMiddle()
        {
            Group("Drive Lane Middle");
            Junk(22.3f, 22.9f, 0.5f);
            Junk(26.3f, 19.4f, 0.5f);
            Junk(28.4f, 12.9f, 0.5f);
            P("ER_ShippingContainer_Orange_A", 28.7f, 20.6f, 84, 0.95f);
            P("ER_ShippingContainer_Blue_A", 24.6f, 22.5f, 0, 0.9f);
            P("ER_Sedan_Wrecked_A", 34.2f, 14.5f, 84, 0.8f);
            P("ER_WoodenPallet_A", 24.6f, 19.8f, 85, 0.9f);
            P("ER_WoodenBox_E", 24.6f, 19.8f, 80, 0.75f, 0.27f);
            Tyres(22.2f, 13.2f, 3);
            Tyres(22.3f, 14.5f, 1);
            P("ER_ScrapMetalPile_A", 30.2f, 12.9f, 40, 1.2f);
            Cargo(28.7f, 16.7f, 5f);
            Column(31f, 22.6f);
            Column(26f, 17.6f);
            Oil(32.4f, 18.4f, 2.2f);
            Lamp(27f, 23.8f, 180);
            Point(33.4f, 3.4f, 21.4f, Warm, 9f, 9f, true);
            Point(24.4f, 3f, 17.4f, Warm, 7f, 8f);
            Point(31f, 2.8f, 15.4f, Amber, 6f, 7f);
        }

        static void LaneSouth()
        {
            Group("Drive Lane South");
            Junk(26.4f, 11f, 0.5f);
            Junk(30.2f, 1f, 0.5f);
            Junk(29.8f, 8.4f, 0.4f);
            P("ER_CargoLiftPlatform_A", 32.4f, 3.6f, 0, 1.1f);
            P("ER_MCrate04", 31.7f, 4.2f, 5, 1.1f, 0.45f);
            P("ER_MCrate04", 32.9f, 4.3f, -8, 1.1f, 0.45f);
            P("ER_MCrate04", 32.3f, 4.2f, 12, 1f, 1.33f);
            Stripe(32.4f, 6.2f, 5f, 0.25f); Stripe(29.7f, 3.6f, 0.25f, 5f);
            P("ER_ShippingContainer_Red_A", 31.6f, 10.6f, 0, 0.9f);
            P("ER_ShippingContainer_Gray_A", 27.6f, 4.4f, 90, 0.85f);
            P("ER_Forklift_A", 33f, 7.9f, 170, 0.6f);
            P("ER_WoodenPallet_A", 22.2f, 10.6f, 90, 0.75f);
            P("ER_WoodenBox_B", 22.2f, 10.6f, 85, 0.65f, 0.23f);
            P("ER_FuelDrum_A", 35.2f, 10.8f, 0, 0.95f);
            Cargo(28.2f, 7.6f, 85f);
            P("ER_MCrate02", 23f, 1.4f, 10, 0.9f);
            P("ER_MCrate02", 25.2f, 1.5f, -8, 0.9f);
            Column(27.4f, 9.6f);
            Label("LIFT", 31.6f, 7.3f, 7f);
            Oil(24f, 5.4f, 2f);
            Lamp(31.5f, 11.8f, 180);
            Point(32.4f, 3.2f, 6f, Amber, 8f, 8f, true);
            Point(24f, 3.1f, 8.4f, Warm, 7f, 8f);
            Point(24.6f, 2.8f, 3.6f, Warm, 4f, 6f);
        }

        // ---------------------------------------------------------------- parking halls

        static void HallA()
        {
            Group("Hall A");
            Junk(1.6f, 41f, 0.6f);
            Junk(9f, 31.8f, 0.7f);
            Junk(12.4f, 38.9f, 0.6f);
            for (int i = 0; i < 3; i++) Bay(16f, 38.9f - i * 3.1f, 8f);
            P("ER_MilitaryTruck_A", 16.4f, 37.3f, 90, 0.9f);
            P("ER_MilitaryTruck_A", 15.6f, 34.2f, 88, 0.9f);
            P("ER_MilitaryJeep_A", 17.4f, 31.5f, -3, 0.82f);
            P("ER_ArmoredPersonnelCarrier_A", 5.2f, 38.9f, 90, 0.78f);
            P("ER_MobileRadarTruck_A", 4.9f, 33.9f, 93, 0.9f);
            // Cargo unloaded between the two ranks.
            Cargo(10.4f, 38.8f, 10f);
            Cargo(10.4f, 33.4f, 80f);
            P("ER_WoodenCrate_A", 10.9f, 36f, 30, 1.1f);
            P("ER_MCrate01", 9.6f, 41.2f, 88, 1f);
            P("ER_MCrate01", 11.9f, 41.2f, 92, 1f);
            P("ER_MCrate01", 11.9f, 41.2f, 86, 0.95f, 0.7f);
            P("ER_ToolCabinet_A", 14f, 41.4f, 180, 1.3f);
            P("ER_MechanicWorkbench_A", 16f, 41.2f, 180, 1.8f);
            P("ER_StoreShelf_SingleSided_A", 18.2f, 41.4f, 180, 1f);
            Tyres(20f, 41.1f, 4);
            Tyres(1f, 36.2f, 3);
            Tyres(1f, 31.2f, 2);
            P("ER_FuelDrum_A", 12.6f, 30.9f, 0, 0.95f);
            P("ER_FuelDrum_A", 13.5f, 30.8f, 40, 0.95f);
            P("ER_JerryCan_A", 12f, 31.8f, 70, 0.55f);
            Column(12f, 36.2f);
            Column(8.8f, 36.2f);
            Oil(13.4f, 35.8f, 2f); Oil(9f, 37.6f, 1.6f);
            Label("A", 19.4f, 39.9f, 18f);
            Lamp(5f, 41.8f, 180); Lamp(14f, 41.8f, 180);
            Point(4.6f, 3.6f, 36.2f, Cool, 8f, 9f);
            Point(11f, 3.3f, 35f, Warm, 9f, 9f, true);
            Point(18.4f, 3.6f, 40f, Warm, 6f, 7f);
            Point(19f, 3.4f, 33f, Amber, 7f, 7f);
        }

        static void HallB()
        {
            Group("Hall B");
            Junk(11.4f, 21.2f, 0.7f);
            Junk(9f, 19.2f, 0.5f);
            Junk(8.4f, 29.2f, 0.5f);
            Junk(19.6f, 29.2f, 0.4f);
            Junk(19.8f, 15.6f, 0.4f);
            Junk(11.6f, 16f, 0.5f);
            for (int i = 0; i < 2; i++) Bay(16.2f, 29.6f - i * 3.5f, 7.6f);
            for (int i = 0; i < 2; i++) Bay(16.2f, 20.9f - i * 2.8f, 7.6f);
            P("ER_TankerTruck_A", 16f, 27.9f, 0, 0.74f);
            P("ER_DeliveryVan_A", 16.6f, 24.8f, 3, 0.9f);
            P("ER_FlatbedTruck_A", 15.6f, 19.7f, -2, 0.84f);
            P("ER_MilitaryTruck_A", 16.2f, 16.7f, 90, 0.88f);
            P("ER_Sedan_B", 8f, 21.6f, 28, 0.82f);
            P("ER_MilitaryJeep_A", 6f, 27.2f, -6, 0.82f);
            P("ER_Ambulance_A", 6.4f, 17f, 180, 0.76f);
            P("ER_CarEngine_A", 7.6f, 24.8f, 40, 0.8f);
            P("ER_WoodenPallet_A", 15.6f, 22.3f, 5, 0.85f);
            P("ER_ShippingBox_A", 15.2f, 22.3f, 15, 0.8f, 0.25f);
            P("ER_ShippingBox_C", 16.1f, 22.3f, 70, 0.7f, 0.25f);
            Cargo(4.3f, 24f, 85f);
            Cargo(11f, 28.3f, 5f);
            P("ER_FurnitureDebrisPile_A", 4.3f, 20f, 40, 1f);
            Tyres(19.6f, 22.5f, 3);
            Tyres(11.6f, 19f, 2);
            P("ER_FuelDrum_B", 12.3f, 17.3f, 0, 0.95f);
            P("ER_CarTire_Damaged_A", 12.9f, 25.2f, 80, 0.5f);
            P("ER_JerryCan_A", 9.5f, 25.6f, 30, 0.55f);
            Column(11f, 25.6f);
            Column(13f, 21.8f);
            Oil(10.4f, 22.6f, 2.6f); Oil(13f, 26.6f, 1.8f); Oil(9.6f, 18.6f, 1.8f);
            Label("B", 18f, 22.4f, 16f);
            Lamp(13f, 29.8f, 180); Lamp(4.6f, 29.8f, 180);
            Point(6f, 3.4f, 25f, Warm, 7f, 8f);
            Point(12.6f, 3.4f, 23.6f, Warm, 9f, 9f, true);
            Point(19.4f, 3.4f, 25.6f, Amber, 6f, 7f);
            Point(8.2f, 3.2f, 18.6f, Cool, 6f, 8f);
            Point(18.6f, 3.5f, 18.2f, Amber, 6f, 7f);
        }

        static void HallC()
        {
            Group("Hall C");
            Junk(1.4f, 13.8f, 0.7f);
            Junk(1.2f, 1.4f, 0.6f);
            Junk(12f, 12.2f, 0.7f);
            Junk(19.6f, 1.2f, 0.6f);
            Junk(11.4f, 2.2f, 0.6f);
            P("ER_WoodPlankPile_A", 1.3f, 9.8f, 0, 0.7f);
            Point(11.6f, 3.4f, 2.4f, Warm, 5f, 7f);
            for (int i = 0; i < 2; i++) Bay(15.8f, 9.4f - i * 3.4f, 8f);
            P("ER_MobileRadarTruck_A", 16.4f, 7.8f, 90, 0.9f);
            P("ER_ArmoredPersonnelCarrier_A", 15.4f, 3.7f, 88, 0.78f);
            P("ER_FireTruck_A", 5.2f, 12.6f, 4, 0.74f);
            P("ER_MilitaryTruck_A", 4.9f, 8.3f, 90, 0.88f);
            P("ER_FlatbedTruck_A", 4.9f, 4f, 182, 0.82f);
            P("ER_ShippingContainer_Green_A", 15.8f, 12.6f, 0, 0.9f);
            Cargo(10f, 5.2f, 88f);
            Cargo(10.4f, 9.6f, 10f);
            P("ER_WoodPlankPile_A", 19.8f, 12.6f, 5, 0.7f);
            Tyres(19.8f, 10.4f, 3);
            Tyres(1f, 6.2f, 4);
            Tyres(9.6f, 2.4f, 2);
            P("ER_FuelDrum_A", 12.6f, 14.3f, 0, 0.95f);
            P("ER_ScrapMetalPile_A", 9.2f, 7.4f, 30, 1.2f);
            Column(12f, 7f);
            Column(9.2f, 11.4f);
            Oil(8.6f, 10.2f, 2f); Oil(12.2f, 4.6f, 2f);
            Label("C", 19.4f, 10f, 16f);
            Lamp(5f, 14.8f, 180); Lamp(15.4f, 14.8f, 180);
            Point(5f, 3.5f, 10f, Cool, 8f, 9f);
            Point(11.4f, 3.3f, 8.2f, Warm, 9f, 9f, true);
            Point(18.8f, 3.4f, 5.6f, Amber, 7f, 7f);
            Point(15.6f, 3.4f, 10.2f, Warm, 5f, 7f);
            Point(8.4f, 2.9f, 4f, Warm, 5f, 6f);
        }

        // ---------------------------------------------------------------- service side

        static void Repair()
        {
            Group("Repair Hall");
            Junk(44f, 25.2f, 0.7f);
            Junk(50.6f, 25f, 0.6f);
            Junk(56f, 30.8f, 0.5f);
            Junk(37.3f, 25.2f, 0.6f);
            Junk(54.2f, 33.4f, 0.6f);
            Cargo(45.4f, 27.6f, 12f);
            foreach (float x in new[] { 45.6f, 49.2f })
            {
                Box("Hoist Post", x, 0, 34.4f, 0.4f, 2.7f, 0.4f, hazard);
                Box("Hoist Post", x, 0, 31.2f, 0.4f, 2.7f, 0.4f, hazard);
                Box("Hoist Arm", x, 0.8f, 32.8f, 0.3f, 0.15f, 3f, metal);
            }
            P("ER_MilitaryJeep_A", 47.4f, 32.8f, 180, 0.8f, 0.95f);
            P("ER_MilitaryTruck_A", 40.6f, 35f, -90, 0.88f);
            P("ER_FlatbedTruck_A", 40.4f, 27.8f, 176, 0.82f);
            P("ER_ArmoredPersonnelCarrier_A", 53f, 28f, -86, 0.76f);
            P("ER_CarEngine_A", 51.4f, 32.2f, 70, 1f);
            P("ER_WoodenPallet_A", 52f, 35.2f, 0, 0.9f);
            P("ER_CarEngine_A", 52f, 35.2f, 10, 0.9f, 0.27f);
            for (int i = 0; i < 2; i++)
            {
                P("ER_MechanicWorkbench_A", 50.2f + i * 2.2f, 38.2f, 180, 1.9f);
                P("ER_ToolPegboard_A", 50.2f + i * 2.2f, 38.8f, 180, 1.5f, 1.2f);
                P("ER_ToolCabinet_A", 38.4f + i * 1.4f, 38.3f, 180, 1.4f);
            }
            P("ER_AirCompressor_A", 42.8f, 38.2f, 180, 1.7f);
            P("ER_StoreShelf_SingleSided_A", 56.5f, 34.6f, -90, 1f);
            P("ER_StoreShelf_SingleSided_A", 56.5f, 32.6f, -90, 1f);
            Tyres(55.8f, 37.8f, 5);
            Tyres(56f, 36.4f, 3);
            Tyres(47f, 25.4f, 3);
            P("ER_CarBattery_A", 49f, 29.6f, 30, 0.55f);
            P("ER_JerryCan_A", 45f, 29.8f, 10, 0.55f);
            P("ER_WorkshopStool_A", 50.8f, 36.8f, 0, 0.8f);
            P("ER_ScrapMetalPile_A", 48.2f, 27.4f, 0, 1.4f);
            Column(44.4f, 36.6f);
            Column(43.6f, 31.6f);
            Stripe(47.4f, 30.4f, 5f, 0.2f); Stripe(47.4f, 35.2f, 5f, 0.2f);
            Oil(47.2f, 32.6f, 2.8f); Oil(43f, 30.6f, 2f);
            Label("REPAIR", 40.6f, 31.2f, 10f);
            Lamp(41f, 38.8f, 180); Lamp(51.4f, 38.8f, 180);
            Point(40f, 3.5f, 31f, Warm, 8f, 9f);
            Point(47.6f, 3.6f, 36.4f, Warm, 9f, 9f, true);
            Point(53.6f, 3.2f, 32.4f, Warm, 7f, 8f);
            Point(47f, 3.2f, 27.8f, Amber, 7f, 8f);
        }

        static void Parts()
        {
            Group("Parts Store");
            Cargo(40.4f, 41.6f, 4f);
            Cargo(43f, 41.4f, -6f);
            Junk(48.4f, 42.4f, 0.5f);
            Junk(56f, 40f, 0.5f);
            P("ER_WoodenPallet_A", 50.6f, 41.4f, 0, 0.9f);
            P("ER_CarEngine_A", 50.6f, 41.4f, 8, 0.9f, 0.27f);
            P("ER_MCrate01", 50.4f, 44f, 90, 0.9f);
            P("ER_MCrate01", 50.4f, 44f, 86, 0.85f, 0.64f);
            P("ER_ShippingBox_A", 52f, 44.2f, 10, 0.8f);
            P("ER_ShippingBox_C", 52.1f, 43.2f, 50, 0.7f);
            for (int i = 0; i < 4; i++) P("ER_StoreShelf_SingleSided_A", 40.2f + i * 1.9f, 44.4f, 180, 1f);
            Tyres(54f, 44.1f, 5);
            Tyres(56f, 44.1f, 4);
            Tyres(56.1f, 42.6f, 3);
            P("ER_WoodenPallet_A", 54.4f, 41.2f, 90, 0.8f);
            P("ER_CarEngine_A", 54.4f, 41.2f, 80, 0.9f, 0.24f);
            P("ER_CarBattery_A", 48.6f, 44.2f, 0, 0.55f);
            P("ER_CarBattery_A", 49.2f, 44.1f, 30, 0.55f);
            Lamp(46f, 44.8f, 180);
            Point(43.6f, 2.7f, 43.2f, Cool, 6f, 7f);
            Point(51f, 2.8f, 43f, Cool, 7f, 8f, true);
        }

        static void FuelPoint()
        {
            Group("Fuel Point");
            Junk(37.2f, 13f, 0.6f);
            Junk(47.6f, 13.2f, 0.6f);
            Tyres(52.8f, 20.8f, 3);
            P("ER_TankerTrailer_A", 47.6f, 21f, 180, 0.72f);
            P("ER_TankerTruck_A", 41.4f, 14.6f, 176, 0.72f);
            Box("Pump Island", 43f, 0, 18f, 4.4f, 0.16f, 1.3f, concrete);
            P("ER_FuelPump_B", 41.8f, 18f, 180, 1.8f, 0.16f);
            P("ER_FuelPump_B", 44.2f, 18f, 180, 1.8f, 0.16f);
            Column(43f, 18f);
            for (int i = 0; i < 4; i++)
            {
                P("ER_FuelDrum_A", 49.2f + i * 0.95f, 17.6f, i * 40f, 1f);
                P("ER_FuelDrum_B", 49.6f + i * 0.95f, 16.6f, i * 70f, 1f);
            }
            P("ER_FuelDrum_A", 49.7f, 17.1f, 20, 0.95f, 1f);
            P("ER_FuelDrum_A", 51.6f, 17.1f, 80, 0.95f, 1f);
            P("ER_SandContainer_A", 52.6f, 23.1f, 180, 0.9f);
            P("ER_MobileGenerator_A", 52.6f, 14.2f, -90, 1.8f);
            P("ER_ElectricalCabinet_D", 38.4f, 23.2f, 180, 0.95f);
            for (int i = 0; i < 4; i++) P("ER_JerryCan_A", 46.4f + i * 0.5f, 17.6f, i * 20f, 0.55f);
            PipeRun("ER_PipeBundle_Separatle_B", 46.6f, 2.1f, 23.6f, 3);
            Stripe(43f, 19.4f, 5.4f, 0.2f); Stripe(43f, 16.7f, 5.4f, 0.2f);
            Oil(47f, 18.9f, 2f);
            Oil(40f, 17.2f, 2.2f);
            Label("FUEL", 39.2f, 19.8f, 10f);
            Warning(53.7f, 19f, -90, Red);
            Point(43f, 3.3f, 19f, Amber, 9f, 9f, true);
            Point(50.4f, 3.1f, 19f, Amber, 7f, 8f);
            Point(39f, 3.2f, 14.8f, Warm, 5f, 7f);
            Point(49f, 2.8f, 14.4f, Warm, 5f, 7f);
        }

        static void GuardRoom()
        {
            Group("Guard Room");
            for (int i = 0; i < 4; i++) P("ER_MilitaryLocker_A", 37f + i * 0.85f, 11.5f, 180, 1.9f);
            P("ER_CheckoutCounter_A", 40.4f, 8.2f, 180, 0.9f);
            P("ER_MetalChair_A", 40.4f, 9.7f, 170, 1f);
            P("ER_ComputerTerminal_A", 42.4f, 11.2f, 180, 1.3f);
            P("ER_ComputerTerminal_A", 43.9f, 11.2f, 180, 1.3f);
            P("ER_WeaponWorkbench_A", 41.4f, 4.2f, 0, 1.8f);
            P("ER_FilingCabinet_A", 36.9f, 4.6f, 90, 1f);
            P("ER_WoodenBarricade_A", 43f, 7.6f, 90, 0.8f);
            Lamp(40.4f, 11.8f, 180);
            Point(40.4f, 2.7f, 8f, Warm, 7f, 8f, true);
            Point(43.2f, 1.6f, 10f, Cold, 2.5f, 4f);
        }

        static void CrewRoom()
        {
            Group("Crew Room");
            for (int i = 0; i < 2; i++)
            {
                P("ER_MetalBed_A", 52.6f + i * 2.4f, 10.7f, 180, 1f);
                P("ER_MCrate01", 52.6f + i * 2.4f, 8.9f, 90, 0.65f);
            }
            P("ER_SleepingBag_Open_A", 46.6f, 4.6f, 90, 0.9f);
            P("ER_WoodenShelf_A", 45.6f, 9.8f, 90, 0.9f);
            Junk(48.2f, 3.9f, 0.5f);
            P("ER_MilitaryLocker_A", 46f, 11.4f, 180, 1.9f);
            P("ER_MilitaryLocker_A", 46.85f, 11.4f, 180, 1.9f);
            P("ER_WoodenTable_A", 50.8f, 6.4f, 5, 0.85f);
            P("ER_WoodenChair_A", 50.2f, 7.6f, 180, 1f);
            P("ER_WoodenChair_A", 51.6f, 7.5f, 165, 1f);
            P("ER_WoodenChair_A", 48.9f, 6.2f, 85, 1f);
            P("ER_PortableRadio_A", 51.2f, 6.4f, 170, 0.5f, 0.86f);
            P("ER_Sofa_A", 56f, 5.8f, -90, 0.7f);
            P("ER_Television_A", 53.6f, 5.6f, 90, 0.9f);
            Lamp(54f, 11.8f, 180);
            Point(50.4f, 2.6f, 7.6f, Warm, 7f, 8f, true);
            Point(54.8f, 2.4f, 8f, Amber, 5f, 6f);
        }

        // Small stones scattered over the vehicle areas.
        static void Debris()
        {
            Group("Debris");
            for (int i = 0; i < 260; i++)
            {
                float x = 0.6f + (Width - 1.2f) * (float)random.NextDouble(), z = 0.6f + (Depth - 1.2f) * (float)random.NextDouble();
                char room = Room(Mathf.FloorToInt((Depth - z) / Cell), Mathf.FloorToInt(x / Cell));
                if (room == '.' || room == 'U' || room == 'K' || room == 'Q' || room == 'T') continue;
                P("ER_Debris_Rocks_0" + (1 + random.Next(9)), x, z, random.Next(360), 0.14f + 0.22f * (float)random.NextDouble());
            }
        }

        // ---------------------------------------------------------------- pieces

        // Rises 2.3 m towards the north over the depth of the ramp room.
        static void RampSlab(string name, float x, float width, float lift, Material material)
        {
            var tilt = Quaternion.Euler(-15f, 0f, 0f);
            var slab = Primitive(name, PrimitiveType.Cube, material);
            slab.transform.localScale = new Vector3(width, 0.3f, 8.9f);
            slab.transform.SetPositionAndRotation(new Vector3(x, 1.12f + lift, 43.75f) - tilt * Vector3.up * 0.15f, tilt);
        }

        static void Column(float x, float z)
        {
            Box("Column", x, 0, z, 0.7f, 2.55f, 0.7f, concrete);
            Box("Column Band", x, 0.35f, z, 0.73f, 0.55f, 0.73f, hazard);
        }

        static void Tyres(float x, float z, int count)
        {
            for (int i = 0; i < count; i++)
                P("ER_CarTire_Damaged_A", x + 0.06f * (i % 2), z - 0.05f * (i % 3), i * 50f, 0.5f, i * 0.48f);
        }

        // A loaded pallet, taller than a standing character.
        static void Cargo(float x, float z, float yaw)
        {
            P("ER_WoodenPallet_A", x, z, yaw, 1.05f);
            P("ER_WoodenBox_E", x, z, yaw + 3f, 0.8f, 0.31f);
            P("ER_WoodenBox_B", x, z, yaw - 6f, 0.75f, 1.32f);
        }

        // Painted line between parking slots; vehicles stand along X.
        static void Bay(float x, float z, float length) => Quad("Bay Line", x, 0.013f, z, length, 0.14f, paint);

        // Irregular stain with a few drops around it.
        static void Oil(float x, float z, float size)
        {
            Blot(x, z, size * 0.5f);
            for (int i = 0; i < 4; i++)
            {
                float angle = random.Next(360) * Mathf.Deg2Rad, distance = size * (0.55f + 0.3f * (float)random.NextDouble());
                Blot(x + Mathf.Sin(angle) * distance, z + Mathf.Cos(angle) * distance, size * (0.03f + 0.07f * (float)random.NextDouble()));
            }
        }

        static void Blot(float x, float z, float radius)
        {
            const int Segments = 36;
            float a = random.Next(360), b = random.Next(360), c = random.Next(360), squash = 0.6f + 0.3f * (float)random.NextDouble();
            var vertices = new List<Vector3> { new Vector3(x, 0.012f, z) };
            var triangles = new List<int>();
            for (int i = 0; i < Segments; i++)
            {
                float angle = i * Mathf.PI * 2f / Segments;
                float edge = radius * (0.75f + 0.16f * Mathf.Sin(angle * 2f + a) + 0.1f * Mathf.Sin(angle * 3f + b) + 0.06f * Mathf.Sin(angle * 7f + c));
                vertices.Add(new Vector3(x + Mathf.Sin(angle) * edge, 0.012f, z + Mathf.Cos(angle) * edge * squash));
                triangles.AddRange(new[] { 0, i + 1, (i + 1) % Segments + 1 });
            }
            FlatMesh("Oil Stain", vertices, triangles, oil);
        }

        // A pair of smooth wheel tracks through the given x, z points.
        static void Track(params float[] route)
        {
            int count = route.Length / 2;
            Vector3 At(int i)
            {
                i = Mathf.Clamp(i, 0, count - 1);
                return new Vector3(route[i * 2], 0.016f, route[i * 2 + 1]);
            }
            var line = new List<Vector3>();
            for (int i = 0; i < count - 1; i++)
            for (int step = 0; step < 10; step++)
            {
                // Catmull-Rom spline.
                Vector3 p0 = At(i - 1), p1 = At(i), p2 = At(i + 1), p3 = At(i + 2);
                float t = step / 10f;
                line.Add(0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * (t * t) +
                                 (3f * p1 - p0 - 3f * p2 + p3) * (t * t * t)));
            }
            line.Add(At(count - 1));

            foreach (float side in new[] { -0.85f, 0.85f })
            {
                var vertices = new List<Vector3>();
                var triangles = new List<int>();
                for (int i = 0; i < line.Count; i++)
                {
                    var forward = (line[Mathf.Min(i + 1, line.Count - 1)] - line[Mathf.Max(i - 1, 0)]).normalized;
                    var right = new Vector3(forward.z, 0, -forward.x);
                    vertices.Add(line[i] + right * (side - 0.17f));
                    vertices.Add(line[i] + right * (side + 0.17f));
                    if (i == 0) continue;
                    int n = i * 2;
                    triangles.AddRange(new[] { n - 2, n, n + 1, n - 2, n + 1, n - 1 });
                }
                FlatMesh("Tyre Track", vertices, triangles, tyreTrack);
            }
        }

        static void FlatMesh(string name, List<Vector3> vertices, List<int> triangles, Material material)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.SetNormals(vertices.ConvertAll(_ => Vector3.up));
            mesh.RecalculateBounds();
            // Primitive() parents the object to the current group; only its mesh is replaced.
            var go = Primitive(name, PrimitiveType.Quad, material);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // A low heap of small workshop rubbish; nothing here blocks movement or sight.
        static void Junk(float x, float z, float radius)
        {
            (string name, float scale)[] kinds =
            {
                ("ER_WoodScrapPile_A", 0.7f), ("ER_ScrapMetalPile_A", 0.7f), ("ER_CarWheel_Damaged_A", 0.5f), ("ER_JerryCan_A", 0.5f),
                ("ER_PlasticBag_01", 0.45f), ("ER_PlasticBag_02", 0.45f), ("ER_Debris_Paper_3D_03", 1.2f), ("ER_Debris_Paper_3D_07", 1.2f),
                ("ER_ShippingBox_D", 0.5f), ("ER_BoardedPlanks_A", 0.8f), ("ER_MetalDrum_Crushed_A", 0.55f), ("ER_CarBattery_A", 0.5f),
            };
            int first = random.Next(kinds.Length);
            for (int i = 0; i < 7; i++)
            {
                // Step 5 is coprime with the list length, so one heap never repeats an item.
                var kind = kinds[(first + i * 5) % kinds.Length];
                float angle = (i * 51f + random.Next(30)) * Mathf.Deg2Rad, distance = radius * (i == 0 ? 0f : 0.55f + 0.45f * (float)random.NextDouble());
                P(kind.name, x + Mathf.Sin(angle) * distance, z + Mathf.Cos(angle) * distance, random.Next(360), kind.scale);
            }
        }

        // Yellow guard posts and a painted threshold.
        static void VehicleGate(float x, float z, float width)
        {
            Stripe(x, z, 0.3f, width - 0.7f);
            foreach (int side in new[] { -1, 1 })
            {
                float edge = z + side * (width / 2 - 0.45f);
                Cylinder("Guard Post", x + 0.55f, 0, edge, 0.24f, 1f, hazard);
                Cylinder("Guard Post", x - 0.55f, 0, edge, 0.24f, 1f, hazard);
            }
        }
    }
}
