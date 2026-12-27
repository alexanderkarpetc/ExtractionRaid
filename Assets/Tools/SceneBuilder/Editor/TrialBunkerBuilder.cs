using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using static SceneBuilder.Editor.ArenaBuilder;
using static SceneBuilder.Editor.SceneKit;

namespace SceneBuilder.Editor
{
    // Environment-only level: a bunker where people were run through trials. A few big halls in the middle, a ring of
    // connected rooms around them, and five wings at the edges. A wing is a player spawn, a trap room and a curved tunnel inwards.
    // Coordinates below are on the usual 3 m grid; the finished level is scaled up to the proportions of HideoutScene_V3.
    internal static class TrialBunkerBuilder
    {
        internal static readonly Vector3 HideoutScale = new Vector3(1.2f, 1.1f, 1.2f);

        // Middle: H trial hall, Q specimen hall, B control room, r corridors.
        // Ring: a stores, b canteen, c medbay, d dormitory, e lobby, X lift, f armoury, g laboratory, h washroom, i morgue, C cage,
        // j archive, k power, l warehouse, m isolation, n pump room.
        // Wings: 1 G shooting gallery, 2 z steam, 3 v y burners, 4 w p q t o gas, 5 P toxic pools.
        static readonly string[] Map =
        {
            "............PPPPPP555...........",
            "............PPPPPP555...........",
            "............PPPPPP555.......222.",
            ".1111.......PPPPPP..........222.",
            ".1111.......................222.",
            ".1111.................XXX...zzz.",
            ".GG.......aaaabbbbbcccXXX...zzz.",
            ".GG....dddaaaabbbbbccceee...zzz.",
            ".GG....dddaaaabbbbbccceee...zzz.",
            ".GG....dddHHHHHHrrrrrreee.......",
            ".GG....fffHHHHHHrQQQQQeee.......",
            ".GG....fffHHHHHHrQQQQQggg.......",
            ".GG....fffHHHHHHrQQQQQggg.......",
            ".......hhhrrrrrrrQQQQQggg.......",
            ".......hhhBBBBBjjjjQQQiii.......",
            ".......hhhBBBBBjjjjkkkiii.......",
            ".......lllBBBBBjjjjkkkiii.......",
            ".......lllmmmmmmnnnkkkCC...vvv..",
            ".......lllmmmmmmnnnn..CC...vvv..",
            "pppqq......................vvvyy",
            "pppqqoooo..................vvvyy",
            "44444oooo..................vvv..",
            "ttwwwoooo.................3333..",
            "ttwww.....................3333..",
        };

        static readonly HashSet<string> Doors = new HashSet<string>
        {
            // Ring.
            "7,13,E", "8,21,E", "12,8,S", "13,23,S", "18,15,E", "6,23,S", "17,21,E",
            // Ring to the middle.
            "8,15,S", "8,20,S", "9,9,E", "14,9,E", "16,12,S", "14,20,S",
            // Between the halls.
            "13,16,E", "13,11,S", "15,14,E", "16,18,E",
            // Wings.
            "1,17,E", "5,1,S", "20,1,S", "20,4,S", "21,0,S", "21,3,S", "21,4,E", "4,29,S", "21,28,S", "20,29,E",
        };

        static readonly HashSet<string> Openings = new HashSet<string>
        {
            // Ring.
            "7,9,E", "7,18,E", "9,8,S", "15,8,S", "10,23,S", "15,21,E", "17,18,E", "17,9,E",
            // Ring to the middle.
            "8,12,S", "8,17,S", "11,9,E", "9,21,E", "12,21,E", "13,9,E", "16,17,S",
            // Between the halls.
            "10,15,E", "11,15,E", "12,12,S", "12,13,S", "9,19,S", "11,16,E", "13,14,S", "13,16,S", "14,18,E",
            // Tunnel mouths.
            "2,11,E", "6,8,S", "12,2,S", "14,6,E", "21,8,E", "18,12,S", "8,28,S", "12,24,E", "16,28,S", "15,24,E",
            // Closed by bars, see Bars.
            "13,12,S", "13,13,S", "12,16,E", "16,22,S",
        };

        // No way through, but everybody sees and shoots through them.
        static readonly string[] Bars = { "13,12,S", "13,13,S", "12,16,E", "16,22,S" };

        // Short walls inside rooms.
        static readonly HashSet<string> Partitions = new HashSet<string>
        {
            "6,11,E", "6,15,E", "8,23,S", "8,24,S", "13,8,E", "15,23,S", "15,24,S", "16,19,E", "17,12,E",
        };

        internal static readonly SceneRecipe Recipe = new SceneRecipe
        {
            Name = "Trial Bunker",
            Description = "Big halls in the middle, a ring of connected rooms around them and five spawn wings with trap rooms and curved " +
                          "tunnels. Hideout V3 proportions, 115 x 86 m, environment only.",
            ScenePath = "Assets/Scenes/Concepts/TrialBunker_Environment.unity",
            RenderFolder = "LevelDesign/TrialBunker",
            Build = () => BuildScene(Recipe, Map, Doors, Openings, 41, Compose),
            Render = () => RenderShots(Recipe),
            Shots = new[]
            {
                Shot("00_overview", 48f, 34f, 118f), Shot("01_trial_hall", 39f, 39f, 23f), Shot("02_specimen_hall", 58.5f, 35.5f, 22f),
                Shot("03_control_room", 37.5f, 26f, 19f), Shot("04_ring_north_west", 31f, 48f, 23f), Shot("05_ring_north_east", 61f, 48f, 24f),
                Shot("06_ring_west", 25.5f, 33f, 22f), Shot("07_ring_east", 70.5f, 31f, 22f), Shot("08_ring_south_west", 32f, 18.5f, 23f),
                Shot("09_ring_south_east", 58f, 21f, 24f), Shot("10_gallery", 7f, 47f, 27f), Shot("11_gas", 13f, 8f, 25f),
                Shot("12_steam", 88.5f, 54f, 24f), Shot("13_burners", 86f, 10.5f, 25f), Shot("14_toxic_pools", 49f, 66f, 23f),
                Shot("15_tunnel", 28f, 60f, 22f), Shot("16_game_view", 50f, 37f, 14.6f),
            },
        };

        internal static SceneShot Shot(string name, float x, float z, float distance) =>
            new SceneShot(name, x * HideoutScale.x, z * HideoutScale.z, distance);

