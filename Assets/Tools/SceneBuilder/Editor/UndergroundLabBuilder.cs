using System.Collections.Generic;
using UnityEngine;
using static SceneBuilder.Editor.SceneKit;

namespace SceneBuilder.Editor
{
    // Environment-only look-dev level: a missile silo and laboratory next to a metro platform.
    internal static class UndergroundLabBuilder
    {
        // M medbay, B barracks, S storage, E power, c corridor, L lab, H missile hall, O control room,
        // X containment, C cargo, K checkpoint, G canteen, P platform, T track.
        static readonly string[] Map =
        {
            "MMMMMBBBBBBSSSSEEEEE",
            "MMMMMBBBBBBSSSSEEEEE",
            "MMMMMBBBBBBSSSSEEEEE",
            "cccccccccccccccEEEEE",
            "LLLLcHHHHHHHHHcEEEEE",
            "LLLLcHHHHHHHHHcEEEEE",
            "LLLLcHHHHHHHHHcOOOOO",
            "LLLLcHHHHHHHHHcOOOOO",
            "XXXXcHHHHHHHHHcOOOOO",
            "XXXXcccccccccccCCCCC",
            "XXXXKKKKcccGGGGCCCCC",
            "XXXXKKKKcccGGGGCCCCC",
            "PPPPPPPPPPPPPPPPPPPP",
            "PPPPPPPPPPPPPPPPPPPP",
            "TTTTTTTTTTTTTTTTTTTT",
            "TTTTTTTTTTTTTTTTTTTT",
        };

        // "row,col,side": side S is the edge to the row below, E the edge to the column on the right.
        static readonly HashSet<string> Doors = new HashSet<string>
        {
            "2,2,S", "2,6,S", "2,9,S", "2,12,S", "1,4,E", "1,14,E", "5,17,S", "7,14,E", "8,17,S",
            "3,1,S", "5,3,E", "9,3,E", "9,5,S", "11,6,S", "9,12,S", "11,13,S",
        };

        static readonly HashSet<string> Openings = new HashSet<string>
        {
            "3,14,E", "7,1,S", "6,4,E", "6,13,E", "3,8,S", "3,9,S", "3,10,S", "8,8,S", "8,9,S", "8,10,S",
            "9,14,E", "11,8,S", "11,9,S", "11,10,S", "11,16,S", "11,17,S",
        };

        internal static readonly SceneRecipe Recipe = new SceneRecipe
        {
            Name = "Underground Lab",
            Description = "Abandoned missile silo and laboratory next to a metro platform. 60 x 48 m, environment only.",
            ScenePath = "Assets/Scenes/Concepts/UndergroundLab_Environment.unity",
            RenderFolder = "LevelDesign/UndergroundLab",
            Build = () => BuildScene(Recipe, Map, Doors, Openings, 7, Compose),
            Render = () => RenderShots(Recipe),
            Shots = new[]
            {
                new SceneShot("00_overview", 30f, 22.5f, 66f), new SceneShot("01_missile_hall", 28.5f, 28f, 24f),
                new SceneShot("02_laboratory", 6f, 29.5f, 17f), new SceneShot("03_containment", 6f, 17.5f, 16f),
                new SceneShot("04_medbay", 7.5f, 43.2f, 16f), new SceneShot("05_barracks", 24f, 43.2f, 18f),
                new SceneShot("06_storage", 39f, 43.2f, 15f), new SceneShot("07_power", 52.5f, 39f, 22f),
                new SceneShot("08_control", 52.5f, 25f, 16f), new SceneShot("09_cargo", 52.5f, 16.2f, 16f),
                new SceneShot("10_checkpoint", 18f, 15f, 14.6f), new SceneShot("11_canteen", 39f, 15f, 14.6f),
                new SceneShot("12_platform", 38f, 6.5f, 22f), new SceneShot("13_tunnel", 8f, 6f, 18f),
            },
        };

        static void Compose()
        {
            Atmosphere(new Vector3(28.5f, 0, 28.5f));
            Floors(FloorKey);
            var walls = new Dictionary<char, Material>
            {
                ['L'] = Wall("Lab"), ['X'] = Wall("Containment"), ['M'] = Wall("Med"), ['G'] = Wall("Med"),
                ['B'] = Wall("Military"), ['K'] = Wall("Military"), ['S'] = Wall("Military"), ['C'] = Wall("Military"),
                ['E'] = Wall("Power"), ['O'] = Wall("Control"),
                ['c'] = Wall("Corridor"), ['H'] = Wall("Corridor"), ['P'] = Wall("Corridor"),
            };
            // The track stays open to the platform and is closed by rock outside.
            Walls(walls, "XLMEOGBKSCHPcT.", "T");
            Perimeter();
            Railway();
            MissileHall();
            Corridors();
            Laboratory();
            Containment();
            Medbay();
            Barracks();
            Storage();
            Power();
            ControlRoom();
            Cargo();
            Checkpoint();
            Canteen();
            Platform();
            Litter(room => room == 'T' ? 0 : room == 'O' || room == 'L' ? 0.55 : 0.28);
        }

