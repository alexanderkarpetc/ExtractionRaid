using System.Collections.Generic;
using System.IO;
using System.Linq;
using Constants;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameEditor
{
    /// <summary>
    /// Turns the armor exports in <see cref="SourceRoot"/> into game-ready pieces: import settings,
    /// material, Prefabs/Armor prefab and inventory icon. Each set is a subfolder holding, per item
    /// id "Helmet_X" / "Armor_X": SM_{id}.fbx, T_{id}_BaseColor.png and Icon_{id}.png.
    /// A repaint listed in <see cref="Repaints"/> has no model: only its texture and icon.
    /// A second submesh is treated as see-through visor glass.
    /// Existing prefabs and icons are left alone, so the menu item is safe to run again.
    /// </summary>
    public static class ArmorPrefabBuilder
    {
        const string SourceRoot = "Assets/Resources/Character/Equipment";
        const string PrefabRoot = "Assets/Resources/Prefabs/Armor";
        const string TemplateMaterial = SourceRoot + "/Steel/M_Helmet_Steel.mat";
        const string GlassMaterial = SourceRoot + "/M_HelmetGlass.mat";
        const string IconRegistry = "Assets/Resources/Configs/ItemIconRegistry.asset";

        // Elite set folder -> the standard models it repaints (the texture uses the same UVs).
        static readonly (string Set, string Helmet, string Armor)[] Repaints =
        {
            ("AlleyCat", "HardHat/SM_Helmet_HardHat", "Scrap/SM_Armor_Scrap"),
            ("Lynx", "Steel/SM_Helmet_Steel", "Flak/SM_Armor_Flak"),
            ("Tiger", "Tactical/SM_Helmet_Tactical", "PlateCarrier/SM_Armor_PlateCarrier"),
            ("Panther", "Ranger/SM_Helmet_Ranger", "Ranger/SM_Armor_Ranger"),
            ("Jaguar", "Riot/SM_Helmet_Riot", "HeavyPlate/SM_Armor_HeavyPlate"),
            ("Hellcat", "Juggernaut/SM_Helmet_Juggernaut", "Juggernaut/SM_Armor_Juggernaut"),
        };

        [MenuItem("Raid/Art/Build Armor Prefabs")]
        public static void Build()
        {
            AssetDatabase.Refresh();
            var built = new List<string>();
            var icons = new Dictionary<string, Sprite>();

            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { SourceRoot }))
            {
                string modelPath = AssetDatabase.GUIDToAssetPath(guid);
                string stem = Path.GetFileNameWithoutExtension(modelPath);
                if (!stem.StartsWith("SM_")) continue;

                string id = stem.Substring(3);
                BuildPiece(id, Path.GetDirectoryName(modelPath).Replace('\\', '/'), modelPath, built, icons);
            }

            foreach (var (set, helmet, armor) in Repaints)
            {
                string folder = $"{SourceRoot}/{set}";
                BuildPiece($"Helmet_{set}", folder, $"{SourceRoot}/{helmet}.fbx", built, icons);
                BuildPiece($"Armor_{set}", folder, $"{SourceRoot}/{armor}.fbx", built, icons);
            }

            int assigned = AssignIcons(icons);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Armor] Prefabs built: {(built.Count > 0 ? string.Join(", ", built) : "none")}. " +
                      $"Icons assigned: {assigned}.");
        }

        static void BuildPiece(string id, string folder, string modelPath, List<string> built,
            Dictionary<string, Sprite> icons)
        {
            var icon = ImportIcon($"{folder}/Icon_{id}.png");
            if (icon != null) icons[id] = icon;

            string prefabPath = $"{PrefabRoot}/{id}.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) != null) return;

            var mesh = ImportMesh(modelPath);
            var material = BuildMaterial($"{folder}/M_{id}.mat", $"{folder}/T_{id}_BaseColor.png");
            if (mesh == null || material == null)
            {
                Debug.LogError($"[Armor] {id}: mesh, texture or template material is missing, skipped.");
                return;
            }

            // Vertices are authored in socket space, so the prefab root stays at identity.
            var go = new GameObject(id);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = MaterialsFor(mesh, material);
            PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            Object.DestroyImmediate(go);
            built.Add(id);
        }

        static Mesh ImportMesh(string path)
        {
            if (AssetImporter.GetAtPath(path) is not ModelImporter importer) return null;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importAnimation = false;
            importer.importNormals = ModelImporterNormals.Import;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().FirstOrDefault();
        }

        static Material BuildMaterial(string path, string texturePath)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            var template = AssetDatabase.LoadAssetAtPath<Material>(TemplateMaterial);
            if (texture == null || template == null) return null;

            // Same character shader and settings as the first helmet of the set.
            var material = new Material(template);
            foreach (var property in new[] { "_BaseMap", "_MainTex", "_Texture" })
                if (material.HasProperty(property)) material.SetTexture(property, texture);
            foreach (var property in new[] { "_BaseColor", "_Color" })
                if (material.HasProperty(property)) material.SetColor(property, Color.white);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        // The visor is always the smaller submesh, so this does not depend on import order.
        static Material[] MaterialsFor(Mesh mesh, Material body)
        {
            if (mesh.subMeshCount < 2) return new[] { body };
            var glass = BuildGlass();
            return mesh.GetIndexCount(0) >= mesh.GetIndexCount(1)
                ? new[] { body, glass }
                : new[] { glass, body };
        }

        static Material BuildGlass()
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(GlassMaterial);
            if (existing != null) return existing;

            var glass = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            glass.SetFloat("_Surface", 1f);
            glass.SetFloat("_Blend", 0f);
            glass.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            glass.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            glass.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            glass.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            glass.SetFloat("_ZWrite", 0f);
            glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            glass.SetOverrideTag("RenderType", "Transparent");
            glass.SetShaderPassEnabled("ShadowCaster", false);
            glass.SetShaderPassEnabled("DepthOnly", false);
            glass.renderQueue = (int)RenderQueue.Transparent;
            glass.SetColor("_BaseColor", new Color(0.70f, 0.87f, 0.92f, 0.30f));
            glass.SetFloat("_Smoothness", 0.85f);
            AssetDatabase.CreateAsset(glass, GlassMaterial);
            return glass;
        }

        internal static Sprite ImportIcon(string path)
        {
            if (AssetImporter.GetAtPath(path) is not TextureImporter importer) return null;
            if (importer.textureType != TextureImporterType.Sprite ||
                importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        internal static int AssignIcons(Dictionary<string, Sprite> icons, bool replace = false)
        {
            var registry = AssetDatabase.LoadAssetAtPath<ItemIconRegistryAsset>(IconRegistry);
            if (registry == null || icons.Count == 0) return 0;

            var serialized = new SerializedObject(registry);
            var entries = serialized.FindProperty("_entries");
            int assigned = 0;

            foreach (var pair in icons)
            {
                SerializedProperty entry = null;
                for (int i = 0; i < entries.arraySize && entry == null; i++)
                {
                    var candidate = entries.GetArrayElementAtIndex(i);
                    if (candidate.FindPropertyRelative("DefinitionId").stringValue == pair.Key) entry = candidate;
                }

                if (entry == null)
                {
                    entries.InsertArrayElementAtIndex(entries.arraySize);
                    entry = entries.GetArrayElementAtIndex(entries.arraySize - 1);
                    entry.FindPropertyRelative("DefinitionId").stringValue = pair.Key;
                    entry.FindPropertyRelative("Icon").objectReferenceValue = null;
                }

                var icon = entry.FindPropertyRelative("Icon");
                if (icon.objectReferenceValue == pair.Value
                    || (icon.objectReferenceValue != null && !replace)) continue;
                icon.objectReferenceValue = pair.Value;
                assigned++;
            }

            serialized.ApplyModifiedProperties();
            return assigned;
        }
    }
}
