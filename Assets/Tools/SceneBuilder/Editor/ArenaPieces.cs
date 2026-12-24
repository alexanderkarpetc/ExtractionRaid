using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEngine;
using static SceneBuilder.Editor.SceneKit;

namespace SceneBuilder.Editor
{
    // Brickwork, canal and machinery the project has no prefabs for. Fronts face +Z at yaw 0.
    internal static partial class ArenaBuilder
    {
        // Height of one brick course in the wall texture at its 4 m tiling; broken edges step by it.
        const float Course = 0.235f;
        // Metres per texture tile on grass and roads.
        const float GroundTile = 6f;

        internal static void CreateArenaMaterials()
        {
            const string source = Materials + "Props/Floor/M_Floor_Bunker.mat";
            brick = Textured("Arena_Brick", "Assets/Resources/Environment/Textures/WallBrick02.tga", new Color(0.84f, 0.76f, 0.72f), Vector2.one);
            mossyBrick = Textured("Arena_BrickMossy", "Assets/Resources/Environment/Textures/WallBrick01.tga", new Color(0.8f, 0.74f, 0.7f), Vector2.one);
            grass = Textured("Arena_Grass", "Assets/Resources/Environment/FullOpaqueGrass/Textures/T_Grass_Color.png",
                new Color(0.62f, 0.64f, 0.5f), Vector2.one);
            stone = SurfaceMaterial("Arena_Stone", source, "T_Floor_01", new Color(0.8f, 0.78f, 0.74f), -0.2f);
            timber = SurfaceMaterial("Arena_Timber", source, "T_Wall_Floor12", new Color(0.62f, 0.44f, 0.31f), 0f);
            steel = Lit("Arena_Steel", new Color(0.3f, 0.31f, 0.33f), 0f, 0.3f);
            rust = Lit("Arena_Rust", new Color(0.46f, 0.21f, 0.12f), 0f, 0.15f);
            darkRust = Lit("Arena_DarkRust", new Color(0.26f, 0.34f, 0.35f), 0f, 0.2f);
            roofing = Lit("Arena_Roofing", new Color(0.4f, 0.36f, 0.33f), 0f, 0.2f);
            bluePaint = Lit("Arena_BluePaint", new Color(0.12f, 0.32f, 0.7f, 0.82f), 0f, 0.2f, default, true);
            redPaint = Lit("Arena_RedPaint", new Color(0.66f, 0.12f, 0.1f, 0.82f), 0f, 0.2f, default, true);
            whitePaint = Lit("Arena_WhitePaint", new Color(0.8f, 0.79f, 0.74f), 0f, 0.2f);
            worn = Lit("Arena_WornPaint", new Color(0.36f, 0.35f, 0.37f), 0f, 0.1f);
            dirt = Lit("Arena_Dirt", new Color(0.3f, 0.2f, 0.12f, 0.36f), 0f, 0.05f, default, true);
            water = Lit("Arena_Water", new Color(0.07f, 0.11f, 0.09f), 0f, 0.92f);
            blueSteel = Lit("Arena_BlueSteel", new Color(0.14f, 0.32f, 0.62f), 0f, 0.35f);
            redSteel = Lit("Arena_RedSteel", new Color(0.6f, 0.12f, 0.09f), 0f, 0.35f);
            yellowSteel = Lit("Arena_YellowSteel", new Color(0.72f, 0.48f, 0.12f), 0f, 0.35f);
        }