        // ---------------------------------------------------------------- rooms

        static void MissileHall()
        {
            Group("Missile Hall");
            P("ER_Missile_A", 28.5f, 28.5f, 0, 1f);
            foreach (float x in new[] { 25f, 31.5f })
            {
                Box("Cradle", x, 0, 28.5f, 0.7f, 1.2f, 3.2f, metal);
                Box("Cradle Foot", x, 0, 28.5f, 1.3f, 0.25f, 4.4f, metal);
            }
            Stripe(28.5f, 24.3f, 21f, 0.22f);
            Stripe(28.5f, 32.7f, 21f, 0.22f);
            Stripe(18.1f, 28.5f, 0.22f, 8.6f);
            Stripe(38.9f, 28.5f, 0.22f, 8.6f);
            Label("SILO 04", 28.5f, 22.9f, 16f);

            P("ER_ComputerTerminal_A", 18.6f, 34.9f, 180, 1.4f);
            P("ER_ComputerTerminal_A", 20.4f, 34.9f, 180, 1.4f);
            P("ER_ElectricalCabinet_A", 16.9f, 34.9f, 180, 1.1f);
            P("ER_ElectricalCabinet_D", 36.4f, 34.8f, 180, 1.1f);
            P("ER_ElectricalPanel_A", 39.4f, 34.8f, 180, 1.1f);
            P("ER_MobileGenerator_A", 39.8f, 23.4f, 20, 2f);
            P("ER_AirCompressor_A", 16.9f, 22.8f, 90, 1.6f);
            P("ER_FuelDrum_A", 35.3f, 22.3f, 0, 1.1f);
            P("ER_FuelDrum_A", 36.3f, 22.2f, 40, 1.1f);
            P("ER_FuelDrum_B", 35.7f, 23.2f, 80, 1.1f);
            P("ER_ToolCabinet_A", 20.2f, 22.2f, 0, 1.3f);
            P("ER_Workbench_A", 22.3f, 22.1f, 0, 1.3f);
            P("ER_JerryCan_A", 22.2f, 22.1f, 25, 0.55f, 0.92f);
            P("ER_WoodenBox_B", 16.6f, 25.2f, 90, 1f);
            P("ER_WoodenCrate_A", 16.6f, 25.3f, 70, 1f, 0.9f);
            P("ER_ScrapMetalPile_A", 22.4f, 25.2f, 30, 1.2f);
            P("ER_MetalSupportPost_A", 15.6f, 35.4f, 0, 1.3f);
            P("ER_MetalSupportPost_A", 41.4f, 35.4f, 0, 1.3f);

            Lamp(20f, 35.8f, 180); Lamp(37f, 35.8f, 180);
            Spot(23f, 8f, 28.5f, new Color(1f, 0.86f, 0.66f), 90f, 14f, 88f);
            Spot(34f, 8f, 28.5f, new Color(1f, 0.86f, 0.66f), 90f, 14f, 88f);
            Point(18.5f, 2.6f, 33.8f, Cool, 5f, 8f);
            Point(38f, 2.6f, 33.8f, Warm, 5f, 8f);
            Point(38.5f, 2.4f, 23.5f, Warm, 5f, 8f);
            Point(19f, 2.4f, 23.5f, Warm, 3.5f, 8f);
        }

