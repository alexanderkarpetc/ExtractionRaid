using System.Collections.Generic;
using System.IO;
using System.Linq;
using Constants;
using Quests;
using State;
using UnityEditor;
using UnityEngine;

namespace GameEditor
{
    /// <summary>
    /// Creates the content behind the lever rifle and the ammo catalog: the delivery asset with
    /// its barrel, item icons, balance rows, and calibers in shops, crates and quest rewards.
    /// Only adds what is missing, so hand-tuned numbers survive and it is safe to run again.
    /// </summary>
    public static class LeverRifleAndAmmoSetup
    {
        const string DeliveryId = "LeverAction";
        const string DeliveryPath = "Assets/Resources/WeaponBuilder/Deliveries/LeverAction.asset";
        const string DatabasePath = "Assets/Resources/WeaponBuilder/CoreDefinitionDatabase.asset";
        const string BarrelPath = "Assets/Resources/Prefabs/Modules/Module_Delivery_LeverAction.prefab";
        const string MaterialRoot = "Assets/Resources/Prefabs/Modules/Materials";
        const string IconRoot = "Assets/Resources/UI/AmmoIcons";
        const string Configs = "Assets/Resources/Configs";

        [MenuItem("Raid/Weapons/Set Up Lever Rifle and Ammo")]
        public static void Run()
        {
            AssetDatabase.Refresh();

            var delivery = EnsureDelivery();
            AddToDatabase(delivery);
            int icons = AssignIcons();
            int rows = AddBalanceRows();
            int prices = RaiseUltraPrices();
            int configs = UpdateConfigs();

            AssetDatabase.SaveAssets();
            Debug.Log($"[Ammo] Lever rifle ready. Icons set: {icons}, balance rows added: {rows}, " +
                      $"ultra prices raised: {prices}, " +
                      $"shops, crates and quests changed: {configs}.");
        }

        // ── Lever rifle ──────────────────────────────────────

        static DeliveryCoreDefinition EnsureDelivery()
        {
            var delivery = AssetDatabase.LoadAssetAtPath<DeliveryCoreDefinition>(DeliveryPath);
            if (delivery == null)
            {
                delivery = ScriptableObject.CreateInstance<DeliveryCoreDefinition>();
                AssetDatabase.CreateAsset(delivery, DeliveryPath);

                var created = new SerializedObject(delivery);
                created.FindProperty("_id").stringValue = DeliveryId;
                created.FindProperty("_formFactor").stringValue = "Lever Rifle";
                created.FindProperty("_pattern").intValue = (int)FiringPattern.LeverAction;
                WriteTiers(created.FindProperty("_statsByTier"));
                created.ApplyModifiedProperties();
            }

            var serialized = new SerializedObject(delivery);
            var barrel = serialized.FindProperty("_barrelPrefab");
            if (barrel.objectReferenceValue == null)
            {
                var existing = AssetDatabase.LoadAssetAtPath<GameObject>(BarrelPath);
                barrel.objectReferenceValue = existing != null ? existing : BuildBarrel();
                serialized.ApplyModifiedProperties();
            }
            EditorUtility.SetDirty(delivery);
            return delivery;
        }

        static void WriteTiers(SerializedProperty tiers)
        {
            // Common to Legendary, the same curve as the other deliveries.
            float[] power = { 0.5f, 0.53125f, 0.625f, 0.78125f, 1f };
            tiers.arraySize = power.Length;
            for (int i = 0; i < power.Length; i++)
            {
                float good = power[i], slow = 2f - good;
                var tier = tiers.GetArrayElementAtIndex(i);
                Set("FireInterval", 0.9f * slow);
                tier.FindPropertyRelative("ProjectilesPerShot").intValue = 1;
                Set("SpreadAngle", 0f);
                Set("ConeHalfAngle", 35f);
                Set("BodyRotationSpeed", 200f * good);
                Set("AimFollowSharpness", 7f * good);
                Set("RecoilKickForward", 4.5f * slow);
                Set("RecoilKickSide", 1.5f * slow);
                Set("RecoilRecoverySpeed", 2f * good);
                Set("EquipTime", 0.4f * slow);
                Set("UnequipTime", 0.25f * slow);
                tier.FindPropertyRelative("MagazineSize").intValue = Mathf.CeilToInt(8f * good);
                Set("ReloadTime", 2.4f * slow);
                // One round hits like a full shotgun volley, twice as fast in flight.
                Set("DamageMultiplier", 7f);
                Set("ProjectileSpeedMultiplier", 2f);

                void Set(string field, float value) => tier.FindPropertyRelative(field).floatValue = value;
            }
        }

