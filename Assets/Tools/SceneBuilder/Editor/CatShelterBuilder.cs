using System.Collections.Generic;
using UnityEngine;
using static SceneBuilder.Editor.SceneKit;

namespace SceneBuilder.Editor
{
    // Environment-only look-dev level: a homely shelter with cat wallpaper that decays towards a hidden laboratory.
    // Small zones are joined by short passages in three loops.
    internal static class CatShelterBuilder
    {
        // E entrance, V living room, N kitchen, B bedroom, W bathroom, A shrine, F greenhouse,
        // D ruined nursery, S generator room, X hidden laboratory, c passages.
        static readonly string[] Map =
        {
            "...BBBB..WWW..XXXXXX.",
            "...BBBBccWWWccXXXXXX.",
            "...BBBB..WWW..XXXXXX.",
            ".....c....c.......c..",
            ".....c....c.......c..",
            "....VVVVV.cAAAA..DDDD",
            "....VVVVVccAAAAccDDDD",
            "..ccVVVVV..AAAA..DDDD",
            "..c....c...AAAA...c..",
            "..c....c.....c....c..",
            ".EE...NNNN..FFFF..c..",
            ".EE...NNNNccFFFF.SSS.",
            "......NNNN..FFFFcSSS.",
            "............FFFF.....",
        };

        static readonly HashSet<string> Doors = new HashSet<string>
        {
            "9,2,S", "2,5,S", "1,8,E", "2,10,S", "1,11,E", "9,7,S", "11,11,E", "6,14,E", "2,18,S", "10,18,S", "12,16,E",
        };

        static readonly HashSet<string> Openings = new HashSet<string>
        {
            "7,3,E", "4,5,S", "1,6,E", "6,8,E", "6,10,E", "7,7,S", "11,9,E", "8,13,S", "9,13,S", "6,16,E",
            "4,18,S", "7,18,S", "12,15,E", "1,13,E",
        };

        internal static readonly SceneRecipe Recipe = new SceneRecipe
        {
            Name = "Cat Shelter",
            Description = "Ten small zones joined by short passages: from a cosy living room to the laboratory the cats came from. " +
                          "63 x 42 m, environment only.",
            ScenePath = "Assets/Scenes/Concepts/CatShelter_Environment.unity",
            RenderFolder = "LevelDesign/CatShelter",
            Build = () => BuildScene(Recipe, Map, Doors, Openings, 9, Compose),
            Render = () => RenderShots(Recipe),
            Shots = new[]
            {
                new SceneShot("00_overview", 33f, 20f, 64f), new SceneShot("01_entrance", 6.5f, 10f, 14.6f),
                new SceneShot("02_living_room", 19.5f, 22.8f, 16f), new SceneShot("03_kitchen", 24f, 7.8f, 15f),
                new SceneShot("04_bedroom", 15f, 37.8f, 15f), new SceneShot("05_bathroom", 31.5f, 37.8f, 14.6f),
                new SceneShot("06_shrine", 39f, 21.5f, 17f), new SceneShot("07_greenhouse", 42f, 6.5f, 17f),
                new SceneShot("08_nursery", 57f, 22.8f, 15f), new SceneShot("09_generator", 55.5f, 6.5f, 14.6f),
                new SceneShot("10_laboratory", 51f, 37.8f, 19f), new SceneShot("11_breach", 38.5f, 37.5f, 14.6f),
                new SceneShot("12_passage", 30f, 24f, 14.6f),
            },
        };

        static Material wax, soil, flame, growLight, paws, bulbWarm, bulbRed, bulbBlue;