        static void Corridors()
        {
            Group("Corridors");
            PipeRun("ER_PipeBundle_Separatle_D", 16.5f, 2.0f, 38.6f, 2);
            PipeRun("ER_PipeBundle_Separatle_A", 22.3f, 2.0f, 38.6f, 1);
            PipeRun("ER_PipeBundle_Separatle_I", 31f, 1.9f, 38.6f, 1);
            PipeRun("ER_PipeBundle_Separatle_B", 10.5f, 1.6f, 38.65f, 2);
            PipeRun("ER_PipeBundle_Separatle_D", 18.5f, 2.0f, 20.6f, 2);
            PipeRun("ER_PipeBundle_Separatle_F", 35f, 1.8f, 20.5f, 1);
            PipeRun("ER_PipeBundle_Separatle_A", 38f, 1.9f, 20.6f, 2);

            P("ER_VendingMachine_A", 1.3f, 37.8f, 180, 1.8f);
            P("ER_FilingCabinet_A", 41f, 38.2f, 180, 0.85f);
            P("ER_ElectricalCabinet_C", 42.1f, 38.4f, 180, 1.7f);
            P("ER_WoodenBox_C", 12.8f, 22.2f, 10, 1f);
            P("ER_ShippingBox_B", 44.1f, 34.6f, 90, 0.8f);
            P("ER_ShippingBox_A", 44.2f, 34.6f, 70, 0.6f, 0.45f);
            P("ER_SandbagBarricade_A", 26.2f, 14.6f, 180, 1f);
            P("ER_SandbagBarricade_A", 31.2f, 16.6f, 180, 1f);
            P("ER_ConcreteBlockPile_B", 11.2f, 36.9f, 40, 0.6f);
            P("ER_BulletinBoard_A", 24.2f, 15.2f, 90, 1.3f, 1.0f);

            Label("A", 3.5f, 37.2f, 13f);
            Label("B", 43.4f, 37.2f, 13f);
            Label("< LAB", 16.5f, 19.2f, 10f);
            Label("CARGO >", 41f, 19.2f, 10f);

            foreach (float x in new[] { 4.5f, 13.5f, 24f, 33.8f, 42.5f }) WarmCorridorLamp(x, 38.8f, 180);
            foreach (float x in new[] { 22.8f, 34.5f, 41.8f }) WarmCorridorLamp(x, 20.8f, 180);
            Point(13.5f, 2.5f, 29.5f, Warm, 6f, 8f);
            Point(43.5f, 2.5f, 26f, Warm, 6f, 8f);
            Point(43.5f, 2.5f, 32.5f, Warm, 4.5f, 8f);
            Point(13.5f, 2.5f, 20.5f, Cool, 3f, 7f);
            Point(28.5f, 2.6f, 14.5f, Warm, 5f, 8f);
            Puddle(18f, 37.3f, 2.4f, 3); Puddle(35.5f, 19.3f, 2.2f, 5); Puddle(13.4f, 25f, 2f, 7);
        }

        static void Laboratory()
        {
            Group("Laboratory");
            foreach (float z in new[] { 26.2f, 29f, 31.8f })
            {
                P("ER_KitchenBaseCabinet_A", 0.75f, z, 90, 1.35f);
                P("ER_MedicalLabTray_A", 0.75f, z + 0.5f, 90, 0.75f, 0.81f);
            }
            P("ER_PatientMonitor_A", 0.75f, 28.4f, 90, 0.75f, 0.81f);
            P("ER_PatientMonitor_A", 0.75f, 31.1f, 90, 0.75f, 0.81f);

            P("ER_KitchenBaseCabinet_A", 5.6f, 29.4f, 0, 1.35f);
            P("ER_KitchenBaseCabinet_A", 5.6f, 28.55f, 180, 1.35f);
            P("ER_MedicalLabTray_A", 5f, 29f, 10, 0.9f, 0.81f);
            P("ER_MedicalLabTray_A", 6.3f, 28.9f, 170, 0.8f, 0.81f);
            P("ER_WorkshopStool_A", 5.2f, 27.5f, 0, 0.75f);
            P("ER_WorkshopStool_A", 6.5f, 30.5f, 60, 0.75f);

            P("ER_ComputerTerminal_A", 7.6f, 35f, 180, 1.35f);
            P("ER_ComputerTerminal_A", 9.2f, 35f, 180, 1.35f);
            P("ER_ComputerTerminal_A", 10.8f, 35f, 180, 1.35f);
            P("ER_MetalChair_A", 8.4f, 33.5f, 15, 1f);
            for (int i = 0; i < 4; i++) Server(11.35f, 24.9f + i * 1.15f, -90);
            P("ER_MedicineCabinet_A", 8.2f, 24.6f, 0, 1f);
            P("ER_InstrumentCart_A", 8.7f, 27.6f, 35, 1f);

            Capsule(1.7f, 34.3f, false);
            Label("LAB 1", 8.6f, 32f, 12f);

            Lamp(9.2f, 35.8f, 180); Lamp(0.2f, 29f, 90);
            Point(5.8f, 3f, 29.5f, Cold, 9f, 10f, true);
            Point(9.2f, 2.5f, 33.8f, Cold, 5f, 7f);
            Point(2f, 2.5f, 26.4f, Cold, 4f, 7f);
            Point(10.2f, 1.6f, 26.6f, new Color(0.35f, 1f, 0.6f), 1.5f, 4f);
        }

