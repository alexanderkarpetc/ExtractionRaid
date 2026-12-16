using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using static SceneBuilder.Editor.SceneKit;

namespace SceneBuilder.Editor
{
    // School furniture that the project has no prefabs for. Fronts face +Z at yaw 0.
    internal static partial class SchoolBuilder
    {
        // Pieces of one name share a mesh.
        static readonly Dictionary<string, (Mesh mesh, Material[] materials)> pieces = new Dictionary<string, (Mesh, Material[])>();

        static GameObject Piece(string name, float x, float y, float z, Quaternion rotation, Action<MeshSketch> draw)
        {
            if (!pieces.TryGetValue(name, out var piece))
            {
                var sketch = new MeshSketch();
                draw(sketch);
                pieces[name] = piece = (sketch.ToMesh(name), sketch.Materials);
            }
            var go = MeshSketch.Spawn(name, piece.mesh, piece.materials);
            go.transform.SetPositionAndRotation(new Vector3(x, y, z), rotation);
            return go;
        }

        static GameObject Piece(string name, float x, float z, float yaw, Action<MeshSketch> draw) =>
            Piece(name, x, 0f, z, Quaternion.Euler(0, yaw, 0), draw);

        static void Legs(MeshSketch s, float width, float depth, float height, Material material)
        {
            foreach (float x in new[] { -width / 2f, width / 2f })
            foreach (float z in new[] { -depth / 2f, depth / 2f }) s.Box(x, 0, z, 0.05f, height, 0.05f, material);
        }

        // ---------------------------------------------------------------- classroom

        static void DrawDesk(MeshSketch s)
        {
            Legs(s, 1.12f, 0.38f, 0.72f, green);
            s.Box(0, 0.72f, 0, 1.25f, 0.04f, 0.52f, wood);
            s.Box(0, 0.36f, 0.2f, 1.1f, 0.3f, 0.02f, wood);
            s.Box(0, 0.56f, -0.02f, 1.1f, 0.02f, 0.36f, wood);
        }

        static void Desk(float x, float z, float yaw) => Piece("School Desk", x, z, yaw, DrawDesk);

        // A desk for two with its chairs; pupils look along yaw.
        static void DeskSet(float x, float z, float yaw)
        {
            float jitter = yaw - 5f + random.Next(11);
            Desk(x, z, jitter);
            var rotation = Quaternion.Euler(0, yaw, 0);
            foreach (float side in new[] { -0.31f, 0.31f })
            {
                if (random.NextDouble() < 0.12) continue;
                var chair = rotation * new Vector3(side, 0, -0.52f - 0.08f * (float)random.NextDouble());
                P("ER_MetalChair_A", x + chair.x, z + chair.z, yaw - 12f + random.Next(25), 0.85f);
            }
        }

        static void FallenDesk(float x, float z, float yaw) =>
            Piece("School Desk", x, 0.26f, z, Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(-90f, 0, 0), DrawDesk);

        static void TeacherDesk(float x, float z, float yaw) => Piece("Teacher Desk", x, z, yaw, s =>
        {
            s.Box(0, 0.73f, 0, 1.5f, 0.04f, 0.7f, wood);
            s.Box(0, 0.2f, 0.3f, 1.4f, 0.53f, 0.03f, darkWood);
            s.Box(-0.52f, 0.05f, 0, 0.4f, 0.68f, 0.6f, darkWood);
            s.Box(0.7f, 0, 0, 0.04f, 0.73f, 0.6f, darkWood);
            for (int i = 0; i < 3; i++) s.Box(-0.52f, 0.12f + i * 0.2f, -0.31f, 0.34f, 0.17f, 0.02f, wood);
        });

        static void HeadmasterDesk(float x, float z, float yaw) => Piece("Headmaster Desk", x, z, yaw, s =>
        {
            s.Box(0, 0.74f, 0, 2.2f, 0.06f, 0.95f, darkWood);
            s.Box(0, 0.745f, 0, 1.3f, 0.06f, 0.6f, green);
            s.Box(0, 0.1f, 0.4f, 2f, 0.64f, 0.04f, darkWood);
            foreach (float side in new[] { -0.8f, 0.8f }) s.Box(side, 0, 0, 0.5f, 0.74f, 0.8f, darkWood);
            s.Box(-0.7f, 0.8f, 0.1f, 0.3f, 0.06f, 0.22f, red);
            s.Box(-0.68f, 0.86f, 0.1f, 0.26f, 0.05f, 0.2f, cream);
        });