        // Barrel, tube magazine, wooden fore-end, front sight and the lever loop under the receiver.
        static GameObject BuildBarrel()
        {
            var steel = BuildMaterial("Module_Mat_LeverAction", new Color(0.23f, 0.23f, 0.26f));
            var wood = BuildMaterial("Module_Mat_LeverAction_Wood", new Color(0.36f, 0.22f, 0.12f));

            var root = new GameObject("Module_Delivery_LeverAction");
            Part("DeliveryBarrelMesh", PrimitiveType.Cylinder, steel, new Vector3(0f, 0.012f, 0.25f),
                new Vector3(0.032f, 0.25f, 0.032f), 90f);
            Part("TubeMagazine", PrimitiveType.Cylinder, steel, new Vector3(0f, -0.020f, 0.21f),
                new Vector3(0.026f, 0.21f, 0.026f), 90f);
            Part("ForeEnd", PrimitiveType.Cube, wood, new Vector3(0f, -0.012f, 0.14f),
                new Vector3(0.052f, 0.052f, 0.20f), 0f);
            Part("FrontSight", PrimitiveType.Cube, steel, new Vector3(0f, 0.036f, 0.47f),
                new Vector3(0.008f, 0.020f, 0.016f), 0f);
            Part("LeverFront", PrimitiveType.Cube, steel, new Vector3(0f, -0.080f, -0.065f),
                new Vector3(0.014f, 0.060f, 0.010f), 0f);
            Part("LeverBottom", PrimitiveType.Cube, steel, new Vector3(0f, -0.110f, -0.110f),
                new Vector3(0.014f, 0.010f, 0.100f), 0f);
            Part("LeverBack", PrimitiveType.Cube, steel, new Vector3(0f, -0.080f, -0.155f),
                new Vector3(0.014f, 0.060f, 0.010f), 0f);

            // Projectiles leave from this height, like every other barrel.
            float spawnHeight = Dev.DevCheats.Config?.Parallax?.ProjectileSpawnHeight ?? 0f;
            var muzzle = new GameObject("MuzzlePoint");
            muzzle.transform.SetParent(root.transform, false);
            muzzle.transform.localPosition = new Vector3(0f, spawnHeight, 0.51f);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, BarrelPath);
            Object.DestroyImmediate(root);
            return prefab;

            void Part(string name, PrimitiveType shape, Material material, Vector3 position, Vector3 scale, float pitch)
            {
                var part = GameObject.CreatePrimitive(shape);
                part.name = name;
                Object.DestroyImmediate(part.GetComponent<Collider>());
                part.transform.SetParent(root.transform, false);
                part.transform.localPosition = position;
                part.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
                part.transform.localScale = scale;
                part.GetComponent<Renderer>().sharedMaterial = material;
            }
        }