        static void Compose()
        {
            wax = Lit("CandleWax", new Color(0.85f, 0.78f, 0.62f), 0f, 0.3f);
            soil = Lit("Soil", new Color(0.16f, 0.1f, 0.065f), 0f, 0.05f);
            flame = Lit("CandleFlame", Color.black, 0f, 0f, new Color(2.4f, 1.1f, 0.25f));
            growLight = Lit("GrowLight", Color.black, 0f, 0f, new Color(1.6f, 0.35f, 1.5f));
            paws = Lit("PawPrints", new Color(0.1f, 0.4f, 0.16f), 0f, 0.5f, new Color(0.03f, 0.3f, 0.08f));
            bulbWarm = Lit("BulbWarm", Color.black, 0f, 0f, new Color(2f, 1.2f, 0.45f));
            bulbRed = Lit("BulbRed", Color.black, 0f, 0f, new Color(1.6f, 0.25f, 0.12f));
            bulbBlue = Lit("BulbBlue", Color.black, 0f, 0f, new Color(0.2f, 0.9f, 1.4f));

            Atmosphere(new Vector3(19.5f, 0, 22.8f));
            Floors(FloorKey);
            Walls(new Dictionary<char, Material>
            {
                ['V'] = Wall("Cats"), ['N'] = Wall("Cats"), ['B'] = Wall("Cats"),
                ['A'] = Wall("CatsMoldy"), ['F'] = Wall("CatsMoldy"), ['D'] = Wall("CatsTorn"),
                ['W'] = Wall("Lab"), ['X'] = Wall("Containment"), ['S'] = Wall("Power"), ['E'] = Wall("Military"),
                ['c'] = Wall("Corridor"),
            }, "XVNBDAFWSEc.");
            RockShell();
            Entrance();
            LivingRoom();
            Kitchen();
            Bedroom();
            Bathroom();
            Shrine();
            Greenhouse();
            Nursery();
            Generator();
            Laboratory();
            Passages();
            // The escaped cat walked from the broken capsule all the way to the sofa.
            Group("Paw Trail");
            PawTrail(new Vector2(51.6f, 38.2f), new Vector2(55.5f, 35.4f), new Vector2(55.7f, 23.6f), new Vector2(54.4f, 22.4f),
                new Vector2(43.6f, 22.5f), new Vector2(41.6f, 19f), new Vector2(36.4f, 19f), new Vector2(34.2f, 22.5f),
                new Vector2(26f, 22.6f), new Vector2(23.2f, 24.3f), new Vector2(20.2f, 23.6f));
            Litter(room => room == 'D' || room == 'X' ? 0.6 : room == 'S' || room == 'c' ? 0.3 : 0.08);
        }

        static string FloorKey(char room)
        {
            double roll = random.NextDouble();
            switch (room)
            {
                case 'V': case 'B': case 'D': return "T_Wall_Floor12|3";
                case 'N': return "T_Floor_03|3";
                case 'W': return roll < 0.3 ? "T_Floor_02_B|3" : "T_Floor_02|3";
                case 'A': return "T_Wall_Floor11|3";
                case 'F': return "T_Floor_02_C|3";
                case 'X': return roll < 0.5 ? "T_Floor_02_B|3" : "T_Floor_02|3";
                case 'S': return "T_Floor_05|3";
                case 'E': return "T_Floor_04|3";
                default: return roll < 0.5 ? "T_Floor_01|3" : roll < 0.8 ? "T_Floor_01_01|3" : "T_Floor_01_03|3";
            }
        }

        // ---------------------------------------------------------------- rooms

        static void Entrance()
        {
            Group("Entrance");
            P("ER_BunkerSecurityDoor_A", 4.6f, 11.75f, 180, 2.5f);
            Stripe(4.6f, 10.9f, 2.6f, 0.25f);
            P("ER_SandbagBarricade_A", 4.7f, 8.9f, 5, 0.9f);
            P("ER_MilitaryLocker_A", 8.6f, 10.9f, -90, 1.8f);
            P("ER_MilitaryLocker_A", 8.6f, 10.1f, -90, 1.8f);
            P("ER_WoodenBox_A", 8.3f, 7.8f, 10, 1f);
            P("ER_ShippingBox_D", 8.3f, 7.8f, 35, 0.7f, 0.9f);
            P("ER_PlasticBag_01", 6.9f, 8.4f, 20, 0.7f, 0.02f);
            Cat(3.6f, 10.2f, 150, 0.8f);
            Label("SHELTER 9", 5.4f, 7.6f, 7f);
            Warning(6f, 11.75f, 180, Red);
            Point(5f, 2.7f, 9.4f, Warm, 6f, 7f, true);
        }