        static void Blackboard(float x, float z, float yaw, string text)
        {
            Piece("Blackboard", x, z, yaw, s =>
            {
                s.Box(0, 0.85f, 0, 3.2f, 1.2f, 0.04f, darkWood);
                s.Box(0, 0.9f, 0.015f, 1.56f, 1.1f, 0.04f, boardGreen);
                foreach (float side in new[] { -1.19f, 1.19f }) s.Box(side, 0.9f, 0.015f, 0.74f, 1.1f, 0.04f, boardGreen);
                s.Box(0, 0.82f, 0.08f, 3.2f, 0.03f, 0.12f, wood);
                for (int i = 0; i < 3; i++) s.Box(-0.4f + i * 0.35f, 0.85f, 0.09f, 0.09f, 0.02f, 0.02f, white);
                s.Box(0.9f, 0.85f, 0.09f, 0.16f, 0.05f, 0.07f, cream);
            });
            var rotation = Quaternion.Euler(0, yaw, 0);
            var go = new GameObject("Chalk");
            go.transform.SetParent(group);
            // Text reads from its -Z side.
            go.transform.SetPositionAndRotation(new Vector3(x, 1.45f, z) + rotation * new Vector3(0, 0, 0.045f), rotation * Quaternion.Euler(0, 180f, 0));
            var label = go.AddComponent<TextMeshPro>();
            label.rectTransform.sizeDelta = new Vector2(1.5f, 1f);
            label.text = text;
            label.fontSize = 2.2f;
            label.alignment = TextAlignmentOptions.Center;
            label.color = new Color(0.9f, 0.92f, 0.86f, 0.8f);
        }

        static void Bookcase(float x, float z, float yaw) => Piece("Bookcase " + random.Next(4), x, z, yaw, s =>
        {
            s.Box(0, 0, -0.17f, 1.8f, 2f, 0.03f, darkWood);
            foreach (float side in new[] { -0.89f, 0f, 0.89f }) s.Box(side, 0, 0, 0.04f, 2f, 0.36f, darkWood);
            for (int shelf = 0; shelf < 6; shelf++) s.Box(0, shelf * 0.39f, 0, 1.8f, 0.04f, 0.36f, darkWood);
            for (int shelf = 0; shelf < 5; shelf++)
                for (float u = -0.84f; u < 0.82f;)
                {
                    float width = 0.04f + 0.05f * (float)random.NextDouble();
                    bool post = u + width > -0.04f && u < 0.04f;
                    if (!post && random.NextDouble() < 0.82)
                        s.Box(u + width / 2f, shelf * 0.39f + 0.04f, 0.02f, width - 0.006f, 0.2f + 0.11f * (float)random.NextDouble(), 0.24f,
                            bookColours[random.Next(bookColours.Length)]);
                    u += width;
                }
        });

        // Wall newspaper with sheets and photos.
        static void NoticeBoard(float x, float z, float yaw, int variant) => Piece("Notice Board " + variant, x, z, yaw, s =>
        {
            s.Box(0, 0.95f, 0, 1.7f, 1.1f, 0.04f, darkWood);
            s.Box(0, 1f, 0.012f, 1.6f, 1f, 0.04f, variant % 2 == 0 ? red : blue);
            s.Box(0, 1.83f, 0.03f, 1.3f, 0.1f, 0.03f, yellow);
            for (int column = 0; column < 5; column++)
            for (int row = 0; row < 2; row++)
                if (random.NextDouble() < 0.8)
                    s.Box(-0.6f + column * 0.3f, 1.08f + row * 0.38f, 0.03f, 0.2f, 0.26f + 0.06f * (float)random.NextDouble(), 0.015f,
                        random.NextDouble() < 0.7 ? white : cream);
        });