        // Start, two control points, end. Both ends lie on a tunnel mouth.
        static readonly Vector2[][] Tunnels =
        {
            new[] { new Vector2(36f, 64.5f), new Vector2(28f, 64.5f), new Vector2(25.5f, 59f), new Vector2(25.5f, 51f) },
            new[] { new Vector2(7.5f, 33f), new Vector2(7.5f, 27f), new Vector2(13f, 28.5f), new Vector2(21f, 28.5f) },
            new[] { new Vector2(27f, 7.5f), new Vector2(34f, 7.5f), new Vector2(37.5f, 9f), new Vector2(37.5f, 15f) },
            new[] { new Vector2(85.5f, 45f), new Vector2(85.5f, 38f), new Vector2(82f, 34.5f), new Vector2(75f, 34.5f) },
            new[] { new Vector2(85.5f, 21f), new Vector2(85.5f, 26f), new Vector2(81f, 25.5f), new Vector2(75f, 25.5f) },
        };

        static Material ember, slime, wet;

        static void Compose()
        {
            CreateArenaMaterials();
            ember = Lit("Ember", new Color(0.12f, 0.03f, 0.01f), 0f, 0.1f, new Color(1.9f, 0.42f, 0.05f));
            slime = Lit("ToxicSlime", new Color(0.05f, 0.2f, 0.07f), 0f, 0.85f, new Color(0.02f, 0.2f, 0.05f));
            wet = Lit("WetFloor", new Color(0.06f, 0.08f, 0.09f, 0.6f), 0f, 0.7f, default, true);

            Atmosphere(new Vector3(39f * HideoutScale.x, 0, 39f * HideoutScale.z));
            Floors(FloorKey);
            Walls(WallLooks(), "HQBcgzoCiXekPGvyhdfablmnjwpqt12345r.", "", Partitions);
            BarredOpenings();
            foreach (var tunnel in Tunnels) Tunnel(tunnel);

            TrialHall(); SpecimenHall(); ControlRoom(); Corridors();
            Stores(); Canteen(); Medbay(); Dormitory(); Lobby(); Armoury(); Laboratory(); Washroom(); Morgue(); Archive(); Power();
            Warehouse(); Isolation(); PumpRoom();
            GalleryWing(); GasWing(); SteamWing(); BurnerWing(); PoolWing();
            FightSetup();
            Litter(room => room == 'j' ? 0.6 : room == 'r' ? 0.25 : 0.12);
            ScaleToHideout("Trial Bunker");
        }

        static Dictionary<char, Material> WallLooks()
        {
            var looks = new Dictionary<char, Material>();
            void Use(string look, string rooms) { foreach (char room in rooms) looks[room] = SceneKit.Wall(look); }
            Use("Military", "HfGe1X"); Use("Containment", "QoC"); Use("Control", "Bj"); Use("Med", "cim"); Use("Lab", "gzh2");
            Use("Garage", "Pal5"); Use("Power", "kvyn3"); Use("Corridor", "rbdwpqt4.");
            return looks;
        }

        static string FloorKey(char room)
        {
            double roll = random.NextDouble();
            switch (room)
            {
                case 'c': case 'h': case 'z': case 'i': return roll < 0.3 ? "T_Floor_02_B|3" : "T_Floor_02|3";
                case 'Q': case 'g': case 'o': case 'C': return "T_Floor_02_C|3";
                case 'H': case 'e': case 'X': case 'f': case 'G': return "T_Floor_04|3";
                case 'B': case 'k': case 'n': case 'v': return "T_Floor_05|3";
                case 'b': case 'd': case 'j': return "T_Wall_Floor11|3";
                default: return roll < 0.5 ? "T_Floor_01|3" : roll < 0.8 ? "T_Floor_01_01|3" : "T_Floor_01_03|3";
            }
        }

        // Everything but lights, camera and volume goes under one root, the way the hideout itself was enlarged.
        internal static void ScaleToHideout(string name)
        {
            var parts = SceneManager.GetActiveScene().GetRootGameObjects().Where(go => go.name != "Atmosphere").ToArray();
            var root = new GameObject(name).transform;
            foreach (var part in parts) part.transform.SetParent(root, true);
            root.localScale = HideoutScale;
            foreach (var light in root.GetComponentsInChildren<Light>()) light.range *= HideoutScale.x;
        }

        // ---------------------------------------------------------------- tunnels

        static void Tunnel(Vector2[] curve)
        {
            Group("Tunnel");
            const int Steps = 24;
            const float Half = 1.5f, Thickness = 0.16f;
            var points = new Vector2[Steps + 1];
            var sides = new Vector2[Steps + 1];
            for (int i = 0; i <= Steps; i++)
            {
                float t = i / (float)Steps, u = 1f - t;
                points[i] = u * u * u * curve[0] + 3f * u * u * t * curve[1] + 3f * u * t * t * curve[2] + t * t * t * curve[3];
                var ahead = u * u * (curve[1] - curve[0]) + 2f * u * t * (curve[2] - curve[1]) + t * t * (curve[3] - curve[2]);
                sides[i] = new Vector2(-ahead.y, ahead.x).normalized;
            }

            TunnelFloor(points, sides, Half);
            var face = SceneKit.Wall("Corridor");
            var sketch = new MeshSketch();
            foreach (float sign in new[] { -1f, 1f })
            {
                float run = 0f;
                for (int i = 0; i < Steps; i++)
                {
                    Vector3 from = Flat(points[i] + sides[i] * (sign * Half)), to = Flat(points[i + 1] + sides[i + 1] * (sign * Half));
                    Vector3 line = to - from, outward = Flat(sides[i] + sides[i + 1]).normalized * sign;
                    Vector2 uv = new Vector2(run / Cell, 0), uvLength = new Vector2(line.magnitude / Cell, 0);
                    sketch.Face(from, line, Vector3.up * WallHeight, -outward, face, uv, uvLength, Vector2.up);
                    sketch.Face(from + outward * Thickness, line, Vector3.up * WallHeight, outward, face, uv, uvLength, Vector2.up);
                    sketch.Box((from + to) / 2f + outward * (Thickness / 2f) + Vector3.up * (WallHeight + 0.01f),
                        new Vector3(Thickness + 0.02f, 0.03f, line.magnitude + 0.06f), black, Quaternion.LookRotation(line));
                    // A pipe follows the left wall, ribs mark the sections.
                    if (sign > 0f)
                        Beam(sketch, from - outward * 0.12f + Vector3.up * 1.9f, to - outward * 0.12f + Vector3.up * 1.9f, 0.14f, darkRust);
                    if (i % 4 == 2)
                        sketch.Box(from - outward * 0.04f + Vector3.up * (WallHeight / 2f), new Vector3(0.12f, WallHeight, 0.26f), concrete,
                            Quaternion.LookRotation(line));
                    run += line.magnitude;
                }
            }
            sketch.ToObject("Tunnel Walls", true);
            // Small cover on alternating sides; about 2 m of the width stay free.
            Vector2 near = points[7] + sides[7] * 0.95f, far = points[17] - sides[17] * 1.05f;
            Solid("ER_WoodenBox_C", near.x, near.y, Mathf.Atan2(-sides[7].y, sides[7].x) * Mathf.Rad2Deg, 0.8f);
            Solid("ER_MetalDrum_B", far.x, far.y, 0f, 0.95f);
            foreach (int i in new[] { 4, 12, 20 }) Point(points[i].x, 2.3f, points[i].y, i == 12 ? Cold : Warm, 4.5f, 7f);
        }

