using System.Collections.Generic;
using UnityEngine;
using static SceneBuilder.Editor.ArenaBuilder;
using static SceneBuilder.Editor.SceneKit;
using static SceneBuilder.Editor.TrialBunkerBuilder;

namespace SceneBuilder.Editor
{
    // Environment-only level: a shelter where people lived for decades. A round atrium in the middle, the blown-off gear door in
    // the west, homes in the north, a diner in the south and a farm in the east that nobody keeps under control any more.
    // Coordinates below are on the usual 3 m grid; the finished level is scaled up to the proportions of HideoutScene_V3.
    internal static class ShelterBuilder
    {
        // A atrium, o cave, E gear door hall, D decontamination, O overseer, M clinic, G armoury, K diner, k kitchen, y cold store,
        // R reactor, F farm, S seed lab, W water, r c homes corridor, abghimn homes, l lounge, w showers, p laundry, d e t T x passages.
        static readonly string[] Map =
        {
            ".....aabbgghhiillll..........",
            ".....aabbgghhiillllSSSS......",
            "...rrrrrrrrrrrrrrrrSSSSWWWWWW",
            ".OOOOwwwwppccmmnn..SSSSWWWWWW",
            ".OOOOwwwwppccmmnn..SSSSWWWWWW",
            ".OOOO...AAAAAAAA...FFFFFFFFFF",
            ".OOOO...AAAAAAAA...FFFFFFFFFF",
            "..EEEE..AAAAAAAA...FFFFFFFFFF",
            "ooEEEEDDAAAAAAAAdddFFFFFFFFFF",
            "ooEEEEDDAAAAAAAAdddFFFFFFFFFF",
            "..EEEE..AAAAAAAA...FFFFFFFFFF",
            "..MMMM..AAAAAAAA...FFFFFFFFFF",
            "..MMMM..AAAAAAAA...FFFFFFFFFF",
            "..MMMMxx...ee......tt....TT..",
            "..MMMMxxKKKKKKK....tt....TT..",
            "....GGGGKKKKKKKkkkyyyRRRRRR..",
            "....GGGGKKKKKKKkkkyyyRRRRRR..",
            "....GGGGKKKKKKKkkkyyyRRRRRR..",
            "........KKKKKKKkkkyyyRRRRRR..",
            ".....................RRRRRR..",
        };

        static readonly HashSet<string> Doors = new HashSet<string>
        {
            // Homes.
            "1,5,S", "1,8,S", "1,9,S", "1,12,S", "1,13,S", "2,6,S", "2,9,S", "2,14,S", "2,15,S", "3,8,E", "2,18,E",
            // West side.
            "2,3,S", "6,3,S", "10,4,S", "14,6,S", "14,4,S",
            // South and east.
            "15,14,E", "17,17,E", "17,20,E", "14,19,S", "3,22,E",
        };

        static readonly HashSet<string> Openings = new HashSet<string>
        {
            "8,1,E", "9,1,E", "8,5,E", "9,5,E", "8,7,E", "9,7,E", "8,15,E", "9,15,E", "8,18,E", "9,18,E",
            "4,11,S", "4,12,S", "2,11,S", "2,12,S", "12,11,S", "12,12,S", "13,11,S", "13,12,S",
            "1,16,S", "13,5,E", "14,7,E", "16,14,E", "12,19,S", "12,20,S", "12,25,S", "12,26,S", "14,25,S", "14,26,S",
            "4,20,S", "4,25,S",
        };

        // Short walls inside rooms.
        static readonly HashSet<string> Partitions = new HashSet<string> { "3,6,E", "12,4,E", "15,5,E", "16,19,S", "3,2,E" };

        internal static readonly SceneRecipe Recipe = new SceneRecipe
        {
            Name = "Shelter 17",
            Description = "A lived-in shelter: gear door, round atrium, homes, diner, reactor and an overgrown farm. " +
                          "Hideout V3 proportions, 104 x 72 m, environment only.",
            ScenePath = "Assets/Scenes/Concepts/Shelter17_Environment.unity",
            RenderFolder = "LevelDesign/Shelter17",
            Build = () => BuildScene(Recipe, Map, Doors, Openings, 17, Compose),
            Render = () => RenderShots(Recipe),
            Shots = new[]
            {
                Shot("00_overview", 43.5f, 27f, 104f), Shot("01_atrium", 36f, 32.5f, 31f), Shot("02_gear_door", 11f, 32.5f, 21f),
                Shot("03_overseer", 9f, 44f, 18f), Shot("04_homes_west", 24f, 53f, 23f), Shot("05_homes_east", 44f, 53f, 23f),
                Shot("06_showers", 24f, 47.5f, 18f), Shot("07_diner", 35f, 10f, 24f), Shot("08_kitchen", 53.5f, 8.5f, 21f),
                Shot("09_clinic", 12f, 20.5f, 19f), Shot("10_armoury", 18f, 11f, 18f), Shot("11_farm", 66f, 32.5f, 28f),
                Shot("12_farm_overgrown", 80f, 32.5f, 26f), Shot("13_seed_lab", 63f, 50.5f, 20f), Shot("14_water", 78f, 49f, 21f),
                Shot("15_reactor", 72f, 8f, 23f), Shot("16_game_view", 66f, 31f, 14.6f),
            },
        };

        const float HubX = 36f, HubZ = 33f, HubRadius = 12f;

        static Material leaf, leafLight, bark, soil, growLight, fungusGlow, pumpkin, cob, wet, cleanWater, core;

        static void Compose()
        {
            CreateArenaMaterials();
            leaf = Lit("CropLeaf", new Color(0.13f, 0.34f, 0.08f), 0f, 0.2f);
            leafLight = Lit("CropLeafLight", new Color(0.36f, 0.56f, 0.2f), 0f, 0.25f);
            bark = Lit("MutantBark", new Color(0.17f, 0.13f, 0.1f), 0f, 0.12f);
            soil = Lit("Soil", new Color(0.16f, 0.1f, 0.065f), 0f, 0.05f);
            growLight = Lit("GrowLight", Color.black, 0f, 0f, new Color(1.6f, 0.35f, 1.5f));
            fungusGlow = Lit("FungusGlow", new Color(0.06f, 0.34f, 0.4f), 0f, 0.35f, new Color(0.02f, 0.2f, 0.25f));
            pumpkin = Lit("Pumpkin", new Color(0.86f, 0.36f, 0.06f), 0f, 0.35f);
            cob = Lit("CornCob", new Color(0.92f, 0.68f, 0.1f), 0f, 0.3f);
            wet = Lit("WetFloor", new Color(0.06f, 0.08f, 0.09f, 0.6f), 0f, 0.7f, default, true);
            cleanWater = Lit("CleanWater", new Color(0.12f, 0.42f, 0.55f, 0.72f), 0f, 0.9f, new Color(0.01f, 0.06f, 0.09f), true);
            core = Lit("ReactorCore", Color.black, 0f, 0f, new Color(0.25f, 1.3f, 1.8f));

            Atmosphere(new Vector3(HubX * HideoutScale.x, 0, HubZ * HideoutScale.z));
            Floors(FloorKey);
            Walls(WallLooks(), "AFKRWSMwEOGDkylabghimnprcdetTxo.", "", Partitions);
            RoundHall();
            Wayfinding();

            Atrium(); GearDoorHall(); Decontamination(); Overseer();
            Corridor(); Homes(); Lounge(); Showers();
            Diner(); Kitchen(); ColdStore(); Clinic(); Armoury(); Passages();
            FarmBeds(); Overgrowth(); SeedLab(); WaterPlant(); Reactor();
            FightSetup();
            Litter(room => room == 'r' || room == 'K' ? 0.25 : room == 'F' || room == 'R' ? 0 : 0.12);
            ScaleToHideout("Shelter 17");
        }