        static void Portraits(float x, float z, int variant) => Piece("Portrait " + variant, x, z, 180, s =>
        {
            s.Box(0, 1.25f, 0, 0.56f, 0.74f, 0.04f, darkWood);
            s.Box(0, 1.3f, 0.012f, 0.46f, 0.64f, 0.04f, variant == 0 ? leather : plinth);
            s.Box(0, 1.3f, 0.02f, 0.34f, 0.24f, 0.04f, black);
            s.Box(0, 1.54f, 0.02f, 0.17f, 0.22f, 0.04f, cream);
            s.Box(0, 1.72f, 0.022f, 0.19f, 0.07f, 0.04f, variant == 0 ? plinth : leather);
        });

        static void MapPanel(float x, float z, float yaw) => Piece("World Map", x, z, yaw, s =>
        {
            s.Box(0, 0.9f, 0, 2.1f, 1.2f, 0.03f, darkWood);
            s.Box(0, 0.95f, 0.01f, 2f, 1.1f, 0.03f, blue);
            // Rough continents: x, bottom, width, height.
            float[,] land =
            {
                { -0.66f, 1.62f, 0.5f, 0.26f }, { -0.6f, 1.48f, 0.3f, 0.16f }, { -0.46f, 1.12f, 0.2f, 0.34f }, { 0.05f, 1.62f, 0.24f, 0.22f },
                { 0.06f, 1.2f, 0.28f, 0.36f }, { 0.48f, 1.58f, 0.72f, 0.3f }, { 0.5f, 1.44f, 0.36f, 0.16f }, { 0.72f, 1.12f, 0.24f, 0.16f },
            };
            for (int i = 0; i < land.GetLength(0); i++)
                s.Box(new Vector3(land[i, 0], land[i, 1] + land[i, 3] / 2f, 0.015f), new Vector3(land[i, 2], land[i, 3], 0.03f), i % 3 == 0 ? yellow : green,
                    Quaternion.Euler(0, 0, -8f + i * 5f % 17f));
        });

        static void PeriodicTable(float x, float z, float yaw) => Piece("Periodic Table", x, z, yaw, s =>
        {
            s.Box(0, 0.85f, 0, 1.9f, 1.2f, 0.03f, white);
            Material[] kinds = { red, yellow, green, blue, orange };
            for (int row = 0; row < 7; row++)
            for (int column = 0; column < 18; column++)
            {
                bool gap = row == 0 ? column > 0 && column < 17 : row < 3 && column > 1 && column < 12;
                if (!gap) s.Box(-0.82f + column * 0.0965f, 1.78f - row * 0.125f, 0.01f, 0.08f, 0.1f, 0.03f, kinds[column < 2 ? 0 : column < 12 ? 1 : column < 16 ? 2 : column - 13]);
            }
        });

        static void Globe(float x, float z, float y)
        {
            Cylinder("Globe Stand", x, y, z, 0.22f, 0.04f, darkWood);
            Cylinder("Globe Axis", x, y, z, 0.03f, 0.16f, darkWood);
            Sphere("Globe", x, y + 0.3f, z, Vector3.one * 0.32f, blue);
            Sphere("Globe Land", x + 0.03f, y + 0.33f, z - 0.02f, new Vector3(0.27f, 0.22f, 0.3f), green);
        }

        static void LabBench(float x, float z, float yaw) => Piece("Lab Bench", x, z, yaw, s =>
        {
            s.Box(0, 0.05f, 0, 1.9f, 0.8f, 0.6f, cream);
            s.Box(0, 0.85f, 0, 2f, 0.05f, 0.75f, boardGreen);
            for (int i = 0; i < 4; i++) s.Box(-0.69f + i * 0.46f, 0.12f, 0.305f, 0.42f, 0.66f, 0.015f, white);
            s.Box(-0.8f, 0.9f, -0.2f, 0.04f, 0.3f, 0.04f, metal);
            s.Box(-0.8f, 1.18f, -0.12f, 0.04f, 0.04f, 0.2f, metal);
        });

        static void Flasks(float x, float z, float y)
        {
            for (int i = 0; i < 4; i++)
            {
                float height = 0.12f + 0.05f * (i % 3);
                Cylinder("Reagent", x - 0.24f + i * 0.14f, y, z + 0.06f * (i % 2), 0.08f, height * 0.6f, i % 2 == 0 ? orange : blue);
                Cylinder("Flask", x - 0.24f + i * 0.14f, y, z + 0.06f * (i % 2), 0.1f, height, pane);
            }
        }