        static Vector3 Flat(Vector2 point) => new Vector3(point.x, 0, point.y);

        static void TunnelFloor(Vector2[] points, Vector2[] sides, float half)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int i = 0; i < points.Length; i++)
            {
                // Left edge, then right edge.
                vertices.Add(Flat(points[i] + sides[i] * half));
                vertices.Add(Flat(points[i] - sides[i] * half));
                if (i == 0) continue;
                int n = i * 2;
                triangles.AddRange(new[] { n - 2, n, n + 1, n - 2, n + 1, n - 1 });
            }
            var mesh = new Mesh { name = "Tunnel Floor" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, vertices.Select(v => new Vector2(v.x, v.z) / Cell).ToList());
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            MeshSketch.Spawn(mesh.name, mesh, new[] { concrete }).AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        // ---------------------------------------------------------------- shared pieces

        static void BarredOpenings()
        {
            Group("Bars");
            foreach (string id in Bars)
            {
                string[] p = id.Split(',');
                int r = int.Parse(p[0]), c = int.Parse(p[1]);
                bool south = p[2] == "S";
                float x = south ? (c + 0.5f) * Cell : (c + 1) * Cell, z = south ? Depth - (r + 1) * Cell : Depth - (r + 0.5f) * Cell;
                var sketch = new MeshSketch();
                for (int i = 0; i <= 10; i++) sketch.Box(-1.5f + i * 0.3f, 0, 0, 0.05f, 2.4f, 0.05f, darkRust);
                foreach (float y in new[] { 0.06f, 0.75f, 2.36f }) sketch.Box(0, y, 0, 3f, 0.08f, 0.09f, darkRust);
                sketch.ToObject("Bars").transform.SetPositionAndRotation(new Vector3(x, 0, z), Quaternion.Euler(0, south ? 0 : 90, 0));
                // Ends below eye level, so sight and bullets pass.
                Blocker("Bars Collider", x, 0.4f, z, south ? 3f : 0.2f, 0.8f, south ? 0.2f : 3f);
            }
        }

        // 2.5 m of wire that stops walking but not bullets.
        static void Wire(float x, float z, bool alongX)
        {
            P("ER_BiberWire_A", x, z, alongX ? 90 : 0, 1f);
            Blocker("Wire Collider", x, 0.4f, z, alongX ? 2.5f : 0.7f, 0.8f, alongX ? 0.7f : 2.5f);
        }

        // Closed trapdoor: only the look of a pit, the floor stays walkable.
        static void PitLid(float x, float z)
        {
            Quad("Pit", x, 0.012f, z, 1.9f, 1.9f, black);
            Quad("Pit Lid", x, 0.016f, z, 1.7f, 1.7f, darkRust);
            for (int i = 0; i < 4; i++) Quad("Pit Gap", x - 0.63f + i * 0.42f, 0.02f, z, 0.05f, 1.7f, black);
        }

        internal static void Column(float x, float z)
        {
            Box("Column", x, 0, z, 0.9f, WallHeight, 0.9f, concrete);
            Box("Column Cap", x, WallHeight, z, 0.94f, 0.03f, 0.94f, black);
            Box("Column Stripe", x, 0.9f, z, 0.92f, 0.25f, 0.92f, hazard);
            Blocker("Column", x, WallHeight / 2f, z, 0.9f, WallHeight, 0.9f);
        }

        static void Tube(float x, float z, bool broken)
        {
            Capsule(x, z, broken);
            Blocker("Capsule", x, 1.3f, z, 1.9f, 2.6f, 1.9f);
        }

        internal static void Rack(float x, float z, float yaw)
        {
            Server(x, z, yaw);
            Blocker("Server", x, 0.9f, z, 1.1f, 1.8f, 1.1f);
        }

        internal static void Boiler(float x, float z)
        {
            Cylinder("Boiler Base", x, 0, z, 1.3f, 0.2f, metal);
            Cylinder("Boiler", x, 0.2f, z, 1.6f, 1.9f, darkRust);
            foreach (float y in new[] { 0.5f, 1.2f, 1.9f }) Cylinder("Boiler Band", x, y, z, 1.68f, 0.1f, steel);
            Cylinder("Boiler Flue", x, 2.1f, z, 0.4f, 0.5f, rust);
            Box("Fire Door", x, 0.45f, z - 0.8f, 0.6f, 0.45f, 0.1f, glowRed);
            Blocker("Boiler", x, 1f, z, 1.5f, 2f, 1.5f);
        }

        static void Spill(float x, float z, float radius) => Patch(x, z, radius, fluid, 0.02f);

