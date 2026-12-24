using System.Collections.Generic;
using UnityEngine;
using static SceneBuilder.Editor.ArenaBuilder;
using static SceneBuilder.Editor.SceneKit;

namespace SceneBuilder.Editor
{
    // Concrete work and machines the project has no prefabs for. Fronts face +Z at yaw 0.
    internal static partial class ConstructionSiteBuilder
    {
        // Ground the player walks on.
        static void Floor(float x0, float z0, float x1, float z1, Material material)
        {
            const float Tile = 6f;
            var sketch = new MeshSketch();
            sketch.Face(new Vector3(x0, 0, z0), Vector3.right * (x1 - x0), Vector3.forward * (z1 - z0), Vector3.up, material,
                new Vector2(x0, z0) / Tile, new Vector2((x1 - x0) / Tile, 0), new Vector2(0, (z1 - z0) / Tile));
            sketch.ToObject("Floor", true);
        }

        // Square bar between two points.
        static void Beam(MeshSketch sketch, Vector3 from, Vector3 to, float thickness, Material material)
        {
            var line = to - from;
            sketch.Box((from + to) / 2f, new Vector3(thickness, thickness, line.magnitude), material, Quaternion.LookRotation(line));
        }

        // ---------------------------------------------------------------- concrete work

        static void Column(float x, float z, float height) => Assemble("Column", x, z, 0f, s =>
        {
            s.Box(0, 0, 0, 0.56f, height, 0.56f, stone);
            s.Box(0, 0, 0, 0.8f, 0.12f, 0.8f, stone);
            foreach (float a in new[] { -0.18f, 0.18f })
            foreach (float b in new[] { -0.18f, 0.18f })
                s.Box(new Vector3(a, height + 0.35f, b), new Vector3(0.05f, 0.8f, 0.05f), rust,
                    Quaternion.Euler(random.Next(16) - 8, 0, random.Next(16) - 8));
        });

        static void UpperSlab(float x0, float x1)
        {
            float middle = (x0 + x1) / 2f, width = x1 - x0;
            Assemble("Upper Slab", middle, 34.1f, 0f, s =>
            {
                s.Box(0, 3f, 0, width, 0.26f, 2.4f, stone);
                s.Box(0, 2.7f, 0.1f, width, 0.3f, 0.4f, stone);
                // Bent rebar along the unfinished edges.
                for (float u = -width / 2f + 0.3f; u < width / 2f; u += 0.7f)
                    s.Box(new Vector3(u, 3.14f, -1.4f), new Vector3(0.05f, 0.05f, 0.6f), rust, Quaternion.Euler(random.Next(24) - 6, random.Next(20) - 10, 0));
            });
        }

        // Cinder blocks laid in courses; the last ones are missing.
        static void BlockWall(float x0, float z0, float x1, float z1, float height)
        {
            const float Course = 0.3f, Length = 0.6f;
            var from = new Vector3(x0, 0, z0);
            var line = new Vector3(x1, 0, z1) - from;
            float total = line.magnitude;
            var along = line / total;
            var rotation = Quaternion.LookRotation(new Vector3(-along.z, 0, along.x), Vector3.up);
            var sketch = new MeshSketch();
            int rows = Mathf.RoundToInt(height / Course);
            float phase = random.Next(100);
            for (int row = 0; row < rows; row++)
            {
                for (float at = row % 2 == 0 ? 0f : -Length / 2f; at < total - 0.02f; at += Length)
                {
                    float start = Mathf.Max(0f, at), end = Mathf.Min(total, at + Length), centre = (start + end) / 2f;
                    if (end - start < 0.05f) continue;
                    float crest = height - Course * Mathf.Max(0f, 2.2f * Mathf.Sin(centre * 1.1f + phase));
                    if (row > 1 && (row + 0.5f) * Course > crest) continue;
                    sketch.Box(from + along * centre + Vector3.up * ((row + 0.5f) * Course), new Vector3(end - start - 0.025f, Course - 0.025f, 0.3f),
                        block, rotation);
                }
            }
            // Mortar shows between the blocks and stops light leaking through.
            sketch.Box(from + line / 2f + Vector3.up * (Course * 1f), new Vector3(total, Course * 2f - 0.03f, 0.26f), stone, rotation);
            sketch.ToObject("Block Wall", true);
        }

