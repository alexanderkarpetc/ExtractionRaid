using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static SceneBuilder.Editor.ArenaBuilder;
using static SceneBuilder.Editor.SceneKit;

namespace SceneBuilder.Editor
{
    // Environment-only boss arena: a pile-up on a highway bend with a small filling station beside it.
    // Unlike the walled yards this is a 78 m curved strip: four lanes of dead cars make narrow aisles, a crash in the middle
    // leaves the only open ground, and the station lot is a side pocket. Rocks and guardrails close it, not walls.
    // Things on the road are placed by (s, t): metres along the bend and metres off the centre line, outwards positive.
    // The station has its own frame (u, v): along the road and away from it. Everything is played on one level.
    internal static class GasStationBuilder
    {
        // The level is not built on the 3 m grid.
        static readonly string[] Map = Enumerable.Repeat(new string('.', 24), 18).ToArray();
        static readonly HashSet<string> NoEdges = new HashSet<string>();

        internal static readonly SceneRecipe Recipe = new SceneRecipe
        {
            Name = "Highway Pile-up",
            Description = "Boss arena: a jam of wrecked cars on a highway bend. Tight aisles between the lanes, an open crash site in the " +
                          "middle and a filling station on the side. 78 m of road, 22 m wide, environment only.",
            ScenePath = "Assets/Scenes/Concepts/GasStation_Environment.unity",
            RenderFolder = "LevelDesign/GasStation",
            Build = () => BuildScene(Recipe, Map, NoEdges, NoEdges, 41, Compose),
            Render = () => RenderShots(Recipe),
            Shots = new[]
            {
                new SceneShot("00_overview", 42f, 31f, 78f), new SceneShot("01_west_end", 14f, 12f, 21f),
                new SceneShot("02_west_jam", 30f, 16f, 22f), new SceneShot("03_crash", 49f, 28f, 22f),
                new SceneShot("04_station", 34f, 41f, 27f), new SceneShot("05_shop", 28.5f, 47f, 21f),
                new SceneShot("06_east_jam", 61f, 43f, 22f), new SceneShot("07_east_end", 66f, 53f, 21f),
                new SceneShot("08_game_view", 31f, 18f, 14.6f),
            },
        };

        const float Radius = 60f, CenterX = 8f, CenterZ = 72f, Edge = 11f, StationAt = 42f;
        static Material asphalt, slab, tiles, oil, soot, teal, cream;

        static void Compose()
        {
            CreateArenaMaterials();
            CreateStationMaterials();
            Atmosphere(new Vector3(36f, 0, 20f));
            Sunset();
            Highway();
            Borders();
            WestJam();
            Crash();
            EastJam();
            EastEnd();
            Station();
            Shop();
            Lot();
            Nature();
            FightSetup();
            Wear();
        }

        static void CreateStationMaterials()
        {
            const string source = Materials + "Props/Floor/M_Floor_Bunker.mat";
            asphalt = Asphalt();
            slab = SurfaceMaterial("Station_Slab", source, "T_Floor_01_04", new Color(0.82f, 0.8f, 0.76f), -0.2f);
            tiles = SurfaceMaterial("Station_Tiles", source, "T_Floor_05", new Color(0.92f, 0.9f, 0.84f), -0.1f);
            oil = Lit("Station_Oil", new Color(0.04f, 0.035f, 0.04f, 0.72f), 0f, 0.9f, default, true);
            soot = Lit("Station_Soot", new Color(0.05f, 0.045f, 0.04f, 0.6f), 0f, 0.05f, default, true);
            teal = Lit("Station_Teal", new Color(0.09f, 0.46f, 0.38f), 0f, 0.3f);
            cream = Lit("Station_Cream", new Color(0.78f, 0.72f, 0.6f), 0f, 0.2f);
        }

        static void Sunset()
        {
            Daylight();
            RenderSettings.ambientLight = new Color(0.54f, 0.54f, 0.66f);
            var sun = group.GetComponentInChildren<Light>();
            sun.transform.rotation = Quaternion.Euler(33f, -62f, 0f);
            sun.color = new Color(1f, 0.72f, 0.46f);
            sun.intensity = 2f;
        }

        // ---------------------------------------------------------------- frames