        static void Containment()
        {
            Group("Containment");
            Capsule(1.7f, 21.6f, false);
            Capsule(1.7f, 18.4f, false);
            Capsule(1.7f, 15.2f, true);
            P("ER_SecureCargoContainer_A", 8.2f, 14.7f, 0, 1.15f);
            P("ER_SecureCargoContainer_A", 10.4f, 22.2f, 90, 1f);
            P("ER_RadioactiveWasteDrum_A", 5.3f, 13f, 0, 1.15f);
            P("ER_RadioactiveWasteDrum_A", 4.4f, 12.8f, 60, 1.15f);
            P("ER_RadioactiveWasteDrum_A", 4.9f, 13.9f, 130, 1.15f);
            P("ER_RadioactiveWasteDrum_A", 11.2f, 13f, 20, 1.15f);
            P("ER_RadioactiveWasteDrum_A", 11.2f, 14.1f, 200, 1.15f);
            P("ER_ComputerTerminal_A", 7.6f, 23f, 180, 1.35f);
            P("ER_PowerControlPanel_A", 6.3f, 23.3f, 180, 1.7f);
            P("ER_InstrumentCart_A", 5.2f, 19.6f, 70, 1f);
            P("ER_ConcreteWallDebris_A", 2.2f, 23.3f, 10, 0.5f);
            P("ER_ConcreteBlockPile_B", 2.6f, 25f, 70, 0.55f);
            P("ER_VentilationUnit_A", 10.6f, 16.6f, -90, 1.5f);

            Fluid(3.5f, 15.4f, 3.6f, 2.6f);
            Fluid(5.4f, 16.6f, 1.5f, 1.1f);
            Fluid(5f, 15.2f, 0.9f, 0.7f);
            Stripe(8.2f, 12.95f, 3.6f, 0.18f);
            Stripe(8.2f, 16.45f, 3.6f, 0.18f);
            Stripe(6.4f, 14.7f, 0.18f, 3.5f);
            Stripe(10f, 14.7f, 0.18f, 3.5f);
            Label("X-07", 8.2f, 18.2f, 13f);
            Mist(6f, 0.55f, 18f, 11.5f, 11.5f, toxicMist);

            Warning(11.8f, 21.2f, -90, Red); Warning(6f, 12.2f, 0, Red);
            Point(3.6f, 1.6f, 15.4f, Toxic, 7f, 8f, true);
            Point(8.3f, 2.8f, 14.4f, Red, 4f, 6f);
            Point(8.5f, 2.7f, 21f, Cold, 3f, 7f);
        }

        static void Medbay()
        {
            Group("Medbay");
            for (int i = 0; i < 4; i++)
            {
                float x = 1.7f + i * 3.3f;
                P("ER_HospitalBed_A", x, 46.5f, -90, 2.2f);
                P("ER_HospitalBedsideCabinet_A", x + 1.15f, 47.3f, 180, 0.95f);
                if (i % 2 == 0) P("ER_PatientMonitor_A", x + 1.15f, 47.3f, 180, 0.65f, 0.9f);
                if (i < 3) P("ER_MedicalPrivacyScreen_A", x + 1.95f, 46.1f, 90, 1.7f);
            }
            P("ER_HospitalBed_A", 11.2f, 41.8f, 0, 2.2f);
            P("ER_InstrumentCart_A", 11.4f, 40.5f, 10, 1f);
            P("ER_PatientMonitor_A", 12.9f, 42.2f, -110, 1.1f);
            P("ER_MedicineCabinet_A", 0.6f, 41f, 90, 1f);
            P("ER_MedicineCabinet_A", 0.6f, 42.1f, 90, 1f);
            P("ER_KitchenSinkCabinet_A", 3.2f, 39.9f, 0, 1f);
            P("ER_MedicineWallCabinet_A", 4.9f, 47.75f, 180, 1f, 1.4f);
            Label("MED", 6.2f, 42.6f, 14f);

            Lamp(4f, 47.8f, 180); Lamp(11f, 47.8f, 180);
            Point(4.2f, 2.9f, 44.2f, Cool, 7f, 9f);
            Point(11.2f, 2.9f, 42.6f, Cool, 8f, 8f, true);
            Point(11.2f, 2.5f, 46.4f, Cool, 3f, 6f);
        }

