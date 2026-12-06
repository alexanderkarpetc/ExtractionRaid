using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LevelDesign.Editor
{
    public static class SectorLayoutImporter
    {
        // Unity strips this empty ownership marker from player builds.
        const string Marker = "__SectorLayoutImporter";

        public static GameObject Import(string file, Scene scene, string sector, Rect area, float sectorSize,
            int surfaceLayers, Func<GameObject, bool> confirmReplace)
        {
            if (!scene.IsValid() || scene != SceneManager.GetActiveScene() || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Open the target scene in Edit Mode.");
            var sceneId = string.IsNullOrEmpty(scene.path) ? scene.name : scene.path;
            var map = JObject.Parse(File.ReadAllText(Path.Combine(Path.GetDirectoryName(file), "map.json")));
            var layout = JObject.Parse(File.ReadAllText(file));
            if ((string)map["scene"] != sceneId || (string)layout["scene"] != sceneId ||
                (string)map["sectorId"] != sector || (string)layout["sector"] != sector)
                throw new InvalidDataException("The layout and its map.json must match the active scene and selected sector.");
            bool Matches(string key, float value) => Mathf.Abs(Number(map, key) - value) <= 0.001f;
            if (!Matches("minX", area.xMin) || !Matches("maxX", area.xMax) ||
                !Matches("minZ", area.yMin) || !Matches("maxZ", area.yMax) || !Matches("sectorSize", sectorSize) ||
                (string)map["pixelOrigin"] != "top-left" || (string)map["rightAxis"] != "+X" || (string)map["upAxis"] != "+Z")
                throw new InvalidDataException("The grid differs from map.json. Load the matching overview.");
            if (!(layout["objects"] is JArray objects))
                throw new InvalidDataException("The layout requires an objects array.");

            string name = "Layout_" + sector;
            var roots = scene.GetRootGameObjects();
            var matches = roots.Where(root => root.name == name).ToArray();
            GameObject previous = matches.FirstOrDefault();
            if (matches.Length > 1 || (previous && previous.transform.Find(Marker)?.gameObject.tag != "EditorOnly"))
                throw new InvalidDataException($"A conflicting root named {name} exists. Resolve the name before importing.");
            var placements = new List<(GameObject prefab, Vector3 position, float yaw, bool ground)>();
            Collider[] surfaces = null;
            for (int i = 0; i < objects.Count; i++)
            {
                try
                {
                    if (!(objects[i] is JObject item)) throw new InvalidDataException("Expected an object.");
                    string guid = (string)item["prefabGuid"];
                    string path = Guid.TryParseExact(guid, "N", out _) ? AssetDatabase.GUIDToAssetPath(guid) : "";
                    var prefab = AssetCatalogExporter.IsPrefab(path) ? AssetDatabase.LoadAssetAtPath<GameObject>(path) : null;
                    if (!prefab) throw new InvalidDataException($"Unknown prefab GUID '{guid}'.");
                    float right = Number(item, "right"), down = Number(item, "down");
                    if (right < 0 || right > area.width || down < 0 || down > area.height)
                        throw new InvalidDataException("Position is outside the sector.");
                    var pos = new Vector3(area.xMin + right, 0, area.yMax - down);
                    float yaw = item["rotationY"] == null ? 0 : Number(item, "rotationY");
                    bool ground = item["y"] == null;
                    if (ground)
                    {
                        if (surfaces == null)
                        {
                            Physics.SyncTransforms();
                            surfaces = roots.Where(root => root != previous)
                                .SelectMany(root => root.GetComponentsInChildren<Collider>())
                                .Where(c => c.enabled && !c.isTrigger && (surfaceLayers & (1 << c.gameObject.layer)) != 0).ToArray();
                        }
                        pos.y = SurfaceHeight(surfaces, pos);
                    }
                    else pos.y = Number(item, "y");
                    placements.Add((prefab, pos, yaw, ground));
                }
                catch (Exception e) { throw new InvalidDataException($"Object {i + 1}: {e.Message}", e); }
            }
            if (previous && (confirmReplace == null || !confirmReplace(previous))) return null;

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            string action = "Import " + name;
            Undo.SetCurrentGroupName(action);
            try
            {
                if (previous) Undo.DestroyObjectImmediate(previous);
                var root = new GameObject(name);
                Undo.RegisterCreatedObjectUndo(root, action);
                var marker = new GameObject(Marker) { tag = "EditorOnly" };
                Undo.RegisterCreatedObjectUndo(marker, action);
                Undo.SetTransformParent(marker.transform, root.transform, action);
                foreach (var p in placements)
                {
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(p.prefab, root.transform);
                    Undo.RegisterCreatedObjectUndo(instance, action);
                    var t = instance.transform;
                    Undo.RecordObject(t, action);
                    t.SetPositionAndRotation(p.position, Quaternion.Euler(0, p.yaw, 0));
                    if (p.ground)
                    {
                        float bottom = float.PositiveInfinity;
                        foreach (var renderer in instance.GetComponentsInChildren<Renderer>())
                            if (renderer.enabled) bottom = Mathf.Min(bottom, renderer.bounds.min.y);
                        if (float.IsFinite(bottom)) t.position += Vector3.up * (p.position.y - bottom);
                    }
                    PrefabUtility.RecordPrefabInstancePropertyModifications(t);
                }
                Undo.FlushUndoRecordObjects();
                Undo.CollapseUndoOperations(group);
                return root;
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                throw;
            }
        }

        static float Number(JObject obj, string key)
        {
            var token = obj[key];
            if (token == null || (token.Type != JTokenType.Integer && token.Type != JTokenType.Float) ||
                !float.IsFinite((float)token)) throw new InvalidDataException($"Expected a finite number for {key}.");
            return (float)token;
        }

        static float SurfaceHeight(Collider[] surfaces, Vector3 point)
        {
            float height = float.NegativeInfinity;
            foreach (var collider in surfaces)
            {
                var bounds = collider.bounds;
                if (point.x < bounds.min.x || point.x > bounds.max.x || point.z < bounds.min.z || point.z > bounds.max.z) continue;
                var ray = new Ray(new Vector3(point.x, bounds.max.y + 1, point.z), Vector3.down);
                if (collider.Raycast(ray, out var hit, bounds.size.y + 2)) height = Mathf.Max(height, hit.point.y);
            }
            if (!float.IsFinite(height)) throw new InvalidDataException("No surface collider here. Check Surface Layers or specify world y.");
            return height;
        }
    }
}