        static void LivingRoom()
        {
            Group("Living Room");
            P("ER_RedCarpet_A", 19.3f, 22.6f, 0, 0.95f, 0.012f);
            P("ER_Sofa_A", 19.3f, 20.4f, 0, 0.78f);
            Cat(20.4f, 20.6f, 10, 0.6f, 0.62f);
            P("ER_WoodenTable_B", 19.3f, 22.5f, 0, 1f);
            P("ER_PortableRadio_A", 19.6f, 22.5f, 160, 0.45f, 0.5f);
            P("ER_Armchair_A", 16.6f, 22.9f, -80, 1.3f);
            P("ER_Armchair_A", 22.2f, 22.2f, 80, 1.3f);
            Cat(16.7f, 22.9f, 100, 0.6f, 0.62f);
            P("ER_WoodenTable_B", 19.6f, 26.1f, 0, 1.1f);
            P("ER_Television_A", 19.6f, 26.1f, 180, 1.15f, 0.55f);
            Cat(20.6f, 24.5f, 0, 0.75f);
            P("ER_WoodenShelf_A", 21.9f, 26.5f, 180, 1f);
            P("ER_WoodenShelf_A", 23.5f, 26.5f, 180, 1f);
            P("ER_WoodenCabinet_A", 25.6f, 26.4f, 180, 1f);
            Cat(25.4f, 26.4f, 190, 0.55f, 2f);
            P("ER_FloorLamp_A", 15.2f, 20.2f, 0, 1f);
            P("ER_FloorLamp_A", 24.4f, 20f, 0, 1f);
            P("ER_BookPile_A", 23.9f, 23.4f, 30, 0.9f);
            P("ER_BookPile_A", 17.9f, 23.9f, 80, 0.7f);
            P("ER_WoodenTable_B", 13.2f, 26.1f, 0, 1f);
            P("ER_FoodCanCluster_A", 13.2f, 26.1f, 20, 0.6f, 0.5f);
            P("ER_WoodenStorageChest_A", 12.8f, 23.6f, 90, 1.1f);
            Cat(12.8f, 22.2f, 70, 0.9f);
            Poster(14.3f, 26.8f, 1.2f);
            Garland(12.15f, 26.85f, 26.3f, 18);
            Garland(12.15f, 26.85f, 24.5f, 18);

            Point(19.4f, 2.5f, 22.8f, Warm, 9f, 9f, true);
            Point(15.2f, 1.9f, 20.8f, Amber, 5f, 6f);
            Point(24.4f, 1.9f, 20.6f, Amber, 5f, 6f);
            Point(19.6f, 1.1f, 25f, Cold, 2.5f, 3.5f);
            Point(24f, 2.4f, 25f, Warm, 4f, 6f);
        }

        static void Kitchen()
        {
            Group("Kitchen");
            P("ER_Refrigerator_A", 18.8f, 11.3f, 180, 1.1f);
            P("ER_KitchenStove_A", 20.1f, 11f, 180, 0.9f);
            P("ER_KitchenSinkCabinet_A", 25.4f, 11.2f, 180, 0.95f);
            P("ER_KitchenBaseCabinet_A", 27.8f, 11.4f, 180, 1.35f);
            P("ER_FoodCanCluster_A", 27.2f, 11.4f, 0, 0.6f, 0.82f);
            P("ER_FoodCanCluster_A", 28.5f, 11.4f, 70, 0.6f, 0.82f);
            P("ER_KitchenCabinet_A", 27.2f, 11.6f, 180, 0.9f, 1.5f);
            P("ER_KitchenCabinet_A", 28.2f, 11.6f, 180, 0.9f, 1.5f);
            P("ER_WoodenTable_A", 24f, 7.6f, 0, 1f);
            for (int i = 0; i < 3; i++)
            {
                P("ER_WoodenChair_A", 23f + i * 1f, 8.75f, 180f + i * 9f, 1f);
                P("ER_WoodenChair_A", 23f + i * 1f, 6.45f, i * 12f - 8f, 1f);
            }
            P("ER_FoodCanCluster_A", 24.6f, 7.6f, 40, 0.55f, 1f);
            Cat(23.4f, 7.6f, 160, 0.5f, 1f);
            // Dinner for the whole household.
            for (int i = 0; i < 6; i++) Bowl(18.9f, 9.2f - i * 0.75f);
            Cat(19.9f, 8.5f, -90, 0.8f);
            Cat(19.9f, 6.9f, -80, 0.7f);
            P("ER_ShippingBox_A", 28.9f, 4.4f, 12, 0.9f);
            P("ER_ShippingBox_B", 27.4f, 4.5f, 80, 0.8f);
            P("ER_PlasticBag_01", 26.5f, 5.6f, 70, 0.7f, 0.02f);
            Garland(18.15f, 29.85f, 9.9f, 15);

            Point(24f, 2.4f, 7.6f, Warm, 9f, 8f, true);
            Point(20f, 2.4f, 10f, Amber, 4f, 6f);
            Point(27.4f, 2.4f, 10f, Warm, 5f, 6f);
        }