        static Vector3 Road(float s, float t)
        {
            float angle = s / Radius, reach = Radius + t;
            return new Vector3(CenterX + reach * Mathf.Sin(angle), 0, CenterZ - reach * Mathf.Cos(angle));
        }

        // Yaw that lays local X along the road.
        static float RoadYaw(float s) => -s / Radius * Mathf.Rad2Deg;

        static Vector3 Lot(float u, float v) => Road(StationAt, -Edge) + Quaternion.Euler(0, RoadYaw(StationAt), 0) * new Vector3(u, 0, v);

        static GameObject OnRoad(string name, float s, float t, float yaw, float scale, float y = 0f, Vector3 tilt = default)
        {
            var at = Road(s, t);
            return Solid(name, at.x, at.z, RoadYaw(s) + yaw, scale, y, tilt);
        }

        static GameObject OnLot(string name, float u, float v, float yaw, float scale, float y = 0f, Vector3 tilt = default)
        {
            var at = Lot(u, v);
            return Solid(name, at.x, at.z, RoadYaw(StationAt) + yaw, scale, y, tilt);
        }

        static void LotWall(float u0, float v0, float u1, float v1, string gaps)
        {
            Vector3 from = Lot(u0, v0), to = Lot(u1, v1);
            ArenaBuilder.Wall(from.x, from.z, to.x, to.z, 2.5f, gaps, 0.25f);
        }

        static void LotGround(float u0, float v0, float u1, float v1, float y, Material material)
        {
            Vector3 from = Lot(u0, v0), right = Lot(u1, v0) - from, forward = Lot(u0, v1) - from;
            var sketch = new MeshSketch();
            sketch.Face(from + Vector3.up * y, right, forward, Vector3.up, material, new Vector2(u0, v0) / 6f,
                new Vector2((u1 - u0) / 6f, 0), new Vector2(0, (v1 - v0) / 6f));
            sketch.ToObject("Lot Ground");
        }