        static void ComputerDesk(float x, float z, float yaw)
        {
            Desk(x, z, yaw);
            P("ER_ComputerTerminal_A", x, z, yaw, 0.5f, 0.76f);
            var chair = Quaternion.Euler(0, yaw, 0) * new Vector3(0.06f, 0, 0.62f);
            P("ER_MetalChair_A", x + chair.x, z + chair.z, yaw + 160 + random.Next(40), 0.85f);
        }

        static void ToyBlock(float x, float z, int index)
        {
            float angle = index * 137f * Mathf.Deg2Rad, distance = 0.2f + 0.09f * index;
            Box("Toy Block", x + Mathf.Sin(angle) * distance, index == 4 ? 0.2f : 0.02f, z + Mathf.Cos(angle) * distance, 0.17f, 0.17f, 0.17f,
                bookColours[index % 4]);
        }

        // ---------------------------------------------------------------- halls and services

        static void Bench(float x, float z, float yaw) => Piece("Bench", x, z, yaw, s =>
        {
            Legs(s, 1.6f, 0.26f, 0.42f, metal);
            s.Box(0, 0.42f, 0, 1.8f, 0.05f, 0.38f, wood);
        });

        static void Plant(float x, float z)
        {
            Cylinder("Flower Pot", x, 0f, z, 0.42f, 0.36f, orange);
            Cylinder("Soil", x, 0.34f, z, 0.36f, 0.04f, darkWood);
            P("ER_Bush_0" + (random.Next(2) == 0 ? "1_" : "3"), x, z, random.Next(360), 0.26f + 0.06f * (float)random.NextDouble(), 0.34f);
        }

        static void CoatRack(float x, float z) => Piece("Coat Rack " + random.Next(3), x, z, 0, s =>
        {
            foreach (float side in new[] { -1.2f, 1.2f })
            {
                s.Box(side, 0, 0, 0.06f, 1.7f, 0.06f, metal);
                s.Box(side, 0, 0, 0.06f, 0.05f, 0.5f, metal);
            }
            s.Box(0, 1.6f, 0, 2.4f, 0.07f, 0.04f, wood);
            for (int i = 0; i < 12; i++)
            {
                float u = -1.1f + i * 0.2f;
                s.Box(u, 1.54f, 0.05f, 0.02f, 0.06f, 0.08f, metal);
                if (random.NextDouble() < 0.3)
                    s.Box(u, 0.75f, 0.08f, 0.13f, 0.82f, 0.34f, bookColours[random.Next(bookColours.Length)]);
            }
        });

        static void Stall(float x, float z, float yaw)
        {
            Piece("Toilet Stall " + random.Next(3), x, z, yaw, s =>
            {
                foreach (float side in new[] { -0.55f, 0.55f }) s.Box(side, 0.15f, 0, 0.04f, 1.5f, 1.3f, cream);
                float angle = -20f - 70f * (float)random.NextDouble();
                var rotation = Quaternion.Euler(0, angle, 0);
                s.Box(new Vector3(-0.5f, 0.9f, 0.65f) + rotation * new Vector3(0.48f, 0, 0), new Vector3(0.94f, 1.4f, 0.03f), green, rotation);
            });
            var back = Quaternion.Euler(0, yaw, 0) * new Vector3(0, 0, -0.18f);
            P("ER_Toilet_A", x + back.x, z + back.z, yaw, 0.46f);
        }

        static void ServingCounter(float x, float z, float yaw) => Piece("Serving Counter", x, z, yaw, s =>
        {
            s.Box(0, 0.06f, 0, 1.4f, 0.82f, 0.6f, white);
            s.Box(0, 0.88f, 0, 1.42f, 0.05f, 0.7f, metal);
            for (int i = 0; i < 3; i++) s.Box(0, 0.82f, 0.4f + i * 0.09f, 1.42f, 0.03f, 0.03f, metal);
            foreach (float side in new[] { -0.6f, 0.6f }) s.Box(side, 0.93f, -0.2f, 0.04f, 0.35f, 0.04f, metal);
            s.Box(0, 1.28f, -0.1f, 1.42f, 0.03f, 0.4f, pane);
            for (int i = 0; i < 3; i++) s.Box(-0.45f + i * 0.45f, 0.93f, 0.05f, 0.36f, 0.06f, 0.3f, i == 1 ? orange : cream);
        });