        static void Bedroom()
        {
            Group("Bedroom");
            for (int i = 0; i < 4; i++)
            {
                P("ER_MetalBed_A", 10.4f + i * 2.6f, 40.6f, 180, 1f);
                if (i < 3) P("ER_WoodenStorageChest_A", 11.7f + i * 2.6f, 41.3f, 180, 0.85f);
            }
            Cat(13f, 40f, 200, 0.6f, 0.62f);
            Cat(18.2f, 39.9f, 170, 0.5f, 0.62f);
            Cat(11.7f, 41.3f, 180, 0.45f, 0.43f);
            P("ER_RedCarpet_B", 15.1f, 36.9f, 0, 0.72f, 0.012f);
            P("ER_CampingTent_A", 11.3f, 36.6f, 0, 0.85f);
            P("ER_BookPile_A", 14.2f, 37.5f, 0, 0.8f);
            P("ER_BookPile_A", 15.6f, 36.3f, 70, 0.6f);
            Cat(15.2f, 37.5f, -100, 0.7f);
            Cat(14f, 36.2f, 60, 0.6f);
            P("ER_WoodenCabinet_A", 19.9f, 41.4f, 180, 0.9f);
            P("ER_FloorLamp_A", 20.3f, 35.2f, 0, 1f);
            P("ER_WoodenTable_B", 18.9f, 34.8f, 0, 0.9f);
            P("ER_PortableRadio_A", 18.9f, 34.8f, 180, 0.45f, 0.45f);
            Garland(9.15f, 20.85f, 41.3f, 16);
            Garland(9.15f, 20.85f, 39.4f, 16);

            Point(14.5f, 2.5f, 38f, Warm, 7f, 9f, true);
            Point(11.3f, 0.8f, 36.2f, Amber, 4f, 3.5f);
            Point(20f, 1.9f, 35.6f, Amber, 4f, 5f);
            Point(18.5f, 2.3f, 39.4f, Warm, 4f, 6f);
        }

        static void Bathroom()
        {
            Group("Bathroom");
            P("ER_Toilet_A", 28f, 40.9f, 180, 0.8f);
            P("ER_PedestalSink_A", 29.6f, 41.4f, 180, 1f);
            P("ER_Bathtub_A", 31.4f, 40.6f, 0, 1.1f);
            Cat(31.4f, 40.5f, 180, 0.75f, 0.2f);
            P("ER_WashingMachine_TopLoad_A", 33.2f, 41f, 180, 0.95f);
            P("ER_WashingMachine_TopLoad_A", 34.7f, 41f, 180, 0.95f);
            Cat(34.7f, 41f, 200, 0.55f, 1.15f);
            P("ER_Plunger_A", 28.9f, 40.2f, 0, 0.5f);
            P("ER_BathroomDebrisPile_A", 28.2f, 35.3f, 0, 1f);
            P("ER_BrokenTilePile_A", 34.4f, 35.6f, 40, 1f);
            P("ER_PlasticBag_02", 30.4f, 36.2f, 100, 0.6f, 0.02f);
            Puddle(31f, 38.7f, 2.4f, 1);
            Puddle(34.6f, 38.4f, 1.8f, 2);
            // Somebody nailed this door shut, but the glow still leaks through.
            P("ER_BoardedPlanks_A", 35.6f, 37.5f, 90, 1.9f, 0.3f);
            P("ER_BoardedPlanks_A", 35.55f, 37.5f, -90, 1.8f, 1.45f);
            Fluid(34.9f, 37.2f, 1.5f, 0.9f);
            Cat(33.6f, 36.8f, 70, 0.85f);

            Lamp(29.6f, 41.8f, 180);
            Point(30f, 2.5f, 39f, Cool, 7f, 8f, true);
            Point(34f, 2.5f, 39.4f, Cool, 4f, 6f);
            Point(34.7f, 1.5f, 37.4f, Toxic, 2.5f, 4f);
        }