        static void Barracks()
        {
            Group("Barracks");
            for (int i = 0; i < 6; i++)
            {
                float x = 17f + i * 2.9f;
                P("ER_MetalBed_A", x, 46.6f, 180, 1f);
                if (i < 5) P("ER_MilitaryLocker_A", x + 1.4f, 47.3f, 180, 1.9f);
            }
            P("ER_WoodenTable_A", 24f, 42.6f, 0, 0.9f);
            P("ER_WoodenChair_A", 23.2f, 41.4f, 0, 1f);
            P("ER_WoodenChair_A", 24.9f, 41.3f, 20, 1f);
            P("ER_WoodenChair_A", 24.2f, 43.9f, 190, 1f);
            P("ER_PortableRadio_A", 24.5f, 42.7f, 160, 0.5f, 0.9f);
            P("ER_Sofa_A", 30.6f, 40.2f, 0, 0.7f);
            P("ER_WoodenTable_B", 30.6f, 41.9f, 0, 1f);
            P("ER_Television_A", 30.6f, 43.7f, 180, 1.1f);
            P("ER_FloorLamp_A", 32.4f, 40f, 0, 1f);
            P("ER_WoodenStorageChest_A", 16f, 43.6f, 90, 1f);
            P("ER_MetalLocker_A", 15.6f, 40f, 90, 1.9f);
            P("ER_MetalLocker_A", 15.6f, 40.9f, 90, 1.9f);
            P("ER_MetalLocker_A", 15.6f, 41.8f, 90, 1.9f);
            Label("QUARTERS", 20.6f, 44.4f, 10f);

            Lamp(21f, 47.8f, 180); Lamp(28f, 47.8f, 180);
            Point(20f, 2.8f, 44.5f, Warm, 6f, 9f);
            Point(27f, 2.8f, 44.5f, Warm, 5f, 9f, true);
            Point(31.6f, 2f, 40.8f, Amber, 5f, 6f);
            Point(30.6f, 1.1f, 42.6f, Cold, 2f, 3f);
        }

        static void Storage()
        {
            Group("Storage");
            for (int i = 0; i < 3; i++)
            {
                P("ER_StoreShelf_SingleSided_A", 35f + i * 2.2f, 47.2f, 180, 1.1f);
                P("ER_WoodenShelf_A", 33.8f, 41f + i * 1.8f, 90, 1.1f);
            }
            P("ER_WoodenBox_E", 41.8f, 46.8f, 0, 0.9f);
            P("ER_WoodenBox_D", 41.8f, 46.8f, 12, 0.8f, 1.17f);
            P("ER_WoodenBox_A", 43.9f, 46.9f, 30, 1f);
            P("ER_ShippingBox_A", 38f, 43.4f, 10, 1f);
            P("ER_ShippingBox_C", 39.1f, 43.2f, 40, 1f);
            P("ER_ShippingBox_D", 38.1f, 43.4f, 60, 0.9f, 0.98f);
            P("ER_WoodenPallet_A", 42.6f, 41.4f, 5, 1.1f);
            P("ER_WoodenBox_C", 42.2f, 41.4f, 8, 0.95f, 0.32f);
            P("ER_WoodenBox_A", 43.2f, 41.4f, -6, 0.9f, 0.32f);
            P("ER_MetalDrum_B", 36.1f, 40f, 0, 1.1f);
            P("ER_MetalDrum_A", 35.1f, 39.9f, 40, 1f);
            Lamp(38f, 47.8f, 180);
            Point(38.5f, 2.9f, 44f, Warm, 10f, 11f, true);
            Point(42.5f, 2.5f, 41.8f, Amber, 4f, 7f);
        }

