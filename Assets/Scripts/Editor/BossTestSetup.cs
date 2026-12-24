using System.Collections.Generic;
using System.IO;
using System.Linq;
using ApplicationCore;
using Constants;
using State;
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
    /// Content behind the Boss Test window: the shared scene with the only bootstrap, the boss
    /// config, and everything a bare environment map needs at play time. Maps are never changed.
    /// </summary>
    static class BossTestSetup
    {
        public const string ScenePath = "Assets/Scenes/BossTest.unity";
        public const string MapFolder = "Assets/Scenes/Concepts";
        public const string BossFolder = "Assets/Resources/Configs/Bots";

        const string PantherPath = BossFolder + "/BossPanther.asset";
        const string PantherLootPath = BossFolder + "/Loot/BossPantherLoot.asset";
        const string BodyPath = "Assets/Resources/Prefabs/Bodies/Bots/BotBodyRegular.prefab";
        const string PayloadPath = "Assets/Resources/WeaponBuilder/Payloads/BallisticRound.asset";
        const string DeliveryPath = "Assets/Resources/WeaponBuilder/Deliveries/Scatter.asset";

        /// <summary>Creates the Panther boss and its loot once. Later tuning happens in the assets.</summary>
        public static void EnsurePanther()
        {
            CreatePanther();
            var boss = AssetDatabase.LoadAssetAtPath<BotTypeConfigAsset>(PantherPath);
            var so = new SerializedObject(boss);
            if (!File.Exists(PantherLootPath))
                so.FindProperty("_loot").objectReferenceValue = CreatePantherLoot();
            // A rare shotgun holds three shells, two with a quick magazine. 0 means not set yet.
            var magazine = so.FindProperty("_magazineSize");
            if (magazine.intValue == 0) magazine.intValue = 8;
            if (!so.ApplyModifiedPropertiesWithoutUndo()) return;
            AssetDatabase.SaveAssetIfDirty(boss);
        }

        // Weapon and armor drop on their own. On top: plain and better shells for the shotgun,
        // meds, three mid-tier finds and one trophy.
        static BotLootConfigAsset CreatePantherLoot()
        {
            var asset = ScriptableObject.CreateInstance<BotLootConfigAsset>();
            asset.ammoMinRounds = 15;
            asset.ammoMaxRounds = 25;

            var so = new SerializedObject(asset);
            var items = so.FindProperty("_items");
            void Item(string id, int min, int max)
            {
                items.arraySize++;
                var entry = items.GetArrayElementAtIndex(items.arraySize - 1);
                entry.FindPropertyRelative("definitionId").stringValue = id;
                entry.FindPropertyRelative("minCount").intValue = min;
                entry.FindPropertyRelative("maxCount").intValue = max;
            }
            Item("Ammo_Shotgun_Advanced", 8, 14);
            Item("Ammo_Shotgun_Ultra", 3, 6);
            Item("Medkit", 1, 2);
            Item("Bandage", 2, 3);

            var categories = so.FindProperty("_categories");
            void Picks(LootCategory category, int count)
            {
                categories.arraySize++;
                var entry = categories.GetArrayElementAtIndex(categories.arraySize - 1);
                entry.FindPropertyRelative("category").intValue = (int)category;
                entry.FindPropertyRelative("minPicks").intValue = count;
                entry.FindPropertyRelative("maxPicks").intValue = count;
            }
            Picks(LootCategory.BossGoods, 3);
            Picks(LootCategory.BossTrophies, 1);
            so.ApplyModifiedPropertiesWithoutUndo();

            AssetDatabase.CreateAsset(asset, PantherLootPath);
            AssetDatabase.SaveAssetIfDirty(asset);
            return asset;
        }

        static void CreatePanther()
        {
            if (File.Exists(PantherPath)) return;

            var asset = ScriptableObject.CreateInstance<BotTypeConfigAsset>();
            var so = new SerializedObject(asset);
            void Float(string name, float value) => so.FindProperty(name).floatValue = value;
            void Int(string name, int value) => so.FindProperty(name).intValue = value;
            void Text(string name, string value) => so.FindProperty(name).stringValue = value;
            void Ref(string name, string path) =>
                so.FindProperty(name).objectReferenceValue = AssetDatabase.LoadMainAssetAtPath(path);

            Text("_typeId", "BossPanther");
            Ref("_bodyPrefab", BodyPath);

            // Rare unlocks four mod slots: muzzle, grip, optic, magazine.
            Ref("_payload", PayloadPath);
            Ref("_delivery", DeliveryPath);
            Int("_weaponRarity", (int)RarityTier.Rare);
            so.FindProperty("_randomMods").boolValue = true;
            Text("_helmetDefinitionId", "Helmet_Panther");
            Text("_bodyArmorDefinitionId", "Armor_Panther");
            Ref("_loot", PantherLootPath);

            Float("_maxHp", 300f);
            Int("_medkitCount", 2);
            Float("_healAmount", 60f);
            Float("_healThreshold", 0.5f);
            Float("_healCooldown", 12f);
            Float("_emergencyHealCooldown", 12f);

            // Pushes into shotgun range instead of trading shots from afar.
            Float("_moveSpeed", 4f);
            Float("_patrolSpeed", 2f);
            Float("_chaseSpeed", 5.2f);
            Float("_visionRange", 35f);
            Float("_visionAngle", 140f);
            Float("_targetMemoryDuration", 12f);
            Float("_reactionTime", 0.4f);
            Float("_accuracy", 0.7f);
            Float("_engageRange", 12f);
            Float("_dodgeCooldown", 3f);
            Int("_behaviors", (int)(BotBehaviorFlags.Patrol | BotBehaviorFlags.Chase | BotBehaviorFlags.Shoot
                                    | BotBehaviorFlags.Heal | BotBehaviorFlags.Dodge));
            so.ApplyModifiedPropertiesWithoutUndo();

            AssetDatabase.CreateAsset(asset, PantherPath);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Builds the shared scene once. Returns false when it could not be created.</summary>
        public static bool EnsureScene()
        {
            if (File.Exists(ScenePath)) return true;

            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (string.IsNullOrEmpty(SceneManager.GetSceneAt(i).path))
                {
                    EditorUtility.DisplayDialog("Boss Test", "Save the open untitled scene first.", "OK");
                    return false;
                }

            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                // The camera and bootstrap stay off until the map is loaded, see PrepareMap.
                ArenaSceneSetup.AddRuntimeObjects(scene, LaunchMode.TestFight, MapIds.BossTestLevelId,
                    active: false);
                return EditorSceneManager.SaveScene(scene, ScenePath);
            }
            finally
            {
                SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        /// <summary>Play Mode only. Makes the loaded map playable and starts the fight.</summary>
        public static bool PrepareMap(Scene map, BotTypeConfigAsset boss)
        {
            foreach (var root in map.GetRootGameObjects())
                foreach (var camera in root.GetComponentsInChildren<Camera>(true))
                    camera.gameObject.SetActive(false);

            SceneManager.SetActiveScene(map); // its lighting and fog
            Physics.SyncTransforms();

            var surface = new GameObject("NavMeshSurface").AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.All;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = ArenaSceneSetup.NavMeshLayers;
            surface.BuildNavMesh();

            AddMarkedPoints(map);
            if (!AddSpawnPoints(boss)) return false;

            var shared = SceneManager.GetSceneByPath(ScenePath).GetRootGameObjects();
            if (!shared.Any(root => root.GetComponent<AppBootstrap>() != null))
            {
                Debug.LogError($"[BossTest] No AppBootstrap in {ScenePath}. Delete the scene to rebuild it.");
                return false;
            }
            foreach (var root in shared) root.SetActive(true);
            return true;
        }

        // Generated maps cannot use game components, so they mark the spots with named empty objects.
        static void AddMarkedPoints(Scene map)
        {
            foreach (var root in map.GetRootGameObjects())
                foreach (var spot in root.GetComponentsInChildren<Transform>())
                {
                    if (spot.name == "PlayerSpawn") spot.gameObject.AddComponent<PlayerSpawnPoint>();
                    else if (spot.name == "BossSpawn") spot.gameObject.AddComponent<BotSpawnPoint>();
                }
        }

        // Points placed on the map win; whatever is missing is picked from the NavMesh.
        static bool AddSpawnPoints(BotTypeConfigAsset boss)
        {
            var bossPoint = Object.FindFirstObjectByType<BotSpawnPoint>();
            var playerPoint = Object.FindFirstObjectByType<PlayerSpawnPoint>();
            if (bossPoint == null || playerPoint == null)
            {
                if (!TryPickSpots(bossPoint, out var bossSpot, out var playerSpot))
                {
                    Debug.LogError("[BossTest] No floor to stand on: the map has no walkable NavMesh near y = 0.");
                    return false;
                }
                if (bossPoint == null)
                {
                    bossPoint = new GameObject("Boss").AddComponent<BotSpawnPoint>();
                    bossPoint.transform.position = bossSpot;
                }
                if (playerPoint == null)
                    new GameObject("Player").AddComponent<PlayerSpawnPoint>().transform.position = playerSpot;
            }

            bossPoint.config = boss;
            bossPoint.spawnChance = 1f;
            return true;
        }

        static bool TryPickSpots(BotSpawnPoint bossPoint, out Vector3 boss, out Vector3 player)
        {
            boss = player = default;
            var floor = NavMesh.CalculateTriangulation().vertices.Where(OnFloor).ToArray();
            if (floor.Length == 0) return false;

            var bounds = new Bounds(floor[0], Vector3.zero);
            foreach (var vertex in floor) bounds.Encapsulate(vertex);

            // About 200 spots on any map size.
            float step = Mathf.Max(2f, Mathf.Sqrt(bounds.size.x * bounds.size.z / 200f));
            var spots = new List<Vector3>();
            for (float x = bounds.min.x + step * 0.5f; x < bounds.max.x; x += step)
                for (float z = bounds.min.z + step * 0.5f; z < bounds.max.z; z += step)
                    if (NavMesh.SamplePosition(new Vector3(x, 0f, z), out var hit, 1f, NavMesh.AllAreas)
                        && OnFloor(hit.position))
                        spots.Add(hit.position);
            if (spots.Count == 0) return false;

            // Central spots first. Skip the ones walled off from most of the map.
            var center = bounds.center;
            var candidates = bossPoint != null
                ? new List<Vector3> { bossPoint.transform.position }
                : spots.OrderBy(s => (s - center).sqrMagnitude).Take(12).ToList();
            int best = 0;
            foreach (var candidate in candidates)
            {
                int reachable = 0;
                float longest = -1f;
                var farthest = candidate;
                foreach (var spot in spots)
                {
                    float length = PathLength(candidate, spot);
                    if (length < 0f) continue;
                    reachable++;
                    if (length <= longest) continue;
                    longest = length;
                    farthest = spot;
                }
                if (reachable <= best) continue;
                best = reachable;
                boss = candidate;
                player = farthest;
                if (reachable * 2 >= spots.Count) break;
            }
            return best > 0;
        }

        static bool OnFloor(Vector3 point) => Mathf.Abs(point.y) < ArenaSceneSetup.MaxFloorHeight;

        // -1 when there is no complete path.
        static float PathLength(Vector3 from, Vector3 to)
        {
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(from, to, NavMesh.AllAreas, path)
                || path.status != NavMeshPathStatus.PathComplete) return -1f;

            float length = 0f;
            var corners = path.corners;
            for (int i = 1; i < corners.Length; i++) length += Vector3.Distance(corners[i - 1], corners[i]);
            return length;
        }
    }
}