        static void Shrine()
        {
            Group("Shrine");
            P("ER_RedCarpet_B", 39f, 19.4f, 0, 0.8f, 0.012f);
            Box("Plinth", 39f, 0, 23.4f, 4.2f, 0.16f, 3.6f, concrete);
            Box("Plinth Step", 39f, 0.16f, 23.4f, 3.2f, 0.16f, 2.8f, concrete);
            P("ER_CatStatue_A", 39f, 23.5f, 180, 1.15f, 0.32f);
            for (int i = 0; i < 9; i++)
            {
                Candle(37.15f + i * 0.46f, 21.8f, 0.16f);
                if (i % 2 == 0) Candle(37.55f + i * 0.36f, 22.15f, 0.32f);
            }
            for (int i = 0; i < 4; i++)
            {
                Cat(36.6f + i * 1.6f, 20.2f, 21f - i * 14f, 0.7f);
                Cat(37.4f + i * 1.1f, 17.9f, 15f - i * 10f, 0.6f);
            }
            foreach (float x in new[] { 34.6f, 43.4f })
            {
                Box("Column", x, 0, 25.4f, 0.8f, 2.5f, 0.8f, concrete);
                Box("Column", x, 0, 19.4f, 0.8f, 2.5f, 0.8f, concrete);
                Vine(x, 24.75f, 0);
                Vine(x, 18.75f, 0);
            }
            for (int i = 0; i < 10; i++) Vine(34.2f + i * 1.05f, 26.6f, 0);
            P("ER_Bush_01_", 34.3f, 17.4f, 0, 0.45f);
            P("ER_Bush_03", 43.9f, 17.4f, 60, 0.4f);
            P("ER_Bush_02_", 36.3f, 25.9f, 20, 0.4f);
            P("ER_FoodCanCluster_A", 37.2f, 21.1f, 30, 0.55f);
            P("ER_BookPile_A", 40.9f, 21.1f, 50, 0.6f);

            Spot(39f, 5.5f, 23.2f, Cold, 26f, 9f, 55f);
            Point(39f, 1.1f, 21.3f, Amber, 7f, 6f, true);
            Point(35.3f, 2f, 18.4f, Amber, 3f, 5f);
            Point(42.7f, 2f, 18.4f, Amber, 3f, 5f);
            Point(39f, 2.3f, 25.8f, Toxic, 1.5f, 6f);
        }

        static void Greenhouse()
        {
            Group("Greenhouse");
            Planter(45.2f, 10.5f, 4.2f);
            Planter(44.8f, 7.7f, 4f);
            Planter(39.6f, 4f, 4.6f);
            Planter(44.6f, 2.3f, 3.6f);
            P("ER_TreePine07", 37.5f, 10.4f, 30, 0.38f);
            P("ER_Bush_03", 38.6f, 11.1f, 0, 0.3f);
            for (int i = 0; i < 6; i++) Vine(42.9f + i * 0.85f, 11.6f, 0);
            for (int i = 0; i < 5; i++) Vine(36.4f, 1.6f + i * 0.9f, 90);
            P("ER_Bush_01_", 36.9f, 9.5f, 40, 0.3f);
            P("ER_Bush_02_", 38.1f, 9.4f, 0, 0.26f);
            P("ER_Bush_03", 47.3f, 8.9f, 80, 0.28f);
            P("ER_Bush_01_", 47.2f, 0.9f, 10, 0.35f);
            P("ER_Bush_03", 41.7f, 2f, 130, 0.3f);
            P("ER_MetalDrum_B", 42.4f, 4.3f, 0, 0.9f);
            P("ER_JerryCan_A", 42.4f, 5.2f, 40, 0.55f);
            P("ER_Workbench_A", 39.4f, 1.9f, 0, 1.2f);
            P("ER_WoodenBox_A", 37.2f, 1.9f, 10, 0.9f);
            Cat(42.3f, 9.2f, 160, 0.8f);
            Cat(38f, 6f, 120, 0.6f);
            Puddle(40.6f, 6.6f, 2.2f, 2);
            Puddle(41.2f, 10f, 1.8f, 1);
            Point(40.4f, 2.5f, 8.2f, Cool, 5f, 8f, true);
            Point(45.6f, 2.5f, 5.2f, Cool, 4f, 7f);
        }

        static void Nursery()
        {
            Group("Ruined Nursery");
            P("ER_Rock_B", 61.2f, 25.4f, 30, 0.62f);
            P("ER_Rock_A", 61.8f, 23.5f, 100, 0.42f);
            P("ER_ConstructionDebrisPile_C", 60.2f, 24.3f, 20, 0.85f);
            P("ER_ConstructionDebrisPile_A", 61.4f, 22.2f, 70, 0.55f);
            P("ER_FurnitureDebrisPile_A", 59.6f, 20.7f, 60, 1.2f);
            P("ER_MetalBed_A", 52.3f, 25.5f, 168, 1f);
            P("ER_Mattress_A", 54.1f, 24.1f, 35, 1.1f);
            P("ER_WoodenCabinet_A", 51.8f, 19.8f, 90, 0.9f);
            P("ER_Television_B", 57.8f, 26.2f, 195, 1f);
            P("ER_CatStatue_B", 57.4f, 21.6f, 50, 1f);
            P("ER_BookPile_A", 53.6f, 20.5f, 10, 0.9f);
            P("ER_BrokenTilePile_A", 58.3f, 20.2f, 70, 1.2f);
            P("ER_BoardedPlanks_A", 61.2f, 19.8f, 20, 1.4f);
            Poster(53.6f, 26.8f, 1.2f);
            Puddle(56.6f, 23.6f, 2.4f, 1);
            Warning(59.6f, 26.75f, 180, Red);
            Point(54f, 2.5f, 22.4f, Cold, 5f, 8f, true);
            Point(59.6f, 2f, 23f, Red, 3.2f, 6f);
            Point(58f, 0.8f, 25.3f, Cold, 3f, 3.5f);
        }