        static void Power()
        {
            Group("Power");
            P("ER_PowerTransformer_A", 49.4f, 43.6f, 0, 1f);
            P("ER_PowerTransformer_A", 55f, 43.6f, 0, 1f);
            foreach (float x in new[] { 49.4f, 55f })
            {
                Stripe(x, 41.9f, 5f, 0.18f); Stripe(x, 45.3f, 5f, 0.18f);
                Stripe(x - 2.5f, 43.6f, 0.18f, 3.5f); Stripe(x + 2.5f, 43.6f, 0.18f, 3.5f);
            }
            for (int i = 0; i < 4; i++) P("ER_ElectricalCabinet_A", 47.6f + i * 2.6f, 47.2f, 180, 1.15f);
            P("ER_ElectricalCabinet_D", 58.6f, 46.9f, 180, 1.1f);
            P("ER_PowerControlPanel_A", 59.5f, 40f, -90, 1.8f);
            P("ER_PowerControlPanel_A", 59.5f, 41.3f, -90, 1.8f);
            P("ER_PowerControlPanel_A", 59.5f, 42.6f, -90, 1.8f);
            P("ER_MobileGenerator_A", 47.6f, 32.2f, 90, 2.2f);
            P("ER_MobileGenerator_A", 50.6f, 32.2f, 90, 2.2f);
            P("ER_FuelDrum_A", 45.9f, 34.8f, 0, 1.1f);
            P("ER_JerryCan_A", 49.1f, 30.9f, 20, 0.6f);
            P("ER_VentilationUnit_A", 58.3f, 37f, -90, 1.9f);
            P("ER_VentilationUnit_A", 58.3f, 34f, -90, 1.9f);
            P("ER_PipeBundle_B", 54.6f, 32.6f, 0, 1f);
            P("ER_ElectricalPanel_A", 57.8f, 31f, 0, 1.1f);
            PipeRun("ER_PipeBundle_Separatle_F", 47f, 1.9f, 47.6f, 4);
            PipeRun("ER_PipeBundle_Separatle_I", 49f, 0.1f, 39.6f, 3);
            for (int i = 0; i < 3; i++)
                P("ER_PipeBundle_Separatle_D", 59.5f, 33.2f + i * 2.9f, 90, 1f, 2.1f);
            P("ER_ScrapMetalPile_A", 46.2f, 40.4f, 0, 1.2f);
            Label("HIGH VOLTAGE", 52.2f, 37.4f, 12f);

            Warning(45.2f, 43.5f, 90, Amber); Warning(59.8f, 44.5f, -90, Amber); Warning(52.5f, 30.2f, 0, Red);
            Point(49.4f, 3.6f, 41.4f, Amber, 10f, 10f, true);
            Point(55.5f, 3.6f, 41.4f, Amber, 10f, 10f);
            Point(48.5f, 2.6f, 33.6f, Amber, 5f, 8f);
            Point(56.8f, 2.6f, 34.6f, Red, 5f, 8f);
            Point(53f, 2.4f, 46.3f, Warm, 4f, 8f);
            Puddle(53f, 34.8f, 2.8f, 2);
        }

        static void ControlRoom()
        {
            Group("Control Room");
            for (int i = 0; i < 4; i++)
            {
                float x = i < 3 ? 46.6f + i * 1.6f : 54.7f;
                P("ER_ComputerTerminal_A", x, 28.8f, 180, 1.4f);
            }
            for (int i = 0; i < 3; i++)
            {
                float x = 48.4f + i * 2.6f;
                P("ER_Workbench_A", x, 25.6f, 0, 1.2f);
                P("ER_PatientMonitor_A", x, 25.7f, 180, 0.65f, 0.84f);
                P("ER_MetalChair_A", x, 24.4f, 10f * (i - 1), 1f);
            }
            for (int i = 0; i < 5; i++) Server(59.3f, 22.2f + i * 1.25f, -90);
            P("ER_FilingCabinet_A", 46f, 21.8f, 0, 0.85f);
            P("ER_FilingCabinet_A", 47.1f, 21.8f, 0, 0.85f);
            P("ER_FilingCabinetBox_A", 49f, 22.1f, 80, 0.7f);
            P("ER_PowerControlPanel_A", 56.2f, 29.3f, 180, 1.8f);
            P("ER_PowerControlPanel_A", 57.5f, 29.3f, 180, 1.8f);
            Label("CONTROL", 52f, 27.1f, 10f);

            Lamp(50f, 29.8f, 180); Lamp(57f, 29.8f, 180);
            Point(50f, 2.5f, 27.5f, Cold, 6f, 8f, true);
            Point(55.5f, 2.6f, 25f, Cold, 5f, 8f);
            Point(58f, 1.5f, 24.8f, new Color(0.35f, 1f, 0.6f), 2f, 4f);
            Point(47.5f, 2.5f, 23.2f, Warm, 3f, 6f);
        }

