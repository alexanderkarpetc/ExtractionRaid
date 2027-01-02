using System.Collections.Generic;
using System.Linq;
using Constants;
using State;
using UnityEditor;
using UnityEngine;
using static Game.Editor.WeaponModelSetup;

namespace Game.Editor
{
    /// <summary>
    /// Builds the grenade prefabs from Prefabs/Grenades/Models, sets their icons, adds balance
    /// rows and shop stock, and writes the import history batches. Prefabs, rows, stock and materials that
    /// already exist are kept, so it is safe to run again.
    /// </summary>
    public static class GrenadeSetup
    {
        const string Root = "Assets/Resources/Prefabs/Grenades";
        const string IconRoot = "Assets/Resources/UI/GrenadeIcons";
        const string BalancePath = "Assets/Resources/Configs/ItemBalance.asset";
        const string ShopPath = "Assets/Resources/Configs/Shops/ShopAL.asset";

        // Drawn larger than life so the silhouette reads from the gameplay camera.
        const float Scale = 2.2f;

        // The frag grenade has had its row and stock from the start.
        static readonly (GrenadeSpec Spec, int Price, float DropWeight, int ShopQuantity)[] Economy =
        {
            (GrenadeCatalog.Shock, 95, 15f, 3),
            (GrenadeCatalog.Fire, 95, 15f, 3),
            (GrenadeCatalog.Impact, 180, 6f, 1),
        };

        // Bounds as exported by build_grenades.py.
        static Model[] Models() => new[]
        {
            Grenade(GrenadeCatalog.Frag, Accent.None, new Vector3(-0.047f, -0.056f, -0.047f), new Vector3(0.047f, 0.078f, 0.056f)),
            Grenade(GrenadeCatalog.Shock, Accent.Glow, new Vector3(-0.035f, -0.060f, -0.039f), new Vector3(0.035f, 0.079f, 0.050f)),
            Grenade(GrenadeCatalog.Fire, Accent.Glow, new Vector3(-0.047f, -0.056f, -0.047f), new Vector3(0.047f, 0.087f, 0.047f)),
            Grenade(GrenadeCatalog.Impact, Accent.None, new Vector3(-0.052f, -0.052f, -0.051f), new Vector3(0.045f, 0.070f, 0.051f)),
        };

        static Model Grenade(GrenadeSpec spec, Accent accent, Vector3 min, Vector3 max)
        {
            var model = Define(spec.ItemId, accent, min, max);
            model.ModelFolder = Root + "/Models";
            model.MaterialFolder = Root + "/Materials";
            model.PrefabFolder = Root;
            model.Scale = Scale;
            model.Glow = spec.Color;
            model.Colliders = "BoxCollider";
            return model;
        }

        [MenuItem("Raid/Weapons/Set Up Grenades")]
        public static void Run()
        {
            AssetDatabase.Refresh();

            var models = Models();
            foreach (var model in models)
                if (!TryLoadMesh(model)) return;

            if (!AssetDatabase.IsValidFolder(Root + "/Materials")) AssetDatabase.CreateFolder(Root, "Materials");
            var built = models.Where(BuildPrefab).ToArray();

            var icons = new Dictionary<string, Sprite>();
            foreach (var model in models)
            {
                var icon = GameEditor.ArmorPrefabBuilder.ImportIcon($"{IconRoot}/Icon_{model.Name}.png");
                if (icon != null) icons[model.Name] = icon;
            }
            int assigned = GameEditor.ArmorPrefabBuilder.AssignIcons(icons, replace: true);

            int added = 0;
            foreach (var (spec, price, dropWeight, quantity) in Economy)
            {
                added += AddBalanceRow(spec.ItemId, price, dropWeight);
                added += AddStock(spec.ItemId, quantity);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[Grenades] Prefabs built: {built.Length}, icons set: {assigned}, config rows added: {added}.");
            if (built.Length == 0) return;
            bool onlyImpact = built.Length == 1 && built[0].Name == GrenadeCatalog.Impact.ItemId;
            WriteHistory(built, onlyImpact ? "impact-grenade" : "grenades",
                onlyImpact ? "Контактна граната" : "Гранати", "build_grenades.py");
        }

        static bool BuildPrefab(Model model)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(model.PrefabPath) != null) return false;
            model.Before = "—";

            var go = new GameObject(model.Name);
            go.transform.localScale = Vector3.one * Scale;
            go.AddComponent<MeshFilter>().sharedMesh = model.Mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = BuildMaterials(model);
            // A box does not roll like a ball.
            var box = go.AddComponent<BoxCollider>();
            box.center = model.Mesh.bounds.center;
            box.size = model.Mesh.bounds.size;
            PrefabUtility.SaveAsPrefabAsset(go, model.PrefabPath);
            Object.DestroyImmediate(go);
            return true;
        }

        static int AddBalanceRow(string itemId, int price, float dropWeight)
        {
            var balance = new SerializedObject(AssetDatabase.LoadAssetAtPath<ItemBalanceAsset>(BalancePath));
            var row = AddEntry(balance.FindProperty("_entries"), "DefinitionId", itemId);
            if (row == null) return 0;

            row.FindPropertyRelative("Price").intValue = price;
            row.FindPropertyRelative("DropWeight").floatValue = dropWeight;
            row.FindPropertyRelative("MinDropCount").intValue = 1;
            row.FindPropertyRelative("MaxDropCount").intValue = 1;
            balance.ApplyModifiedProperties();
            return 1;
        }

        static int AddStock(string itemId, int quantity)
        {
            var shop = new SerializedObject(AssetDatabase.LoadAssetAtPath<ShopDefinitionAsset>(ShopPath));
            var entry = AddEntry(shop.FindProperty("Stock"), "ItemDefId", itemId);
            if (entry == null) return 0;

            entry.FindPropertyRelative("WeaponPreset").objectReferenceValue = null;
            entry.FindPropertyRelative("Quantity").intValue = quantity;
            shop.ApplyModifiedProperties();
            return 1;
        }

        // Null when the list already has this item.
        static SerializedProperty AddEntry(SerializedProperty list, string idField, string itemId)
        {
            for (int i = 0; i < list.arraySize; i++)
                if (list.GetArrayElementAtIndex(i).FindPropertyRelative(idField).stringValue == itemId) return null;

            list.arraySize++;
            var entry = list.GetArrayElementAtIndex(list.arraySize - 1);
            entry.FindPropertyRelative(idField).stringValue = itemId;
            return entry;
        }
    }
}