        // ---------------------------------------------------------------- pit

        // Vertical boards holding the pit side.
        static void Shoring(float x0, float z0, float x1, float z1)
        {
            var from = new Vector3(x0, 0, z0);
            var line = new Vector3(x1, 0, z1) - from;
            float total = line.magnitude;
            var rotation = Quaternion.LookRotation(new Vector3(-line.z, 0, line.x) / total, Vector3.up);
            var sketch = new MeshSketch();
            int boards = Mathf.RoundToInt(total / 0.4f);
            for (int i = 0; i < boards; i++)
                sketch.Box(from + line * ((i + 0.5f) / boards) + Vector3.down * 1.35f, new Vector3(total / boards - 0.03f, 2.6f, i % 2 == 0 ? 0.12f : 0.2f), timber, rotation);
            sketch.Box(from + line / 2f + Vector3.down * 1.35f, new Vector3(total, 2.6f, 0.06f), earth, rotation);
            sketch.Box(from + line / 2f + Vector3.down * 0.9f, new Vector3(total, 0.2f, 0.34f), steel, rotation);
            sketch.ToObject("Shoring");
        }

        // Concrete strip along the pit, reaching 0.2 m past both points.
        static void Kerb(float x0, float z0, float x1, float z1) => Box("Kerb", (x0 + x1) / 2f, -0.06f, (z0 + z1) / 2f,
            x1 - x0 + 0.4f, 0.16f, z1 - z0 + 0.4f, stone);

        // Stops the player but not bullets: the top is at 0.6 m, like the arena canal.
        static void PitBlocker(float x, float z, float width, float depth)
            => Blocker("Pit Blocker", x, -0.3f, z, width, 1.8f, depth);

        // Invisible box, placed by its centre.
        static void Blocker(string name, float x, float y, float z, float width, float height, float depth)
        {
            var go = new GameObject(name);
            go.transform.SetParent(group);
            go.transform.position = new Vector3(x, y, z);
            go.AddComponent<BoxCollider>().size = new Vector3(width, height, depth);
        }

        // Empty object the Boss Test tool finds by name.
        static void Marker(string name, float x, float z)
        {
            var go = new GameObject(name);
            go.transform.SetParent(group);
            go.transform.position = new Vector3(x, 0f, z);
        }

        // Timber posts with red and white boards. No collider, the blocker does the work.
        static void Guard(float x0, float z0, float x1, float z1)
        {
            var from = new Vector3(x0, 0, z0);
            var line = new Vector3(x1, 0, z1) - from;
            float total = line.magnitude;
            var rotation = Quaternion.LookRotation(new Vector3(-line.z, 0, line.x) / total, Vector3.up);
            var sketch = new MeshSketch();
            int posts = Mathf.Max(1, Mathf.RoundToInt(total / 1.6f)), boards = Mathf.RoundToInt(total / 0.5f);
            for (int i = 0; i <= posts; i++) sketch.Box(from + line * (i / (float)posts) + Vector3.up * 0.5f, new Vector3(0.1f, 1f, 0.1f), timber, rotation);
            for (int i = 0; i < boards; i++)
                sketch.Box(from + line * ((i + 0.5f) / boards) + Vector3.up * 0.86f, new Vector3(total / boards, 0.16f, 0.05f), i % 2 == 0 ? redSteel : whitePaint, rotation);
            sketch.Box(from + line / 2f + Vector3.up * 0.45f, new Vector3(total, 0.12f, 0.04f), timber, rotation);
            sketch.ToObject("Guard Rail");
        }

        // Rebar cage waiting for a column.
        static void Starter(float x, float z, float y)
        {
            var sketch = new MeshSketch();
            foreach (float a in new[] { -0.2f, 0.2f })
            foreach (float b in new[] { -0.2f, 0.2f }) sketch.Box(x + a, y, z + b, 0.05f, 1.5f, 0.05f, rust);
            for (int i = 0; i < 4; i++)
            {
                foreach (float a in new[] { -0.2f, 0.2f })
                {
                    sketch.Box(x + a, y + 0.2f + i * 0.35f, z, 0.03f, 0.03f, 0.42f, rust);
                    sketch.Box(x, y + 0.2f + i * 0.35f, z + a, 0.42f, 0.03f, 0.03f, rust);
                }
            }
            sketch.ToObject("Rebar Cage");
        }