        static void Generator()
        {
            Group("Generator Room");
            P("ER_MobileGenerator_A", 58.5f, 5.6f, 90, 1.8f);
            P("ER_StoreShelf_SingleSided_A", 52.1f, 8.5f, 180, 1f);
            P("ER_ElectricalCabinet_A", 58.4f, 8.5f, 180, 1f);
            P("ER_FuelDrum_A", 56.6f, 4.8f, 0, 1f);
            P("ER_FuelDrum_B", 55.7f, 4.5f, 40, 1f);
            P("ER_JerryCan_A", 56.2f, 5.6f, 20, 0.55f);
            P("ER_WoodenPallet_A", 53.4f, 6.9f, 0, 0.8f);
            P("ER_ShippingBox_A", 53.1f, 6.9f, 8, 0.8f, 0.24f);
            P("ER_ShippingBox_D", 53.1f, 6.9f, 30, 0.7f, 1.04f);
            Cat(53.9f, 6.8f, 170, 0.6f, 0.24f);
            PipeRun("ER_PipeBundle_Separatle_D", 52.8f, 2.05f, 8.7f, 1);
            Warning(59.7f, 6.4f, -90, Amber);
            Point(55f, 2.5f, 6.4f, Amber, 8f, 7f, true);
            Point(58.4f, 2f, 7f, Red, 2.5f, 4f);
        }

        static void Laboratory()
        {
            Group("Laboratory");
            CatCapsule(45.2f, 40.3f, 160);
            CatCapsule(48.2f, 40.3f, 180);
            Capsule(51.2f, 40.3f, true);
            CatCapsule(54.2f, 40.3f, 200);
            for (int i = 0; i < 3; i++) Server(56.7f + i * 1.2f, 41.3f, 180);
            P("ER_HospitalBed_A", 47.6f, 36.8f, 0, 2.1f);
            P("ER_InstrumentCart_A", 49.4f, 36.4f, 20, 1f);
            P("ER_PatientMonitor_A", 45.6f, 36f, 110, 1.1f);
            P("ER_ComputerTerminal_A", 59.1f, 38.9f, -90, 1.4f);
            P("ER_ComputerTerminal_A", 59.1f, 37.3f, -90, 1.4f);
            P("ER_SecureCargoContainer_A", 58.6f, 35.1f, 0, 0.85f);
            P("ER_MedicineCabinet_A", 42.6f, 34.9f, 90, 1f);
            P("ER_FilingCabinet_A", 42.8f, 40.9f, 90, 1f);
            P("ER_RadioactiveWasteDrum_A", 43.9f, 34.9f, 0, 1f);
            P("ER_RadioactiveWasteDrum_A", 44.8f, 34.6f, 40, 1f);
            P("ER_FoodCanCluster_A", 52.6f, 36f, 20, 0.6f);
            Stripe(50f, 38.75f, 13.6f, 0.2f);
            Label("PROJECT NINE LIVES", 50.4f, 35.1f, 8f);
            Fluid(51.5f, 38.4f, 2.4f, 1.5f);
            Fluid(52.2f, 37.5f, 1.2f, 0.9f);
            Mist(50f, 0.35f, 39.6f, 14f, 4f, toxicMist);

            Point(48f, 2.6f, 37f, Cool, 6f, 8f, true);
            Point(56.5f, 2.6f, 37.4f, Cold, 6f, 8f);
            Point(51.4f, 1.8f, 38.8f, Toxic, 3f, 5f);
            Warning(59.7f, 36.1f, -90, Red);
        }