        static Dictionary<char, Material> WallLooks()
        {
            var looks = new Dictionary<char, Material>();
            void Use(string look, string rooms) { foreach (char room in rooms) looks[room] = SceneKit.Wall(look); }
            Use("Lab", "AMcde"); Use("Containment", "WSwpky"); Use("Military", "EOGDo"); Use("Power", "KRT");
            Use("Med", "Fabghimnl"); Use("Corridor", "rtx.");
            return looks;
        }

        static string FloorKey(char room)
        {
            double roll = random.NextDouble();
            switch (room)
            {
                case 'K': return "T_Floor_03|3";
                case 'k': case 'w': case 'p': case 'M': case 'S': return roll < 0.25 ? "T_Floor_02_B|3" : "T_Floor_02|3";
                case 'a': case 'b': case 'g': case 'h': case 'i': case 'n': case 'l': case 'O': return "T_Wall_Floor12|3";
                case 'E': case 'D': case 'G': case 'y': case 'e': case 'd': return "T_Floor_04|3";
                case 'R': case 'W': case 'T': return "T_Floor_05|3";
                case 'm': case 'o': return "T_Wall_Floor11|3";
                default: return roll < 0.6 ? "T_Floor_01|3" : roll < 0.85 ? "T_Floor_01_01|3" : "T_Floor_01_03|3";
            }
        }

        // ---------------------------------------------------------------- pieces

        // The corners of the square hall are filled up to a circle; four 6 m mouths stay open.
        static void RoundHall()
        {
            Group("Round Hall");
            const int Steps = 14;
            const float Mouth = 3f;
            var face = SceneKit.Wall("Lab");
            float from = Mathf.Asin(Mouth / HubRadius), to = Mathf.PI / 2f - from;
            for (int corner = 0; corner < 4; corner++)
            {
                var turn = Quaternion.Euler(0, corner * 90f, 0);
                var hub = new Vector3(HubX, 0, HubZ);
                var rim = new List<Vector3> { hub + turn * new Vector3(Mouth, 0, HubRadius) };
                for (int i = 0; i <= Steps; i++)
                {
                    float angle = Mathf.Lerp(from, to, i / (float)Steps);
                    rim.Add(hub + turn * new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle)) * HubRadius);
                }
                rim.Add(hub + turn * new Vector3(HubRadius, 0, Mouth));

                var sketch = new MeshSketch();
                float run = 0f;
                for (int i = 1; i < rim.Count; i++)
                {
                    Vector3 line = rim[i] - rim[i - 1], inward = (hub - (rim[i] + rim[i - 1]) / 2f).normalized;
                    var side = Vector3.Cross(Vector3.up, line).normalized;
                    if (Vector3.Dot(side, inward) < 0f) side = -side;
                    sketch.Face(rim[i - 1], line, Vector3.up * WallHeight, side, face, new Vector2(run / Cell, 0), new Vector2(line.magnitude / Cell, 0), Vector2.up);
                    run += line.magnitude;
                    if (i == 1 || i == rim.Count - 1) continue;
                    Beam(sketch, rim[i - 1] + side * 0.05f + Vector3.up * 1.05f, rim[i] + side * 0.05f + Vector3.up * 1.05f, 0.12f, hazard);
                    Beam(sketch, rim[i - 1] + side * 0.1f + Vector3.up * 2.35f, rim[i] + side * 0.1f + Vector3.up * 2.35f, 0.1f, ledAmber);
                }
                sketch.ToObject("Round Wall", true);