        static void CanteenTable(float x, float z) => Piece("Canteen Table", x, z, random.Next(9) - 4, s =>
        {
            Legs(s, 1.5f, 0.6f, 0.71f, metal);
            s.Box(0, 0.71f, 0, 1.8f, 0.04f, 0.8f, cream);
            foreach (float side in new[] { -0.72f, 0.72f })
            {
                s.Box(0, 0.42f, side, 1.7f, 0.05f, 0.3f, blue);
                foreach (float end in new[] { -0.7f, 0.7f }) s.Box(end, 0, side, 0.05f, 0.42f, 0.26f, metal);
            }
        });

        static void Piano(float x, float z, float yaw) => Piece("Piano", x, 0.6f, z, Quaternion.Euler(0, yaw, 0), s =>
        {
            s.Box(0, 0, -0.1f, 1.5f, 1.2f, 0.35f, darkWood);
            s.Box(0, 0.62f, 0.2f, 1.5f, 0.08f, 0.35f, darkWood);
            s.Box(0, 0.7f, 0.22f, 1.36f, 0.025f, 0.2f, white);
            for (int i = 0; i < 22; i++) if (i % 7 != 2 && i % 7 != 6) s.Box(-0.64f + i * 0.06f, 0.72f, 0.18f, 0.025f, 0.02f, 0.11f, black);
            foreach (float side in new[] { -0.7f, 0.7f }) s.Box(side, 0, 0.32f, 0.08f, 0.62f, 0.08f, darkWood);
        });

        static void Lectern(float x, float z, float yaw) => Piece("Lectern", x, 0.6f, z, Quaternion.Euler(0, yaw, 0), s =>
        {
            s.Box(0, 0, 0, 0.7f, 1.1f, 0.45f, darkWood);
            s.Box(0, 0.5f, 0.23f, 0.36f, 0.36f, 0.02f, yellow);
            s.Box(new Vector3(0, 1.14f, 0), new Vector3(0.8f, 0.05f, 0.55f), wood, Quaternion.Euler(12f, 0, 0));
        });

        // Four folding seats in one frame, facing the stage in the west.
        static void SeatRow(float x, float z)
        {
            int variant = random.Next(4);
            Piece("Hall Seats " + variant, x, z, -90 - 2 + random.Next(5), s =>
            {
                for (int i = 0; i < 5; i++) s.Box(-1.06f + i * 0.53f, 0, 0, 0.05f, 0.62f, 0.45f, metal);
                for (int i = 0; i < 4; i++)
                {
                    float u = -0.795f + i * 0.53f;
                    s.Box(new Vector3(u, 0.7f, -0.22f), new Vector3(0.46f, 0.5f, 0.05f), leather, Quaternion.Euler(-10f, 0, 0));
                    // Some seats are folded up.
                    bool up = i == variant || i == variant * 2 % 3;
                    s.Box(new Vector3(u, up ? 0.6f : 0.43f, up ? -0.12f : 0.02f), new Vector3(0.46f, 0.05f, 0.42f), red, Quaternion.Euler(up ? -75f : 0f, 0, 0));
                }
            });
        }

        // ---------------------------------------------------------------- gym

