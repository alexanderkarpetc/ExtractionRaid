using State;
using UnityEditor;
using UnityEngine;
using static Game.Editor.WeaponModelSetup;

namespace Game.Editor
{
    /// <summary>
    /// Builds the prefabs of the visible weapon mods from the Attachment meshes in Prefabs/Modules/Models,
    /// adds the mounts to the weapon prefabs, links the mods to their definitions and writes the import
    /// history batch. Mounts that already exist are kept, so they can be tuned in the prefabs by hand.
    /// </summary>
    public static class WeaponAttachmentSetup
    {
        const string DefinitionRoot = "Assets/Resources/WeaponBuilder/Attachments";
        const string Prefix = "Attachment_";
        const int WeaponLayer = 12;

        static readonly Color Red = new Color(1f, 0.16f, 0.10f);

        // Bounds as exported by build_attachments.py. Muzzle devices start at the barrel tip, optics at the rail foot.
        static Model[] Models()
        {
            var models = new[]
            {
                Define(Prefix + "MuzzleBrake", Accent.None, new Vector3(-0.026f, -0.023f, -0.040f), new Vector3(0.026f, 0.023f, 0.059f)),
                Define(Prefix + "PowerComp", Accent.Glow, new Vector3(-0.024f, -0.024f, -0.040f), new Vector3(0.024f, 0.024f, 0.054f)),
                Define(Prefix + "ScatterChoke", Accent.None, new Vector3(-0.033f, -0.030f, -0.040f), new Vector3(0.033f, 0.030f, 0.052f)),
                Define(Prefix + "AutoHeatSink", Accent.None, new Vector3(-0.031f, -0.025f, -0.042f), new Vector3(0.031f, 0.032f, 0.066f)),
                Define(Prefix + "RedDot", Accent.Glow, new Vector3(-0.022f, 0f, -0.034f), new Vector3(0.025f, 0.058f, 0.034f)),
                Define(Prefix + "SniperScope", Accent.None, new Vector3(-0.023f, 0f, -0.105f), new Vector3(0.024f, 0.061f, 0.112f)),
                Define(Prefix + "LaserFocusing", Accent.Glow, new Vector3(-0.025f, 0f, -0.050f), new Vector3(0.025f, 0.059f, 0.050f)),
            };
            models[4].Glow = models[6].Glow = Red;
            return models;
        }

        [MenuItem("Raid/Weapons/Build Weapon Attachments")]
        public static void Build()
        {
            var models = Models();

            // Nothing is changed in the prefabs until every mesh has been checked.
            foreach (var model in models)
                if (!TryLoadMesh(model)) return;

            foreach (var model in models)
            {
                BuildPrefab(model);
                LinkDefinition(model);
            }

            // The same positions as MUZZLE and OPTIC in build_attachments.py, relative to the parent.
            AddMount("Module_Delivery_BallisticPistol", null, "MuzzleMount", 0.018f, 0.082f, 0.80f);
            AddMount("Module_Delivery_SingleAction",    null, "MuzzleMount", 0.007f, 0.138f, 1f);
            AddMount("Module_Delivery_Auto",            null, "MuzzleMount", 0.004f, 0.302f, 1f);
            AddMount("Module_Delivery_Scatter",         null, "MuzzleMount", 0.009f, 0.412f, 1.25f);
            AddMount("Module_Delivery_LeverAction",     null, "MuzzleMount", 0.012f, 0.515f, 0.85f);
            AddMount("Module_Payload_BallisticPistol", "KickGroup", "OpticMount", 0.0375f, -0.030f, 0.80f);
            AddMount("Module_Payload_BallisticRound",  "KickGroup", "OpticMount", 0.0505f,  0.005f, 1f);
            AddMount("Module_Payload_LaserCharge",     "KickGroup", "OpticMount", 0.0575f,  0f,     1f);

            AssetDatabase.SaveAssets();
            Debug.Log($"[WeaponAttachments] Built {models.Length} mods and the mounts of 8 weapon prefabs.");
            WriteHistory(models, "weapon-attachments", "Моди зброї: приціли та дулові насадки", "build_attachments.py");
        }

        static void BuildPrefab(Model model)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(model.PrefabPath);
            model.Before = existing == null ? "—" : Triangles(existing.GetComponent<MeshFilter>().sharedMesh).ToString();

            var root = existing != null ? PrefabUtility.LoadPrefabContents(model.PrefabPath) : new GameObject(model.Name);
            try
            {
                if (existing == null)
                {
                    root.layer = WeaponLayer;
                    root.AddComponent<MeshFilter>();
                    root.AddComponent<MeshRenderer>();
                }
                root.GetComponent<MeshFilter>().sharedMesh = model.Mesh;
                root.GetComponent<MeshRenderer>().sharedMaterials = BuildMaterials(model);

                // WeaponView moves the muzzle point here.
                if (Definition(model).Slot == AttachmentSlot.Muzzle && root.transform.Find("MuzzleTip") == null)
                    AddChild(root.transform, "MuzzleTip").localPosition = new Vector3(0f, 0f, model.Max.z + 0.01f);

                PrefabUtility.SaveAsPrefabAsset(root, model.PrefabPath);
            }
            finally
            {
                if (existing != null) PrefabUtility.UnloadPrefabContents(root);
                else Object.DestroyImmediate(root);
            }
        }

        static AttachmentDefinition Definition(Model model)
            => AssetDatabase.LoadAssetAtPath<AttachmentDefinition>(
                $"{DefinitionRoot}/{model.Name.Substring(Prefix.Length)}.asset");

        static void LinkDefinition(Model model)
        {
            var definition = new SerializedObject(Definition(model));
            definition.FindProperty("_modelPrefab").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<GameObject>(model.PrefabPath);
            definition.ApplyModifiedProperties();
        }

        static void AddMount(string prefabName, string parentName, string mountName, float y, float z, float scale)
        {
            string path = $"{ModuleRoot}/{prefabName}.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var parent = parentName == null ? root.transform : root.transform.Find(parentName);
                if (parent.Find(mountName) != null) return;

                var mount = AddChild(parent, mountName);
                mount.localPosition = new Vector3(0f, y, z);
                mount.localScale = Vector3.one * scale;
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static Transform AddChild(Transform parent, string name)
        {
            var child = new GameObject(name) { layer = WeaponLayer }.transform;
            child.SetParent(parent, false);
            return child;
        }
    }
}
