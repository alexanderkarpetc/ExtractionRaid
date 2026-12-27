using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace SceneBuilder.Editor
{
    // Shared pieces for generated levels. State below is valid only while one build runs.
    // Grid: 3 m cells, X to the right, Z up the map. Prop fronts face +Z at yaw 0 unless noted.
    internal static class SceneKit
    {
        const string ConceptFolder = "Assets/Scenes/Concepts";
        const string AssetFolder = ConceptFolder + "/SceneBuilder_Materials";
        const string Textures = "Assets/Resources/Environment/Textures/Ground/";
        internal const string Materials = "Assets/Resources/Environment/Materials/";
        internal const float Cell = 3f;
        internal const float WallHeight = 2.55f;
        internal const float TrackY = -1.2f;

        // Map rows go from north to south; '.' is solid rock.
        // Doors and openings are "row,col,side": S is the edge to the row below, E to the column on the right.
        static string[] Map;
        static HashSet<string> Doors, Openings;

        internal static float Width => Map[0].Length * Cell;
        internal static float Depth => Map.Length * Cell;

        static Dictionary<string, string> prefabs;
        static readonly List<string> missing = new List<string>();
        static readonly List<Material> ownMaterials = new List<Material>();
        internal static Transform group;
        internal static System.Random random;

        internal static Material black, concrete, metal, hazard, glass, fluid, specimen, ledGreen, ledAmber, glowGreen, glowRed,
            mist, toxicMist;

        internal static bool BuildScene(SceneRecipe recipe, string[] map, HashSet<string> doors, HashSet<string> openings,
            int seed, Action compose)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[SceneBuilder] Leave Play Mode first.");
                return false;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
            if (File.Exists(recipe.ScenePath) && !EditorUtility.DisplayDialog(recipe.Name,
                    $"Rebuild the scene? Manual changes in {Path.GetFileNameWithoutExtension(recipe.ScenePath)} will be lost.",
                    "Rebuild", "Cancel"))
                return false;

            Map = map;
            Doors = doors;
            Openings = openings;
            random = new System.Random(seed);
            missing.Clear();
            ownMaterials.Clear();
            IndexPrefabs();
            if (!AssetDatabase.IsValidFolder(ConceptFolder))
                AssetDatabase.CreateFolder("Assets/Scenes", "Concepts");
            if (!AssetDatabase.IsValidFolder(AssetFolder))
                AssetDatabase.CreateFolder(ConceptFolder, "SceneBuilder_Materials");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            CreateMaterials();
            compose();

            EditorSceneManager.SaveScene(scene, recipe.ScenePath);
            // SaveAssets() would also flush unrelated unsaved changes in the project.
            foreach (var material in ownMaterials) AssetDatabase.SaveAssetIfDirty(material);
            if (missing.Count > 0)
                Debug.LogWarning("[SceneBuilder] Missing: " + string.Join(", ", missing.Distinct()));
            Debug.Log("[SceneBuilder] Built " + recipe.ScenePath);
            return true;
        }

        // ---------------------------------------------------------------- shell

        internal static char Room(int row, int col) =>
            row < 0 || col < 0 || row >= Map.Length || col >= Map[0].Length ? '.' : Map[row][col];

        internal static void Floors(Func<char, string> floorKey)
        {
            Group("Floors");
            var batches = new Dictionary<string, List<Rect>>();
            for (int r = 0; r < Map.Length; r++)
            for (int c = 0; c < Map[0].Length; c++)
            {
                if (Map[r][c] == '.') continue;
                string key = floorKey(Map[r][c]);
                if (!batches.TryGetValue(key, out var cells)) batches[key] = cells = new List<Rect>();
                cells.Add(new Rect(c * Cell, Depth - (r + 1) * Cell, Cell, Cell));
            }
            foreach (var pair in batches)
            {
                string[] key = pair.Key.Split('|');
                float tile = float.Parse(key[1], System.Globalization.CultureInfo.InvariantCulture);
                bool track = key[0] == "T_Wall_Floor01", platform = key[0] == "T_Wall_Floor10";
                // The plank texture is grey; the tint makes it read as a wooden floor.
                var tint = track ? new Color(0.3f, 0.29f, 0.28f)
                    : key[0] == "T_Wall_Floor12" ? new Color(0.86f, 0.64f, 0.46f) : Color.white;
                var material = SurfaceMaterial("Floor_" + key[0].Replace('/', '_'), Materials + "Props/Floor/M_Floor_Bunker.mat",
                    key[0], tint, track ? -0.3f : -0.1f);
                var vertices = new List<Vector3>(); var uvs = new List<Vector2>(); var triangles = new List<int>();
                foreach (var cell in pair.Value)
                {
                    int start = vertices.Count;
                    float y = track ? TrackY : 0f;
                    foreach (var p in new[] { new Vector2(cell.xMin, cell.yMin), new Vector2(cell.xMin, cell.yMax),
                                 new Vector2(cell.xMax, cell.yMax), new Vector2(cell.xMax, cell.yMin) })
                    {
                        vertices.Add(new Vector3(p.x, y, p.y));
                        // The platform texture spans the whole platform depth, with its stripe at the edge.
                        uvs.Add(platform ? new Vector2(p.x / tile, (p.y - 6f) / 6f) : p / tile);
                    }
                    triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
                }
                var mesh = new Mesh { name = "Floor " + key[0] };
                mesh.SetVertices(vertices); mesh.SetUVs(0, uvs); mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
                var go = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
                go.transform.SetParent(group);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                go.GetComponent<MeshRenderer>().sharedMaterial = material;
                go.GetComponent<MeshCollider>().sharedMesh = mesh;
            }
        }

        // Walls take the style of the adjacent room that comes first in priority. Partitions are walls inside one room.
        internal static void Walls(Dictionary<char, Material> styles, string priority, string unwalled = "",
            HashSet<string> partitions = null)
        {
            Group("Walls");
            var joints = new Dictionary<Vector2Int, int>();
            var ends = new HashSet<Vector2Int>();

            void Edge(int r, int c, bool south)
            {
                char a = Room(r, c), b = south ? Room(r + 1, c) : Room(r, c + 1);
                string id = $"{r},{c},{(south ? 'S' : 'E')}";
                if (a == b && (partitions == null || !partitions.Contains(id))) return;
                if (unwalled.IndexOf(a) >= 0 || unwalled.IndexOf(b) >= 0) return;
                float x = south ? (c + 0.5f) * Cell : (c + 1) * Cell;
                float z = south ? Depth - (r + 1) * Cell : Depth - (r + 0.5f) * Cell;
                var from = south ? new Vector2Int(c, r + 1) : new Vector2Int(c + 1, r);
                var to = south ? new Vector2Int(c + 1, r + 1) : new Vector2Int(c + 1, r + 1);
                foreach (var joint in new[] { from, to })
                {
                    if (joints.ContainsKey(joint)) ends.Remove(joint); else ends.Add(joint);
                    joints[joint] = (joints.TryGetValue(joint, out int mask) ? mask : 0) | (south ? 1 : 2);
                }
                if (Openings.Contains(id)) return;

                bool door = Doors.Contains(id);
                var wall = Spawn(door ? "ER_Wall_Door_Bunker_A" : "ER_Wall_Bunker_A");
                if (!wall) return;
                wall.transform.SetPositionAndRotation(new Vector3(x, 0, z), Quaternion.Euler(0, south ? 0 : 90, 0));
                if (door) wall.transform.localScale = new Vector3(1f, 0.85f, 2f);
                char style = priority.IndexOf(a) < priority.IndexOf(b) ? a : b;
                if (wall.TryGetComponent<MeshRenderer>(out var renderer)) renderer.sharedMaterial = styles[style];
            }

            for (int r = -1; r < Map.Length; r++)
            for (int c = -1; c < Map[0].Length; c++)
            {
                if (c >= 0) Edge(r, c, true);
                if (r >= 0) Edge(r, c, false);
            }
            // Corners, junctions, free ends and opening ends get a pillar that hides the module seams.
            foreach (var joint in joints)
            {
                bool opening = Openings.Any(o => TouchesOpening(o, joint.Key));
                if (joint.Value != 3 && !opening && !ends.Contains(joint.Key)) continue;
                if (opening && joint.Value != 3 && InsideOpening(joint.Key)) continue;
                float x = joint.Key.x * Cell, z = Depth - joint.Key.y * Cell;
                Box("Pillar", x, 0, z, 0.44f, WallHeight + 0.02f, 0.44f, concrete);
                Box("Pillar Cap", x, WallHeight + 0.02f, z, 0.46f, 0.02f, 0.46f, black);
            }
        }

        static (Vector2Int, Vector2Int) OpeningEnds(string id)
        {
            string[] p = id.Split(',');
            int r = int.Parse(p[0]), c = int.Parse(p[1]);
            return p[2] == "S" ? (new Vector2Int(c, r + 1), new Vector2Int(c + 1, r + 1))
                : (new Vector2Int(c + 1, r), new Vector2Int(c + 1, r + 1));
        }

        static bool TouchesOpening(string id, Vector2Int joint)
        {
            var ends = OpeningEnds(id);
            return ends.Item1 == joint || ends.Item2 == joint;
        }

        static bool InsideOpening(Vector2Int joint) => Openings.Count(o => TouchesOpening(o, joint)) > 1;

        // Rock along every outer wall, kept low so it never hides the rooms behind it.
        internal static void RockShell()
        {
            Group("Rock");
            for (int r = 0; r < Map.Length; r++)
            for (int c = 0; c < Map[0].Length; c++)
            {
                if (Map[r][c] == '.') continue;
                RockEdge(r, c, 0, 1); RockEdge(r, c, 0, -1); RockEdge(r, c, 1, 0); RockEdge(r, c, -1, 0);
            }
        }

        static void RockEdge(int r, int c, int dx, int dz)
        {
            if (Room(r - dz, c + dx) != '.') return;
            // Tangent is +X for horizontal edges and +Z for vertical ones.
            int tx = dx == 0 ? 1 : 0, tz = dx == 0 ? 0 : 1;
            float Extend(int sign)
            {
                char inner = Room(r - sign * tz, c + sign * tx), outer = Room(r - dz - sign * tz, c + dx + sign * tx);
                return outer != '.' ? -0.2f : inner == '.' ? 1.4f : 0.15f;
            }
            float back = Extend(-1), front = Extend(1), shift = (front - back) / 2;
            var rock = Spawn(random.NextDouble() < 0.5 ? "ER_StoneWall_A" : "ER_StoneWall_B");
            if (!rock) return;
            float height = (dz < 0 ? 1.2f : 1.6f) * (0.9f + 0.25f * (float)random.NextDouble());
            rock.transform.localScale = new Vector3((Cell + back + front) / 2f, height, 2.3f);
            float x = (c + 0.5f) * Cell + dx * (Cell / 2 + 1.15f) + tx * shift;
            float z = Depth - (r + 0.5f) * Cell + dz * (Cell / 2 + 1.15f) + tz * shift;
            Place(rock, x, -0.15f, z, (dx == 0 ? 0f : 90f) + (random.NextDouble() < 0.5 ? 180f : 0f));
        }

        internal static void Atmosphere(Vector3 cameraTarget)
        {
            Group("Atmosphere");
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.22f, 0.235f, 0.26f);
            RenderSettings.fog = false;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 0.4f;

            var sun = new GameObject("Fill Light").AddComponent<Light>();
            sun.transform.SetParent(group);
            sun.transform.rotation = Quaternion.Euler(62f, -32f, 0f);
            sun.type = LightType.Directional;
            sun.color = new Color(0.62f, 0.74f, 0.9f);
            sun.intensity = 0.42f;
            sun.shadows = LightShadows.Soft;

            var volume = new GameObject("Global Volume").AddComponent<Volume>();
            volume.transform.SetParent(group);
            volume.isGlobal = true;
            volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/SampleSceneProfile.asset");

            var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
            SetupCamera(camera.GetComponent<Camera>());
            AimGameCamera(camera.transform, cameraTarget, 14.6f);
            DynamicGI.UpdateEnvironment();
        }

        internal static void Litter(Func<char, double> chanceOf)
        {
            Group("Litter");
            var papers = prefabs.Keys.Where(k => k.StartsWith("ER_Debris_Paper")).OrderBy(k => k, StringComparer.Ordinal).ToArray();
            if (papers.Length == 0) { missing.Add("ER_Debris_Paper_*"); return; }
            for (int r = 0; r < Map.Length; r++)
            for (int c = 0; c < Map[0].Length; c++)
            {
                double chance = Map[r][c] == '.' ? 0 : chanceOf(Map[r][c]);
                if (chance <= 0 || random.NextDouble() > chance) continue;
                float x = (c + 0.2f + 0.6f * (float)random.NextDouble()) * Cell;
                float z = Depth - (r + 0.2f + 0.6f * (float)random.NextDouble()) * Cell;
                P(papers[random.Next(papers.Length)], x, z, random.Next(360), 0.8f, 0.012f);
            }
        }

        // ---------------------------------------------------------------- pieces

        internal static readonly Color Warm = new Color(1f, 0.8f, 0.56f);
        internal static readonly Color Amber = new Color(1f, 0.58f, 0.22f);
        internal static readonly Color Cool = new Color(0.82f, 0.95f, 1f);
        internal static readonly Color Cold = new Color(0.55f, 0.82f, 1f);
        internal static readonly Color Red = new Color(1f, 0.18f, 0.12f);
        internal static readonly Color Toxic = new Color(0.38f, 1f, 0.42f);

        internal static void Capsule(float x, float z, bool broken, bool creature = true)
        {
            Cylinder("Capsule Base", x, 0, z, 2.1f, 0.35f, metal);
            // Only the rim of the glowing disc stays visible around the dark plate.
            Cylinder("Capsule Ring", x, 0.35f, z, 1.9f, 0.1f, broken ? glowRed : glowGreen);
            Cylinder("Capsule Plate", x, 0.45f, z, 1.74f, 0.03f, metal);
            if (broken)
            {
                Cylinder("Broken Glass", x, 0.48f, z, 1.6f, 0.45f, glass);
                var cap = Cylinder("Fallen Cap", x + 1.5f, 0.1f, z - 1.4f, 1.3f, 0.3f, metal);
                cap.transform.rotation = Quaternion.Euler(14f, 30f, 8f);
                return;
            }
            // The cap is narrower than the glass so the gameplay camera can see inside.
            Cylinder("Fluid", x, 0.48f, z, 1.5f, 1.95f, fluid);
            Cylinder("Glass", x, 0.48f, z, 1.64f, 2.15f, glass);
            Cylinder("Capsule Top", x, 2.63f, z, 1.3f, 0.2f, metal);
            Point(x + 0.5f, 1.5f, z - 1.2f, Toxic, 2.2f, 5f);
            if (!creature) return;
            Sphere("Specimen Body", x, 1.05f, z - 0.1f, new Vector3(0.62f, 1f, 0.5f), specimen);
            Sphere("Specimen Head", x + 0.06f, 1.62f, z - 0.2f, new Vector3(0.46f, 0.5f, 0.5f), specimen);
        }

        internal static void Server(float x, float z, float yaw)
        {
            P("ER_ElectricalCabinet_C", x, z, yaw, 1.9f);
            var rotation = Quaternion.Euler(0, yaw, 0);
            for (int i = 0; i < 5; i++)
            {
                var offset = rotation * new Vector3(-0.3f + 0.15f * random.Next(5), 0, 0.43f);
                var material = random.NextDouble() < 0.7 ? ledGreen : ledAmber;
                Box("LED", x + offset.x, 0.5f + i * 0.28f, z + offset.z, 0.07f, 0.05f, 0.07f, material);
            }
        }

        internal static void WarmCorridorLamp(float x, float z, float yaw)
        {
            Lamp(x, z, yaw);
            Point(x, 2.5f, z - 1.2f, Warm, 6.5f, 8f);
        }

        internal static void Lamp(float x, float z, float yaw)
        {
            var lamp = Spawn("ER_WallLamp_A");
            if (!lamp) return;
            lamp.transform.localScale = new Vector3(1.4f, 0.5f, 0.5f);
            lamp.transform.SetPositionAndRotation(new Vector3(x, 2.35f, z), Quaternion.Euler(0, yaw, 0));
        }

        internal static void Warning(float x, float z, float yaw, Color color)
        {
            var lamp = Spawn("ER_WarningWallLight_A");
            if (!lamp) return;
            lamp.transform.SetPositionAndRotation(new Vector3(x, 1.8f, z), Quaternion.Euler(0, yaw, 0));
            foreach (var light in lamp.GetComponentsInChildren<Light>())
            {
                light.lightmapBakeType = LightmapBakeType.Realtime;
                light.color = color;
                light.intensity = 2f;
                light.range = 6f;
            }
        }

        internal static void Point(float x, float y, float z, Color color, float intensity, float range, bool shadows = false)
        {
            var light = new GameObject("Point Light").AddComponent<Light>();
            light.transform.SetParent(group);
            light.transform.position = new Vector3(x, y, z);
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        }

        internal static void Spot(float x, float y, float z, Color color, float intensity, float range, float angle)
        {
            var light = new GameObject("Spot Light").AddComponent<Light>();
            light.transform.SetParent(group);
            light.transform.SetPositionAndRotation(new Vector3(x, y, z), Quaternion.Euler(90, 0, 0));
            light.type = LightType.Spot;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.spotAngle = angle;
            light.innerSpotAngle = angle * 0.5f;
            light.shadows = LightShadows.Soft;
        }

        internal static void PipeRun(string name, float x, float y, float z, int count)
        {
            for (int i = 0; i < count; i++) P(name, x + i * 2.85f, z, 0, 1f, y);
        }

        internal static void Stripe(float x, float z, float width, float depth) => Quad("Floor Stripe", x, 0.014f, z, width, depth, hazard);

        internal static void Puddle(float x, float z, float size, int index)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>($"{Materials}Glass/Puddle0{index}.mat");
            if (material) Quad("Puddle", x, 0.018f, z, size, size, material);
        }

        internal static void Fluid(float x, float z, float width, float depth)
        {
            var spill = Primitive("Fluid Spill", PrimitiveType.Cylinder, fluid);
            spill.transform.position = new Vector3(x, 0.02f, z);
            spill.transform.localScale = new Vector3(width, 0.006f, depth);
        }

        internal static void Mist(float x, float y, float z, float width, float depth, Material material) =>
            Quad("Mist", x, y, z, width, depth, material);

        internal static void Label(string text, float x, float z, float size, float alpha = 0.3f)
        {
            var go = new GameObject("Floor Text " + text);
            go.transform.SetParent(group);
            go.transform.SetPositionAndRotation(new Vector3(x, 0.03f, z), Quaternion.Euler(90, 0, 0));
            var label = go.AddComponent<TextMeshPro>();
            label.rectTransform.sizeDelta = new Vector2(16, 3);
            label.text = text;
            label.fontSize = size;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.color = new Color(0.85f, 0.78f, 0.6f, alpha);
        }

        internal static void Quad(string name, float x, float y, float z, float width, float depth, Material material)
        {
            var quad = Primitive(name, PrimitiveType.Quad, material);
            quad.transform.SetPositionAndRotation(new Vector3(x, y, z), Quaternion.Euler(90, 0, 0));
            quad.transform.localScale = new Vector3(width, depth, 1);
            quad.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // Flat circle painted on the ground.
        internal static void Ring(string name, float x, float z, float radius, float width, Material material)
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

        internal static void Box(string name, float x, float bottom, float z, float width, float height, float depth, Material material)
        {
            var box = Primitive(name, PrimitiveType.Cube, material);
            box.transform.position = new Vector3(x, bottom + height / 2, z);
            box.transform.localScale = new Vector3(width, height, depth);
        }

        internal static GameObject Cylinder(string name, float x, float bottom, float z, float diameter, float height, Material material)
        {
            var cylinder = Primitive(name, PrimitiveType.Cylinder, material);
            cylinder.transform.position = new Vector3(x, bottom + height / 2, z);
            cylinder.transform.localScale = new Vector3(diameter, height / 2, diameter);
            return cylinder;
        }

        internal static void Sphere(string name, float x, float y, float z, Vector3 size, Material material)
        {
            var sphere = Primitive(name, PrimitiveType.Sphere, material);
            sphere.transform.position = new Vector3(x, y, z);
            sphere.transform.localScale = size;
        }

        internal static GameObject Primitive(string name, PrimitiveType type, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(group);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            if (material == glass || material == fluid) renderer.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        // Centres the visible bounds on X/Z and rests them on y, so prefab pivots do not matter.
        // upright drops the rotation authored on the prefab root.
        internal static GameObject P(string name, float x, float z, float yaw, float scale, float y = 0f, bool upright = false)
        {
            var go = scale > 0f ? Spawn(name) : null;
            if (!go) return null;
            if (upright) go.transform.rotation = Quaternion.identity;
            go.transform.localScale *= scale;
            Place(go, x, y, z, yaw);
            return go;
        }

        internal static void Place(GameObject go, float x, float y, float z, float yaw)
        {
            go.transform.rotation = Quaternion.Euler(0, yaw, 0) * go.transform.rotation;
            go.transform.position = Vector3.zero;
            var renderers = go.GetComponentsInChildren<Renderer>().Where(r => r.enabled && !(r is ParticleSystemRenderer)).ToArray();
            if (renderers.Length == 0) { go.transform.position = new Vector3(x, y, z); return; }
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            go.transform.position = new Vector3(x - bounds.center.x, y - bounds.min.y, z - bounds.center.z);
        }

        // Prefab that must stop the player and bullets: gets a box collider when it has none of its own.
        internal static GameObject Solid(string name, float x, float z, float yaw, float scale, float y = 0f, Vector3 tilt = default)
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

        internal static GameObject Spawn(string name)
        {
            var prefab = prefabs.TryGetValue(name, out string path) ? AssetDatabase.LoadAssetAtPath<GameObject>(path) : null;
            if (!prefab) { missing.Add(name); return null; }
            return (GameObject)PrefabUtility.InstantiatePrefab(prefab, group);
        }

        internal static void Group(string name) => group = new GameObject(name).transform;

        internal static void IndexPrefabs()
        {
            prefabs = new Dictionary<string, string>();
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab",
                         new[] { "Assets/Resources/Environment/Prefabs", "Assets/Prefabs/Environment" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                // One authored prefab has a trailing space in its file name.
                string key = Path.GetFileNameWithoutExtension(path).Trim();
                if (!prefabs.ContainsKey(key)) prefabs[key] = path;
            }
        }

        // ---------------------------------------------------------------- materials

        // Shared wall looks, so levels reuse one set of materials.
        internal static Material Wall(string look)
        {
            switch (look)
            {
                case "Lab": return Wall(look, "T_Wall_02", Color.white, 0.2f);
                case "Containment": return Wall(look, "T_Wall_03", new Color(0.8f, 0.88f, 0.84f), 0f);
                case "Med": return Wall(look, "T_Wall_05", Color.white, 0.5f);
                case "Military": return Wall(look, "T_Wall_01", Color.white, 0.3f);
                case "Power": return Wall(look, "T_Wall_01", new Color(1f, 0.82f, 0.6f), 0.5f);
                case "Control": return Wall(look, "T_Wall_04", Color.white, 0.2f);
                case "Corridor": return Wall(look, "T_Wall_07", Color.white, 0.3f);
                case "Garage": return Wall(look, "T_Wall_03", new Color(0.86f, 0.83f, 0.76f), -0.35f);
                case "Cats": return Wall(look, "T_Wall_06", Color.white, 0.1f);
                case "CatsMoldy": return Wall(look, "T_Wall_06_02", Color.white, 0f);
                case "CatsTorn": return Wall(look, "T_Wall_06_03", new Color(0.85f, 0.83f, 0.8f), -0.2f);
                default: throw new ArgumentException("Unknown wall look " + look);
            }
        }

        static Material Wall(string look, string texture, Color tint, float saturation) =>
            SurfaceMaterial("Wall_" + look, Materials + "Bunker/WallDouble01.mat", texture, tint, saturation);

        internal static void CreateMaterials()
        {
            black = Lit("Black", Color.black, 0f, 0f);
            concrete = SurfaceMaterial("Concrete", Materials + "Props/Floor/M_Floor_Bunker.mat", "T_Floor_01",
                new Color(0.82f, 0.8f, 0.78f), -0.2f);
            metal = Lit("DarkMetal", new Color(0.27f, 0.3f, 0.32f), 0.1f, 0.4f);
            hazard = Lit("HazardPaint", new Color(0.72f, 0.47f, 0.1f), 0f, 0.15f);
            specimen = Lit("Specimen", new Color(0.6f, 0.62f, 0.42f), 0f, 0.6f, new Color(0.1f, 0.12f, 0.05f));
            glass = Lit("CapsuleGlass", new Color(0.7f, 0.95f, 0.9f, 0.16f), 0f, 0.95f, default, true);
            fluid = Lit("CapsuleFluid", new Color(0.15f, 0.7f, 0.28f, 0.28f), 0f, 0.85f, new Color(0.02f, 0.12f, 0.035f), true);
            ledGreen = Lit("LedGreen", Color.black, 0f, 0f, new Color(0.15f, 1.5f, 0.35f));
            ledAmber = Lit("LedAmber", Color.black, 0f, 0f, new Color(1.6f, 0.65f, 0.08f));
            glowRed = Lit("LedRed", Color.black, 0f, 0f, new Color(0.9f, 0.08f, 0.05f));
            glowGreen = Lit("CapsuleGlow", Color.black, 0f, 0f, new Color(0.1f, 0.9f, 0.25f));
            mist = MistMaterial("TunnelMist", new Color(0.16f, 0.2f, 0.24f), new Color(0.3f, 0.36f, 0.4f), 0.4f);
            toxicMist = MistMaterial("ToxicMist", new Color(0.1f, 0.2f, 0.1f), new Color(0.25f, 0.45f, 0.22f), 0.22f);
        }

        internal static Material Lit(string name, Color color, float metallic, float smoothness, Color emission = default, bool transparent = false)
        {
            var material = Asset(name, () => new Material(Shader.Find("Universal Render Pipeline/Lit")));
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            if (emission.maxColorComponent > 0f)
            {
                material.EnableKeyword("_EMISSION");
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                material.SetColor("_EmissionColor", emission);
            }
            if (transparent)
            {
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_Blend", 0f);
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", 0f);
                material.SetOverrideTag("RenderType", "Transparent");
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue = (int)RenderQueue.Transparent;
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        internal static Material SurfaceMaterial(string name, string sourcePath, string texture, Color tint, float saturation)
        {
            var material = Asset(name, () => new Material(AssetDatabase.LoadAssetAtPath<Material>(sourcePath)));
            var map = AssetDatabase.LoadAssetAtPath<Texture2D>(Textures + texture + ".png");
            if (!map) missing.Add(texture);
            material.SetTexture("_Texture", map);
            material.SetTextureScale("_Texture", Vector2.one);
            material.SetTextureOffset("_Texture", Vector2.zero);
            material.SetColor("_Color2", tint);
            material.SetFloat("_ColorStreng", 1f);
            material.SetFloat("_Saturate", saturation);
            material.SetFloat("_Smoothness", 0.22f);
            EditorUtility.SetDirty(material);
            return material;
        }

        internal static Material MistMaterial(string name, Color color, Color highlight, float opacity)
        {
            var material = Asset(name, () => new Material(AssetDatabase.LoadAssetAtPath<Material>(Materials + "Bunker/BunkerFog.mat")));
            material.SetColor("_BaseColor", color);
            material.SetColor("_HighlightColor", highlight);
            material.SetFloat("_Opacity", opacity);
            material.SetFloat("_NoiseOpacity", 0.8f);
            material.SetFloat("_EdgeSoftness", 0.5f);
            material.SetFloat("_DepthFadeDistance", 0.6f);
            EditorUtility.SetDirty(material);
            return material;
        }

        internal static Material Asset(string name, Func<Material> create)
        {
            string path = $"{AssetFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = create();
                AssetDatabase.CreateAsset(material, path);
            }
            ownMaterials.Add(material);
            return material;
        }

        // ---------------------------------------------------------------- renders

        internal static void SetupCamera(Camera camera)
        {
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.fieldOfView = 45f;
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 200f;
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
        }

        // Same pitch as the gameplay camera.
        internal static void AimGameCamera(Transform camera, Vector3 target, float distance)
        {
            var rotation = SceneShot.Rotation;
            camera.SetPositionAndRotation(target - rotation * Vector3.forward * distance, rotation);
        }

        internal static void RenderShots(SceneRecipe recipe)
        {
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", recipe.RenderFolder));
            Directory.CreateDirectory(folder);
            bool async = ShaderUtil.allowAsyncCompilation;
            var owner = EditorUtility.CreateGameObjectWithHideFlags("Scene Builder Capture", HideFlags.HideAndDontSave, typeof(Camera));
            RenderTexture target = null;
            Texture2D image = null;
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                var camera = owner.GetComponent<Camera>();
                camera.enabled = false;
                SetupCamera(camera);
                target = new RenderTexture(1600, 1000, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
                camera.targetTexture = target;
                camera.aspect = (float)target.width / target.height;
                var request = new RenderPipeline.StandardRequest { destination = target };
                if (!RenderPipeline.SupportsRenderRequest(camera, request))
                    throw new InvalidOperationException("The active render pipeline does not support render requests.");
                // The first frames after a rebuild miss lighting and new materials, so spend them on discarded shots.
                AimGameCamera(camera.transform, recipe.Shots[0].Target, recipe.Shots[0].Distance);
                for (int i = 0; i < 4; i++) RenderPipeline.SubmitRenderRequest(camera, request);
                // The overview comes first in the list but is taken last: right after a rebuild its textures are still black.
                foreach (var shot in recipe.Shots.Skip(1).Append(recipe.Shots[0]))
                {
                    AimGameCamera(camera.transform, shot.Target, shot.Distance);
                    RenderPipeline.SubmitRenderRequest(camera, request);
                    var previous = RenderTexture.active;
                    RenderTexture.active = target;
                    image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0, false);
                    RenderTexture.active = previous;
                    File.WriteAllBytes(Path.Combine(folder, shot.Name + ".png"), image.EncodeToPNG());
                }
                Debug.Log("[SceneBuilder] Renders saved to " + folder);
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = async;
                Object.DestroyImmediate(owner);
                if (target) { target.Release(); Object.DestroyImmediate(target); }
                if (image) Object.DestroyImmediate(image);
            }
        }
    }
}