                // Top of the filled corner.
                var vertices = new List<Vector3> { hub + turn * new Vector3(HubRadius, 0, HubRadius) };
                vertices.AddRange(rim);
                for (int i = 0; i < vertices.Count; i++) vertices[i] += Vector3.up * (WallHeight + 0.01f);
                var triangles = new List<int>();
                for (int i = 1; i < rim.Count; i++) triangles.AddRange(new[] { 0, i + 1, i });
                var mesh = new Mesh { name = "Round Wall Top" };
                mesh.SetVertices(vertices);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals(); mesh.RecalculateBounds();
                MeshSketch.Spawn(mesh.name, mesh, new[] { black });
            }
        }

        // Prop against the round wall, front to the centre. Angle 0 is north, clockwise.
        static void AtRim(string name, float angle, float radius, float scale) =>
            Solid(name, HubX + Mathf.Sin(angle * Mathf.Deg2Rad) * radius, HubZ + Mathf.Cos(angle * Mathf.Deg2Rad) * radius, angle + 180f, scale);

        static void RoundBlocker(float x, float z, float radius, float height)
        {
            for (int i = 0; i < 3; i++)
            {
                var go = new GameObject("Round Blocker");
                go.transform.SetParent(group);
                go.transform.SetPositionAndRotation(new Vector3(x, height / 2f, z), Quaternion.Euler(0, i * 30f, 0));
                go.AddComponent<BoxCollider>().size = new Vector3(radius * 1.6f, height, radius * 1.6f);
            }
        }

        // Coloured lines on the floor lead from the atrium: blue to the homes, green to the farm, red to the diner, yellow to the exit.
        static void Wayfinding()
        {
            Group("Wayfinding");
            Quad("Line", 36.6f, 0.014f, 47.55f, 0.22f, 10.7f, bluePaint); Quad("Line", 33f, 0.014f, 52.9f, 7.4f, 0.22f, bluePaint);
            Quad("Line", 51.6f, 0.014f, 33.6f, 14f, 0.22f, leafLight);
            Quad("Line", 35.4f, 0.014f, 19.4f, 0.22f, 8.6f, redPaint);
            Quad("Line", 21f, 0.014f, 32.4f, 7.4f, 0.22f, hazard);
            Label("HOMES", 34.8f, 46.6f, 6f, 0.6f); Label("FARM >", 52.4f, 32.4f, 7f, 0.6f);
            Label("DINER", 37.3f, 19.6f, 6f, 0.6f); Label("< EXIT", 21f, 33.6f, 6f, 0.6f);
        }

        // Raised bed 6 x 1.6 m with a lamp along the back. Kinds: 0 corn, 1 cabbage, 2 tomatoes, 3 pumpkins.
        static void Bed(float x, float z, int kind)
        {
            var sketch = new MeshSketch();
            sketch.Box(x, 0, z, 6f, 0.5f, 1.6f, metal);
            sketch.Box(x, 0.36f, z, 6.04f, 0.1f, 1.64f, hazard);
            sketch.Box(x, 0.5f, z, 5.8f, 0.03f, 1.4f, soil);
            foreach (float side in new[] { -2.9f, 2.9f }) sketch.Box(x + side, 0.5f, z + 0.72f, 0.08f, 1.5f, 0.08f, metal);
            sketch.Box(x, 1.95f, z + 0.72f, 6f, 0.09f, 0.26f, metal);
            sketch.Box(x, 1.83f, z + 0.66f, 5.6f, 0.12f, 0.1f, growLight);
            int count = kind == 0 ? 10 : kind == 3 ? 5 : 8, rows = kind == 3 ? 1 : 2;
            for (int row = 0; row < rows; row++)
            for (int i = 0; i < count; i++)
            {
                float px = x - 2.6f + 5.2f * (i + 0.5f * row * (kind == 3 ? 0 : 1)) / count + 0.12f;
                float pz = rows == 1 ? z - 0.05f : z - 0.35f + row * 0.7f;
                if (random.NextDouble() < 0.08) continue;
                float turn = random.Next(360), size = 0.85f + 0.3f * (float)random.NextDouble();
                if (kind == 0) Corn(sketch, px, pz, turn, size);
                else if (kind == 1) Cabbage(sketch, px, pz, turn, size);
                else if (kind == 2) Tomato(sketch, px, pz, turn, size);
                else Pumpkin(sketch, px, pz, turn, size);
            }
            sketch.ToObject("Farm Bed");
            Blocker("Farm Bed", x, 0.4f, z, 6f, 0.8f, 1.6f);
            Point(x, 2.5f, z - 0.9f, new Color(1f, 0.55f, 0.95f), 5f, 5.5f);
        }

        // Pointed leaves around a stem, visible from both sides.
        static void Leaves(MeshSketch sketch, float x, float y, float z, float turn, int count, float tilt, float length, float width, Material material)
        {
            for (int i = 0; i < count; i++)
            {
                var rotation = Quaternion.Euler(0, turn + i * 360f / count, 0) * Quaternion.Euler(-tilt, 0, 0);
                Vector3 left = rotation * new Vector3(-width / 2f, 0, length / 2f), right = rotation * new Vector3(width / 2f, 0, length / 2f);
                foreach (float side in new[] { -1f, 1f })
                    sketch.Face(new Vector3(x, y, z), left, right, rotation * Vector3.up * side, material, Vector2.zero, Vector2.right, Vector2.up);
            }
        }

        static void Corn(MeshSketch sketch, float x, float z, float turn, float size)
        {
            float height = 1.3f * size;
            sketch.Box(x, 0.5f, z, 0.05f, height, 0.05f, leafLight);
            for (int i = 0; i < 4; i++)
                Leaves(sketch, x, 0.6f + i * 0.27f * size, z, turn + i * 80f, 2, 48f, 0.62f - i * 0.07f, 0.15f, i % 2 == 0 ? leaf : leafLight);
            sketch.Box(new Vector3(x + 0.07f, 0.5f + 0.62f * height, z - 0.06f), new Vector3(0.11f, 0.3f, 0.11f), cob, Quaternion.Euler(0, turn, 14f));
            Leaves(sketch, x, 0.48f + height, z, turn, 4, 65f, 0.2f, 0.05f, cob);
        }

        static void Cabbage(MeshSketch sketch, float x, float z, float turn, float size)
        {
            Leaves(sketch, x, 0.54f, z, turn, 6, 25f, 0.3f * size, 0.2f, leaf);
            Leaves(sketch, x, 0.56f, z, turn + 30f, 5, 58f, 0.24f * size, 0.18f, leafLight);
            sketch.Box(new Vector3(x, 0.64f, z), Vector3.one * 0.17f * size, leafLight, Quaternion.Euler(35f, turn, 40f));
        }

        static void Tomato(MeshSketch sketch, float x, float z, float turn, float size)
        {
            sketch.Box(x, 0.5f, z, 0.04f, 0.95f, 0.04f, timber);
            for (int i = 0; i < 3; i++) Leaves(sketch, x, 0.62f + i * 0.24f, z, turn + i * 40f, 4, 20f, 0.3f * size, 0.14f, i == 2 ? leafLight : leaf);
            for (int i = 0; i < 4; i++)
            {
                var offset = Quaternion.Euler(0, turn + i * 90f, 0) * Vector3.forward * 0.17f;
                sketch.Box(new Vector3(x, 0.68f + i * 0.13f, z) + offset, Vector3.one * 0.11f, redSteel, Quaternion.Euler(40f, i * 30f, 30f));
            }
        }

        static void Pumpkin(MeshSketch sketch, float x, float z, float turn, float size)
        {
            Leaves(sketch, x, 0.54f, z, turn, 5, 12f, 0.62f * size, 0.24f, leaf);
            Sphere("Pumpkin", x, 0.5f + 0.2f * size, z, new Vector3(0.6f, 0.44f, 0.6f) * size, pumpkin);
            sketch.Box(new Vector3(x, 0.5f + 0.45f * size, z), new Vector3(0.07f, 0.16f, 0.07f), leaf, Quaternion.Euler(12f, turn, 8f));
        }

        // Glowing mushrooms. Big groups stop the player.
        static void Fungus(float x, float z, float size)
        {
            for (int i = 0; i < 4; i++)
            {
                float scale = size * (i == 0 ? 1f : 0.35f + 0.3f * (float)random.NextDouble()), angle = i * 2.1f + size;
                float px = x + (i == 0 ? 0f : Mathf.Sin(angle) * 0.55f * size), pz = z + (i == 0 ? 0f : Mathf.Cos(angle) * 0.55f * size);
                Cylinder("Mushroom Stem", px, 0, pz, 0.2f * scale, 0.8f * scale, whitePaint);
                Sphere("Mushroom Gills", px, 0.76f * scale, pz, new Vector3(1.02f, 0.2f, 1.02f) * scale, whitePaint);
                Sphere("Mushroom Cap", px, 0.84f * scale, pz, new Vector3(0.95f, 0.5f, 0.95f) * scale, fungusGlow);
                for (int spot = 0; spot < 4; spot++)
                {
                    var side = Quaternion.Euler(0, spot * 90f + i * 40f, 0) * Vector3.forward * (0.26f * scale);
                    Sphere("Mushroom Spot", px + side.x, 1.03f * scale, pz + side.z, new Vector3(0.15f, 0.06f, 0.15f) * scale, whitePaint);
                }
            }
            Point(x, 0.7f * size, z - 0.9f * size, new Color(0.3f, 0.95f, 1f), 3f, 4.5f);
            if (size >= 1f) Blocker("Mushrooms", x, 0.6f, z, 0.9f * size, 1.2f, 0.9f * size);
        }

        // Dense bush that hides whoever stands behind it.
        static void Thicket(float x, float z, float size)
        {
            P("ER_Bush_0" + (random.Next(2) == 0 ? "1_" : "2_"), x, z, random.Next(360), size, -0.05f);
            // Seen from above a single bush is hollow, a smaller one fills the middle.
            P("ER_Bush_03", x, z, random.Next(360), 0.6f * size, 0.3f * size);
            Blocker("Thicket", x, 0.6f, z, 1.5f * size, 1.2f, 1.5f * size);
        }

        // Low growth without colliders, thinner further away from the centre.
        static void Undergrowth(float centerX, float centerZ, float near, float far, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = i * 2.4f, reach = (float)random.NextDouble(), radius = Mathf.Lerp(near, far, reach * reach);
                float x = centerX + Mathf.Sin(angle) * radius, z = centerZ + Mathf.Cos(angle) * radius;
                float size = Mathf.Lerp(0.5f, 0.24f, reach) * (0.8f + 0.4f * (float)random.NextDouble());
                if (x > 86f || x < 73.6f || z > 44f || z < 21.8f) continue;
                if (Mathf.Abs(x - 77.6f) < 3.6f && Mathf.Abs(z - 38.4f) < 1.4f) continue;
                P("ER_Bush_0" + (i % 3 == 0 ? "3" : i % 3 == 1 ? "1_" : "2_"), x, z, random.Next(360), size, -0.04f);
            }
        }

        // Glass tube with a plant instead of a specimen, open at the top so the plant is not dimmed by the glass.
        static void SeedTube(float x, float z, string plant, float scale)
        {
            Cylinder("Tube Base", x, 0, z, 2.1f, 0.4f, metal);
            Cylinder("Tube Ring", x, 0.4f, z, 1.9f, 0.08f, glowGreen);
            Cylinder("Tube Soil", x, 0.48f, z, 1.6f, 0.12f, soil);
            P(plant, x, z, 25f, scale, 0.58f);
            Cylinder("Tube Glass", x, 0.48f, z, 1.72f, 0.6f, glass);
            Ring("Tube Top", x, z, 0.8f, 0.14f, metal);
            group.GetChild(group.childCount - 1).position += Vector3.up * 1.08f;
            Point(x, 2.2f, z - 0.7f, new Color(0.8f, 1f, 0.7f), 4f, 3.5f);
            Blocker("Seed Tube", x, 1.3f, z, 1.9f, 2.6f, 1.9f);
        }

        static void WallVines(float fromX, float toX, float z)
        {
            for (float x = fromX; x < toX; x += 1.05f)
            {
                float size = 0.32f + 0.14f * (float)random.NextDouble();
                P("ER_Vine_0" + (1 + random.Next(6)), x, z, 0, size, WallHeight - 0.03f - 5.5f * size);
            }
        }

        static void Basin(float x, float z, float width, float length)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                Box("Basin Rim", x, 0, z + side * length / 2f, width + 0.4f, 0.5f, 0.4f, stone);
                Box("Basin Rim", x + side * width / 2f, 0, z, 0.4f, 0.5f, length, stone);
            }
            Quad("Basin Bottom", x, 0.02f, z, width, length, blueSteel);
            Quad("Basin Water", x, 0.36f, z, width, length, cleanWater);
            Blocker("Basin", x, 0.4f, z, width + 0.4f, 0.8f, length + 0.4f);
        }

        static void WaterTank(float x, float z)
        {
            Cylinder("Tank Foot", x, 0, z, 2.1f, 0.2f, metal);
            Cylinder("Tank", x, 0.2f, z, 2f, 2.1f, blueSteel);
            foreach (float y in new[] { 0.6f, 1.8f }) Cylinder("Tank Band", x, y, z, 2.08f, 0.1f, steel);
            Cylinder("Tank Lid", x, 2.3f, z, 1.4f, 0.15f, steel);
            RoundBlocker(x, z, 1.05f, 2.4f);
        }

        // ---------------------------------------------------------------- entrance and atrium

        static void Atrium()
        {
            Group("Atrium");
            Ring("Atrium Ring", HubX, HubZ, 6.6f, 0.2f, hazard);
            Ring("Atrium Ring", HubX, HubZ, 10.9f, 0.12f, hazard);
            // A tree in a round bed: the only sky these people had.
            Cylinder("Tree Bed", HubX, 0, HubZ, 5f, 0.55f, stone);
            Cylinder("Tree Bed Rim", HubX, 0.55f, HubZ, 5.1f, 0.08f, hazard);
            Cylinder("Tree Soil", HubX, 0.6f, HubZ, 4.6f, 0.05f, soil);
            RoundBlocker(HubX, HubZ, 2.5f, 0.8f);
            P("ER_TreeMaple01", HubX, HubZ, 20, 0.42f, 0.6f);
            foreach (float x in new[] { 34.6f, 37.5f }) P("ER_Bush_03", x, 31.8f, 40, 0.34f, 0.55f);
            P("ER_Bush_01_", 36.2f, 34.7f, 0, 0.36f, 0.55f);
            Blocker("Tree Trunk", HubX, 1.2f, HubZ, 0.6f, 2.4f, 0.6f);
            foreach (float x in new[] { 30.6f, 41.4f }) { Column(x, 38.4f); Column(x, 27.6f); }
            Solid("ER_GalleryBench_A", 36f, 28.9f, 180f, 1.2f); Solid("ER_GalleryBench_A", 36f, 37.1f, 0f, 1.2f);
            Solid("ER_GalleryBench_A", 31.9f, 33f, -90f, 1.2f); Solid("ER_GalleryBench_A", 40.1f, 33f, 90f, 1.2f);

            AtRim("ER_SlotMachine_A", 32f, 11f, 1f); AtRim("ER_SlotMachine_A", 39.5f, 11f, 1f); AtRim("ER_SlotMachine_A", 47f, 11f, 1f);
            AtRim("ER_DisplayRefrigerator_A", 58f, 11f, 1f);
            AtRim("ER_VendingMachine_Broken_A", 122f, 11.1f, 1.9f); AtRim("ER_VendingMachine_Broken_A", 129f, 11.1f, 1.9f);
            AtRim("ER_TradeCounter_A", 151f, 9f, 1f);
            AtRim("ER_StoreShelf_Stocked_A", 149f, 11.1f, 2f);
            AtRim("ER_CheckoutCounter_A", 297f, 9.6f, 1f);
            AtRim("ER_InformationSign_A", 338f, 10.8f, 0.7f);
            AtRim("ER_ComputerTerminal_A", 320f, 10.9f, 1.3f);
            AtRim("ER_Sofa_A", 222f, 10.7f, 0.7f);
            AtRim("ER_FloorLamp_A", 236f, 10.9f, 1f); AtRim("ER_FloorLamp_A", 208f, 10.9f, 1f);
            Solid("ER_SandbagBarricade_A", 27.6f, 30.6f, 78f, 1f);
            Solid("ER_WoodenBox_B", 43.6f, 35f, 70f, 1f);
            Label("SHELTER 17", 36f, 25.4f, 9f, 0.6f);
            Spot(HubX, 7f, HubZ, new Color(1f, 0.95f, 0.8f), 90f, 13f, 100f);
            foreach (float x in new[] { 29f, 43f }) { Point(x, 2.4f, 39f, Warm, 7f, 8f); Point(x, 2.4f, 27f, Warm, 7f, 8f); }
            LightRow(Warm, 5f, new Vector2(36f, 42.6f), new Vector2(36f, 23.6f), new Vector2(26.6f, 33f), new Vector2(45.4f, 33f));
        }

        static void GearDoorHall()
        {
            Group("Cave");
            Patch(3.2f, 33.4f, 2.5f, dirt, 0.014f); Patch(6.6f, 32.2f, 1.7f, dirt, 0.016f); Patch(2f, 31.6f, 1.6f, dirt, 0.018f);
            for (int i = 1; i < 9; i++) P("ER_Debris_Rocks_1" + i, 1.2f + i * 0.62f, i % 2 == 0 ? 35.2f - i * 0.1f : 30.9f + i * 0.12f, i * 50, 0.9f + 0.1f * i, 0.012f);
            Solid("ER_Rock_A", 1f, 35f, 30f, 0.36f); Solid("ER_Rock_B", 1f, 31f, 80f, 0.36f);
            Solid("ER_SleepingBag_A", 4.4f, 35.1f, 80f, 0.9f);
            Point(3f, 2.2f, 33f, Cold, 5f, 7f);

            Group("Gear Door");
            // The door was pushed in and lies on its back in the hall.
            const float X = 11.4f, Z = 33f, Radius = 2.3f;
            Cylinder("Gear", X, 0, Z, Radius * 2f, 0.34f, steel);
            Cylinder("Gear Band", X, 0.34f, Z, 3.7f, 0.03f, hazard);
            Cylinder("Gear Face", X, 0.35f, Z, 3.3f, 0.05f, blueSteel);
            var teeth = new MeshSketch();
            for (int i = 0; i < 12; i++)
            {
                var turn = Quaternion.Euler(0, i * 30f, 0);
                teeth.Box(new Vector3(X, 0.17f, Z) + turn * Vector3.forward * (Radius + 0.16f), new Vector3(0.62f, 0.34f, 0.5f), steel, turn);
            }
            teeth.ToObject("Gear Teeth");
            RoundBlocker(X, Z, 2.6f, 0.8f);
            Label("17", X, Z, 22f, 0.95f);
            group.GetChild(group.childCount - 1).position += Vector3.up * 0.4f;

            // What is left in the wall: posts and an arch of teeth.
            foreach (float z in new[] { 29.8f, 36.2f })
            {
                Box("Gear Post", 6f, 0, z, 1.1f, 2.7f, 0.7f, steel);
                Blocker("Gear Post", 6f, 1.35f, z, 1.1f, 2.7f, 0.7f);
            }
            var arch = new MeshSketch();
            Vector3 Rib(int i) => new Vector3(6f, 2.6f + 0.9f * Mathf.Sin(i * Mathf.PI / 8f), 33f - 3.1f * Mathf.Cos(i * Mathf.PI / 8f));
            for (int i = 0; i < 8; i++) Beam(arch, Rib(i), Rib(i + 1), 0.26f, i % 2 == 0 ? steel : hazard);
            arch.ToObject("Gear Arch");
            Stripe(6.9f, 33f, 0.4f, 5.6f);
            Solid("ER_PowerControlPanel_A", 8f, 38.4f, 180f, 1.4f);
            Solid("ER_WoodenBox_E", 16.4f, 37.8f, 0f, 1f); Solid("ER_MilitaryCrate_A", 14.2f, 38.2f, 90f, 1.2f);
            Solid("ER_SandbagBarricade_A", 15.4f, 29.2f, 60f, 1f);
            Solid("ER_MetalDrum_A", 7f, 27.8f, 0f, 1f); Solid("ER_MetalDrum_B", 8f, 27.7f, 0f, 1f);
            P("ER_Debris_Rocks_04", 8.2f, 31f, 0, 1.4f, 0.01f); P("ER_Debris_Rocks_09", 8f, 35.4f, 50, 1.4f, 0.01f);
            Warning(13.4f, 38.75f, 180, Amber);
            Point(11.4f, 2.7f, 33f, Warm, 10f, 9f, true);
            LightRow(Amber, 5f, new Vector2(9f, 37f), new Vector2(15f, 28.6f));
        }

        static void Decontamination()
        {
            Group("Decontamination");
            var frame = new MeshSketch();
            foreach (float x in new[] { 19.6f, 22.4f })
            {
                foreach (float z in new[] { 30.3f, 35.7f }) frame.Box(x, 0, z, 0.3f, 2.5f, 0.3f, yellowSteel);
                frame.Box(x, 2.4f, 33f, 0.2f, 0.12f, 5.4f, yellowSteel);
                for (int i = 0; i < 5; i++) frame.Box(x, 2.25f, 31f + i, 0.12f, 0.16f, 0.12f, metal);
            }
            frame.ToObject("Shower Frames");
            Patch(21f, 34.2f, 1f, wet, 0.02f); Patch(20.2f, 31.2f, 0.7f, wet, 0.02f);
            Mist(21f, 0.4f, 33f, 5.6f, 5.6f, mist);
            LightRow(Cool, 6f, new Vector2(21f, 33f));
        }

        static void Overseer()
        {
            Group("Overseer");
            P("ER_RedCarpet_B", 9f, 45f, 0, 1f, 0.012f);
            Solid("ER_OutfitterCounter_A", 9f, 45.4f, 180f, 1.1f);
            Solid("ER_Armchair_A", 9f, 47f, 180f, 1.2f);
            foreach (float x in new[] { 6.8f, 8.1f }) Solid("ER_ComputerTerminal_A", x, 50f, 180f, 1.2f);
            Rack(3.8f, 49.8f, 90f); Rack(3.8f, 48.4f, 90f);
            Solid("ER_WoodenShelf_A", 14.4f, 48f, -90f, 1.1f); Solid("ER_WoodenShelf_A", 14.4f, 46.2f, -90f, 1.1f);
            Solid("ER_Sofa_A", 3.9f, 43.4f, 90f, 0.65f); Solid("ER_WoodenTable_B", 5.6f, 43.4f, 90f, 1f);
            Solid("ER_FilingCabinet_A", 14.2f, 41f, -90f, 1f); Solid("ER_FilingCabinet_A", 14.2f, 42f, -90f, 1f);
            Solid("ER_FloorLamp_A", 4f, 40f, 0f, 1f);
            P("ER_BookPile_A", 6.2f, 41.4f, 30, 1f);
            Label("OVERSEER", 9f, 42.4f, 6f, 0.5f);
            Point(9f, 2.5f, 45.4f, Warm, 9f, 9f, true);
            LightRow(Amber, 4f, new Vector2(4.6f, 41f)); LightRow(Cold, 4f, new Vector2(5.5f, 48.8f));
        }

        // ---------------------------------------------------------------- homes

        static void Corridor()
        {
            Group("Homes Corridor");
            PipeRun("ER_PipeBundle_Separatle_D", 40.5f, 2.05f, 53.7f, 2);
            Solid("ER_SleepingBag_A", 13f, 52.5f, 95f, 0.9f);
            Solid("ER_WoodenHandCart_A", 23f, 53.2f, 90f, 0.7f);
            Solid("ER_MetalLocker_A", 34.6f, 53.6f, 180f, 1.9f);
            Solid("ER_WoodenBox_C", 55.8f, 51.8f, 5f, 0.9f);
            // Home numbers in front of the doors.
            int number = 1;
            foreach (float x in new[] { 16.5f, 25.5f, 28.5f, 37.5f, 40.5f }) Label("0" + number++, x, 53.2f, 5f, 0.6f);
            Label("06", 43.5f, 52.9f, 5f, 0.6f); Label("07", 46.5f, 52.9f, 5f, 0.6f);
            foreach (float x in new[] { 11f, 21f, 31f, 41f, 52f }) Point(x, 2.4f, 52.5f, Warm, 6f, 7.5f);
        }

        static void Homes()
        {
            // 01: everything still in its place.
            Group("Home 01");
            Solid("ER_MetalBed_A", 16f, 58.5f, 0f, 1.1f); Solid("ER_MetalBed_A", 18f, 58.5f, 0f, 1.1f);
            Solid("ER_HospitalBedsideCabinet_A", 19.4f, 59.4f, 180f, 0.8f); Solid("ER_Television_A", 20.2f, 56.4f, -90f, 1f);
            P("ER_RedCarpet_B", 17.6f, 56f, 0, 0.44f, 0.012f);
            Point(18f, 2.3f, 57f, Warm, 7f, 6f, true);
            // 02: somebody hoarded cans for the next end of the world.
            Group("Home 02");
            Solid("ER_MetalBed_A", 22f, 58.6f, 0f, 1.1f);
            foreach (float x in new[] { 24.2f, 26f }) Solid("ER_StoreShelf_Stocked_A", x, 59.4f, 180f, 1.7f);
            foreach (float z in new[] { 55f, 56f }) P("ER_FoodCanCluster_A", 22.2f, z, 40, 0.9f);
            P("ER_FoodCanCluster_A", 23.6f, 57.2f, 90, 0.9f); Solid("ER_ShippingBox_A", 26.2f, 57.2f, 10f, 0.9f);
            Point(24f, 2.3f, 57f, Amber, 6f, 6f);
            // 03: the gambler.
            Group("Home 03");
            Solid("ER_SlotMachine_A", 32.2f, 58.9f, -90f, 1f); Solid("ER_SlotMachine_A", 32.2f, 57.6f, -90f, 1f);
            Solid("ER_DinerTable_A", 30f, 57f, 0f, 1.3f);
            Solid("ER_DinerBarStool_A", 30f, 55.8f, 0f, 1f); Solid("ER_DinerBarStool_A", 28.8f, 57.2f, 90f, 1f);
            P("ER_Mattress_A", 28.4f, 59f, 90, 1.2f);
            Point(30.4f, 2.3f, 57.2f, Red, 5f, 6f); Point(28.6f, 2.3f, 55.4f, Warm, 4f, 5f);
            // 04: the reader.
            Group("Home 04");
            foreach (float x in new[] { 34.2f, 35.9f }) Solid("ER_WoodenShelf_A", x, 59.5f, 180f, 1.1f);
            Solid("ER_Armchair_A", 34.4f, 56.6f, 60f, 1.2f); Solid("ER_FloorLamp_A", 34f, 58f, 0f, 1f);
            Solid("ER_MetalBed_A", 37.9f, 58.6f, 0f, 1.1f);
            P("ER_BookPile_A", 36f, 57.2f, 10, 1.1f); P("ER_BookPile_A", 35.6f, 55.2f, 70, 0.9f);
            Point(35.4f, 2.3f, 57.4f, Warm, 7f, 6f);
            // 05: a family with children.
            Group("Home 05");
            Solid("ER_MetalBed_A", 40.2f, 58.6f, 0f, 1.1f); Solid("ER_MetalBed_A", 42f, 58.9f, 0f, 0.8f); Solid("ER_MetalBed_A", 43.6f, 58.9f, 0f, 0.8f);
            P("ER_RedCarpet_A", 42.8f, 55.8f, 0, 0.42f, 0.012f); P("ER_RangeDuck_A", 43.2f, 56f, 200, 0.45f);
            for (int i = 0; i < 6; i++) Box("Toy Block", 41.6f + i * 0.24f, 0, 55.2f + 0.3f * (i % 3), 0.18f, 0.18f, 0.18f, i % 3 == 0 ? redSteel : i % 3 == 1 ? blueSteel : yellowSteel);
            P("ER_CatPoster", 41.2f, 59.8f, 0, 1f, 1.1f, true);
            Point(42f, 2.3f, 57f, Warm, 7f, 6f);
            // 06: the farm came through the pipes.
            Group("Home 06");
            WallVines(39.6f, 42.2f, 50.7f);
            Solid("ER_MetalBed_A", 40.2f, 47.6f, 0f, 1.1f);
            Fungus(41.8f, 46.2f, 0.8f); Fungus(44.2f, 48.2f, 0.6f);
            P("ER_Bush_03", 44f, 46f, 0, 0.45f); P("ER_Bush_01_", 40.2f, 49.6f, 30, 0.35f);
            Patch(42f, 47.6f, 1.6f, dirt, 0.016f);
            Point(42f, 2.2f, 48.4f, Toxic, 4f, 6f);
            // 07: barricaded from the inside, not well enough.
            Group("Home 07");
            Solid("ER_WoodenCabinet_A", 48.4f, 50f, 200f, 1f); Solid("ER_Sofa_A", 49.2f, 47.8f, 15f, 0.6f);
            Solid("ER_MetalBed_A", 46f, 47.3f, 0f, 1.1f); P("ER_BoardedPlanks_A", 46.8f, 49.8f, 20, 1.4f);
            Point(48f, 2.2f, 47.6f, Red, 4f, 6f);
        }

        static void Lounge()
        {
            Group("Lounge");
            P("ER_RedCarpet_A", 54f, 57.2f, 0, 0.8f, 0.012f);
            Solid("ER_Sofa_A", 54f, 55.3f, 0f, 0.75f); Solid("ER_Television_A", 54f, 59.3f, 180f, 1.3f);
            Solid("ER_Armchair_A", 56.2f, 57.2f, -90f, 1.2f);
            foreach (float x in new[] { 46f, 47.7f, 49.4f }) Solid("ER_WoodenShelf_A", x, 59.5f, 180f, 1.1f);
            // Billiard table.
            Assemble("Billiard Table", 48.2f, 56.8f, 0f, s =>
            {
                s.Box(0, 0.45f, 0, 2.6f, 0.4f, 1.5f, timber);
                s.Box(0, 0.85f, 0, 2.3f, 0.02f, 1.2f, leaf);
                foreach (float x in new[] { -1.1f, 1.1f })
                foreach (float z in new[] { -0.55f, 0.55f }) s.Box(x, 0, z, 0.18f, 0.45f, 0.18f, timber);
            });
            for (int i = 0; i < 7; i++) Sphere("Ball", 47.5f + 0.23f * i, 0.93f, 56.6f + 0.2f * (i * 3 % 4), Vector3.one * 0.11f, i % 2 == 0 ? redSteel : yellowSteel);
            Point(48.2f, 2.2f, 56.8f, Warm, 8f, 7f, true);
            Point(54f, 2.2f, 57.8f, Cold, 5f, 6f);
        }

        static void Showers()
        {
            Group("Showers");
            foreach (float z in new[] { 46.8f, 48.4f }) Solid("ER_Toilet_A", 15.9f, z, 90f, 0.7f);
            foreach (float x in new[] { 16.2f, 17.6f }) Solid("ER_PedestalSink_A", x, 50.5f, 180f, 1f);
            foreach (float x in new[] { 22.2f, 23.8f, 25.4f })
            {
                Box("Shower Pole", x, 0, 50.7f, 0.08f, 2.3f, 0.08f, steel);
                Box("Shower Head", x, 2.2f, 50.45f, 0.3f, 0.08f, 0.5f, steel);
                Patch(x, 49.9f, 0.6f, wet, 0.02f);
            }
            Solid("ER_Bathtub_A", 23.8f, 47.2f, 90f, 1.1f);
            Mist(23.6f, 0.5f, 48.8f, 5.4f, 4f, mist);
            LightRow(Cool, 6f, new Vector2(18f, 48f), new Vector2(23.8f, 48f));

            Group("Laundry");
            foreach (float x in new[] { 30.6f, 32f }) Solid("ER_WashingMachine_TopLoad_A", x, 50.1f, 180f, 0.9f);
            Solid("ER_WoodenTable_B", 31.8f, 47.2f, 90f, 1.1f);
            Patch(29.6f, 47.4f, 0.9f, wet, 0.02f);
            LightRow(Cool, 5f, new Vector2(30f, 48.4f));
        }

        // ---------------------------------------------------------------- diner

        static void Diner()
        {
            Group("Diner");
            // Booths along the west and south walls, round tables in the middle, the bar in front of the kitchen hatch.
            foreach (float z in new[] { 13f, 9.4f, 5.8f })
            {
                Solid("ER_DinerBooth_A", 26.2f, z + 1.15f, 180f, 1.9f); Solid("ER_DinerBooth_A", 26.2f, z - 1.15f, 0f, 1.9f);
                Solid("ER_DinerTable_A", 26.2f, z, 0f, 1.1f);
            }
            foreach (float x in new[] { 31.6f, 36.6f })
            foreach (float z in new[] { 6.4f, 12f })
            {
                Solid("ER_DinerTable_A", x, z, 15f, 1.4f);
                Solid("ER_DinerBarStool_A", x - 1.3f, z, 90f, 1f); Solid("ER_DinerBarStool_A", x + 1.2f, z + 0.5f, -80f, 1f);
            }
            foreach (float z in new[] { 5.4f, 8.4f, 11.4f }) Solid("ER_BarCounter_A", 42.4f, z, -90f, 2.9f);
            foreach (float z in new[] { 5f, 6.6f, 8.2f, 9.8f, 11.4f }) Solid("ER_DinerBarStool_A", 41.2f, z, 90f, 1f);
            P("ER_CoffeeStation_A", 42.4f, 6.4f, -90, 1.5f, 0.88f);
            P("ER_DinerSign_A", 30f, 17.85f, 0, 1.2f, 1.4f);
            P("ER_OrbitCoffeePoster_A", 41.6f, 17.85f, 0, 1.1f, 1.1f);
            Solid("ER_VendingMachine_Broken_A", 43.6f, 17f, 180f, 1.9f);
            Solid("ER_SlotMachine_A", 31.6f, 3.8f, 0f, 1f);
            P("ER_FoodCanCluster_A", 36.6f, 12f, 40, 0.5f, 1.27f);
            Point(34f, 2.5f, 9.4f, Warm, 11f, 11f, true);
            Point(30f, 1.7f, 15.8f, Red, 3.5f, 5.5f); Point(42f, 2.3f, 8.6f, Amber, 7f, 7f);
            LightRow(Warm, 6f, new Vector2(27f, 11f), new Vector2(27.4f, 5f), new Vector2(38f, 15.6f));
        }

        static void Kitchen()
        {
            Group("Kitchen");
            // Serving hatch in the wall behind the bar.
            Box("Hatch Counter", 45f, 0, 10.5f, 0.6f, 0.95f, 2.6f, steel);
            Blocker("Hatch Counter", 45f, 0.45f, 10.5f, 0.6f, 0.9f, 2.6f);
            foreach (float x in new[] { 47.4f, 49f }) Solid("ER_KitchenStove_A", x, 14.1f, 180f, 0.9f);
            Solid("ER_KitchenSinkCabinet_A", 51f, 14.3f, 180f, 1f); Solid("ER_Refrigerator_B", 53.2f, 14f, 180f, 1.1f);
            Solid("ER_KitchenBaseCabinet_A", 49.4f, 9.6f, 0f, 1.35f); Solid("ER_KitchenBaseCabinet_A", 49.4f, 8.75f, 180f, 1.35f);
            P("ER_FoodCanCluster_A", 49f, 9.2f, 0, 0.8f, 0.82f);
            Solid("ER_KitchenBaseCabinet_A", 49.4f, 5.7f, 0f, 1.35f); Solid("ER_KitchenBaseCabinet_A", 49.4f, 4.85f, 180f, 1.35f);
            Solid("ER_WoodenBox_A", 46f, 4f, 10f, 0.9f);
            Point(49.4f, 2.5f, 9f, Cool, 9f, 9f, true);
        }

        static void ColdStore()
        {
            Group("Cold Store");
            foreach (float x in new[] { 55.6f, 61.6f }) Solid("ER_Refrigerator_A", x, 14.3f, 180f, 1.3f);
            Solid("ER_StoreShelf_Stocked_A", 55.4f, 4f, 0f, 2f); Solid("ER_StoreShelf_Stocked_A", 57.8f, 4f, 0f, 2f);
            Solid("ER_ShippingBox_B", 61.8f, 4f, 0f, 1f); Solid("ER_WoodenBox_D", 61.6f, 10.6f, 90f, 1f);
            Solid("ER_WoodenBox_A", 55f, 10.6f, 5f, 1f); Solid("ER_ShippingBox_A", 55.2f, 12f, 20f, 0.9f);
            Mist(58.5f, 0.3f, 9f, 8f, 11f, mist);
            LightRow(Cold, 6f, new Vector2(58.5f, 12.4f), new Vector2(58.5f, 6f));
        }

        // ---------------------------------------------------------------- west rooms

        static void Clinic()
        {
            Group("Clinic");
            foreach (float z in new[] { 25.2f, 22.4f }) Solid("ER_HospitalBed_A", 7.4f, z, 90f, 2.2f);
            Solid("ER_MedicalPrivacyScreen_A", 7.4f, 23.8f, 0f, 1.7f);
            Solid("ER_PatientMonitor_A", 9.4f, 26.2f, 180f, 1.2f); Solid("ER_InstrumentCart_A", 10.2f, 23.4f, 20f, 1f);
            Solid("ER_KitchenBaseCabinet_A", 6.6f, 18.6f, 90f, 1.35f); P("ER_MedicalLabTray_A", 6.6f, 18.4f, 90, 0.8f, 0.82f);
            Solid("ER_WoodenTable_A", 10.4f, 19f, 0f, 0.8f); Solid("ER_MetalChair_A", 10.4f, 20.2f, 180f, 1f);
            Solid("ER_HospitalBed_A", 16.8f, 24.6f, 0f, 2.2f); Solid("ER_HospitalBedsideCabinet_A", 16f, 26.4f, 180f, 1f);
            Label("CLINIC", 13f, 17f, 6f, 0.5f);
            Point(10f, 2.5f, 21f, Cool, 9f, 9f, true); LightRow(Cool, 5f, new Vector2(16.4f, 22.6f));
        }

        static void Armoury()
        {
            Group("Armoury");
            Solid("ER_ArmoryDisplay_A", 22.9f, 10.4f, -90f, 1f); Solid("ER_WeaponWorkbench_A", 13f, 10.4f, 90f, 1.9f);
            foreach (float x in new[] { 15.8f, 16.5f, 17.2f }) Solid("ER_MilitaryLocker_A", x, 14.4f, 180f, 1.9f);
            Solid("ER_MilitaryCrate_A", 22.8f, 7.4f, 0f, 1.4f); Solid("ER_MilitaryCrate_A", 23f, 13.4f, 0f, 1.4f);
            Solid("ER_RangeDummy_A", 16.6f, 8.2f, 180f, 1f); Solid("ER_WoodenBox_B", 20.4f, 10f, 10f, 1f);
            Point(16f, 2.4f, 10.4f, Warm, 7f, 8f, true); LightRow(Red, 4f, new Vector2(20f, 8f));
        }

        static void Passages()
        {
            Group("Passages");
            Solid("ER_WoodenBox_C", 23.2f, 20.2f, 8f, 0.9f); Solid("ER_MetalDrum_A", 18.8f, 20.3f, 0f, 0.8f);
            Solid("ER_WoodenHandCart_A", 58.2f, 18.2f, 10f, 0.8f); Solid("ER_ShippingBox_C", 62.2f, 16f, 0f, 1f);
            Solid("ER_SandContainer_A", 75.8f, 18.6f, 90f, 0.8f);
            Patch(79.4f, 20f, 1.2f, dirt, 0.016f);
            LightRow(Warm, 5f, new Vector2(21f, 18f), new Vector2(60f, 18f)); LightRow(Amber, 5f, new Vector2(78f, 18f));
            LightRow(Warm, 5f, new Vector2(51f, 33f), new Vector2(36f, 48f), new Vector2(36f, 19.6f));
            WallVines(50.6f, 56.6f, 35.6f);
        }

        // ---------------------------------------------------------------- farm

        static void FarmBeds()
        {
            Group("Farm");
            // West half still looks like a farm: beds in rows, the robot keeps working.
            Bed(61.4f, 41.6f, 0); Bed(69.6f, 41.6f, 2);
            Bed(61.4f, 37.8f, 1); Bed(69.6f, 37.8f, 3);
            Bed(61.4f, 27.8f, 3); Bed(69.6f, 27.8f, 0);
            Bed(69.6f, 23.6f, 1);
            Solid("ER_ServiceRobot_A", 65.6f, 32.8f, 60f, 0.55f);
            Solid("ER_WoodenHandCart_A", 60.2f, 34.8f, 80f, 0.9f); P("ER_Bush_03", 60.2f, 34.8f, 0, 0.3f, 0.55f);
            WaterTank(58.6f, 24f);
            Solid("ER_Workbench_A", 64.8f, 21.8f, 0f, 1.3f);
            Solid("ER_MetalDrum_B", 73.8f, 30.2f, 0f, 1f);
            foreach (float z in new[] { 39.7f, 30f }) Patch(65f, z, 1f, wet, 0.02f);
            foreach (float x in new[] { 62f, 68f, 73f }) Patch(x, 33.4f, 1.3f, dirt, 0.016f);
            WallVines(69f, 74.6f, 44.6f);
            LightRow(new Color(1f, 0.92f, 0.72f), 7f, new Vector2(61f, 33f), new Vector2(68f, 33f), new Vector2(65f, 25.4f), new Vector2(65.6f, 43.6f));
        }

        static void Overgrowth()
        {
            Group("Overgrowth");
            const float X = 81.4f, Z = 32.8f;
            Patch(X, Z, 6.6f, dirt, 0.014f); Patch(77.6f, 41f, 3f, dirt, 0.016f); Patch(84f, 25f, 3f, dirt, 0.016f);
            // The thing that ate the east half.
            P("ER_TreeStump_Large_B", X, Z, 30, 1.45f, -0.05f);
            P("ER_Rad_Tree01", X, Z + 0.2f, 0, 0.9f, 0.7f);
            RoundBlocker(X, Z, 2.1f, 1.6f);
            Roots(X, Z);
            Bed(77.6f, 38.4f, 2);
            Thicket(85.6f, 43.4f, 1f); Thicket(83f, 43.8f, 0.8f); Thicket(85.8f, 40f, 0.9f); Thicket(85.6f, 23f, 1f);
            Thicket(82.6f, 22.4f, 0.8f); Thicket(75.8f, 30.6f, 0.6f);
            Thicket(85.9f, 34f, 0.7f); Thicket(85.6f, 32f, 0.95f); Thicket(85.8f, 29.8f, 0.8f); Thicket(85.7f, 25.6f, 0.85f);
            Undergrowth(X, Z, 2.9f, 8.5f, 34); Undergrowth(84f, 42.4f, 0.8f, 3f, 8); Undergrowth(84.4f, 23.4f, 0.8f, 3.4f, 9);
            foreach (float x in new[] { 75.4f, 80.6f }) P("ER_Bush_03", x, 20.2f, 30, 0.34f, -0.04f);
            P("ER_Bush_01_", 79.8f, 45.6f, 0, 0.36f, -0.04f); P("ER_Bush_02_", 75.6f, 45.4f, 70, 0.26f, -0.04f);
            Fungus(84.6f, 36.8f, 1.5f); Fungus(78f, 27.4f, 1.3f); Fungus(83.2f, 26.4f, 1.1f); Fungus(74.6f, 35f, 0.7f); Fungus(80.8f, 42.4f, 1f);
            WallVines(79.6f, 86f, 44.6f);
            Solid("ER_WoodenBarricade_A", 74.8f, 24f, 80f, 1f);
            Point(X, 2.4f, Z - 1.6f, Toxic, 9f, 9f, true);
            LightRow(Toxic, 4f, new Vector2(84.6f, 41.6f), new Vector2(84f, 24.6f)); LightRow(Cold, 4f, new Vector2(77.4f, 24.4f));
        }

        // Crooked roots along the floor, drawn as one mesh. Nobody stumbles over them.
        static void Roots(float x, float z)
        {
            var sketch = new MeshSketch();
            for (int i = 0; i < 16; i++)
            {
                // Every second root is short and thin.
                float reach = i % 2 == 0 ? 6f : 3.4f, girth = i % 2 == 0 ? 0.46f : 0.26f, bend = 0f, length = 0f;
                float angle = i * Mathf.PI / 8f + 0.2f * (float)random.NextDouble();
                var at = new Vector3(x + Mathf.Sin(angle) * 1.2f, 0.3f, z + Mathf.Cos(angle) * 1.2f);
                while (length < reach)
                {
                    bend = Mathf.Clamp(bend + 0.24f * ((float)random.NextDouble() - 0.5f), -0.2f, 0.2f);
                    angle += bend;
                    var step = new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle)) * 0.3f;
                    var next = at + step;
                    next.y = Mathf.Lerp(0.3f, 0.01f, length / 1.8f);
                    if (next.x > 86.7f || next.x < 74f || next.z > 44.6f || next.z < 21.4f) break;
                    // Overlapping pieces hide the joints.
                    Beam(sketch, at - step * 0.3f, next + step * 0.3f, girth * (1f - 0.85f * length / reach), bark);
                    at = next;
                    length += 0.3f;
                }
            }
            sketch.ToObject("Roots");
        }

        static void SeedLab()
        {
            Group("Seed Lab");
            // Samples of the old world, each in its own tube.
            SeedTube(60f, 55.4f, "ER_Bush_02_", 0.52f); SeedTube(63f, 55.4f, "ER_TreePine07", 0.27f); SeedTube(66f, 55.4f, "ER_TreeMaple01", 0.24f);
            Solid("ER_KitchenBaseCabinet_A", 63f, 50.4f, 0f, 1.35f); Solid("ER_KitchenBaseCabinet_A", 63f, 49.55f, 180f, 1.35f);
            P("ER_MedicalLabTray_A", 62.4f, 50f, 15, 0.9f, 0.82f); P("ER_Bush_03", 63.8f, 50f, 0, 0.2f, 0.82f);
            Solid("ER_ComputerTerminal_A", 67.9f, 47f, -90f, 1.3f); Solid("ER_WorkshopStool_A", 65.4f, 49.4f, 0f, 0.8f);
            Solid("ER_FilingCabinet_A", 57.9f, 46f, 90f, 1f); Solid("ER_FilingCabinet_A", 57.9f, 47f, 90f, 1f);
            Label("SEED BANK", 63f, 52.6f, 6f, 0.9f);
            Point(63f, 2.5f, 50.6f, Cool, 9f, 9f, true);
        }

        static void WaterPlant()
        {
            Group("Water Plant");
            Basin(74f, 51f, 5.4f, 3f); Basin(82f, 51f, 5.4f, 3f);
            WaterTank(71f, 46.6f); WaterTank(85.4f, 46.7f);
            Solid("ER_PipeBundle_B", 81.6f, 46.4f, 0f, 0.85f);
            Solid("ER_VentilationUnit_A", 73.2f, 46f, 90f, 0.9f);
            PipeRun("ER_PipeBundle_Separatle_F", 71.4f, 1.7f, 53.5f, 5);
            Patch(78f, 48.6f, 1.2f, wet, 0.02f);
            Label("WATER", 77.8f, 47.6f, 6f, 0.5f);
            Point(78f, 2.4f, 50.4f, Cold, 9f, 10f, true); LightRow(Cool, 5f, new Vector2(72f, 48.4f), new Vector2(84f, 48.4f));
        }

        static void Reactor()
        {
            Group("Reactor");
            const float X = 72f, Z = 7.4f;
            Cylinder("Reactor Base", X, 0, Z, 5f, 0.4f, metal);
            Cylinder("Reactor Ring", X, 0.4f, Z, 4.4f, 0.12f, hazard);
            Cylinder("Reactor Shell", X, 0.5f, Z, 2.9f, 0.5f, steel);
            Cylinder("Reactor Core", X, 1f, Z, 1.9f, 1.1f, core);
            Cylinder("Reactor Cap", X, 2.1f, Z, 1.7f, 0.35f, steel);
            var ribs = new MeshSketch();
            for (int i = 0; i < 6; i++)
            {
                var turn = Quaternion.Euler(0, i * 60f + 30f, 0);
                ribs.Box(new Vector3(X, 1.4f, Z) + turn * Vector3.forward * 1.3f, new Vector3(0.24f, 1.8f, 0.3f), yellowSteel, turn);
                Beam(ribs, new Vector3(X, 0.3f, Z) + turn * Vector3.forward * 1.4f, new Vector3(X, 0.3f, Z) + turn * Vector3.forward * 2.7f, 0.3f, darkRust);
            }
            ribs.ToObject("Reactor Ribs");
            RoundBlocker(X, Z, 2.6f, 2.4f);
            Ring("Reactor Line", X, Z, 4f, 0.18f, hazard);

            foreach (float x in new[] { 66f, 67.5f, 69f }) Solid("ER_ComputerTerminal_A", x, 14f, 180f, 1.3f);
            foreach (float z in new[] { 11.8f, 10.4f, 4.4f, 3f }) Rack(80f, z, -90f);
            Boiler(65f, 1.6f); Boiler(67.2f, 1.6f);
            Solid("ER_PowerTransformer_A", 77.4f, 1.6f, 0f, 0.7f);
            Solid("ER_ElectricalCabinet_D", 65f, 11.8f, 90f, 1f);
            Solid("ER_RadioactiveWasteDrum_A", 63.9f, 4.4f, 0f, 1f); Solid("ER_RadioactiveWasteDrum_A", 64.8f, 4.2f, 0f, 1f);
            Label("REACTOR", 72f, 12.6f, 7f, 0.5f);
            Warning(73.4f, 14.75f, 180, Amber);
            Point(X, 2.6f, Z - 2f, new Color(0.45f, 0.9f, 1f), 12f, 10f, true); Point(X, 1.6f, Z + 2.6f, new Color(0.45f, 0.9f, 1f), 6f, 6f);
            LightRow(Amber, 6f, new Vector2(66f, 11f), new Vector2(78f, 11.6f)); LightRow(Red, 4f, new Vector2(66.4f, 3.4f));
        }

        // Only for fighting on this map by itself: a random spawn, the boss waits in the atrium.
        static void FightSetup()
        {
            Group("Fight Setup");
            Marker("PlayerSpawn", 3f, 33f);
            Marker("PlayerSpawn", 78f, 48.8f);
            Marker("PlayerSpawn", 69f, 11.6f);
            Marker("PlayerSpawn", 51.6f, 57.4f);
            Marker("BossSpawn", 36f, 26.8f);
        }
    }
}
