using System.Collections.Generic;
using System.IO;
using System.Linq;
using ApplicationCore;
using Constants;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using View.SpawnPoints;

namespace Editor
{
    /// <summary>
    /// Turns the generated FactoryArena_Environment into a playable scene. Works on a copy,
    /// because Scene Builder overwrites the original. Re-running replaces the copy.
    /// </summary>
    public static class ArenaSceneSetup
    {
        const string SourcePath = "Assets/Scenes/Concepts/FactoryArena_Environment.unity";
        const string TargetPath = "Assets/Scenes/FactoryArena.unity";
        const string NavMeshFolder = "Assets/Scenes/FactoryArena";
        const string NavMeshPath = NavMeshFolder + "/NavMesh.asset";
        const string TemplatePath = "Assets/Scenes/TestScene.unity"; // donor of AppBootstrap and EventSystem
        const string CameraPrefabPath = "Assets/Resources/Prefabs/Main Camera.prefab";

        internal const int NavMeshLayers = 57345; // same mask as Level_01
        internal const float MaxFloorHeight = 0.6f; // spawn on the floor, not on roofs or crates

        static readonly Rect Map = new(0f, 0f, 90f, 66f);
        static readonly Rect BlueBase = new(3f, 54f, 18f, 9f);
        static readonly Rect RedBase = new(69f, 3f, 18f, 9f);

        static readonly Vector2[] CrateSpots =
        {
            new(14f, 23f), new(40.5f, 29.5f), new(78f, 41.5f), new(44f, 50f), new(47f, 13f),
        };

        [MenuItem("Raid/Arena/Build Playable Scene")]
        static void Build()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Arena", "Stop Play Mode first.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (File.Exists(TargetPath) && !EditorUtility.DisplayDialog("Arena",
                    $"{TargetPath} exists. Rebuild it? Manual changes in it will be lost.", "Rebuild", "Cancel"))
                return;

            AssetDatabase.DeleteAsset(TargetPath);
            if (!AssetDatabase.CopyAsset(SourcePath, TargetPath))
            {
                EditorUtility.DisplayDialog("Arena", $"Could not copy {SourcePath}.", "OK");
                return;
            }

            var scene = EditorSceneManager.OpenScene(TargetPath, OpenSceneMode.Single);
            foreach (var camera in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Object.DestroyImmediate(camera.gameObject);

            BakeNavMesh();
            string report = AddSpawnPoints();
            AddRuntimeObjects(scene, LaunchMode.Arena, ArenaConstants.LevelId);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AddToBuildSettings();

            Debug.Log($"[ArenaSceneSetup] {report}");
            EditorUtility.DisplayDialog("Arena is ready",
                $"{TargetPath}\n\n{report}\n\nOpen Window > Multiplayer > Multiplayer Play Mode, " +
                "enable Player 2 and press Play. Host in one window, join 127.0.0.1 in the other.", "OK");
        }

        static void BakeNavMesh()
        {
            var surface = new GameObject("NavMeshSurface").AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.All;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = NavMeshLayers;
            surface.BuildNavMesh();

            if (surface.navMeshData == null) return; // reported through the empty spawn points
            if (!AssetDatabase.IsValidFolder(NavMeshFolder))
                AssetDatabase.CreateFolder("Assets/Scenes", "FactoryArena");
            AssetDatabase.DeleteAsset(NavMeshPath);
            AssetDatabase.CreateAsset(surface.navMeshData, NavMeshPath);
        }