        static void CourtLines(float x, float z, float width, float depth)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                Quad("Court Line", x + side * width / 2f, 0.013f, z, 0.07f, depth, white);
                Quad("Court Line", x, 0.013f, z + side * depth / 2f, width, 0.07f, white);
                // Free-throw lane.
                Quad("Court Line", x + side * (width / 2f - 4f), 0.013f, z, 0.07f, 3.6f, white);
                foreach (float edge in new[] { -1.8f, 1.8f }) Quad("Court Line", x + side * (width / 2f - 2f), 0.013f, z + edge, 4f, 0.07f, white);
                Ring("Court Circle", x + side * (width / 2f - 4f), z, 1.5f, 0.07f, white);
            }
            Quad("Court Line", x, 0.013f, z, 0.07f, depth, white);
            Ring("Court Circle", x, z, 1.8f, 0.07f, white);
        }

        static void Ring(string name, float x, float z, float radius, float width, Material material)
        {
            var sketch = new MeshSketch();
            const int Segments = 40;
            for (int i = 0; i < Segments; i++)
            {
                float a = i * Mathf.PI * 2f / Segments, middle = a + Mathf.PI / Segments, length = 2f * radius * Mathf.Sin(Mathf.PI / Segments) + 0.01f;
                var outward = new Vector3(Mathf.Sin(middle), 0, Mathf.Cos(middle));
                var tangent = new Vector3(outward.z, 0, -outward.x);
                sketch.Face(new Vector3(x, 0.014f, z) + outward * (radius - width / 2f) - tangent * (length / 2f), tangent * length, outward * width,
                    Vector3.up, material, Vector2.zero, Vector2.right, Vector2.up);
            }
            sketch.ToObject(name);
        }

        static void Hoop(float x, float z, float yaw) => Piece("Basketball Hoop", x, z, yaw, s =>
        {
            s.Box(0, 2.35f, 0.25f, 0.12f, 0.12f, 0.5f, metal);
            s.Box(0, 2.15f, 0.5f, 1.8f, 1.05f, 0.05f, white);
            s.Box(0, 2.35f, 0.53f, 0.6f, 0.45f, 0.01f, red);
            s.Box(0, 2.4f, 0.535f, 0.5f, 0.35f, 0.01f, white);
            for (int i = 0; i < 14; i++)
            {
                float angle = i * 360f / 14f;
                var rotation = Quaternion.Euler(0, angle, 0);
                s.Box(new Vector3(0, 2.3f, 0.82f) + rotation * new Vector3(0, 0, 0.24f), new Vector3(0.12f, 0.03f, 0.03f), orange, rotation);
                s.Box(new Vector3(0, 2.1f, 0.82f) + rotation * new Vector3(0, 0, 0.2f), new Vector3(0.012f, 0.4f, 0.012f), white, rotation);
            }
        });

        static void VolleyballNet(float x, float z) => Piece("Volleyball Net", x, z, 90, s =>
        {
            foreach (float y in new[] { 1.3f, 2.12f }) s.Box(0, y, 0, 8.9f, 0.05f, 0.02f, white);
            for (int i = 1; i < 6; i++) s.Box(0, 1.3f + i * 0.14f, 0, 8.9f, 0.012f, 0.012f, black);
            for (int i = 0; i < 60; i++) s.Box(-4.42f + i * 0.15f, 1.32f, 0, 0.012f, 0.8f, 0.012f, black);
        });

        static void Scoreboard(float x, float z, float yaw) => Piece("Scoreboard", x, z, yaw, s =>
        {
            s.Box(0, 1.2f, 0, 1.8f, 1f, 0.06f, boardGreen);
            s.Box(0, 2.05f, 0.02f, 1.8f, 0.1f, 0.06f, red);
            foreach (float side in new[] { -0.45f, 0.45f })
            {
                s.Box(side, 1.35f, 0.02f, 0.6f, 0.55f, 0.05f, white);
                s.Box(side, 1.42f, 0.03f, 0.1f, 0.41f, 0.05f, black);
            }
        });

        static void WallBars(float x, float z, float yaw) => Piece("Wall Bars", x, z, yaw, s =>
        {
            foreach (float side in new[] { -0.48f, 0.48f }) s.Box(side, 0, 0, 0.05f, 2.45f, 0.14f, darkWood);
            for (int i = 0; i < 13; i++) s.Box(0, 0.12f + i * 0.18f, 0.04f, 0.94f, 0.035f, 0.045f, wood);
        });

        static void GymHorse(float x, float z, float yaw) => Piece("Vaulting Horse", x, z, yaw, s =>
        {
            s.Box(0, 0.85f, 0, 1.3f, 0.35f, 0.4f, leather);
            foreach (float end in new[] { -0.5f, 0.5f })
            foreach (float side in new[] { -1f, 1f })
                s.Box(new Vector3(end, 0.43f, side * 0.2f), new Vector3(0.06f, 0.9f, 0.06f), metal, Quaternion.Euler(-side * 9f, 0, 0));
        });

        static void GymBench(float x, float z, float yaw) => Piece("Gym Bench", x, z, yaw, s =>
        {
            s.Box(0, 0.3f, 0, 2.8f, 0.05f, 0.26f, wood);
            foreach (float end in new[] { -1.2f, 0f, 1.2f }) s.Box(end, 0, 0, 0.06f, 0.3f, 0.32f, darkWood);
        });

        static void Ball(float x, float z) => Sphere("Ball", x, 0.13f, z, Vector3.one * 0.26f, orange);

        static void PingPong(float x, float z) => Piece("Ping-pong Table", x, z, 4, s =>
        {
            Legs(s, 2.2f, 1.1f, 0.72f, metal);
            s.Box(0, 0.72f, 0, 2.6f, 0.04f, 1.45f, green);
            s.Box(0, 0.742f, 0, 2.6f, 0.022f, 0.03f, white);
            s.Box(0, 0.76f, 0, 0.02f, 0.15f, 1.6f, white);
        });

        // ---------------------------------------------------------------- yard

        static void Tree(float x, float z, float scale) =>
            P(random.Next(2) == 0 ? "ER_TreeMaple01" : "ER_TreeMaple04", x, z, random.Next(360), scale, -0.05f);

        static void ParkBench(float x, float z, float yaw) => Piece("Park Bench", x, z, yaw, s =>
        {
            foreach (float end in new[] { -0.75f, 0.75f })
            {
                s.Box(end, 0, 0, 0.12f, 0.42f, 0.5f, plinth);
                s.Box(new Vector3(end, 0.65f, -0.27f), new Vector3(0.06f, 0.55f, 0.06f), metal, Quaternion.Euler(-12f, 0, 0));
            }
            for (int i = 0; i < 3; i++) s.Box(0, 0.42f, -0.16f + i * 0.16f, 1.9f, 0.05f, 0.13f, blue);
            for (int i = 0; i < 2; i++) s.Box(new Vector3(0, 0.68f + i * 0.18f, -0.26f - i * 0.04f), new Vector3(1.9f, 0.13f, 0.04f), blue, Quaternion.Euler(-12f, 0, 0));
        });

        static void Planter(float x, float z, float width)
        {
            Box("Planter", x, 0f, z, width, 0.45f, 0.9f, plinth);
            Box("Planter Soil", x, 0.4f, z, width - 0.16f, 0.08f, 0.74f, darkWood);
            for (int i = 0; i < 3; i++) P("ER_Bush_03", x + (i - 1) * width * 0.3f, z, random.Next(360), 0.26f, 0.42f);
        }

        static void PaintedTyre(float x, float z, int index)
        {
            var tyre = P("ER_CarTire_Damaged_A", x, z, index * 35, 0.36f);
            if (!tyre) return;
            Material[] paints = { white, yellow, blue, red };
            foreach (var renderer in tyre.GetComponentsInChildren<MeshRenderer>())
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++) materials[i] = paints[index % paints.Length];
                renderer.sharedMaterials = materials;
            }
            Cylinder("Tyre Soil", x, 0.1f, z, 0.5f, 0.14f, darkWood);
        }

        static void Climber(float x, float z) => Piece("Climbing Frame", x, z, 12, s =>
        {
            for (int i = 0; i < 4; i++)
            for (int j = 0; j < 4; j++) s.Box(-1.2f + i * 0.8f, 0, -1.2f + j * 0.8f, 0.06f, i % 3 == 0 || j % 3 == 0 ? 1.6f : 2.2f, 0.06f, blue);
            for (int level = 0; level < 3; level++)
            for (int i = 0; i < 4; i++)
            {
                s.Box(0, 0.5f + level * 0.52f, -1.2f + i * 0.8f, 2.46f, 0.05f, 0.05f, level == 1 ? yellow : red);
                s.Box(-1.2f + i * 0.8f, 0.5f + level * 0.52f, 0, 0.05f, 0.05f, 2.46f, level == 1 ? yellow : red);
            }
        });

        static void Swing(float x, float z) => Piece("Swing", x, z, 80, s =>
        {
            foreach (float end in new[] { -1.4f, 1.4f })
            foreach (float side in new[] { -1f, 1f })
                s.Box(new Vector3(end, 1.1f, side * 0.45f), new Vector3(0.07f, 2.3f, 0.07f), green, Quaternion.Euler(-side * 20f, 0, 0));
            s.Box(0, 2.15f, 0, 2.9f, 0.08f, 0.08f, green);
            foreach (float seat in new[] { -0.6f, 0.6f })
            {
                foreach (float chain in new[] { -0.22f, 0.22f }) s.Box(seat + chain, 0.5f, 0, 0.02f, 1.65f, 0.02f, metal);
                s.Box(seat, 0.46f, 0, 0.5f, 0.04f, 0.26f, wood);
            }
        });

        static void Bars(float x, float z) => Piece("Pull-up Bars", x, z, 90, s =>
        {
            for (int i = 0; i < 4; i++)
            {
                s.Box(-1.8f + i * 1.2f, 0, 0, 0.07f, 1.5f + i * 0.28f, 0.07f, metal);
                if (i > 0) s.Box(-2.4f + i * 1.2f, 1.2f + i * 0.28f, 0, 1.2f, 0.04f, 0.04f, metal);
            }
        });

        static void Sandbox(float x, float z) => Piece("Sandbox", x, z, 0, s =>
        {
            s.Box(0, 0, 0, 2.5f, 0.12f, 2.5f, cream);
            foreach (float side in new[] { -1.3f, 1.3f })
            {
                s.Box(side, 0, 0, 0.2f, 0.28f, 2.8f, red);
                s.Box(0, 0, side, 2.8f, 0.28f, 0.2f, yellow);
            }
        });

        static void Hopscotch(float x, float z)
        {
            for (int i = 0; i < 6; i++)
            {
                bool pair = i == 2 || i == 4;
                float width = pair ? 1.2f : 0.6f, row = z - i * 0.6f;
                Quad("Chalk", x, 0.013f, row, width, 0.04f, white);
                foreach (float side in new[] { -width / 2f, width / 2f }) Quad("Chalk", x + side, 0.013f, row - 0.3f, 0.04f, 0.6f, white);
                if (pair) Quad("Chalk", x, 0.013f, row - 0.3f, 0.04f, 0.6f, white);
                Quad("Chalk", x, 0.013f, row - 0.6f, width, 0.04f, white);
            }
        }

        // "ШКОЛА 7" on the roof edge, built from strokes: the project font has no Cyrillic.
        static void Sign(float x, float z, float y)
        {
            float[][] glyphs =
            {
                new[] { 0f, 0f, 0f, 1f, 0.5f, 0f, 0.5f, 1f, 1f, 0f, 1f, 1f, 0f, 0f, 1f, 0f },
                new[] { 0f, 0f, 0f, 1f, 0f, 0.5f, 1f, 1f, 0f, 0.5f, 1f, 0f },
                new[] { 0f, 0f, 0f, 1f, 1f, 0f, 1f, 1f, 0f, 0f, 1f, 0f, 0f, 1f, 1f, 1f },
                new[] { 0f, 0f, 0.35f, 1f, 0.35f, 1f, 1f, 1f, 1f, 0f, 1f, 1f },
                new[] { 0f, 0f, 0.5f, 1f, 1f, 0f, 0.5f, 1f, 0.2f, 0.35f, 0.8f, 0.35f },
                new float[0],
                new[] { 0f, 1f, 1f, 1f, 1f, 1f, 0.35f, 0f },
            };
            const float Width = 0.62f, Height = 0.85f, Step = 0.94f;
            var sketch = new MeshSketch();
            for (int g = 0; g < glyphs.Length; g++)
            for (int i = 0; i + 3 < glyphs[g].Length; i += 4)
            {
                var from = new Vector3(x + g * Step + glyphs[g][i] * Width, y + glyphs[g][i + 1] * Height, z);
                var to = new Vector3(x + g * Step + glyphs[g][i + 2] * Width, y + glyphs[g][i + 3] * Height, z);
                float length = Vector3.Distance(from, to) + 0.12f, angle = Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg;
                sketch.Box((from + to) / 2f, new Vector3(length, 0.12f, 0.12f), red, Quaternion.Euler(0, 0, angle));
            }
            sketch.ToObject("School Sign");
        }
    }
}