        static void Passages()
        {
            Group("Passages");
            // Entrance to living room.
            Poster(7.5f, 20.8f, 1.2f);
            P("ER_WoodenBox_A", 10.4f, 20.4f, 0, 0.9f);
            Cat(10.4f, 20.4f, 190, 0.65f, 0.83f);
            P("ER_ShippingBox_C", 6.6f, 16.2f, 80, 0.8f);
            Point(7.5f, 2.4f, 19.4f, Warm, 5f, 6f);
            Point(7.5f, 2.4f, 14.6f, Warm, 4f, 5f);
            // Living room to bedroom, then to the bathroom.
            P("ER_BookPile_A", 17.4f, 29.2f, 30, 0.9f);
            P("ER_BookPile_A", 15.6f, 30.9f, 80, 0.7f);
            Point(16.5f, 2.4f, 30f, Warm, 5f, 6f);
            Poster(23.4f, 38.8f, 1.2f);
            P("ER_ShippingBox_B", 24.9f, 38.3f, 90, 0.7f);
            P("ER_PlasticBag_03", 22.6f, 37f, 40, 0.6f, 0.02f);
            Point(24f, 2.4f, 37.4f, Warm, 5f, 6f);
            // Bathroom to shrine: the first green spots.
            P("ER_AirConditioner_Outdoor_A", 32.1f, 26.1f, -90, 0.7f);
            for (int i = 0; i < 6; i++) Vine(30.4f, 24.8f + i * 0.9f, 90);
            P("ER_MetalDrum_A", 32.4f, 30.4f, 0, 0.8f);
            Puddle(31.2f, 27.6f, 1.8f, 2);
            Poster(28.5f, 23.8f, 1.2f);
            Point(31.5f, 2.4f, 29f, Cool, 4f, 6f);
            Point(30f, 2.4f, 22.5f, Warm, 5f, 6f);
            // Living room to kitchen, kitchen to greenhouse, shrine to greenhouse.
            P("ER_WoodenStorageChest_A", 23.5f, 15.4f, -90, 0.9f);
            Cat(23.5f, 15.4f, -90, 0.6f, 0.45f);
            Point(22.5f, 2.4f, 15f, Warm, 5f, 6f);
            P("ER_WoodenBox_A", 31.6f, 8.4f, 5, 0.8f);
            for (int i = 0; i < 4; i++) Vine(33f + i * 0.8f, 8.6f, 0);
            Point(33f, 2.4f, 7.5f, Warm, 4f, 6f);
            for (int i = 0; i < 3; i++) Vine(41.6f, 12.8f + i * 0.8f, -90);
            Point(40.5f, 2.4f, 13.5f, Toxic, 2f, 5f);
            // Towards the ruins.
            P("ER_ConstructionDebrisPile_C", 48.3f, 23.4f, 70, 0.33f);
            P("ER_MetalSupportPost_A", 46.4f, 23.6f, 0, 1.2f);
            Point(48f, 2.3f, 22.3f, Amber, 4f, 6f);
            P("ER_VentilationUnit_A", 56.3f, 30.4f, -90, 0.8f);
            Point(55.5f, 2.3f, 30f, Red, 4f, 6f);
            P("ER_MetalDrum_A", 56.5f, 14.4f, 0, 0.9f);
            P("ER_PipeBundle_Separatle_D", 54.4f, 13f, 90, 1f, 1.9f);
            Point(55.5f, 2.3f, 13f, Amber, 5f, 6f);
            Point(49.5f, 2.3f, 4.5f, Amber, 4f, 5f);
            // Behind the boarded door.
            Fluid(38.4f, 37.3f, 3f, 1.5f);
            P("ER_RadioactiveWasteDrum_A", 37.3f, 38.5f, 20, 0.8f);
            for (int i = 0; i < 4; i++) Vine(38.6f + i * 0.8f, 38.6f, 0);
            P("ER_BrokenTilePile_A", 40.4f, 36.7f, 0, 0.9f);
            Mist(39f, 0.3f, 37.5f, 5.6f, 2.8f, toxicMist);
            Point(38.6f, 1.6f, 37.5f, Toxic, 5f, 6f);
        }

        // ---------------------------------------------------------------- pieces

        static void Cat(float x, float z, float yaw, float scale, float y = 0f) =>
            P("ER_CatStatue_B", x, z, yaw, scale, y, true);