        static string AddSpawnPoints()
        {
            var root = new GameObject("ArenaSpawnPoints").transform;
            var blue = Snap(Grid(BlueBase, 4.5f), 2f);
            var red = Snap(Grid(RedBase, 4.5f), 2f);

            // Everything else must be reachable, otherwise bots and crates end up walled off.
            var reachable = new List<Vector3>();
            bool connected = blue.Count > 0 && red.Count > 0 && IsReachable(blue[0], red[0]);
            if (blue.Count > 0)
                reachable = Snap(Grid(Map, 9f), 2f)
                    .Where(p => !Near(p, BlueBase) && !Near(p, RedBase) && IsReachable(blue[0], p))
                    .ToList();
            var crates = blue.Count > 0
                ? Snap(CrateSpots, 4f).Where(p => IsReachable(blue[0], p)).ToList()
                : new List<Vector3>();

            Place(root, ArenaPointKind.Blue, blue);
            Place(root, ArenaPointKind.Red, red);
            Place(root, ArenaPointKind.Bot, reachable);
            Place(root, ArenaPointKind.Crate, crates);

            string report = $"Spawn points: {blue.Count} blue, {red.Count} red, " +
                            $"{reachable.Count} bot, {crates.Count} crate.";
            return connected ? report : report + " WARNING: the bases are not connected by the NavMesh.";
        }

        static IEnumerable<Vector2> Grid(Rect area, float step)
        {
            for (float x = area.xMin + step * 0.5f; x < area.xMax; x += step)
                for (float z = area.yMin + step * 0.5f; z < area.yMax; z += step)
                    yield return new Vector2(x, z);
        }

        static List<Vector3> Snap(IEnumerable<Vector2> spots, float maxDistance)
        {
            var result = new List<Vector3>();
            foreach (var spot in spots)
                if (NavMesh.SamplePosition(new Vector3(spot.x, 0f, spot.y), out var hit, maxDistance, NavMesh.AllAreas)
                    && Mathf.Abs(hit.position.y) < MaxFloorHeight)
                    result.Add(hit.position);
            return result;
        }

        static bool IsReachable(Vector3 from, Vector3 to)
        {
            var path = new NavMeshPath();
            return NavMesh.CalculatePath(from, to, NavMesh.AllAreas, path)
                   && path.status == NavMeshPathStatus.PathComplete;
        }

        static bool Near(Vector3 point, Rect area)
        {
            const float margin = 8f;
            return point.x > area.xMin - margin && point.x < area.xMax + margin
                && point.z > area.yMin - margin && point.z < area.yMax + margin;
        }

        static void Place(Transform root, ArenaPointKind kind, List<Vector3> positions)
        {
            for (int i = 0; i < positions.Count; i++)
            {
                var go = new GameObject($"{kind}_{i + 1:00}");
                go.transform.SetParent(root, false);
                go.transform.position = positions[i];
                go.AddComponent<ArenaSpawnPoint>().kind = kind;
            }
        }

        /// <summary>Camera, AppBootstrap and EventSystem: all a scene needs to run by itself.</summary>
        internal static void AddRuntimeObjects(Scene scene, LaunchMode mode, string levelId, bool active = true)
        {
            var cameraPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CameraPrefabPath);
            var cameraObject = (GameObject)PrefabUtility.InstantiatePrefab(cameraPrefab, scene);
            cameraObject.SetActive(active);

            // TestScene already has both objects wired, including prefab references.
            bool templateWasOpen = SceneManager.GetSceneByPath(TemplatePath).isLoaded;
            var template = EditorSceneManager.OpenScene(TemplatePath, OpenSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            foreach (var source in template.GetRootGameObjects())
            {
                bool isBootstrap = source.GetComponent<AppBootstrap>() != null;
                if (!isBootstrap && source.name != "EventSystem") continue;

                var copy = Object.Instantiate(source);
                copy.name = source.name;
                SceneManager.MoveGameObjectToScene(copy, scene);
                if (!isBootstrap) continue;

                var serialized = new SerializedObject(copy.GetComponent<AppBootstrap>());
                serialized.FindProperty("_launchMode").intValue = (int)mode;
                serialized.FindProperty("_defaultLevelId").stringValue = levelId;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                copy.SetActive(active);
            }
            if (!templateWasOpen) EditorSceneManager.CloseScene(template, true);
        }

        static void AddToBuildSettings()
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != TargetPath).ToList();
            scenes.Add(new EditorBuildSettingsScene(TargetPath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