        static void Ladder(float x, float z, float y, float height)
        {
            var sketch = new MeshSketch();
            foreach (float side in new[] { -0.25f, 0.25f }) sketch.Box(x + side, y, z, 0.07f, height, 0.07f, yellowSteel);
            for (float at = 0.3f; at < height; at += 0.35f) sketch.Box(x, y + at, z, 0.5f, 0.05f, 0.05f, yellowSteel);
            sketch.ToObject("Ladder");
        }

        // ---------------------------------------------------------------- stores

        // 1.5 x 1.45 x 1.1 m of cinder blocks.
        static void BlockPallet(float x, float z, float yaw) => Assemble("Block Pallet", x, z, yaw, s =>
        {
            foreach (float side in new[] { -0.45f, 0f, 0.45f }) s.Box(0, 0, side, 1.5f, 0.1f, 0.1f, timber);
            for (int i = 0; i < 6; i++) s.Box(-0.65f + i * 0.26f, 0.1f, 0, 0.2f, 0.04f, 1.1f, timber);
            int missingBlocks = random.Next(4);
            for (int row = 0; row < 4; row++)
            for (int i = 0; i < 3; i++)
            for (int j = 0; j < 3; j++)
            {
                if (row == 3 && i * 3 + j < missingBlocks) continue;
                s.Box(-0.48f + i * 0.48f, 0.14f + row * 0.32f, -0.35f + j * 0.35f, 0.46f, 0.3f, 0.33f, block);
            }
        });

        // Floor slabs on timber spacers, 4.4 x 1.75 x 1.8 m.
        static void SlabStack(float x, float z, float yaw) => Assemble("Slab Stack", x, z, yaw, s =>
        {
            for (int i = 0; i < 5; i++)
            {
                float shift = (i % 3 - 1) * 0.08f;
                foreach (float side in new[] { -1.5f, 1.5f }) s.Box(side, i * 0.35f, 0, 0.14f, 0.12f, 1.7f, timber);
                s.Box(shift, 0.12f + i * 0.35f, shift * 0.6f, 4.4f, 0.23f, 1.8f, stone);
                // Hollow cores show at the ends.
                foreach (float end in new[] { -2.2f, 2.2f })
                    for (int h = 0; h < 5; h++) s.Box(shift + end, 0.17f + i * 0.35f, shift * 0.6f - 0.64f + h * 0.32f, 0.02f, 0.13f, 0.16f, black);
            }
        });

        // Precast well rings: a stack of two and a single one.
        static void ConcreteRings(float x, float z)
        {
            WellRing(x, 0f, z);
            WellRing(x + 0.05f, 1.02f, z - 0.04f);
            WellRing(x + 1.5f, 0f, z + 1.6f);
        }

        // 1.9 m wide, 1 m high.
        static void WellRing(float x, float y, float z)
        {
            const int Sides = 20;
            const float Radius = 0.86f;
            var sketch = new MeshSketch();
            float width = 2f * (Radius + 0.09f) * Mathf.Tan(Mathf.PI / Sides) + 0.01f;
            for (int i = 0; i < Sides; i++)
            {
                var rotation = Quaternion.Euler(0, i * 360f / Sides, 0);
                sketch.Box(new Vector3(x, y + 0.5f, z) + rotation * Vector3.forward * Radius, new Vector3(width, 1f, 0.18f), stone, rotation);
            }
            sketch.ToObject("Well Ring", true);
        }

        static void RebarBundle(float x, float z, float yaw) => Assemble("Rebar Bundle", x, z, yaw, s =>
        {
            foreach (float at in new[] { -1.8f, 0f, 1.8f }) s.Box(at, 0, 0, 0.14f, 0.14f, 1f, timber);
            for (int i = 0; i < 18; i++)
                s.Box(((float)random.NextDouble() - 0.5f) * 0.4f, 0.14f + 0.07f * (i % 3), -0.4f + 0.045f * i, 5.4f, 0.06f, 0.06f, rust);
        });