        // Ribbon that follows the bend.
        static void Strip(string name, float s0, float s1, float t0, float t1, float y, Material material)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt((s1 - s0) / 1.5f));
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int i = 0; i <= steps; i++)
            {
                float s = Mathf.Lerp(s0, s1, i / (float)steps);
                vertices.Add(Road(s, t0) + Vector3.up * y);
                vertices.Add(Road(s, t1) + Vector3.up * y);
                // t0 is the inner side, so this winds clockwise seen from above.
                if (i < steps) triangles.AddRange(new[] { i * 2, i * 2 + 2, i * 2 + 1, i * 2 + 2, i * 2 + 3, i * 2 + 1 });
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, vertices.ConvertAll(v => new Vector2(v.x, v.z) / 6f));
            mesh.SetNormals(vertices.ConvertAll(_ => Vector3.up));
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            MeshSketch.Spawn(name, mesh, new[] { material }).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // Invisible wall between two points.
        static void Barrier(Vector3 from, Vector3 to)
        {
            var go = new GameObject("Barrier");
            go.transform.SetParent(group);
            go.transform.SetPositionAndRotation((from + to) / 2f + Vector3.up * 1.5f, Quaternion.LookRotation(to - from));
            go.AddComponent<BoxCollider>().size = new Vector3(0.6f, 3f, (to - from).magnitude + 0.4f);
        }

        // Prefab that must stop the player and bullets: gets a box collider when it has none of its own.
        static GameObject Solid(string name, float x, float z, float yaw, float scale, float y = 0f, Vector3 tilt = default)
        {
            var go = P(name, x, z, 0f, scale);
            if (!go) return null;
            var parts = new List<Transform> { go.transform };
            var bounds = BoundsOf(go);
            if (!go.GetComponentInChildren<Collider>())
            {
                var box = new GameObject(name + " Collider");
                box.transform.SetParent(group);
                box.transform.position = bounds.center;
                box.AddComponent<BoxCollider>().size = bounds.size;
                parts.Add(box.transform);
            }
            var turn = Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(tilt);
            foreach (var part in parts)
                part.SetPositionAndRotation(bounds.center + turn * (part.position - bounds.center), turn * part.rotation);
            float drop = y - BoundsOf(go).min.y;
            foreach (var part in parts) part.position += Vector3.up * drop;
            return go;
        }

        static Bounds BoundsOf(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>().Where(r => r.enabled && !(r is ParticleSystemRenderer)).ToArray();
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }

        // ---------------------------------------------------------------- road and borders

        static void Highway()
        {
            Group("Highway");
            // One flat collider under road and lot: the NavMesh agent cannot climb a step. Visible layers only paint it.
            Blocker("Walk Floor", 40f, -0.5f, 29f, 84f, 1f, 72f);
            Ground(-60f, -50f, 130f, 110f, -0.04f, grass);
            Strip("Road", -30f, 108f, -Edge, Edge, 0f, asphalt);
            foreach (float t in new[] { -Edge - 0.6f, Edge }) Strip("Verge", -30f, 108f, t, t + 0.6f, -0.006f, dirt);
            foreach (float t in new[] { -9.6f, 9.46f }) Strip("Edge Line", -30f, 108f, t, t + 0.14f, 0.008f, whitePaint);
            foreach (float t in new[] { -0.22f, 0.08f }) Strip("Center Line", -30f, 108f, t, t + 0.14f, 0.008f, yellowSteel);
            for (int i = 0; i < 27; i++)
                foreach (float t in new[] { -5.2f, 5.06f }) Strip("Lane Line", -28f + i * 5f, -25.6f + i * 5f, t, t + 0.14f, 0.008f, whitePaint);
        }

        static void Borders()
        {
            Group("Borders");
            for (int i = 0; i < 20; i++) OnRoad("ER_RoadGuardrail_A", -1f + i * 5.2f, Edge + 0.1f, 90f, 0.87f);
            for (int i = 0; i < 28; i++) Barrier(Road(-3f + i * 3f, Edge + 0.3f), Road(i * 3f, Edge + 0.3f));
            // Inner side: rocks along the road, then round the back of the station lot.
            for (int i = 0; i < 8; i++) RockBorder(Road(-3f + i * 2.96f, -Edge - 0.3f), Road(-0.04f + i * 2.96f, -Edge - 0.3f));
            RockBorder(Lot(-17f, 3.1f), Lot(-17f, 12f));
            RockBorder(Lot(-17f, 12f), Lot(-15.5f, 21.3f));
            RockBorder(Lot(-15.5f, 21.3f), Lot(-11f, 21.3f));
            RockBorder(Lot(9f, 21.3f), Lot(14.5f, 20f));
            RockBorder(Lot(14.5f, 20f), Lot(17f, 3.1f));
            for (int i = 0; i < 6; i++) RockBorder(Road(63.3f + i * 2.9f, -Edge - 0.3f), Road(66.2f + i * 2.9f, -Edge - 0.3f));
        }

        // Boulders of uneven size just behind an invisible wall. The outside is on the left going from the first point.
        static void RockBorder(Vector3 from, Vector3 to)
        {
            Barrier(from, to);
            var along = (to - from).normalized;
            var outside = new Vector3(-along.z, 0, along.x);
            float length = (to - from).magnitude;
            for (float at = 1.2f; at < length; at += 2.5f)
            {
                float scale = 0.42f + 0.26f * (float)random.NextDouble();
                var spot = from + along * at + outside * (0.4f + scale * 1.5f);
                P("ER_Rock_" + "ABCDE"[random.Next(5)], spot.x, spot.z, random.Next(360), scale, -0.25f);
            }
        }

        // ---------------------------------------------------------------- pile-up

        // Lanes run at t -7.8, -2.6, 2.6 and 7.8. Vehicles keep the size they have in Level_01.
        static void WestJam()
        {
            Group("West Jam");
            OnRoad("ER_Sedan_B", 11f, -7.8f, 4f, 1f);
            OnRoad("ER_CivilianSedan_A", 18.8f, -7.4f, -9f, 1.4f);
            OnRoad("ER_DeliveryVan_A", 26.2f, -8f, 3f, 1f);
            OnRoad("ER_Sedan_B_03", 33.4f, -7.2f, 17f, 1f);

            OnRoad("ER_CivilianSedan_A", 9.4f, -2.7f, -10f, 1.4f);
            OnRoad("ER_Sedan_Wrecked_A", 16.2f, -2.8f, 14f, 1f);
            OnRoad("ER_Sedan_B_02", 24.6f, -3f, -5f, 1f);
            OnRoad("ER_Ambulance_A", 32.4f, -2.2f, 8f, 1f);

            OnRoad("ER_Sedan_B_02", 13.2f, 2.9f, 6f, 1f);
            // The bus is the big sight blocker, it splits the jam in two.
            OnRoad("ER_SchoolBus_A", 22.4f, 2.6f, 97f, 1.25f);
            OnRoad("ER_PoliceCar_A", 31.4f, 3.4f, -32f, 1f);

            OnRoad("ER_Motorhome_A", 9.6f, 8f, -4f, 1.15f);
            OnRoad("ER_Sedan_B", 18.2f, 8.6f, 9f, 1f);
            OnRoad("ER_Sedan_Wrecked_A", 26.2f, 8.4f, -14f, 1f);
            // Left on the asphalt.
            RoadProp("ER_CarDoor_Damaged_A", 14.6f, 0.3f, 20f, 0.6f);
            RoadProp("ER_CarHood_Damaged_A", 28.6f, -5.2f, 70f, 0.7f);
            RoadProp("ER_CarWheel_Damaged_A", 27.6f, 5.4f, 10f, 0.6f);
            RoadProp("ER_TrafficCone_A", 6.6f, 5f, 0f, 1.1f);
            RoadLight(21f, -5.2f, Warm, 5f);
        }

        static void Crash()
        {
            Group("Crash");
            // The one open place: a tanker broke in two and burnt out.
            OnRoad("ER_TankerTruck_A", 39.6f, 5.2f, -30f, 1f);
            OnRoad("ER_TankerTrailer_A", 51.4f, 5.6f, 16f, 1f, 0f, new Vector3(84f, 0f, 0f));
            OnRoad("ER_Sedan_Wrecked_A", 41.4f, -3.6f, 64f, 1f);
            OnRoad("ER_Sedan_Wrecked_A", 53.4f, -3.2f, -38f, 1f);
            OnRoad("ER_FuelDrum_B", 45.4f, 1.2f, 20f, 1f);
            OnRoad("ER_FuelDrum_A", 47f, -0.8f, 0f, 1f);
            RoadPatch(44.6f, 2f, 4.6f, soot);
            RoadPatch(40.4f, 1.6f, 2.4f, soot);
            RoadPatch(47.6f, 2.2f, 2f, oil);
            RoadPatch(42.6f, 9f, 1.4f, oil);
            RoadProp("ER_CarTire_Damaged_A", 45.4f, -2.8f, 0f, 0.55f);
            RoadProp("ER_CarDoor_Damaged_A", 49f, -4f, 130f, 0.6f);
            RoadLight(44.6f, 1.6f, Amber, 9f);
        }

        static void EastJam()
        {
            Group("East Jam");
            OnRoad("ER_Sedan_B", 56.6f, -7.6f, 12f, 1f);
            OnRoad("ER_CivilianSedan_A", 64.4f, -8f, -5f, 1.4f);
            OnRoad("ER_Sedan_B_02", 71.8f, -7.6f, 6f, 1f);

            OnRoad("ER_FireTruck_A", 62.4f, -2.6f, -7f, 1f);
            OnRoad("ER_Sedan_B_03", 71f, -2.3f, 14f, 1f);

            OnRoad("ER_CivilianSedan_A", 59.6f, 3.1f, 18f, 1.4f);
            OnRoad("ER_DeliveryVan_A", 67.8f, 3f, -8f, 1f);

            OnRoad("ER_Sedan_B_02", 63.6f, 8.5f, -6f, 1f);
            OnRoad("ER_Sedan_Wrecked_A", 71.6f, 7.8f, 16f, 1f);
            RoadProp("ER_CarWheel_Damaged_A", 63.6f, 0.6f, 40f, 0.6f);
            RoadProp("ER_CarHood_Damaged_A", 67.4f, 6f, 10f, 0.7f);
            RoadLight(64f, 5.6f, Cool, 5f);
        }

        // Army roadblock that stopped the traffic.
        static void EastEnd()
        {
            Group("Roadblock");
            OnRoad("ER_MilitaryTruck_A", 80.6f, -5.6f, 8f, 1f);
            OnRoad("ER_ArmoredPersonnelCarrier_A", 80.8f, 4.4f, -6f, 1f);
            OnRoad("ER_SandbagBarricade_A", 76.6f, 0.8f, 90f, 0.95f);
            OnRoad("ER_SandbagBarricade_A", 76.8f, -5f, 92f, 0.95f);
            OnRoad("ER_ConcreteBarrier_Damaged_A", 76.8f, 4.6f, 4f, 0.95f);
            RoadProp("ER_TrafficCone_A", 75.4f, 2.8f, 0f, 1.1f);
            RoadProp("ER_TrafficCone_A", 75.4f, -3f, 30f, 1.1f);
            RoadLight(75.6f, 0.4f, Cold, 6f);
        }

        // Small things without a collider.
        static void RoadProp(string name, float s, float t, float yaw, float scale)
        {
            var at = Road(s, t);
            P(name, at.x, at.z, RoadYaw(s) + yaw, scale, 0.01f);
        }

        static void RoadPatch(float s, float t, float size, Material material)
        {
            var at = Road(s, t);
            Patch(at.x, at.z, size, material, 0.012f);
        }

        static void RoadLight(float s, float t, Color color, float intensity)
        {
            var at = Road(s, t);
            Point(at.x, 2.8f, at.z, color, intensity, 9f);
        }

        // ---------------------------------------------------------------- filling station

        static void Station()
        {
            Group("Station");
            LotGround(-17f, -0.6f, 17f, 21.6f, -0.012f, asphalt);
            LotGround(-10.6f, 2f, 10.6f, 8.8f, -0.004f, slab);
            LotGround(-11f, 11f, 9f, 21f, 0.004f, tiles);
            // Canopy: only legs and beams are left, so the camera sees through it.
            const float Left = -9f, Right = 9f, Near = 3.4f, Far = 7.4f;
            foreach (float u in new[] { Left, Right })
            foreach (float v in new[] { Near, Far }) OnLot("ER_FuelStationCanopyColumn_A", u, v, 90f, 0.72f);
            var at = Lot(0f, 0f);
            Assemble("Canopy Frame", at.x, at.z, RoadYaw(StationAt), s =>
            {
                const float Top = 3.7f;
                foreach (float v in new[] { Near, Far }) Beam(s, new Vector3(Left - 1f, Top, v), new Vector3(Right + 1f, Top, v), 0.22f, teal);
                foreach (float u in new[] { Left, 0f, Right }) Beam(s, new Vector3(u, Top, Near - 0.9f), new Vector3(u, Top, Far + 0.9f), 0.18f, teal);
                for (int i = 0; i < 6; i++) Beam(s, new Vector3(-7.5f + i * 3f, Top, Near), new Vector3(-7.5f + i * 3f, Top, Far), 0.08f, steel);
                s.Box(new Vector3(7f, Top + 0.1f, 5.8f), new Vector3(2.6f, 0.05f, 2.2f), rust, Quaternion.Euler(5f, 0, 8f));
            });
            // One row of pumps along the road; a car took out one of them.
            LotGround(-6.6f, 4.7f, 7f, 6.1f, 0.002f, cream);
            foreach (float u in new[] { 5.8f, 2.4f }) OnLot("ER_FuelPump_B", u, 5.4f, 0f, 1.8f);
            OnLot("ER_FuelPump_B_02", -1.4f, 5.9f, 20f, 1.8f, 0f, new Vector3(0f, 0f, 76f));
            OnLot("ER_CivilianSedan_A", -4.9f, 4.5f, 24f, 1.4f);
            LotLight(0f, 5.4f, Cool, 6f);
        }

        static void Shop()
        {
            Group("Shop");
            // 20 x 10 m: sales hall with a snack corner on the left, store room on the right, five ways in and out.
            LotWall(-11f, 11f, 9f, 11f, "door 1.6 3.8; window 4.8 7.6; window 8.4 11.2; door 12 14; door 16 18");
            LotWall(-11f, 11f, -11f, 21f, "door 5.6 7.6");
            LotWall(9f, 11f, 9f, 21f, "door 5.4 7.4");
            LotWall(-11f, 21f, 9f, 21f, "");
            LotWall(3.6f, 11f, 3.6f, 21f, "door 5.8 7.8");
            var front = Lot(-1f, 10.9f);
            Assemble("Shop Band", front.x, front.z, RoadYaw(StationAt), s =>
            {
                s.Box(0, 2.5f, 0, 20.4f, 0.32f, 0.36f, teal);
                s.Box(0, 2.82f, 0, 20.5f, 0.07f, 0.42f, cream);
            });
            // Rows of shelves make aisles; every row can be walked around.
            foreach (float u in new[] { -7.8f, -5f, -2.2f })
            foreach (float v in new[] { 14.3f, 16.9f }) OnLot("ER_StoreShelf_A", u, v, 90f, 1.45f);
            for (int i = 0; i < 5; i++) OnLot("ER_DisplayRefrigerator_A", -8f + i * 1.15f, 20.3f, 180f, 0.95f);
            OnLot("ER_CheckoutCounter_A", 1.5f, 14.2f, 0f, 1f);
            foreach (float u in new[] { -1f, 1.2f })
            {
                OnLot("ER_DinerTable_A", u, 18.2f, 0f, 1f);
                OnLot("ER_DinerBooth_A", u, 19.1f, 180f, 1.2f);
            }
            OnLot("ER_VendingMachine_Broken_A", 2.8f, 20.4f, 180f, 1.9f);
            // Store room.
            foreach (float u in new[] { 5f, 6.8f }) OnLot("ER_StoreShelf_SingleSided_A", u, 20.4f, 0f, 1f);
            OnLot("ER_WoodenPallet_A", 6.4f, 15.6f, 6f, 0.85f);
            OnLot("ER_ShippingBox_A", 6.4f, 15.6f, 20f, 0.9f, 0.26f);
            OnLot("ER_WoodenBox_E", 4.5f, 12.4f, 4f, 0.8f);
            LotLight(-7.6f, 16f, Warm, 6f);
            LotLight(0.6f, 16.4f, Cool, 6f);
            LotLight(6.4f, 17.6f, Amber, 6f);
        }

        static void Lot()
        {
            Group("Lot");
            // Yards on both sides of the shop, joined through its side doors.
            OnLot("ER_Dumpster_A", -14.2f, 19.2f, 6f, 0.85f);
            OnLot("ER_WoodenPallet_A", -15.4f, 14.6f, 10f, 0.9f);
            OnLot("ER_WoodenBox_B", -15.4f, 14.6f, 16f, 0.8f, 0.27f);
            OnLot("ER_Sedan_B_03", -14f, 7.8f, 80f, 1f);
            OnLot("ER_VendingMachine_Broken_A", 3.2f, 10.4f, 180f, 1.9f);
            OnLot("ER_FlatbedTruck_A", 13.4f, 12.8f, 80f, 1f);
            OnLot("ER_AirCompressor_A", 15.2f, 6.6f, -90f, 1.4f);
            OnLot("ER_ConcreteBarrier_Damaged_A", 12.6f, 4.4f, 60f, 0.95f);
            LotLight(-13.6f, 12f, Amber, 5f);
            LotLight(12f, 7f, Warm, 4f);
        }

        static void LotLight(float u, float v, Color color, float intensity)
        {
            var at = Lot(u, v);
            Point(at.x, 2.7f, at.z, color, intensity, 8f);
        }

        // ---------------------------------------------------------------- outside and wear

        static void Nature()
        {
            Group("Nature");
            // Forest on the inner side, behind the station. South of the road only low growth, trees there would hide the fight.
            for (int i = 0; i < 29; i++)
            {
                float s = -18f + i * 4f, t = -15.5f - 5f * (float)random.NextDouble() - (i % 2) * 5f;
                if (s > 12f && s < 72f) t -= 21f;
                var at = Road(s, t);
                P("ER_TreePine0" + (1 + random.Next(8)), at.x, at.z, random.Next(360), 0.85f + 0.4f * (float)random.NextDouble(), -0.1f);
            }
            for (int i = 0; i < 24; i++)
            {
                var at = Road(-18f + i * 4.4f, 13.6f + 5f * (float)random.NextDouble());
                P("ER_Bush_0" + (random.Next(2) == 0 ? "3" : "1_"), at.x, at.z, random.Next(360), 0.35f + 0.25f * (float)random.NextDouble(), -0.05f);
            }
            for (int i = 0; i < 9; i++)
            {
                var at = Road(-14f + i * 12f, 27f + 5f * (i % 2));
                Tree(at.x, at.z, 0.75f);
            }
            for (int i = 0; i < 5; i++)
            {
                var at = Road(-8f + i * 20f, 14.4f);
                P("ER_UtilityPole_A", at.x, at.z, RoadYaw(-8f + i * 20f) + 90f, 1.1f);
            }
            // The jam goes on past both ends.
            RoadProp("ER_Sedan_B_03", -10.6f, -7f, 3f, 1f);
            RoadProp("ER_Sedan_B", -10f, 2.6f, -6f, 1f);
            RoadProp("ER_CivilianSedan_A", -11.4f, -2.2f, 5f, 1.4f);
            RoadProp("ER_DeliveryVan_A", -18f, 7.6f, 0f, 1f);
            RoadProp("ER_Sedan_B_02", -19f, -3.4f, 6f, 1f);
            RoadProp("ER_MilitaryJeep_A", 90f, 2.6f, 170f, 1f);
            RoadProp("ER_MilitaryTent_A", 93f, -6f, 0f, 0.9f);
            // Station sign on the verge.
            var sign = Lot(15.4f, 3.6f);
            Assemble("Sign Pole", sign.x, sign.z, RoadYaw(StationAt), s => s.Box(0, 0, 0, 0.24f, 3.4f, 0.24f, cream));
            P("ER_FuelStationSign_A", sign.x, sign.z, 180f + RoadYaw(StationAt), 0.95f, 3f);
        }

        // Only for fighting on this map by itself. Delete the group when the road goes into a level.
        static void FightSetup()
        {
            Group("Fight Setup");
            Barrier(Road(-2f, -Edge - 0.4f), Road(-2f, Edge + 0.4f));
            Barrier(Road(77.8f, -Edge - 0.4f), Road(77.8f, Edge + 0.4f));
            Vector3 player = Road(2.6f, 0f), boss = Road(46.6f, -5.4f);
            Marker("PlayerSpawn", player.x, player.z);
            Marker("BossSpawn", boss.x, boss.z);
        }

        static void Wear()
        {
            Group("West End");
            // A bus on its side closes most of the way back.
            OnRoad("ER_SchoolBus_A", -3f, -5.6f, 4f, 1.25f, 0f, new Vector3(0f, 0f, 88f));
            OnRoad("ER_ConcreteBarrier_Damaged_A", -1.6f, 3.6f, 4f, 0.95f);
            OnRoad("ER_ConcreteBarrier_Damaged_A", -1.7f, 7.8f, -6f, 0.95f);
            Group("Wear");
            // Skid marks run into the crash.
            foreach (float t in new[] { -0.9f, 0.9f }) Strip("Skid Mark", 27f, 40f, t, t + 0.24f, 0.006f, soot);
            foreach (float t in new[] { 5.4f, 7.2f }) Strip("Skid Mark", 54f, 60f, t, t + 0.24f, 0.006f, soot);
            for (int i = 0; i < 14; i++)
                RoadPatch(2f + i * 5.4f, -9f + 18f * (float)random.NextDouble(), 0.7f + 0.9f * (float)random.NextDouble(), i % 3 == 0 ? oil : dirt);
            for (int i = 0; i < 12; i++)
            {
                // Grass creeps in from both edges.
                RoadPatch(1f + i * 6.4f, i % 2 == 0 ? 10.5f : -10.6f, 0.9f + 0.6f * (float)random.NextDouble(), grass);
            }
            for (int i = 0; i < 60; i++)
            {
                var at = Road(76f * (float)random.NextDouble(), -10f + 20f * (float)random.NextDouble());
                P("ER_Debris_Paper_3D_0" + (1 + random.Next(9)), at.x, at.z, random.Next(360), 0.9f + 0.5f * (float)random.NextDouble(), 0.01f);
            }
        }
    }
}