        static void Cargo()
        {
            Group("Cargo");
            P("ER_CargoLiftPlatform_A", 57.2f, 18f, 0, 1.1f);
            Stripe(57.2f, 15.6f, 4.6f, 0.2f); Stripe(54.9f, 18f, 0.2f, 4.8f);
            P("ER_ShippingContainer_Orange_A", 48f, 19.4f, 0, 0.9f);
            P("ER_Forklift_A", 51.2f, 15.6f, 60, 0.75f);
            P("ER_WoodenPallet_A", 46.5f, 15.2f, 0, 1.1f);
            P("ER_WoodenBox_E", 46.5f, 15.2f, 5, 0.8f, 0.32f);
            P("ER_WoodenPallet_A", 58.4f, 13.4f, 90, 1.1f);
            P("ER_MetalDrum_A", 57.9f, 12.9f, 0, 0.85f, 0.32f);
            P("ER_MetalDrum_A", 58.8f, 13.9f, 60, 0.75f, 0.32f);
            P("ER_WallControlButton_A", 54.4f, 20.6f, 180, 0.5f, 1.1f);
            Label("LIFT 2", 52.6f, 18.6f, 10f);
            Lamp(50f, 20.8f, 180);
            Warning(54.3f, 20.8f, 180, Amber); Warning(59.8f, 16f, -90, Amber);
            Point(50f, 3f, 16.5f, Warm, 7f, 9f, true);
            Point(57.2f, 2.8f, 17.6f, Amber, 7f, 8f);
        }

        static void Checkpoint()
        {
            Group("Checkpoint");
            for (int i = 0; i < 6; i++) P("ER_MilitaryLocker_A", 18.6f + i * 0.9f, 17.4f, 180, 1.9f);
            P("ER_WeaponWorkbench_A", 13.3f, 14.4f, 90, 1.9f);
            P("ER_ToolPegboard_A", 12.3f, 14.4f, 90, 1.6f, 1.2f);
            P("ER_CheckoutCounter_A", 21.4f, 13.4f, 0, 0.9f);
            P("ER_MetalChair_A", 19.2f, 13.2f, 70, 0.9f);
            P("ER_SandbagBarricade_A", 16.2f, 13.6f, 180, 0.9f);
            P("ER_WoodenCrate_A", 13.2f, 17.2f, 15, 1f);
            Lamp(20.5f, 17.8f, 180);
            Point(18.4f, 2.8f, 15f, Warm, 7f, 9f, true);
            Label("CHECK", 17.8f, 15.4f, 9f);
        }

        static void Canteen()
        {
            Group("Canteen");
            // Diner prefabs are authored small; these scales match the hideout cafe.
            P("ER_BarCounter_A", 42.5f, 16.1f, 180, 3.8f);
            P("ER_CoffeeStation_A", 42.5f, 17.45f, 180, 3.8f);
            for (int i = 0; i < 3; i++) P("ER_DinerBarStool_A", 41.2f + i * 1.2f, 15.2f, 180f + i * 25f, 1f);
            for (int i = 0; i < 2; i++)
            {
                float x = 35.4f + i * 2.3f;
                P("ER_DinerBooth_A", x, 13.1f, 0, 1.5f);
                P("ER_DinerTable_A", x, 13.95f, 0, 1.2f);
                P("ER_DinerBooth_A", x, 14.8f, 180, 1.5f);
            }
            P("ER_Refrigerator_B", 33.9f, 17.1f, 90, 1f);
            P("ER_VendingMachine_Broken_A", 44.4f, 13f, -90, 1.9f);
            Lamp(41.5f, 17.8f, 180);
            Point(36f, 2.7f, 14.8f, Amber, 6f, 8f);
            Point(41.5f, 2.7f, 14.8f, Warm, 6f, 8f, true);
        }

        static void Platform()
        {
            Group("Platform");
            P("ER_WoodenBox_D", 3f, 10.9f, 0, 1f);
            P("ER_WoodenBox_A", 4.8f, 10.8f, 30, 1f);
            P("ER_ShippingBox_A", 3.1f, 10.9f, 20, 0.8f, 1.15f);
            P("ER_SandbagBarricade_A", 21.6f, 9.6f, 10, 1f);
            P("ER_SandbagBarricade_A", 35.4f, 9.6f, -10, 1f);
            P("ER_VendingMachine_A", 11.2f, 10.9f, 180, 1.8f);
            P("ER_VendingMachine_A", 13.4f, 10.9f, 180, 1.8f);
            P("ER_InformationSign_A", 37.5f, 11.2f, 180, 0.8f);
            P("ER_WoodenPallet_A", 46f, 10.6f, 15, 1.1f);
            P("ER_MetalDrum_B", 46f, 10.6f, 0, 1f, 0.32f);
            P("ER_FuelDrum_B", 56.9f, 11f, 0, 1.1f);
            P("ER_FuelDrum_A", 57.9f, 10.8f, 50, 1.1f);
            for (int i = 0; i < 6; i++)
            {
                float x = 6f + i * 9.6f;
                Box("Column", x, 0, 7.9f, 0.7f, WallHeight, 0.7f, concrete);
                Box("Column Cap", x, WallHeight, 7.9f, 0.72f, 0.02f, 0.72f, black);
            }
            Label("ZARYA STATION", 28.5f, 9.7f, 14f);
            foreach (float x in new[] { 8f, 16.5f, 25.3f, 36.2f, 43f, 57f })
                Warning(x, 11.8f, 180, Amber);
            foreach (float x in new[] { 8f, 18f, 28.5f, 39f, 51f })
                Point(x, 2.7f, 9.2f, Warm, 7f, 9f);
            Puddle(15.5f, 8.8f, 2.6f, 1); Puddle(52.6f, 8.4f, 2.4f, 4);
        }