        static Material BuildMaterial(string name, Color color)
        {
            string path = $"{MaterialRoot}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static void AddToDatabase(DeliveryCoreDefinition delivery)
        {
            var database = new SerializedObject(AssetDatabase.LoadAssetAtPath<CoreDefinitionDatabase>(DatabasePath));
            var deliveries = database.FindProperty("_deliveries");
            for (int i = 0; i < deliveries.arraySize; i++)
                if (deliveries.GetArrayElementAtIndex(i).objectReferenceValue == delivery) return;

            deliveries.arraySize++;
            deliveries.GetArrayElementAtIndex(deliveries.arraySize - 1).objectReferenceValue = delivery;
            database.ApplyModifiedProperties();
        }

        // ── Icons and balance ────────────────────────────────

        static int AssignIcons()
        {
            var icons = new Dictionary<string, Sprite>();
            foreach (var guid in AssetDatabase.FindAssets("Icon_ t:Texture2D", new[] { IconRoot }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var sprite = ArmorPrefabBuilder.ImportIcon(path);
                if (sprite != null) icons[Path.GetFileNameWithoutExtension(path).Substring("Icon_".Length)] = sprite;
            }
            // The two older rounds get the new look too, so all of them read as one set.
            return ArmorPrefabBuilder.AssignIcons(icons, replace: true);
        }

        static int AddBalanceRows()
        {
            var balance = new SerializedObject(
                AssetDatabase.LoadAssetAtPath<ItemBalanceAsset>($"{Configs}/ItemBalance.asset"));
            var entries = balance.FindProperty("_entries");
            var known = new HashSet<string>();
            for (int i = 0; i < entries.arraySize; i++)
                known.Add(entries.GetArrayElementAtIndex(i).FindPropertyRelative("DefinitionId").stringValue);

            int added = 0;
            foreach (var def in ItemDefinition.Registry.Values
                         .Where(d => d.Category == ItemCategory.Ammo || d.Id == DeliveryId))
            {
                if (!known.Add(def.Id)) continue;

                // A stack found in a crate: a sixth to a half of a full one, less for better rounds.
                int tier = Mathf.Max(1, def.AmmoTier);
                int min = Mathf.Max(1, def.MaxStackSize / (6 * tier));
                int max = Mathf.Max(1, def.MaxStackSize / (2 * tier));

                entries.arraySize++;
                var row = entries.GetArrayElementAtIndex(entries.arraySize - 1);
                row.FindPropertyRelative("DefinitionId").stringValue = def.Id;
                row.FindPropertyRelative("Price").intValue = def.Value;
                row.FindPropertyRelative("DropWeight").floatValue = ItemBalanceAsset.DefaultDropWeight(def);
                row.FindPropertyRelative("MinDropCount").intValue = min;
                row.FindPropertyRelative("MaxDropCount").intValue = max;
                added++;
            }
            balance.ApplyModifiedProperties();
            return added;
        }

        // Ultra rounds were first priced at 8x the standard one; rows tuned by hand since stay.
        static int RaiseUltraPrices()
        {
            const int oldFactor = 8;
            var balance = new SerializedObject(
                AssetDatabase.LoadAssetAtPath<ItemBalanceAsset>($"{Configs}/ItemBalance.asset"));
            var entries = balance.FindProperty("_entries");
            int raised = 0;
            for (int i = 0; i < entries.arraySize; i++)
            {
                var row = entries.GetArrayElementAtIndex(i);
                var def = ItemDefinition.Get(row.FindPropertyRelative("DefinitionId").stringValue);
                if (def == null || def.AmmoTier != AmmoCatalog.TierCount) continue;

                var price = row.FindPropertyRelative("Price");
                if (price.intValue != ItemDefinition.Get(def.AmmoType).Value * oldFactor) continue;
                price.intValue = def.Value;
                raised++;
            }
            balance.ApplyModifiedProperties();
            return raised;
        }

        // ── Shops, crates, quests ────────────────────────────

        static int UpdateConfigs()
        {
            int changed = 0;

            // Open from the start, so no gun is left without ammo.
            changed += Stock("ShopBastion", "Ammo_Pistol", 60);
            changed += Stock("ShopBastion", "Ammo_Shotgun", 30);
            changed += Stock("ShopBastion", "Ammo_Lever", 20);
            changed += Stock("ShopBastion", "Ammo_EnergyPistol", 30);
            changed += Stock("ShopBastion", "Ammo_EnergyShotgun", 20);
            changed += Stock("ShopBastion", "Ammo_EnergyLever", 12);

            // These crates come with, or before, the starting pistol.
            foreach (var crate in new[] { "AmmoBox Start", "StartAmmoBox" })
            {
                changed += SwapDrop(crate, "Ammo_Pistol", keepFirst: false);
                changed += SwapDrop(crate, "Ammo_Pistol", keepFirst: false, list: "_pool");
            }
            // An elite rifle with two stacks of the same round: the second becomes the better one.
            changed += SwapDrop("TestGoodEquip", "Ammo_Rifle_Advanced", keepFirst: true);

            changed += SwapReward("BallisticShotgunQuest", "Ammo_Shotgun", 30);
            changed += SwapReward("FirstBloodQuest", "Ammo_Pistol", 60);
            changed += SwapReward("GoodBusinessQuest", "Ammo_Pistol", 30);
            return changed;
        }

        static int Stock(string shop, string itemId, int quantity)
        {
            var asset = AssetDatabase.LoadAssetAtPath<ShopDefinitionAsset>($"{Configs}/Shops/{shop}.asset");
            if (asset == null) return Missing(shop);

            var serialized = new SerializedObject(asset);
            var stock = serialized.FindProperty("Stock");
            for (int i = 0; i < stock.arraySize; i++)
                if (stock.GetArrayElementAtIndex(i).FindPropertyRelative("ItemDefId").stringValue == itemId) return 0;

            stock.arraySize++;
            var entry = stock.GetArrayElementAtIndex(stock.arraySize - 1);
            entry.FindPropertyRelative("ItemDefId").stringValue = itemId;
            entry.FindPropertyRelative("WeaponPreset").objectReferenceValue = null;
            entry.FindPropertyRelative("Quantity").intValue = quantity;
            serialized.ApplyModifiedProperties();
            return 1;
        }

        static int SwapDrop(string container, string itemId, bool keepFirst,
            string list = "_guaranteedDrops")
        {
            var asset = AssetDatabase.LoadAssetAtPath<ContainerTypeConfigAsset>($"{Configs}/Containers/{container}.asset");
            if (asset == null) return Missing(container);

            var serialized = new SerializedObject(asset);
            var drops = serialized.FindProperty(list);
            for (int i = 0; i < drops.arraySize; i++)
            {
                var id = drops.GetArrayElementAtIndex(i).FindPropertyRelative("definitionId");
                if (id.stringValue != "Ammo_Rifle") continue;
                if (keepFirst)
                {
                    keepFirst = false;
                    continue;
                }
                id.stringValue = itemId;
                serialized.ApplyModifiedProperties();
                return 1;
            }
            return 0;
        }

        static int SwapReward(string quest, string itemId, int count)
        {
            var asset = AssetDatabase.LoadAssetAtPath<QuestDefinition>($"Assets/Resources/Quests/{quest}.asset");
            if (asset == null) return Missing(quest);

            var serialized = new SerializedObject(asset);
            var rewards = serialized.FindProperty("Rewards");
            for (int i = 0; i < rewards.arraySize; i++)
            {
                var reward = rewards.GetArrayElementAtIndex(i);
                var id = reward.FindPropertyRelative("ItemId");
                if (id.stringValue != "Ammo_Rifle") continue;
                id.stringValue = itemId;
                reward.FindPropertyRelative("Count").intValue = count;
                serialized.ApplyModifiedProperties();
                return 1;
            }
            return 0;
        }

        static int Missing(string name)
        {
            Debug.LogWarning($"[Ammo] {name} not found, skipped.");
            return 0;
        }
    }
}