        // Loose material: a rough cone with a collider.
        static void Heap(float x, float z, float radius, float height, Material material)
        {
            const int Segments = 28, Rings = 7;
            float a = random.Next(360), b = random.Next(360);
            var vertices = new List<Vector3> { new Vector3(x, height, z) };
            var triangles = new List<int>();
            for (int r = 1; r <= Rings; r++)
            {
                float t = r / (float)Rings;
                for (int i = 0; i < Segments; i++)
                {
                    float angle = i * Mathf.PI * 2f / Segments;
                    float reach = radius * t * (0.92f + 0.1f * Mathf.Sin(angle * 2f + a) + 0.06f * Mathf.Sin(angle * 5f + b));
                    float bump = r == Rings ? 0f : ((float)random.NextDouble() - 0.5f) * 0.12f * height;
                    // Rounded top, straight slope, soft foot.
                    float y = r == Rings ? -0.02f : height * (0.5f + 0.5f * Mathf.Cos(t * Mathf.PI)) + bump;
                    vertices.Add(new Vector3(x + Mathf.Sin(angle) * reach, y, z + Mathf.Cos(angle) * reach));
                }
            }
            for (int i = 0; i < Segments; i++)
            {
                int next = (i + 1) % Segments;
                triangles.AddRange(new[] { 0, 1 + i, 1 + next });
                for (int r = 0; r < Rings - 1; r++)
                {
                    int inner = 1 + r * Segments, outer = inner + Segments;
                    triangles.AddRange(new[] { inner + i, outer + i, outer + next, inner + i, outer + next, inner + next });
                }
            }
            var mesh = new Mesh { name = "Heap" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, vertices.ConvertAll(v => new Vector2(v.x, v.z + v.y) / 4f));
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            MeshSketch.Spawn("Heap", mesh, new[] { material }).AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        // ---------------------------------------------------------------- machines and huts

        // Site office, 6 x 2.5 x 2.4 m.
        static void Cabin(float x, float z, float yaw) => Assemble("Site Cabin", x, z, yaw, s =>
        {
            foreach (float side in new[] { -2.4f, 2.4f }) s.Box(side, 0, 0, 0.4f, 0.2f, 2.2f, stone);
            s.Box(0, 0.2f, 0, 6f, 2.3f, 2.4f, cabinBlue);
            s.Box(0, 2.5f, 0, 6.2f, 0.1f, 2.6f, roofing);
            for (int i = 0; i < 9; i++) s.Box(-2.8f + i * 0.7f, 2.6f, 0, 0.08f, 0.05f, 2.6f, roofing);
            // Door and windows on both long sides, so it looks right from either.
            foreach (float face in new[] { -1.21f, 1.21f })
            {
                s.Box(-2f, 0.3f, face, 0.95f, 2f, 0.06f, darkRust);
                foreach (float at in new[] { 0f, 1.9f })
                {
                    s.Box(at, 1.1f, face, 1.2f, 0.95f, 0.06f, whitePaint);
                    s.Box(at, 1.18f, face * 1.02f, 1.04f, 0.79f, 0.05f, black);
                    for (int i = 0; i < 4; i++) s.Box(at - 0.39f + i * 0.26f, 1.18f, face * 1.05f, 0.03f, 0.79f, 0.03f, steel);
                }
            }
            s.Box(-2f, 0, 1.6f, 1.1f, 0.16f, 0.6f, timber);
        });

        static void Toilet(float x, float z) => Assemble("Site Toilet", x, z, 180f, s =>
        {
            s.Box(0, 0, 0, 1.2f, 2.2f, 1.2f, cabinBlue);
            s.Box(0, 2.2f, 0, 1.3f, 0.14f, 1.3f, whitePaint);
            s.Box(0, 0.12f, 0.61f, 0.9f, 1.95f, 0.05f, whitePaint);
            s.Box(0.32f, 1f, 0.65f, 0.08f, 0.2f, 0.05f, black);
        });

        static void Mixer(float x, float z, float yaw) => Assemble("Cement Mixer", x, z, yaw, s =>
        {
            foreach (float side in new[] { -0.45f, 0.45f })
            {
                Beam(s, new Vector3(side, 0, -0.5f), new Vector3(side, 0.95f, 0), 0.09f, steel);
                Beam(s, new Vector3(side, 0, 0.5f), new Vector3(side, 0.95f, 0), 0.09f, steel);
            }
            s.Box(0, 0.9f, 0, 1f, 0.08f, 0.08f, steel);
            // Drum tilted towards the front, made of eight-sided bands.
            var tilt = Quaternion.Euler(50f, 0, 0);
            float[] radii = { 0.3f, 0.46f, 0.46f, 0.34f };
            for (int band = 0; band < radii.Length; band++)
                for (int i = 0; i < 8; i++)
                {
                    var turn = tilt * Quaternion.Euler(0, i * 45f, 0);
                    s.Box(new Vector3(0, 1.05f, 0) + turn * new Vector3(0, -0.4f + band * 0.27f, radii[band]),
                        new Vector3(radii[band] * 0.85f, 0.28f, 0.05f), yellowSteel, turn);
                }
            s.Box(new Vector3(0, 1.05f, 0) + tilt * new Vector3(0, -0.5f, 0), new Vector3(0.5f, 0.06f, 0.5f), yellowSteel, tilt);
        });

        // Tracked excavator, 2.6 x 3 x 3.4 m plus an arm reaching 4.4 m to the front.
        static void Excavator(float x, float z, float yaw) => Assemble("Excavator", x, z, yaw, s =>
        {
            foreach (float side in new[] { -1.05f, 1.05f })
            {
                s.Box(side, 0.12f, 0, 0.5f, 0.62f, 3.4f, black);
                s.Box(side, 0f, 0, 0.5f, 0.86f, 2.7f, black);
                for (int i = 0; i < 9; i++) s.Box(side, 0.84f, -1.2f + i * 0.3f, 0.54f, 0.05f, 0.14f, steel);
                for (int i = 0; i < 4; i++) s.Box(side * 1.24f, 0.22f, -1.05f + i * 0.7f, 0.06f, 0.4f, 0.4f, steel);
            }
            s.Box(0, 0.4f, 0, 1.7f, 0.5f, 1.8f, steel);
            s.Box(0, 0.9f, -0.1f, 1.2f, 0.2f, 1.2f, steel);
            // House: engine cover, counterweight, cab on the left.
            s.Box(0, 1.1f, -0.45f, 2.5f, 0.3f, 3f, yellowSteel);
            s.Box(0.25f, 1.4f, -0.8f, 2f, 0.75f, 1.9f, yellowSteel);
            s.Box(0, 1.15f, -1.95f, 2.5f, 1f, 0.45f, steel);
            for (int i = 0; i < 5; i++) s.Box(0.25f, 2.15f, -1.4f + i * 0.28f, 1.3f, 0.04f, 0.12f, steel);
            s.Box(0.85f, 2.1f, -1.3f, 0.14f, 0.5f, 0.14f, black);
            s.Box(-0.75f, 1.4f, 0.35f, 1f, 0.6f, 1.4f, yellowSteel);
            s.Box(-0.75f, 2f, 0.35f, 0.92f, 0.8f, 1.32f, black);
            s.Box(-0.75f, 2.8f, 0.35f, 1.06f, 0.12f, 1.46f, yellowSteel);
            foreach (float a in new[] { -1.21f, -0.29f })
            foreach (float b in new[] { -0.31f, 1.01f }) s.Box(a, 1.95f, b, 0.09f, 0.9f, 0.09f, yellowSteel);
            // Boom, stick and bucket resting on the ground.
            Vector3 foot = new Vector3(0.35f, 1.5f, 0.7f), knee = new Vector3(0.35f, 3.3f, 1.8f), elbow = new Vector3(0.35f, 3.1f, 3.4f),
                wrist = new Vector3(0.35f, 0.95f, 4.1f);
            Beam(s, foot, knee, 0.42f, yellowSteel);
            Beam(s, knee, elbow, 0.38f, yellowSteel);
            Beam(s, elbow + Vector3.up * 0.3f, wrist, 0.32f, yellowSteel);
            Beam(s, new Vector3(0.35f, 1.45f, 1.3f), new Vector3(0.35f, 3f, 2.5f), 0.14f, steel);
            Beam(s, new Vector3(0.35f, 3.5f, 2.2f), elbow + Vector3.up * 0.35f, 0.14f, steel);
            s.Box(new Vector3(0.35f, 0.5f, 3.95f), new Vector3(1.1f, 0.8f, 0.7f), steel, Quaternion.Euler(-14f, 0, 0));
            for (int i = 0; i < 5; i++) s.Box(-0.09f + i * 0.22f, 0f, 3.6f, 0.09f, 0.14f, 0.3f, steel);
        });

        // Tower crane. The jib is above the gameplay camera: only its shadow crosses the arena.
        static void Crane(float x, float z, float jibYaw)
        {
            const float Top = 16f, Half = 0.7f, Section = 1.6f;
            Assemble("Crane Base", x, z, 0f, s =>
            {
                s.Box(0, 0, 0, 3.4f, 0.4f, 3.4f, stone);
                foreach (float a in new[] { -1.15f, 1.15f })
                {
                    s.Box(a, 0.4f, 0, 0.8f, 0.8f, 2.8f, stone);
                    s.Box(a, 1.2f, 0.1f, 0.8f, 0.5f, 2.2f, stone);
                }
            });
            Assemble("Crane Mast", x, z, 0f, s =>
            {
                foreach (float a in new[] { -Half, Half })
                foreach (float b in new[] { -Half, Half }) s.Box(a, 0.4f, b, 0.18f, Top - 0.4f, 0.18f, yellowSteel);
                int sections = Mathf.FloorToInt((Top - 0.4f) / Section);
                for (int i = 0; i < sections; i++)
                {
                    float low = 0.4f + i * Section, high = low + Section, flip = i % 2 == 0 ? 1f : -1f;
                    foreach (float side in new[] { -Half, Half })
                    {
                        Beam(s, new Vector3(-Half * flip, low, side), new Vector3(Half * flip, high, side), 0.09f, yellowSteel);
                        Beam(s, new Vector3(side, low, -Half * flip), new Vector3(side, high, Half * flip), 0.09f, yellowSteel);
                        s.Box(0, high - 0.05f, side, 2f * Half, 0.09f, 0.09f, yellowSteel);
                        s.Box(side, high - 0.05f, 0, 0.09f, 0.09f, 2f * Half, yellowSteel);
                    }
                }
            });
            Assemble("Crane Jib", x, z, jibYaw, s =>
            {
                const float Reach = 24f, Back = -7f;
                foreach (float side in new[] { -0.5f, 0.5f })
                    Beam(s, new Vector3(side, Top, Back), new Vector3(side, Top, Reach), 0.16f, yellowSteel);
                Beam(s, new Vector3(0, Top + 1f, 0), new Vector3(0, Top + 1f, Reach - 1f), 0.14f, yellowSteel);
                for (float at = 0f; at < Reach - 1.4f; at += 1.5f)
                    foreach (float side in new[] { -0.5f, 0.5f })
                    {
                        Beam(s, new Vector3(side, Top, at), new Vector3(0, Top + 1f, at + 0.75f), 0.07f, yellowSteel);
                        Beam(s, new Vector3(0, Top + 1f, at + 0.75f), new Vector3(side, Top, at + 1.5f), 0.07f, yellowSteel);
                    }
                // Tower head with tie rods, cab, counterweights and the hook drawn up.
                s.Box(0, Top, 0, 1.2f, 0.4f, 1.2f, steel);
                s.Box(0, Top + 0.4f, 0, 0.3f, 3.6f, 0.3f, yellowSteel);
                Beam(s, new Vector3(0, Top + 3.9f, 0), new Vector3(0, Top + 1f, 15f), 0.07f, steel);
                Beam(s, new Vector3(0, Top + 3.9f, 0), new Vector3(0, Top + 0.1f, Back + 0.4f), 0.07f, steel);
                s.Box(1f, Top - 1.5f, 0.9f, 1f, 1.6f, 1.2f, whitePaint);
                s.Box(1f, Top - 1f, 1.52f, 0.86f, 0.8f, 0.06f, black);
                s.Box(0, Top - 1.2f, Back + 0.9f, 1.4f, 1.8f, 1.4f, stone);
                s.Box(0, Top - 0.3f, 12f, 0.9f, 0.3f, 0.9f, steel);
                s.Box(0, Top - 2.6f, 12f, 0.05f, 2.4f, 0.05f, black);
                s.Box(0, Top - 3f, 12f, 0.35f, 0.5f, 0.2f, redSteel);
            });
        }
    }
}