        static void CatCapsule(float x, float z, float yaw)
        {
            Capsule(x, z, false, false);
            var cat = P("ER_CatStatue_B", x, z, yaw, 1.5f, 0.6f, true);
            if (!cat) return;
            foreach (var renderer in cat.GetComponentsInChildren<MeshRenderer>())
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++) materials[i] = specimen;
                renderer.sharedMaterials = materials;
            }
        }

        // Faces south, for north walls.
        static void Poster(float x, float z, float y, float scale = 1.1f) => P("ER_CatPoster", x, z, 0, scale, y, true);

        static void Bowl(float x, float z)
        {
            Cylinder("Bowl", x, 0, z, 0.36f, 0.1f, wax);
            Cylinder("Cat Food", x, 0.1f, z, 0.28f, 0.015f, soil);
        }

        static void Candle(float x, float z, float y)
        {
            float height = 0.12f + 0.16f * (float)random.NextDouble();
            Cylinder("Candle", x, y, z, 0.1f, height, wax);
            Sphere("Flame", x, y + height + 0.06f, z, new Vector3(0.05f, 0.11f, 0.05f), flame);
        }

        // Overlapping strands of different shape and size; the prefabs look like identical arches on their own.
        static void Vine(float x, float z, float yaw)
        {
            float scale = 0.3f + 0.15f * (float)random.NextDouble();
            P("ER_Vine_0" + (1 + random.Next(6)), x, z, yaw, scale, WallHeight - 0.03f - 5.5f * scale);
        }

        static void Planter(float x, float z, float width)
        {
            Box("Planter", x, 0, z, width, 0.45f, 1.2f, metal);
            Box("Planter Soil", x, 0.45f, z, width - 0.16f, 0.03f, 1.04f, soil);
            int count = Mathf.FloorToInt(width / 0.45f);
            for (int i = 0; i < count; i++)
                P("ER_Bush_0" + (i % 3 == 2 ? "3" : i % 3 == 1 ? "2_" : "1_"), x - width / 2 + 0.3f + i * (width - 0.6f) / (count - 1),
                    z + (i % 2 == 0 ? 0.22f : -0.22f), random.Next(360), 0.26f + 0.1f * (float)random.NextDouble(), 0.44f);
            // The lamp stands on the planter so it reads as one object from the gameplay camera.
            foreach (int side in new[] { -1, 1 })
                Box("Grow Light Post", x + side * (width / 2 - 0.08f), 0.45f, z + 0.5f, 0.07f, 1.2f, 0.07f, metal);
            Box("Grow Light Housing", x, 1.63f, z + 0.5f, width, 0.08f, 0.2f, metal);
            Box("Grow Light", x, 1.5f, z + 0.46f, width - 0.2f, 0.13f, 0.08f, growLight);
            Point(x - width / 4, 1.5f, z - 0.1f, new Color(1f, 0.5f, 0.95f), 2f, 2.8f);
            Point(x + width / 4, 1.5f, z - 0.1f, new Color(1f, 0.5f, 0.95f), 2f, 2.8f);
        }

        // A string of coloured bulbs sagging between two walls along X.
        static void Garland(float fromX, float toX, float z, int count)
        {
            Vector3 At(float t) => new Vector3(Mathf.Lerp(fromX, toX, t), 2.45f - 1.4f * t * (1f - t), z);
            for (int i = 0; i < count; i++)
            {
                Vector3 point = At((float)i / count), next = At((i + 1f) / count);
                var wire = Primitive("Wire", PrimitiveType.Cube, black);
                wire.transform.SetPositionAndRotation((point + next) / 2, Quaternion.LookRotation(next - point));
                wire.transform.localScale = new Vector3(0.02f, 0.02f, Vector3.Distance(point, next));
                if (i == 0) continue;
                var material = i % 3 == 0 ? bulbRed : i % 3 == 1 ? bulbWarm : bulbBlue;
                Sphere("Bulb", point.x, point.y - 0.07f, point.z, Vector3.one * 0.14f, material);
            }
        }

        // One mesh with alternating left and right prints along the path.
        static void PawTrail(params Vector2[] path)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();

            void Disc(Vector2 centre, float radius)
            {
                const int sides = 10;
                int start = vertices.Count;
                vertices.Add(new Vector3(centre.x, 0.04f, centre.y));
                for (int i = 0; i < sides; i++)
                {
                    float angle = i * Mathf.PI * 2f / sides;
                    vertices.Add(new Vector3(centre.x + Mathf.Sin(angle) * radius, 0.04f, centre.y + Mathf.Cos(angle) * radius));
                    triangles.AddRange(new[] { start, start + 1 + i, start + 1 + (i + 1) % sides });
                }
            }

            bool left = false;
            for (int i = 1; i < path.Length; i++)
            {
                var forward = (path[i] - path[i - 1]).normalized;
                var right = new Vector2(forward.y, -forward.x);
                float length = Vector2.Distance(path[i], path[i - 1]);
                for (float d = 0.2f; d < length; d += 0.5f)
                {
                    left = !left;
                    var centre = path[i - 1] + forward * d + right * (left ? -0.13f : 0.13f);
                    Disc(centre, 0.075f);
                    for (int toe = -1; toe <= 1; toe++)
                        Disc(centre + right * (toe * 0.08f) + forward * (toe == 0 ? 0.125f : 0.1f), 0.033f);
                }
            }

            var mesh = new Mesh { name = "Paw Prints" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(group);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = paws;
        }
    }
}