        static Material Textured(string name, string texture, Color tint, Vector2 scale)
        {
            var material = Lit(name, tint, 0f, 0.08f);
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texture));
            material.SetTextureScale("_BaseMap", scale);
            return material;
        }

        // ---------------------------------------------------------------- brickwork

        // Straight wall being built: distances run from its first point.
        static Vector3 wallStart, wallAlong;
        static MeshSketch wall;

        static void BeginWall(float x0, float z0, float x1, float z1, out float length)
        {
            wallStart = new Vector3(x0, 0, z0);
            var line = new Vector3(x1, 0, z1) - wallStart;
            length = line.magnitude;
            wallAlong = line / length;
            wall = new MeshSketch();
        }

        static Vector3 OnWall(float distance) => wallStart + wallAlong * distance;

        // Brick courses keep one 4 m tiling along the whole wall.
        static void Masonry(float from, float to, float bottom, float top, float half, Material face, Material cap)
        {
            if (to - from < 0.01f || top - bottom < 0.01f) return;
            var side = new Vector3(-wallAlong.z, 0, wallAlong.x);
            Vector3 low = OnWall(from) + Vector3.up * bottom, length = wallAlong * (to - from), height = Vector3.up * (top - bottom);
            Vector2 uv = new Vector2(from, bottom) / 4f, uvLength = new Vector2((to - from) / 4f, 0), uvHeight = new Vector2(0, (top - bottom) / 4f),
                uvSide = new Vector2(half / 2f, 0);
            wall.Face(low + side * half, length, height, side, face, uv, uvLength, uvHeight);
            wall.Face(low - side * half, length, height, -side, face, uv, uvLength, uvHeight);
            wall.Face(low - side * half + height, length, side * (2f * half), Vector3.up, cap, uv, uvLength, new Vector2(0, half / 2f));
            wall.Face(low - side * half, side * (2f * half), height, -wallAlong, face, uv, uvSide, uvHeight);
            wall.Face(low - side * half + length, side * (2f * half), height, wallAlong, face, uv, uvSide, uvHeight);
            if (bottom > 0.01f) wall.Face(low - side * half, length, side * (2f * half), Vector3.down, cap, uv, uvLength, new Vector2(0, half / 2f));
        }

        static void Post(float at, float bottom, float height, float width, float depth, Material material) =>
            wall.Box(OnWall(at) + Vector3.up * (bottom + height / 2f), new Vector3(width, height, depth), material, AlongWall);

        // Local X runs along the wall.
        static Quaternion AlongWall => Quaternion.LookRotation(new Vector3(-wallAlong.z, 0, wallAlong.x), Vector3.up);

        static List<(string kind, float from, float to)> ParseGaps(string gaps)
        {
            var list = new List<(string, float, float)>();
            foreach (string gap in gaps.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] parts = gap.Trim().Split(' ');
                list.Add((parts[0], float.Parse(parts[1], CultureInfo.InvariantCulture), float.Parse(parts[2], CultureInfo.InvariantCulture)));
            }
            return list;
        }

        // Ruined brick wall. Gaps are "kind from to" in metres from the first point: door (framed passage),
        // window (sill and lintel, can be shot through) or breach (collapsed passage with rubble beside it).
        // decay 0 leaves the crest straight, 1 makes it a ruin.
        internal static void Wall(float x0, float z0, float x1, float z1, float height, string gaps, float decay = 1f)
        {
            const float Half = 0.17f;
            BeginWall(x0, z0, x1, z1, out float length);
            var list = ParseGaps(gaps);
            float phase = random.Next(100), at = -Half;
            for (int i = 0; i <= list.Count; i++)
            {
                float end = i < list.Count ? list[i].from : length + Half;
                bool brokenStart = i > 0 && list[i - 1].kind == "breach", brokenEnd = i < list.Count && list[i].kind == "breach";
                int columns = Mathf.Max(1, Mathf.RoundToInt((end - at) / 0.42f));
                for (int c = 0; c < columns; c++)
                {
                    float from = Mathf.Lerp(at, end, c / (float)columns), to = Mathf.Lerp(at, end, (c + 1f) / columns);
                    // Slow waves leave most of the crest whole and eat a few courses here and there.
                    float wave = Mathf.Sin(from * 0.9f + phase) + 0.6f * Mathf.Sin(from * 2.3f + phase * 1.7f);
                    float top = height - Course * Mathf.Max(0, Mathf.RoundToInt(wave * 2f * decay));
                    if (brokenStart) top = Mathf.Min(top, Course * (3 + c * 2 + c % 2));
                    if (brokenEnd) top = Mathf.Min(top, Course * (2 + (columns - 1 - c) * 2 + c % 2));
                    Masonry(from, to, 0f, top, Half, brick, brick);
                }
                if (i == list.Count) break;
                var gap = list[i];
                at = gap.to;
                if (gap.kind == "door")
                    foreach (float side in new[] { gap.from, gap.to }) Post(side, 0f, 2.3f, 0.24f, 0.46f, stone);
                if (gap.kind == "window") WallWindow(gap.from, gap.to, height, Half);
                if (gap.kind == "breach") Rubble(OnWall(gap.to + 0.5f), OnWall(gap.from - 0.3f));
            }
            wall.ToObject("Brick Wall", true);
        }

        static void WallWindow(float from, float to, float height, float half)
        {
            Masonry(from, to, 0f, 0.95f, half, brick, brick);
            Masonry(from, to, 2.1f, height, half, brick, brick);
            float middle = (from + to) / 2f, width = to - from;
            Post(middle, 0.93f, 0.08f, width + 0.2f, 0.5f, stone);
            Post(middle, 2.04f, 0.12f, width + 0.2f, 0.42f, stone);
            int bars = Mathf.Max(2, Mathf.RoundToInt(width / 0.7f));
            for (int i = 0; i <= bars; i++) Post(Mathf.Lerp(from + 0.03f, to - 0.03f, i / (float)bars), 1f, 1.05f, 0.05f, 0.07f, steel);
            Post(middle, 1.55f, 0.05f, width, 0.07f, steel);
        }

        // Loose bricks on both sides of a breach; the passage itself stays clear.
        // Leftover corner of a demolished building: concrete columns at the ends, an optional short return leg at the
        // far end (positive to the left of the wall's direction) and fallen brick.
        static void Ruin(float x0, float z0, float x1, float z1, float leg)
        {
            Wall(x0, z0, x1, z1, 2.4f, "");
            var along = new Vector3(x1 - x0, 0, z1 - z0).normalized;
            var left = new Vector3(-along.z, 0, along.x);
            var end = new Vector3(x1, 0, z1);
            var tip = end + left * leg;
            if (leg != 0f) Wall(x1, z1, tip.x, tip.z, 2.4f, "");
            var sketch = new MeshSketch();
            sketch.Box(x0, 0, z0, 0.46f, 2.6f, 0.46f, stone);
            sketch.Box(x1, 0, z1, 0.46f, 2.6f, 0.46f, stone);
            if (leg != 0f) sketch.Box(tip.x, 0, tip.z, 0.46f, 1.9f, 0.46f, stone);
            for (int i = 0; i < 12; i++)
            {
                var spot = Vector3.Lerp(new Vector3(x0, 0, z0), end, 0.55f + 0.45f * (float)random.NextDouble())
                    + left * ((leg < 0f ? -1f : 1f) * (0.35f + 0.7f * (float)random.NextDouble()));
                sketch.Box(spot + Vector3.up * 0.07f, new Vector3(0.3f, 0.14f, 0.17f), brick,
                    Quaternion.Euler(random.Next(24) - 12, random.Next(360), random.Next(24) - 12));
            }
            sketch.ToObject("Ruin", true);
        }

        static void Rubble(Vector3 first, Vector3 second)
        {
            var side = new Vector3(-wallAlong.z, 0, wallAlong.x);
            foreach (var spot in new[] { first + side * 0.5f, second - side * 0.5f })
                for (int i = 0; i < 9; i++)
                {
                    var offset = new Vector3((float)random.NextDouble() - 0.5f, 0, (float)random.NextDouble() - 0.5f) * 1.1f;
                    wall.Box(spot + offset + Vector3.up * (0.07f + 0.05f * (i % 3)), new Vector3(0.3f, 0.14f, 0.17f), brick,
                        Quaternion.Euler(random.Next(30) - 15, random.Next(360), random.Next(30) - 15));
                }
        }

        // Outer fence with capped piers. The only gap kind is a closed gate.
        static void Fence(float x0, float z0, float x1, float z1, string gates)
        {
            const float Half = 0.22f, Height = 2.6f;
            BeginWall(x0, z0, x1, z1, out float length);
            float at = 0f;
            var list = ParseGaps(gates);
            for (int i = 0; i <= list.Count; i++)
            {
                float end = i < list.Count ? list[i].from : length;
                Masonry(at, end, 0f, Height, Half, mossyBrick, stone);
                Post((at + end) / 2f, Height, 0.14f, end - at, 0.6f, stone);
                Post((at + end) / 2f, 0f, 0.3f, end - at, 0.54f, stone);
                int spans = Mathf.Max(1, Mathf.RoundToInt((end - at) / 6f));
                for (int p = 0; p <= spans; p++)
                {
                    float pier = Mathf.Lerp(at, end, p / (float)spans);
                    Masonry(pier - 0.42f, pier + 0.42f, 0f, Height + 0.3f, 0.42f, mossyBrick, stone);
                    Post(pier, Height + 0.3f, 0.24f, 1.08f, 1.08f, stone);
                }
                if (i == list.Count) break;
                Gate(list[i].from + 0.45f, list[i].to - 0.45f);
                at = list[i].to;
            }
            wall.ToObject("Fence", true);
        }

        static void Gate(float from, float to)
        {
            float middle = (from + to) / 2f, leaf = (to - from) / 2f - 0.06f;
            foreach (float side in new[] { -1f, 1f })
            {
                float center = middle + side * (leaf / 2f + 0.04f);
                Post(center, 0.12f, 1.5f, leaf, 0.07f, darkRust);
                foreach (float y in new[] { 0.1f, 0.85f, 1.6f, 2.45f }) Post(center, y, 0.1f, leaf, 0.14f, steel);
                foreach (float edge in new[] { -0.5f, 0.5f }) Post(center + edge * (leaf - 0.1f), 0.1f, 2.45f, 0.1f, 0.14f, steel);
                for (float u = -leaf / 2f + 0.25f; u < leaf / 2f - 0.1f; u += 0.25f) Post(center + u, 1.65f, 0.95f, 0.05f, 0.05f, steel);
            }
            Post(middle, 1.1f, 0.14f, 0.8f, 0.2f, rust);
        }

        static void Banner(float x, float z, float yaw, Material cloth)
        {
            var sketch = new MeshSketch();
            var rotation = Quaternion.Euler(0, yaw, 0);
            void Part(float u, float y, float n, float width, float height, float depth, Material material) =>
                sketch.Box(new Vector3(x, y, z) + rotation * new Vector3(u, 0, n), new Vector3(width, height, depth), material, rotation);
            Part(0, 1.35f, 0.04f, 1.5f, 1.5f, 0.05f, cloth);
            Part(0, 2.12f, 0.05f, 1.7f, 0.07f, 0.09f, steel);
            Part(0, 1.75f, 0.06f, 1.5f, 0.12f, 0.05f, whitePaint);
            Part(0, 1.05f, 0.06f, 1.5f, 0.12f, 0.05f, whitePaint);
            sketch.ToObject("Team Banner");
        }

        // ---------------------------------------------------------------- canal

        static void Coping(float x0, float z0, float x1, float z1)
        {
            bool alongX = z0 == z1;
            float length = Mathf.Abs(alongX ? x1 - x0 : z1 - z0) + 0.5f;
            var sketch = new MeshSketch();
            sketch.Box((x0 + x1) / 2f, -1.5f, (z0 + z1) / 2f, alongX ? length : 0.5f, 1.66f, alongX ? 0.5f : length, stone);
            sketch.ToObject("Canal Edge", true);
        }

        static void Railing(float x0, float z0, float x1, float z1)
        {
            BeginWall(x0, z0, x1, z1, out float length);
            int spans = Mathf.Max(1, Mathf.RoundToInt(length / 1.6f));
            for (int i = 0; i <= spans; i++) Post(length * i / spans, 0.16f, 0.82f, 0.07f, 0.07f, steel);
            foreach (float y in new[] { 0.55f, 0.94f }) Post(length / 2f, y, 0.06f, length, 0.06f, yellowSteel);
            wall.ToObject("Railing");
        }

        // Keeps characters out of the water but lets shots pass over it.
        static void CanalBlocker(float x, float z, float width, float depth)
        {
            var go = new GameObject("Canal Blocker");
            go.transform.SetParent(group);
            go.transform.position = new Vector3(x, -0.3f, z);
            go.AddComponent<BoxCollider>().size = new Vector3(width, 1.8f, depth);
        }

        // Sluice gate over the water, tall enough to close the view along the canal. Spans X at yaw 0.
        static void Sluice(float x, float z, float yaw) => Assemble("Sluice", x, z, yaw, s =>
        {
            foreach (float side in new[] { -1.6f, 1.6f }) s.Box(side, -1.5f, 0, 0.7f, 4f, 1.4f, stone);
            s.Box(0, -0.6f, 0, 2.6f, 2.6f, 0.2f, darkRust);
            for (int i = 0; i < 4; i++) s.Box(-0.96f + i * 0.64f, -0.6f, 0, 0.14f, 2.6f, 0.34f, rust);
            s.Box(0, 2.1f, 0, 4.2f, 0.4f, 1.2f, stone);
            s.Box(0, 2.5f, 0, 0.5f, 0.3f, 0.4f, yellowSteel);
        });

        // Flat footbridge, 3 m wide; crosses along X at yaw 0.
        static void Bridge(float x, float z, float yaw)
        {
            var sketch = new MeshSketch();
            for (int i = 0; i < 15; i++)
                sketch.Box(new Vector3(-2.24f + i * 0.32f, 0.18f, 0), new Vector3(0.29f, 0.07f, 2.9f + 0.1f * (i % 2)), timber, Quaternion.identity);
            foreach (float side in new[] { -1f, 1f })
            {
                sketch.Box(0, -0.05f, side * 1.3f, 4.6f, 0.2f, 0.16f, steel);
                for (int i = 0; i < 4; i++) sketch.Box(-2.1f + i * 1.4f, 0.2f, side * 1.5f, 0.08f, 0.82f, 0.08f, steel);
                foreach (float y in new[] { 0.58f, 0.98f }) sketch.Box(0, y, side * 1.5f, 4.4f, 0.06f, 0.06f, yellowSteel);
                // Short ramps onto the deck.
                sketch.Box(new Vector3(side * 2.7f, 0.1f, 0), new Vector3(0.8f, 0.06f, 2.8f), steel, Quaternion.Euler(0, 0, -side * 14f));
            }
            var bridge = sketch.ToObject("Bridge", true);
            bridge.transform.SetPositionAndRotation(new Vector3(x, 0, z), Quaternion.Euler(0, yaw, 0));
        }

        // ---------------------------------------------------------------- containers and buildings

        // Weathered neutral colours; only the bases use the bright team ones.
        static void Container(string look, float x, float z, float yaw, float y)
        {
            bool team = look == "Blue" || look == "Red";
            var container = P($"ER_ShippingContainer_{(team ? look : "Gray")}_A", x, z, yaw, 1.1f, y);
            if (!container || team) return;
            var tint = look == "Rust" ? new Color(0.62f, 0.3f, 0.17f) : look == "Ochre" ? new Color(0.78f, 0.56f, 0.26f)
                : look == "Olive" ? new Color(0.44f, 0.51f, 0.36f) : new Color(0.6f, 0.61f, 0.59f);
            var material = Asset("Arena_Container" + look,
                () => new Material(AssetDatabase.LoadAssetAtPath<Material>(Materials + "SeaContainer/SeaContainerAtlasGray.mat")));
            material.SetColor("_Color2", tint);
            EditorUtility.SetDirty(material);
            foreach (var renderer in container.GetComponentsInChildren<MeshRenderer>()) renderer.sharedMaterial = material;
        }

        // Both ends open and the roof cut away, so fights inside stay visible. Runs along X at yaw 0.
        static void OpenContainer(float x, float z, float yaw, Material paint)
        {
            const float Length = 6f, Half = 1.3f, Height = 2.5f;
            var sketch = new MeshSketch();
            sketch.Box(0, 0, 0, Length, 0.06f, Half * 2f, timber);
            foreach (float side in new[] { -1f, 1f })
            {
                sketch.Box(0, 0.06f, side * Half, Length, Height - 0.2f, 0.06f, paint);
                for (float u = -Length / 2f + 0.3f; u < Length / 2f - 0.1f; u += 0.36f)
                    foreach (float face in new[] { -0.05f, 0.05f }) sketch.Box(u, 0.14f, side * Half + face, 0.18f, Height - 0.36f, 0.06f, paint);
                foreach (float y in new[] { 0f, Height - 0.14f }) sketch.Box(0, y, side * Half, Length, 0.14f, 0.18f, steel);
                foreach (float end in new[] { -1f, 1f })
                {
                    sketch.Box(end * Length / 2f, 0, side * Half, 0.18f, Height, 0.2f, steel);
                    // Door leaf folded back along the side.
                    sketch.Box(new Vector3(end * (Length / 2f + 0.5f), Height / 2f, side * (Half + 0.3f)), new Vector3(1.2f, Height - 0.3f, 0.07f),
                        paint, Quaternion.Euler(0, -end * side * 28f, 0));
                }
            }
            foreach (float u in new[] { -Length / 2f, Length / 2f }) sketch.Box(u, Height - 0.12f, 0, 0.16f, 0.14f, Half * 2f, steel);
            var container = sketch.ToObject("Open Container", true);
            container.transform.SetPositionAndRotation(new Vector3(x, 0, z), Quaternion.Euler(0, yaw, 0));
        }

        // Lean-to with its open front at +Z turned by yaw + 180, so yaw 0 opens to the south.
        static void Shed(float x, float z, float width, float depth, float yaw)
        {
            var sketch = new MeshSketch();
            var tilt = Quaternion.Euler(-5f, 0, 0);
            int bays = Mathf.RoundToInt(width / 4.5f);
            for (int i = 0; i <= bays; i++)
            {
                float u = Mathf.Lerp(-width / 2f + 0.15f, width / 2f - 0.15f, i / (float)bays);
                sketch.Box(u, 0, depth / 2f - 0.2f, 0.22f, 2.7f, 0.22f, timber);
                sketch.Box(u, 2.7f, 0, 0.16f, 0.2f, depth, timber);
            }
            sketch.Box(0, 2.6f, depth / 2f - 0.2f, width, 0.22f, 0.16f, timber);
            for (float u = -width / 2f + 0.3f; u < width / 2f; u += 0.6f)
            {
                // A few sheets are rusty, a few are gone.
                double roll = random.NextDouble();
                if (roll < 0.08) continue;
                sketch.Box(new Vector3(u, 3.02f, 0.1f), new Vector3(0.58f, 0.05f, depth + 0.5f), roll < 0.35 ? rust : roofing, tilt);
                sketch.Box(new Vector3(u - 0.26f, 3.06f, 0.1f), new Vector3(0.1f, 0.07f, depth + 0.5f), roll < 0.35 ? rust : roofing, tilt);
            }
            var shed = sketch.ToObject("Shed");
            shed.transform.SetPositionAndRotation(new Vector3(x, 0, z), Quaternion.Euler(0, yaw + 180f, 0));
        }

        // Backdrop building outside the fence.
        internal static void Warehouse(float x, float z, float width, float depth, float height)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                Facade(x - width / 2f, z + side * depth / 2f, x + width / 2f, z + side * depth / 2f, height);
                Facade(x + side * width / 2f, z - depth / 2f, x + side * width / 2f, z + depth / 2f, height);
            }
            Box("Roof", x, height - 0.5f, z, width - 0.2f, 0.2f, depth - 0.2f, roofing);
            for (int i = 0; i < 3; i++) Box("Roof Vent", x + (i - 1) * width * 0.28f, height - 0.3f, z + (i - 1) * depth * 0.16f, 1.4f, 1f, 1.2f, steel);
        }

        static void Facade(float x0, float z0, float x1, float z1, float height)
        {
            BeginWall(x0, z0, x1, z1, out float length);
            Masonry(-0.2f, length + 0.2f, 0f, height, 0.2f, brick, stone);
            Post(length / 2f, height, 0.2f, length + 0.7f, 0.7f, stone);
            int bays = Mathf.Max(1, Mathf.RoundToInt(length / 4f));
            for (int i = 0; i < bays; i++)
            {
                float at = length * (i + 0.5f) / bays;
                Post(at, 1.6f, 2.2f, 1.9f, 0.46f, black);
                Post(at, 1.48f, 0.16f, 2.2f, 0.6f, stone);
                Post(at, 3.8f, 0.2f, 2.2f, 0.54f, stone);
                foreach (float bar in new[] { -0.32f, 0.32f }) Post(at + bar, 1.6f, 2.2f, 0.06f, 0.5f, steel);
                Post(at, 2.7f, 0.06f, 1.9f, 0.5f, steel);
            }
            wall.ToObject("Facade");
        }

        internal static void Tree(float x, float z, float scale) => P("ER_TreeMaple0" + (1 + random.Next(6)), x, z, random.Next(360), scale, -0.05f);

        static void WallLight(float x, float z, float yaw)
        {
            Lamp(x, z, yaw);
            var front = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            Point(x + front.x * 0.6f, 2.1f, z + front.z * 0.6f, Amber, 3.5f, 5f);
        }

        internal static void Tyres(float x, float z, int count)
        {
            for (int i = 0; i < count; i++) P("ER_CarTire_Damaged_A", x + 0.05f * (i % 2), z, i * 50f, 0.5f, i * 0.48f);
        }

        // ---------------------------------------------------------------- machinery

        static void Tank(float x, float z, float diameter, float height)
        {
            Cylinder("Tank Base", x, 0f, z, diameter + 0.7f, 0.25f, stone);
            Cylinder("Tank", x, 0.25f, z, diameter, height, darkRust);
            Sphere("Tank Dome", x, height + 0.25f, z, new Vector3(diameter * 0.99f, diameter * 0.24f, diameter * 0.99f), darkRust);
            foreach (float level in new[] { 0.02f, 0.36f, 0.7f, 0.97f }) Cylinder("Tank Hoop", x, 0.25f + height * level, z, diameter + 0.14f, 0.12f, rust);
            Cylinder("Tank Hatch", x, height + 0.2f + diameter * 0.1f, z, diameter * 0.2f, 0.4f, steel);
            // Ladder on the side the camera sees.
            float front = z - diameter / 2f - 0.14f;
            foreach (float side in new[] { -0.24f, 0.24f }) Box("Ladder", x + side, 0.2f, front, 0.06f, height + 0.3f, 0.06f, yellowSteel);
            for (float y = 0.5f; y < height; y += 0.35f) Box("Ladder Rung", x, y, front, 0.48f, 0.05f, 0.05f, yellowSteel);
        }

        // Ground pipeline about waist high: cover that can be fired over.
        static void BigPipe(float x0, float z0, float x1, float z1, float diameter)
        {
            Vector3 from = new Vector3(x0, 0.2f + diameter / 2f, z0), to = new Vector3(x1, 0.2f + diameter / 2f, z1), line = to - from;
            var rotation = Quaternion.FromToRotation(Vector3.up, line.normalized);
            void Piece(string name, float at, float length, float width, Material material)
            {
                var piece = Cylinder(name, 0, 0, 0, width, length, material);
                piece.transform.SetPositionAndRotation(from + line.normalized * at, rotation);
            }
            float total = line.magnitude;
            Piece("Pipe", total / 2f, total, diameter, rust);
            int joints = Mathf.Max(1, Mathf.RoundToInt(total / 2.2f));
            for (int i = 0; i <= joints; i++) Piece("Pipe Flange", total * i / joints, 0.14f, diameter + 0.2f, steel);
            foreach (var end in new[] { from, to }) Sphere("Pipe Elbow", end.x, end.y, end.z, Vector3.one * (diameter + 0.06f), rust);
            for (int i = 0; i < joints; i++)
            {
                var support = from + line * ((i + 0.5f) / joints);
                Box("Pipe Support", support.x, 0f, support.z, 0.5f, 0.32f, 0.5f, stone);
            }
        }

        // Ground the player walks on.
        internal static void Floor(float x0, float z0, float x1, float z1, Material material)
        {
            const float Tile = 6f;
            var sketch = new MeshSketch();
            sketch.Face(new Vector3(x0, 0, z0), Vector3.right * (x1 - x0), Vector3.forward * (z1 - z0), Vector3.up, material,
                new Vector2(x0, z0) / Tile, new Vector2((x1 - x0) / Tile, 0), new Vector2(0, (z1 - z0) / Tile));
            sketch.ToObject("Floor", true);
        }

        // Square bar between two points.
        internal static void Beam(MeshSketch sketch, Vector3 from, Vector3 to, float thickness, Material material)
        {
            var line = to - from;
            sketch.Box((from + to) / 2f, new Vector3(thickness, thickness, line.magnitude), material, Quaternion.LookRotation(line));
        }

        // Invisible box, placed by its centre.
        internal static void Blocker(string name, float x, float y, float z, float width, float height, float depth)
        {
            var go = new GameObject(name);
            go.transform.SetParent(group);
            go.transform.position = new Vector3(x, y, z);
            go.AddComponent<BoxCollider>().size = new Vector3(width, height, depth);
        }

        // Empty object the Boss Test tool finds by name.
        internal static void Marker(string name, float x, float z)
        {
            var go = new GameObject(name);
            go.transform.SetParent(group);
            go.transform.position = new Vector3(x, 0f, z);
        }

        internal static void Assemble(string name, float x, float z, float yaw, Action<MeshSketch> draw)
        {
            var sketch = new MeshSketch();
            draw(sketch);
            sketch.ToObject(name, true).transform.SetPositionAndRotation(new Vector3(x, 0, z), Quaternion.Euler(0, yaw, 0));
        }

        // 2.8 x 1.4 x 0.9 m.
        static void Lathe(float x, float z, float yaw) => Assemble("Lathe", x, z, yaw, s =>
        {
            foreach (float end in new[] { -1f, 1f }) s.Box(end, 0, 0, 0.7f, 0.7f, 0.8f, darkRust);
            s.Box(0, 0.7f, 0, 2.8f, 0.2f, 0.85f, steel);
            s.Box(-1f, 0.9f, 0, 0.8f, 0.6f, 0.75f, darkRust);
            s.Box(-0.5f, 1.02f, 0, 0.22f, 0.34f, 0.34f, steel);
            s.Box(0.2f, 1.14f, 0, 1.3f, 0.1f, 0.1f, stone);
            s.Box(1.05f, 0.9f, 0, 0.4f, 0.4f, 0.4f, darkRust);
            s.Box(0.2f, 0.9f, 0.1f, 0.4f, 0.16f, 0.7f, yellowSteel);
            s.Box(-1f, 1.5f, 0.1f, 0.3f, 0.06f, 0.3f, redSteel);
        });

        // 1.5 x 2.3 x 1.3 m.
        static void Press(float x, float z, float yaw) => Assemble("Press", x, z, yaw, s =>
        {
            s.Box(0, 0, 0, 1.5f, 0.75f, 1.3f, darkRust);
            foreach (float side in new[] { -0.62f, 0.62f }) s.Box(side, 0.75f, -0.1f, 0.26f, 1f, 0.8f, darkRust);
            s.Box(0, 1.7f, 0, 1.5f, 0.6f, 1.1f, darkRust);
            s.Box(0, 1.2f, 0, 0.7f, 0.5f, 0.6f, steel);
            s.Box(0, 0.75f, 0, 0.9f, 0.12f, 0.9f, steel);
            s.Box(0, 1.85f, 0.56f, 1.1f, 0.2f, 0.04f, hazard);
        });

        // 4 x 0.9 x 0.9 m.
        static void Conveyor(float x, float z, float yaw) => Assemble("Conveyor", x, z, yaw, s =>
        {
            foreach (float end in new[] { -1.7f, 0f, 1.7f })
            foreach (float side in new[] { -0.36f, 0.36f }) s.Box(end, 0, side, 0.1f, 0.72f, 0.1f, steel);
            foreach (float side in new[] { -0.42f, 0.42f }) s.Box(0, 0.68f, side, 4f, 0.2f, 0.07f, yellowSteel);
            s.Box(0, 0.76f, 0, 3.9f, 0.07f, 0.76f, black);
            for (int i = 0; i < 3; i++) s.Box(-1.2f + i * 1.1f, 0.83f, 0.05f * i, 0.5f, 0.3f, 0.4f, i == 1 ? rust : timber);
        });

        static void Boiler(float x, float z)
        {
            Box("Boiler Base", x, 0f, z, 2.6f, 0.4f, 1.8f, stone);
            Cylinder("Boiler", x - 0.4f, 0.4f, z, 1.5f, 1.9f, rust);
            Cylinder("Boiler Hoop", x - 0.4f, 0.8f, z, 1.6f, 0.1f, steel);
            Cylinder("Boiler Hoop", x - 0.4f, 1.8f, z, 1.6f, 0.1f, steel);
            Sphere("Boiler Dome", x - 0.4f, 2.3f, z, new Vector3(1.48f, 0.6f, 1.48f), rust);
            Box("Firebox", x - 0.4f, 0.5f, z - 0.75f, 0.6f, 0.5f, 0.2f, black);
            Box("Ember", x - 0.4f, 0.58f, z - 0.86f, 0.4f, 0.2f, 0.02f, ledAmber);
            Cylinder("Expansion Tank", x + 0.9f, 0.4f, z + 0.2f, 0.7f, 1.2f, darkRust);
        }

        // 2.2 x 1.4 x 1.3 m: motor, coupling and volute on a plinth.
        static void Pump(float x, float z, float yaw)
        {
            Assemble("Pump Plinth", x, z, yaw, s =>
            {
                s.Box(0, 0, 0, 2.2f, 0.3f, 1.3f, stone);
                s.Box(-0.55f, 0.3f, 0, 1f, 0.16f, 0.8f, steel);
                s.Box(0.6f, 0.3f, 0, 0.7f, 0.3f, 0.6f, steel);
                s.Box(-0.55f, 1.1f, 0, 0.36f, 0.2f, 0.3f, yellowSteel);
            });
            var turn = Quaternion.Euler(0, yaw, 0);
            void Part(string name, float u, float y, float diameter, float length, Quaternion axis, Material material)
            {
                var part = Cylinder(name, 0, 0, 0, diameter, length, material);
                part.transform.SetPositionAndRotation(new Vector3(x, y, z) + turn * new Vector3(u, 0, 0), turn * axis);
            }
            var sideways = Quaternion.Euler(0, 0, 90f);
            Part("Motor", -0.55f, 0.8f, 0.7f, 1f, sideways, blueSteel);
            for (int i = 0; i < 4; i++) Part("Motor Rib", -0.95f + i * 0.26f, 0.8f, 0.78f, 0.06f, sideways, blueSteel);
            Part("Coupling", 0.12f, 0.8f, 0.24f, 0.5f, sideways, steel);
            Part("Volute", 0.6f, 0.85f, 1f, 0.46f, sideways, darkRust);
            Part("Outlet", 0.6f, 1.3f, 0.36f, 0.6f, Quaternion.identity, rust);
            Part("Outlet Flange", 0.6f, 1.6f, 0.52f, 0.08f, Quaternion.identity, steel);
        }

        // ---------------------------------------------------------------- ground paint

        static void Capture(string letter, float x, float z)
        {
            // Dark disc so the letter reads on any floor.
            var disc = new List<Vector2>();
            for (int i = 0; i < 40; i++) disc.Add(new Vector2(Mathf.Sin(i * Mathf.PI / 20f), Mathf.Cos(i * Mathf.PI / 20f)) * 2.65f);
            Blob("Capture Disc", x, z, 0.012f, disc, worn);
            Ring("Capture Ring", x, z, 2.7f, 0.2f, whitePaint);
            Ring("Capture Ring", x, z, 2.3f, 0.07f, yellowSteel);
            Label(letter, x, z, 26f, 0.85f);
        }

        // Faded paint: a rectangle with a ragged edge and worn spots.
        static void PaintArea(float x, float z, float width, float depth, Material paint)
        {
            var rim = new List<Vector2>();
            void Side(Vector2 from, Vector2 to)
            {
                int steps = Mathf.RoundToInt(Vector2.Distance(from, to) / 0.45f);
                for (int i = 0; i < steps; i++)
                    rim.Add(Vector2.Lerp(from, to, i / (float)steps) + new Vector2((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f) * 0.5f);
            }
            Vector2 a = new Vector2(-width, -depth) / 2f, b = new Vector2(-width, depth) / 2f, c = -a, d = -b;
            Side(a, b); Side(b, c); Side(c, d); Side(d, a);
            Blob("Team Paint", x, z, 0.012f, rim, paint);
            for (int i = 0; i < 14; i++)
                Patch(x + ((float)random.NextDouble() - 0.5f) * width * 0.9f, z + ((float)random.NextDouble() - 0.5f) * depth * 0.9f,
                    0.25f + 0.6f * (float)random.NextDouble(), worn, 0.014f);
        }

        // Irregular flat spot.
        internal static void Patch(float x, float z, float radius, Material material, float y)
        {
            const int Segments = 32;
            float a = random.Next(360), b = random.Next(360), c = random.Next(360), squash = 0.6f + 0.4f * (float)random.NextDouble();
            var rim = new List<Vector2>();
            for (int i = 0; i < Segments; i++)
            {
                float angle = i * Mathf.PI * 2f / Segments;
                float edge = radius * (0.76f + 0.18f * Mathf.Sin(angle * 2f + a) + 0.12f * Mathf.Sin(angle * 5f + b) + 0.08f * Mathf.Sin(angle * 9f + c));
                rim.Add(new Vector2(Mathf.Sin(angle) * edge, Mathf.Cos(angle) * edge * squash));
            }
            Blob("Ground Patch", x, z, y, rim, material);
        }

        internal static void Ground(float x0, float z0, float x1, float z1, float y, Material material)
        {
            var sketch = new MeshSketch();
            sketch.Face(new Vector3(x0, y, z0), Vector3.right * (x1 - x0), Vector3.forward * (z1 - z0), Vector3.up, material,
                new Vector2(x0, z0) / GroundTile, new Vector2((x1 - x0) / GroundTile, 0), new Vector2(0, (z1 - z0) / GroundTile));
            sketch.ToObject("Ground");
        }

        // Fan around the centre; the rim runs clockwise seen from above.
        static void Blob(string name, float x, float z, float y, List<Vector2> rim, Material material)
        {
            var vertices = new List<Vector3> { new Vector3(x, y, z) };
            var triangles = new List<int>();
            for (int i = 0; i < rim.Count; i++)
            {
                vertices.Add(new Vector3(x + rim[i].x, y, z + rim[i].y));
                triangles.AddRange(new[] { 0, i + 1, (i + 1) % rim.Count + 1 });
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, vertices.ConvertAll(v => new Vector2(v.x, v.z) / GroundTile));
            mesh.SetTriangles(triangles, 0);
            mesh.SetNormals(vertices.ConvertAll(_ => Vector3.up));
            mesh.RecalculateBounds();
            MeshSketch.Spawn(name, mesh, new[] { material }).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