        static void Railway()
        {
            Group("Railway");
            for (float x = 3.1f; x < Width + 8f; x += 6.2f) P("ER_RailwayTrack_Straight_B", x - 3f, 2.9f, 0, 1f, TrackY);
            P("ER_MetroDrivingCar_A", 36f, 2.9f, 90, 0.6f, TrackY + 0.35f);
            P("ER_MetroDrivingCar_A", 47.6f, 2.9f, -90, 0.6f, TrackY + 0.35f);
            Box("Platform Face", Width / 2, TrackY, 6.08f, Width, -TrackY - 0.01f, 0.2f, concrete);
            P("ER_StoneArchway_A", -3.8f, 2.9f, 90, 4f, TrackY);
            P("ER_StoneArchway_A", Width + 3.8f, 2.9f, -90, 4f, TrackY);
            P("ER_ConcreteBlockPile_B", 12.5f, 2f, 0, 1f, TrackY);
            P("ER_ScrapMetalPile_A", 22.3f, 4.6f, 0, 1.4f, TrackY);
            Mist(4f, TrackY + 0.7f, 2.9f, 12f, 5.4f, mist);
            Point(2.5f, 1.6f, 2.9f, Cold, 8f, 11f);
            Point(57.5f, 1.6f, 2.9f, Red, 6f, 10f);
            Point(13f, 1.8f, 2.9f, Cool, 5f, 10f);
            Point(23f, 1.8f, 2.9f, Warm, 7f, 11f);
        }

        // ---------------------------------------------------------------- shell

        static string FloorKey(char room)
        {
            double roll = random.NextDouble();
            switch (room)
            {
                case 'L': return roll < 0.2 ? "T_Floor_02_B|3" : "T_Floor_02|3";
                case 'X': return roll < 0.45 ? "T_Floor_02_C|3" : "T_Floor_02_B|3";
                case 'M': return roll < 0.12 ? "T_Floor_02_B|3" : "T_Floor_02|3";
                case 'G': return "T_Floor_03|3";
                case 'E': case 'C': return "T_Floor_05|3";
                case 'H': return "T_Floor_04|3";
                case 'O': return "T_Floor_05|1.5";
                case 'P': return "T_Wall_Floor10|6";
                case 'T': return "T_Wall_Floor01|6";
                case 'B': case 'K': return "T_Floor_01_04|3";
                default: return roll < 0.5 ? "T_Floor_01|3" : roll < 0.75 ? "T_Floor_01_01|3"
                    : roll < 0.92 ? "T_Floor_01_03|3" : "T_Floor_01_05|3";
            }
        }

        static void Perimeter()
        {
            Group("Rock");
            void Rock(float x, float z, float yaw, float height)
            {
                var rock = Spawn(random.NextDouble() < 0.5 ? "ER_StoneWall_A" : "ER_StoneWall_B");
                if (!rock) return;
                float stretch = 2.5f + (float)random.NextDouble() * 0.4f;
                rock.transform.localScale = new Vector3(stretch, height * (0.9f + (float)random.NextDouble() * 0.25f), 2.4f);
                if (random.NextDouble() < 0.5) yaw += 180f;
                Place(rock, x, 0, z, yaw + (float)random.NextDouble() * 6f - 3f);
                rock.transform.position += Vector3.down * 0.15f;
            }
            for (float x = 0; x <= Width + 1f; x += 4.4f) Rock(x, Depth + 1.2f, 0, 2.3f);
            for (float z = 8.5f; z <= Depth + 1f; z += 4.4f) { Rock(-1.2f, z, 90, 2f); Rock(Width + 1.2f, z, 90, 2f); }
            for (float x = 0; x <= Width + 1f; x += 4.4f)
            {
                var before = group.childCount;
                Rock(x, -1f, 0, 1.3f);
                if (group.childCount > before) group.GetChild(before).position += Vector3.up * (TrackY + 0.1f);
            }
        }
    }
}