        static void Pool(float x, float z, float width, float length)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                Box("Pool Rim", x, 0, z + side * length / 2f, width + 0.4f, 0.4f, 0.4f, stone);
                Box("Pool Rim", x + side * width / 2f, 0, z, 0.4f, 0.4f, length, stone);
            }
            Quad("Pool Bottom", x, 0.03f, z, width, length, slime);
            Quad("Pool", x, 0.24f, z, width, length, fluid);
            // Brighter scum breaks up the flat surface.
            for (float at = 1.3f; at < width - 1f; at += 2.3f)
                Patch(x - width / 2f + at, z + length * (0.3f * (float)random.NextDouble() - 0.15f), length * 0.3f, fluid, 0.26f);
            Blocker("Pool", x, 0.2f, z, width + 0.4f, 0.4f, length + 0.4f);
        }

        internal static void LightRow(Color color, float intensity, params Vector2[] spots)
        {
            foreach (var spot in spots) Point(spot.x, 2.4f, spot.y, color, intensity, 7f);
        }

        // ---------------------------------------------------------------- middle

        static void TrialHall()
        {
            Group("Trial Hall");
            // The ring on the floor stays empty; cover stands around it, wire closes two short cuts.
            Ring("Trial Ring", 39f, 39f, 3.2f, 0.22f, hazard);
            Ring("Trial Ring", 39f, 39f, 2.7f, 0.08f, hazard);
            Label("TRIAL 0", 39f, 39f, 13f);
            Column(34f, 41.8f); Column(44f, 41.8f); Column(34f, 36.2f); Column(44f, 36.2f);
            Solid("ER_PowerTransformer_A", 32.4f, 34.9f, 90f, 0.75f);
            Solid("ER_WoodenBox_E", 41.6f, 43.6f, 5f, 1f);
            Solid("ER_MilitaryCrate_A", 34.2f, 39f, 0f, 1.5f);
            Solid("ER_WoodenBox_B", 43.9f, 39.2f, 90f, 1f);
            Solid("ER_TrainingAutomaton_A", 44f, 33.9f, 0f, 1.1f);
            Solid("ER_RangeDummy_A", 46.8f, 34f, -40f, 1f);
            Wire(38.6f, 34.4f, true); Wire(32f, 40.9f, false);
            PitLid(46.2f, 42.6f);
            foreach (float x in new[] { 33.2f, 40.5f }) P("ER_SectorSign_A", x, 44.85f, 180, 0.8f, 1.6f);
            foreach (float x in new[] { 35.3f, 44.4f }) Warning(x, 44.75f, 180, Red);
            Spot(39f, 6f, 39f, Warm, 60f, 11f, 80f);
            LightRow(Amber, 5f, new Vector2(32.5f, 43f), new Vector2(45.5f, 43f), new Vector2(45.5f, 34.5f));
            LightRow(Red, 3f, new Vector2(32.5f, 36.5f));
        }

        static void SpecimenHall()
        {
            Group("Specimen Hall");
            // Two rows of tubes with a lane between them.
            Tube(54.3f, 39.6f, false); Tube(57.9f, 38.6f, true); Tube(63.6f, 39.6f, false);
            Tube(54.3f, 34.4f, false); Tube(59.6f, 34f, false); Tube(63f, 31.8f, true);
            Solid("ER_ComputerTerminal_A", 52f, 32.4f, 90f, 1.3f);
            Solid("ER_InstrumentCart_A", 57f, 32.6f, 35f, 1f);
            Solid("ER_ShippingBox_B", 65f, 37f, 90f, 1f);
            Solid("ER_RadioactiveWasteDrum_A", 64.9f, 28f, 0f, 1.1f);
            Solid("ER_RadioactiveWasteDrum_A", 64.9f, 29.1f, 0f, 1.1f);
            Spill(58.6f, 37f, 1.7f); Spill(62.6f, 30.2f, 1.3f);
            Label("SPECIMENS", 60.6f, 36.4f, 9f);
            LightRow(Toxic, 3.5f, new Vector2(56f, 37f), new Vector2(62f, 35.5f));
            LightRow(Cool, 5f, new Vector2(53f, 31.5f), new Vector2(60f, 28.8f), new Vector2(60.5f, 40.8f));
        }

        static void ControlRoom()
        {
            Group("Control Room");
            // Consoles face the bars, so the staff could watch the trials.
            foreach (float x in new[] { 37.6f, 39.2f, 40.8f }) Solid("ER_ComputerTerminal_A", x, 28.6f, 180f, 1.3f);
            foreach (float x in new[] { 38.4f, 40.2f }) Solid("ER_MetalChair_A", x, 27f, 10f, 1f);
            foreach (float x in new[] { 31.6f, 32.9f, 34.2f }) Rack(x, 21.8f, 0f);
            Solid("ER_WoodenTable_A", 37.4f, 24.3f, 0f, 0.9f);
            Solid("ER_FilingCabinet_A", 40.6f, 21.9f, 0f, 0.95f);
            Solid("ER_FilingCabinet_A", 41.6f, 21.9f, 0f, 0.95f);
            Solid("ER_ElectricalPanel_A", 31f, 25.2f, 90f, 1f);
            Solid("ER_Armchair_A", 43.7f, 22.3f, -45f, 1.2f);
            foreach (float z in new[] { 23.4f, 27.2f }) Column(35.2f, z);
            Solid("ER_FilingCabinetBox_A", 41f, 24.6f, 80f, 0.6f); P("ER_PortableRadio_A", 37.8f, 24.3f, 160, 0.6f, 0.9f);
            Label("CONTROL", 39.6f, 25.7f, 7f);
            Point(38f, 2.5f, 25.6f, Cold, 8f, 9f, true);
            LightRow(Cool, 4f, new Vector2(32.5f, 23.5f), new Vector2(43f, 24f));
            LightRow(Toxic, 2f, new Vector2(39.2f, 28f));
        }

        static void Corridors()
        {
            Group("Corridors");
            Wire(50.4f, 33.6f, false); Wire(33.2f, 32.4f, true);
            PitLid(54f, 43.5f); PitLid(49.5f, 40.5f); PitLid(46f, 31.5f);
            Solid("ER_MetalDrum_A", 65.3f, 44.3f, 0f, 1f);
            Solid("ER_WoodenBox_C", 55.8f, 44.3f, 5f, 1f);
            Solid("ER_ElectricalCabinet_C", 48.6f, 31.4f, 90f, 1.5f);
            PipeRun("ER_PipeBundle_Separatle_D", 52f, 2f, 44.65f, 2);
            PipeRun("ER_PipeBundle_Separatle_A", 31.8f, 2f, 32.65f, 1);
            Label("< TRIALS", 58f, 43.6f, 7f); Label("SPECIMENS >", 41.5f, 31.4f, 6f);
            LightRow(Warm, 5f, new Vector2(52f, 43.5f), new Vector2(61f, 43.5f), new Vector2(49.5f, 36f), new Vector2(49.5f, 31.5f),
                new Vector2(41f, 31.5f), new Vector2(33f, 31.5f));
        }

        // ---------------------------------------------------------------- ring

        static void Stores()
        {
            Group("Stores");
            foreach (float x in new[] { 31.4f, 33.4f }) Solid("ER_StoreShelf_SingleSided_A", x, 53.5f, 180f, 1.1f);
            foreach (float x in new[] { 37.6f, 39.6f }) Solid("ER_StoreShelf_SingleSided_A", x, 53.5f, 180f, 1.1f);
            Solid("ER_StoreShelf_DoubleSided_A", 34.2f, 48.2f, 90f, 1f);
            Solid("ER_StoreShelf_DoubleSided_A", 38.6f, 49.6f, 0f, 1f);
            Solid("ER_WoodenBox_D", 31.2f, 46.4f, 90f, 1f);
            Solid("ER_ShippingBox_A", 41.2f, 46f, 10f, 1f);
            Solid("ER_ShippingBox_C", 33.2f, 50.9f, 20f, 1f); Solid("ER_ShippingBox_D", 40.9f, 51.6f, 5f, 1f);
            Solid("ER_WoodenCrate_A", 40f, 46.2f, 80f, 1.2f);
            Label("STORES", 36.4f, 51.4f, 6f);
            LightRow(Warm, 6f, new Vector2(33f, 50.5f), new Vector2(39.5f, 51.5f), new Vector2(38f, 47f));
        }

        static void Canteen()
        {
            Group("Canteen");
            foreach (var spot in new[] { new Vector2(45f, 48.2f), new Vector2(50f, 48.4f), new Vector2(54.4f, 47.6f) })
            {
                Solid("ER_WoodenTable_A", spot.x, spot.y, 0f, 0.8f);
                P("ER_WoodenChair_A", spot.x - 0.6f, spot.y + 1f, 180, 1f); P("ER_WoodenChair_A", spot.x + 0.7f, spot.y - 1f, 15, 1f);
            }
            Solid("ER_KitchenStove_A", 49.2f, 53.1f, 180f, 0.9f);
            Solid("ER_KitchenSinkCabinet_A", 51.4f, 53.2f, 180f, 1f);
            Solid("ER_KitchenBaseCabinet_A", 53.8f, 53.4f, 180f, 1.35f);
            Solid("ER_Refrigerator_B", 56.1f, 53.1f, 180f, 1f);
            Solid("ER_VendingMachine_A", 43.4f, 53f, 180f, 1.8f);
            Solid("ER_Sofa_A", 46f, 53.2f, 180f, 0.6f);
            Wire(48.8f, 45.7f, true);
            Label("CANTEEN", 52f, 50.9f, 6f);
            Point(50f, 2.5f, 49f, Warm, 9f, 10f, true);
            LightRow(Warm, 5f, new Vector2(45f, 51.6f), new Vector2(54.6f, 51.4f));
        }

        static void Medbay()
        {
            Group("Medbay");
            foreach (float x in new[] { 58.6f, 61.2f, 63.8f })
            {
                Solid("ER_HospitalBed_A", x, 52.6f, 90f, 2.2f);
                if (x < 63f) Solid("ER_MedicalPrivacyScreen_A", x + 1.3f, 52.4f, 90f, 1.7f);
            }
            Solid("ER_InstrumentCart_A", 60.6f, 49f, 20f, 1f);
            Solid("ER_HospitalBedsideCabinet_A", 65.3f, 50.2f, -90f, 1f);
            Solid("ER_KitchenBaseCabinet_A", 58.8f, 45.6f, 0f, 1.35f);
            P("ER_MedicalLabTray_A", 58.6f, 45.6f, 10, 0.8f, 0.82f);
            Solid("ER_PatientMonitor_A", 65.2f, 48.6f, -90f, 1.2f);
            Label("MEDBAY", 62f, 47.2f, 7f);
            Point(61.5f, 2.5f, 49.5f, Cool, 9f, 9f, true);
        }

        static void Dormitory()
        {
            Group("Dormitory");
            foreach (float z in new[] { 44f, 46.6f }) Solid("ER_MetalBed_A", 22.35f, z, 90f, 1.05f);
            Solid("ER_MetalBed_A", 28.8f, 46.2f, 0f, 1.05f);
            foreach (float x in new[] { 22f, 22.7f, 23.4f }) Solid("ER_MilitaryLocker_A", x, 50.6f, 180f, 1.9f);
            Solid("ER_WoodenTable_B", 25.6f, 45f, 90f, 1.1f);
            Solid("ER_HospitalBedsideCabinet_A", 21.6f, 48.6f, 90f, 0.9f);
            P("ER_Mattress_A", 24.6f, 47.8f, 70, 1.1f);
            LightRow(Warm, 6f, new Vector2(25.5f, 47.5f)); LightRow(Amber, 4f, new Vector2(23f, 44.5f));
        }

        static void Lobby()
        {
            Group("Lobby");
            Solid("ER_CheckoutCounter_A", 70f, 47.6f, 0f, 1f);
            Solid("ER_MetalChair_A", 70f, 49.2f, 180f, 1f);
            foreach (float x in new[] { 72.4f, 73.6f }) Solid("ER_MetalLocker_A", x, 45.5f, 0f, 1.9f);
            Solid("ER_SandbagBarricade_A", 72.6f, 41.8f, 90f, 1f);
            Solid("ER_WoodenBox_C", 67f, 40f, 8f, 1f);
            Label("RECEPTION", 70.4f, 43f, 6f);
            LightRow(Cool, 6f, new Vector2(70.5f, 48.6f), new Vector2(70f, 42f));

            Group("Lift");
            P("ER_CargoLiftPlatform_A", 72.6f, 54.4f, 180, 1f);
            Stripe(70.4f, 52f, 3f, 0.25f);
            Solid("ER_PowerControlPanel_A", 67.2f, 56.4f, 180f, 1.3f);
            Solid("ER_MilitaryCrate_A", 67f, 53f, 0f, 1.2f);
            Label("EXIT", 68.8f, 54.4f, 8f);
            Warning(70f, 56.75f, 180, Amber);
            Point(71.5f, 2.6f, 54f, Warm, 9f, 8f, true);
        }

        static void Armoury()
        {
            Group("Armoury");
            Solid("ER_ArmoryDisplay_A", 21.6f, 39.4f, 90f, 1f);
            Solid("ER_WeaponWorkbench_A", 21.8f, 35.6f, 90f, 1.9f);
            Solid("ER_MilitaryCrate_A", 28.6f, 40.6f, 0f, 1.4f);
            Solid("ER_MilitaryCrate_A", 27.6f, 34.4f, 90f, 1.4f);
            Solid("ER_WoodenBox_B", 25f, 38f, 20f, 1f);
            Solid("ER_MilitaryLocker_A", 29.4f, 34f, -90f, 1.9f);
            Label("ARMOURY", 26.4f, 36.2f, 6f);
            Point(25.5f, 2.5f, 37.5f, Warm, 7f, 9f, true);
        }

        static void Laboratory()
        {
            Group("Laboratory");
            foreach (float z in new[] { 37f, 31.6f }) Solid("ER_KitchenBaseCabinet_A", 74.3f, z, -90f, 1.35f);
            Solid("ER_KitchenBaseCabinet_A", 70f, 36.4f, 0f, 1.35f);
            Solid("ER_KitchenBaseCabinet_A", 70f, 35.55f, 180f, 1.35f);
            P("ER_MedicalLabTray_A", 69.6f, 36f, 10, 0.9f, 0.82f); P("ER_MedicalLabTray_A", 74.3f, 37.4f, 90, 0.8f, 0.82f);
            Solid("ER_WorkshopStool_A", 71.6f, 34.4f, 0f, 0.8f);
            Tube(67.4f, 37.6f, false);
            Rack(67f, 31f, 0f); Rack(68.3f, 31f, 0f);
            Label("LAB", 72.6f, 33.6f, 7f);
            Point(70.5f, 2.5f, 34.4f, Cold, 8f, 9f, true);
        }

        static void Washroom()
        {
            Group("Washroom");
            foreach (float z in new[] { 25f, 26.4f }) Solid("ER_Toilet_A", 21.9f, z, 90f, 0.75f);
            foreach (float x in new[] { 28f, 29.2f }) Solid("ER_PedestalSink_A", x, 24.8f, 0f, 1f);
            Solid("ER_Bathtub_A", 22f, 31.6f, 0f, 1f);
            Solid("ER_WashingMachine_TopLoad_A", 29f, 26.4f, -90f, 0.8f);
            P("ER_BrokenTilePile_A", 25f, 26.2f, 40, 1.3f);
            Patch(26.6f, 28f, 0.8f, wet, 0.02f); Patch(24.2f, 25.6f, 0.6f, wet, 0.02f);
            LightRow(Cool, 6f, new Vector2(24.5f, 29f), new Vector2(27.5f, 26f));
        }

        static void Morgue()
        {
            Group("Morgue");
            foreach (float x in new[] { 70.4f, 73.4f }) Solid("ER_HospitalBed_A", x, 22.4f, 90f, 2.1f);
            Solid("ER_Refrigerator_A", 66.8f, 29.2f, 180f, 1.2f);
            Solid("ER_Refrigerator_A", 68f, 29.2f, 180f, 1.2f);
            Solid("ER_InstrumentCart_A", 72.6f, 28f, 30f, 1f);
            Solid("ER_HospitalBed_A", 69.8f, 28f, 0f, 2.1f);
            Solid("ER_ShippingBox_B", 74f, 29f, 0f, 0.9f);
            Label("COLD ROOM", 70f, 25.6f, 6f);
            LightRow(Cold, 6f, new Vector2(70f, 27.5f)); LightRow(Cold, 4f, new Vector2(71f, 22.6f));

            Group("Cage");
            foreach (float x in new[] { 69f, 71f }) Solid("ER_HospitalBed_A", x, 16.4f, 90f, 2.1f);
            Solid("ER_WoodenBox_E", 67.4f, 16f, 90f, 0.9f);
            P("ER_Mattress_A", 70.6f, 19.4f, 100, 1.1f);
            Label("SUBJECTS", 69f, 18.3f, 5f);
            LightRow(Red, 4f, new Vector2(69f, 18f));
        }

        static void Archive()
        {
            Group("Archive");
            foreach (float z in new[] { 28.4f, 27.4f, 26.4f }) Solid("ER_FilingCabinet_A", 53.6f, z, 90f, 1f);
            foreach (float x in new[] { 46f, 46.9f, 47.8f, 48.7f }) Solid("ER_FilingCabinet_A", x, 21.7f, 0f, 1f);
            foreach (float z in new[] { 24.6f, 27.6f }) Solid("ER_WoodenShelf_A", 47.6f, z, 0f, 1.1f);
            Solid("ER_WoodenTable_A", 51.8f, 24.2f, 0f, 0.85f);
            Solid("ER_FloorLamp_A", 56.3f, 24.6f, 0f, 1f);
            P("ER_BookPile_A", 50.4f, 27.4f, 40, 1.1f); P("ER_BookPile_A", 55.6f, 21.8f, 10, 1f);
            Label("ARCHIVE", 51f, 26f, 7f);
            Point(51f, 2.5f, 26f, Warm, 7f, 9f, true);
            LightRow(Amber, 4f, new Vector2(55.5f, 25f));
        }

        static void Power()
        {
            Group("Power");
            Solid("ER_PowerTransformer_A", 63.2f, 22f, 90f, 0.8f);
            Solid("ER_ElectricalCabinet_D", 58.2f, 25.9f, 180f, 1.1f);
            Solid("ER_ElectricalCabinet_A", 64.4f, 26.2f, 180f, 1f);
            Solid("ER_MobileGenerator_A", 59f, 21.9f, 90f, 1.4f);
            Solid("ER_FuelDrum_A", 65.3f, 18.7f, 0f, 1f);
            Stripe(63.2f, 19.8f, 3f, 0.2f);
            Warning(63f, 26.75f, 180, Amber);
            LightRow(Amber, 6f, new Vector2(62f, 25f), new Vector2(59f, 20f)); LightRow(Red, 3f, new Vector2(64.8f, 21f));
        }

        static void Warehouse()
        {
            Group("Warehouse");
            Solid("ER_WoodenBox_E", 22.4f, 22.8f, 0f, 1f); Solid("ER_WoodenBox_D", 22f, 20.6f, 90f, 1f);
            Solid("ER_ShippingBox_B", 28.8f, 22.8f, 0f, 1f); Solid("ER_ShippingBox_A", 28.9f, 21.3f, 12f, 1f);
            Solid("ER_WoodPlankPile_A", 25.4f, 18.6f, 90f, 0.8f);
            Solid("ER_MetalDrum_A", 21.8f, 16f, 0f, 1f); Solid("ER_MetalDrum_B", 22.9f, 15.9f, 0f, 1f);
            Solid("ER_WoodenHandCart_A", 28.4f, 16.4f, 60f, 0.9f);
            LightRow(Warm, 6f, new Vector2(25.5f, 21.5f), new Vector2(25f, 16.8f));
        }

        static void Isolation()
        {
            Group("Isolation");
            foreach (float x in new[] { 33f, 42.6f, 45.6f }) Solid("ER_MetalBed_A", x, 19.7f, 0f, 1f);
            Solid("ER_MedicalPrivacyScreen_A", 34.5f, 19.8f, 90f, 1.7f); Solid("ER_MedicalPrivacyScreen_A", 44.1f, 19.8f, 90f, 1.7f);
            Solid("ER_MetalChair_A", 41f, 17.2f, 60f, 1f);
            Solid("ER_InstrumentCart_A", 42.2f, 16.3f, 20f, 1f);
            Solid("ER_ShippingBox_C", 33f, 15.7f, 0f, 1f);
            Solid("ER_Television_A", 46.9f, 17.8f, -120f, 1f);
            PitLid(31.6f, 17f); PitLid(37.5f, 18.6f);
            Label("ISOLATION", 44f, 17.4f, 5f);
            LightRow(Cool, 5f, new Vector2(34f, 17.6f), new Vector2(44.4f, 17.6f)); LightRow(Red, 3f, new Vector2(38f, 17f));
        }

        static void PumpRoom()
        {
            Group("Pump Room");
            Solid("ER_PipeBundle_B", 56.8f, 16.3f, 0f, 0.95f);
            Solid("ER_AirCompressor_A", 49.2f, 20.2f, 90f, 1.6f);
            Solid("ER_VentilationUnit_A", 52f, 15.9f, 90f, 1f);
            Solid("ER_MetalDrum_Crushed_A", 55.6f, 20.2f, 20f, 0.9f);
            Wire(54.2f, 18.3f, true);
            Patch(50.6f, 18f, 1.1f, wet, 0.02f); Patch(56.6f, 18.4f, 0.7f, wet, 0.02f);
            LightRow(Amber, 5f, new Vector2(51f, 18f), new Vector2(57f, 17.6f));
        }

        // ---------------------------------------------------------------- wings

        static void GalleryWing()
        {
            Group("Gallery Wing");
            Solid("ER_MetalBed_A", 13.6f, 61.6f, 0f, 1f); Solid("ER_MetalLocker_A", 11.4f, 62.5f, 180f, 1.9f);
            Solid("ER_MetalLocker_A", 12.1f, 62.5f, 180f, 1.9f);
            Solid("ER_WoodenTable_A", 9.2f, 55.4f, 0f, 0.85f); Solid("ER_WoodenBox_C", 14.2f, 55f, 5f, 1f);
            Label("1", 7.4f, 59.4f, 16f);
            Solid("ER_WoodenBox_D", 8.6f, 61.8f, 0f, 1f); Solid("ER_ShippingBox_B", 14f, 57.8f, 90f, 1f);
            P("ER_BulletinBoard_A", 5.6f, 62.85f, 180, 1.4f, 1.1f); P("ER_Mattress_A", 11.2f, 59.8f, 60, 1.2f);
            LightRow(Warm, 6f, new Vector2(6f, 58.5f), new Vector2(12f, 58.5f));

            // Zigzag between barricades, targets along the walls and a gun robot at the far end.
            foreach (float z in new[] { 49.4f, 41.4f }) Solid("ER_SandbagBarricade_A", 4.6f, z, 0f, 1f);
            Solid("ER_SandbagBarricade_A", 7.4f, 45.4f, 0f, 1f); Solid("ER_SandbagBarricade_A", 7.4f, 37.4f, 0f, 1f);
            foreach (float z in new[] { 47.4f, 43.4f }) Solid("ER_RangeTarget_A", 8.3f, z, -135f, 0.9f);
            Solid("ER_RangeTarget_B", 3.8f, 45.6f, 135f, 0.9f); Solid("ER_RangeRobot_A", 4.2f, 34.8f, 30f, 1.1f);
            Solid("ER_GalleryBullseye_A", 4f, 38.6f, 135f, 0.9f);
            Label("KEEP WALKING", 6f, 51.4f, 5f);
            foreach (float z in new[] { 50f, 40f }) Warning(3.25f, z, 90, Red);
            LightRow(Amber, 5f, new Vector2(6f, 50.5f), new Vector2(6f, 43.4f), new Vector2(6f, 36f));
        }

        static void GasWing()
        {
            Group("Gas Wing");
            Solid("ER_MetalBed_A", 1.4f, 13f, 0f, 1f); Solid("ER_WoodenTable_B", 7.6f, 13.9f, 0f, 1.1f);
            Solid("ER_MetalLocker_A", 3f, 14.5f, 180f, 1.9f);
            Solid("ER_WoodenShelf_A", 10.2f, 14.5f, 180f, 1f); Solid("ER_WoodenBox_C", 14.2f, 14f, 0f, 1f);
            Solid("ER_MetalBed_A", 5f, 2f, 0f, 1f); Solid("ER_Toilet_A", 1f, 1.1f, 45f, 0.7f);
            Solid("ER_FilingCabinet_A", 14.2f, 1f, 0f, 1f); Solid("ER_WoodenTable_A", 8.4f, 1.4f, 0f, 0.8f);
            Solid("ER_MetalDrum_B", 14.4f, 4.6f, 0f, 1f);
            P("ER_Mattress_A", 5.6f, 11.4f, 100, 1.2f); Solid("ER_ShippingBox_A", 8.2f, 10f, 15f, 1f);
            Solid("ER_WoodenBox_B", 11.6f, 12.2f, 90f, 0.9f); Solid("ER_WoodenShelf_A", 7f, 5.4f, 180f, 1f);
            Solid("ER_MetalChair_A", 9f, 3f, 160f, 1f); Solid("ER_HospitalBedsideCabinet_A", 3.4f, 0.7f, 0f, 0.9f);
            Label("4", 2f, 7.5f, 11f);
            LightRow(Warm, 5f, new Vector2(4f, 7.5f), new Vector2(11.5f, 7.5f), new Vector2(4.5f, 12f), new Vector2(12f, 12f),
                new Vector2(3f, 3f), new Vector2(10.5f, 3f));

            // The gas hall: tubes and drums on both sides, a broken main in the middle.
            Tube(17f, 10.6f, false); Tube(20.4f, 10.6f, true); Tube(24f, 10.6f, false);
            Solid("ER_PipeBundle_A", 21f, 7.2f, 0f, 0.9f);
            foreach (float x in new[] { 16f, 17.1f, 18.2f }) Solid("ER_RadioactiveWasteDrum_A", x, 3.8f, 0f, 1.1f);
            Solid("ER_VentilationUnit_A", 25.6f, 4f, 0f, 1.1f);
            Spill(19.6f, 8.9f, 1.2f);
            Mist(21f, 0.4f, 7.5f, 11.4f, 8.4f, toxicMist);
            Label("DO NOT INHALE", 21.4f, 5f, 6f);
            Warning(20.5f, 11.75f, 180, Red);
            Point(21f, 2.5f, 7f, Toxic, 8f, 10f, true);
        }

        static void SteamWing()
        {
            Group("Steam Wing");
            Solid("ER_Sofa_A", 86f, 65f, 180f, 0.7f); Solid("ER_MetalLocker_A", 92.5f, 64.6f, -90f, 1.9f);
            Solid("ER_MetalLocker_A", 92.5f, 63.8f, -90f, 1.9f); Solid("ER_WoodenBox_D", 85f, 59.4f, 90f, 1f);
            Solid("ER_WoodenTable_B", 86f, 63f, 0f, 1.1f);
            Solid("ER_ShippingBox_A", 92f, 58.4f, 10f, 1f); P("ER_Mattress_A", 90.6f, 65f, 80, 1.2f);
            Label("2", 89.6f, 61.4f, 16f);
            LightRow(Warm, 6f, new Vector2(88.5f, 61.5f));

            Boiler(85.2f, 55.6f); Boiler(85.2f, 53.4f); Boiler(91.8f, 50.4f); Boiler(91.8f, 48.2f);
            Solid("ER_PipeBundle_B", 88.4f, 51.6f, 0f, 0.9f);
            Solid("ER_PipeBundle_A", 91.6f, 53.8f, 90f, 0.85f);
            Solid("ER_Bathtub_A", 85f, 49.6f, 0f, 1.1f);
            Mist(88.5f, 0.5f, 51f, 8.6f, 11.4f, mist); Mist(88.5f, 1.1f, 50f, 7f, 7f, mist);
            Label("OPEN THE VALVE", 88.6f, 47.6f, 5f);
            Point(88.5f, 2.5f, 53f, Cool, 7f, 9f, true); LightRow(Cold, 5f, new Vector2(88f, 47.5f));
            Point(90.4f, 0.8f, 49f, Red, 3f, 4f); Point(86.8f, 0.8f, 54.4f, Red, 3f, 4f);
        }

        static void BurnerWing()
        {
            Group("Burner Wing");
            Solid("ER_MetalBed_A", 79.2f, 4.6f, 0f, 1f); Solid("ER_WoodenShelf_A", 81.6f, 0.6f, 0f, 1f);
            Solid("ER_WoodenBox_C", 89.2f, 0.9f, 5f, 1f); Solid("ER_JerryCan_A", 88f, 0.8f, 30f, 0.8f);
            Solid("ER_MetalLocker_A", 80.6f, 5.5f, 180f, 1.9f); Solid("ER_MetalLocker_A", 81.3f, 5.5f, 180f, 1.9f);
            Solid("ER_WoodenTable_B", 82.4f, 2.4f, 10f, 1.1f); Solid("ER_ShippingBox_B", 88.9f, 4.8f, 0f, 1f);
            P("ER_Mattress_A", 86.8f, 1.8f, 75, 1.2f);
            Label("3", 85.6f, 3.6f, 14f);
            LightRow(Warm, 6f, new Vector2(84f, 3f));

            // Fire on both sides leaves one lane in the middle.
            foreach (float z in new[] { 8f, 10.6f, 13.2f, 15.8f, 18.4f }) Burner(82.4f, z);
            foreach (float z in new[] { 14f, 16.4f, 18.8f }) Burner(88.7f, z);
            Solid("ER_FuelDrum_A", 89.3f, 7f, 0f, 1f); Solid("ER_FuelDrum_B", 88.3f, 6.9f, 0f, 1f);
            Label("RUN", 85.5f, 9f, 9f);
            Point(83.4f, 1.6f, 11f, Amber, 8f, 7f, true); Point(83.4f, 1.6f, 17f, Amber, 7f, 7f); Point(88f, 1.6f, 16.4f, Amber, 7f, 7f);
            foreach (float z in new[] { 9.8f, 11.2f }) Solid("ER_KitchenStove_A", 95.1f, z, -90f, 0.7f);
            Solid("ER_ToolCabinet_A", 92f, 14.4f, 180f, 1.4f);
            LightRow(Warm, 5f, new Vector2(93f, 12f));
        }

        static void Burner(float x, float z)
        {
            Box("Burner", x, 0, z, 1.8f, 0.45f, 1.5f, metal);
            for (int i = 0; i < 5; i++) Box("Burner Jet", x, 0.45f, z - 0.56f + i * 0.28f, 1.5f, 0.05f, 0.1f, ember);
            foreach (float side in new[] { -0.84f, 0.84f }) Box("Burner Rail", x + side, 0.45f, z, 0.1f, 0.18f, 1.5f, darkRust);
            Blocker("Burner", x, 0.3f, z, 1.8f, 0.6f, 1.5f);
        }

        static void PoolWing()
        {
            Group("Pool Wing");
            Solid("ER_MetalBed_A", 62f, 70.6f, 0f, 1f); Solid("ER_WoodenCabinet_A", 58.8f, 71.4f, 180f, 1f);
            Solid("ER_WoodenBox_B", 55.4f, 64f, 0f, 1f); Solid("ER_MetalDrum_A", 62.2f, 64f, 0f, 1f);
            Solid("ER_WoodenTable_B", 60.6f, 69.2f, 20f, 1.1f); Solid("ER_MetalLocker_A", 56f, 71.4f, 180f, 1.9f);
            P("ER_Mattress_A", 57.2f, 65.6f, 30, 1.2f);
            Label("5", 59.4f, 67f, 16f);
            LightRow(Warm, 6f, new Vector2(58.5f, 67.5f));

            Pool(45f, 69.8f, 12f, 2.8f); Pool(47f, 61.9f, 9.6f, 2.2f);
            Column(41f, 66.4f); Column(45f, 66.4f); Column(49f, 66.4f);
            P("ER_RadioactiveWasteDrum_A", 42f, 70f, 20, 1.1f, 0.05f); P("ER_RadioactiveWasteDrum_A", 47.4f, 69.4f, 70, 1.1f, -0.2f);
            P("ER_BoardedPlanks_A", 45f, 61.8f, 15, 1.6f, 0.05f);
            Solid("ER_PipeBundle_A", 38f, 61.2f, 0f, 0.8f); Solid("ER_RadioactiveWasteDrum_A", 53.2f, 71.2f, 0f, 1f);
            Mist(45f, 0.5f, 69.8f, 12f, 3.6f, toxicMist); Mist(47f, 0.5f, 61.9f, 10f, 3f, toxicMist);
            Label("MIND THE EDGE", 45.4f, 64.4f, 6f);
            Point(45f, 1.6f, 69f, Toxic, 7f, 9f, true); LightRow(Toxic, 4f, new Vector2(48f, 63f));
            LightRow(Warm, 4f, new Vector2(38f, 66f), new Vector2(52.4f, 66.8f));
        }

        // Only for fighting on this map by itself: one of the five spawns is picked at random.
        static void FightSetup()
        {
            Group("Fight Setup");
            Marker("PlayerSpawn", 5f, 60f);
            Marker("PlayerSpawn", 90.4f, 60f);
            Marker("PlayerSpawn", 85f, 2f);
            Marker("PlayerSpawn", 2f, 7.5f);
            Marker("PlayerSpawn", 59.5f, 66f);
            Marker("BossSpawn", 39f, 39f);
        }
    }
}
