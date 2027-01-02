using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using State;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Puts the weapon meshes from Prefabs/Modules/Models into the module prefabs, builds the ballistic
    /// pistol pair and writes the import history batch. Sockets, muzzles and grips already authored in the
    /// prefabs are kept. Safe to run again after re-exporting the models.
    /// </summary>
    public static class WeaponModelSetup
    {
        internal const string ModuleRoot    = "Assets/Resources/Prefabs/Modules";
        const string ModelRoot     = ModuleRoot + "/Models";
        const string MaterialRoot  = ModuleRoot + "/Materials";
        const string MagazinePath  = "Assets/Resources/Prefabs/Magazines/Magazine.prefab";
        const string BallisticPath = "Assets/Resources/WeaponBuilder/Payloads/BallisticRound.asset";
        const string HistoryRoot   = "AssetCatalog/imports";

        const string Ballistic    = "Module_Payload_BallisticRound";
        const string Laser        = "Module_Payload_LaserCharge";
        const string PistolBase   = "Module_Payload_BallisticPistol";
        const string PistolBarrel = "Module_Delivery_BallisticPistol";
        const string Magazine     = "Magazine";

        // The dropped magazine is drawn larger than life so it reads from the gameplay camera.
        const float MagazineScale = 1.6f;

        internal enum Accent { None, Barrel, Glow }

        internal sealed class Model
        {
            public string  Name;
            public string  CopyFrom;
            public Accent  Accent;
            public Vector3 Min, Max;
            public Mesh    Mesh;
            public string  Before;
            public Color   Glow = new Color(0.25f, 0.95f, 0.80f);

            // Other model sets keep their files elsewhere.
            public string ModelFolder = ModelRoot, MaterialFolder = MaterialRoot, PrefabFolder = ModuleRoot;
            public float  Scale = 1f;
            public string Colliders = "Немає";

            public string PrefabPath => Name == Magazine ? MagazinePath : $"{PrefabFolder}/{Name}.prefab";
        }

        internal static Model Define(string name, Accent accent, Vector3 min, Vector3 max, string copyFrom = null)
            => new Model { Name = name, Accent = accent, Min = min, Max = max, CopyFrom = copyFrom };

        // Bounds of the exported meshes in Unity space, used to catch a wrong scale or axis on import.
        static Model[] Models() => new[]
        {
            Define(Ballistic, Accent.None, new Vector3(-0.034f, -0.148f, -0.100f), new Vector3(0.054f, 0.064f, 0.100f)),
            Define(Laser, Accent.Glow, new Vector3(-0.039f, -0.148f, -0.104f), new Vector3(0.040f, 0.071f, 0.100f)),
            Define("Module_Delivery_SingleAction", Accent.Barrel, new Vector3(-0.033f, -0.032f, -0.006f), new Vector3(0.033f, 0.043f, 0.120f)),
            Define("Module_Delivery_Auto", Accent.Barrel, new Vector3(-0.033f, -0.166f, -0.398f), new Vector3(0.033f, 0.046f, 0.300f)),
            Define("Module_Delivery_Scatter", Accent.Barrel, new Vector3(-0.036f, -0.116f, -0.413f), new Vector3(0.033f, 0.034f, 0.400f)),
            Define("Module_Delivery_LeverAction", Accent.Barrel, new Vector3(-0.033f, -0.172f, -0.413f), new Vector3(0.033f, 0.050f, 0.500f)),
            Define(PistolBase, Accent.None, new Vector3(-0.023f, -0.147f, -0.114f), new Vector3(0.023f, 0.049f, 0.160f), Ballistic),
            Define(PistolBarrel, Accent.Barrel, new Vector3(-0.014f, -0.008f, 0.050f), new Vector3(0.014f, 0.032f, 0.080f), "Module_Delivery_SingleAction"),
            Define(Magazine, Accent.None, new Vector3(-0.015f, -0.065f, -0.034f), new Vector3(0.015f, 0.055f, 0.042f)),
        };

        [MenuItem("Raid/Weapons/Build Weapon Models")]
        public static void Build()
        {
            var models = Models();

            // Nothing is changed in the prefabs until every mesh has been checked.
            foreach (var model in models)
                if (!TryLoadMesh(model)) return;

            foreach (var model in models) UpdatePrefab(model);
            WirePistol();
            AssetDatabase.SaveAssets();
            Debug.Log($"[WeaponModels] Built {models.Length} prefabs, {models.Sum(m => Triangles(m.Mesh))} triangles in total.");

            WriteHistory(models, "modular-weapons", "Модульна зброя", "build_weapons.py");
        }

        // ── Import ───────────────────────────────────────────

        internal static bool TryLoadMesh(Model model)
        {
            string path = $"{model.ModelFolder}/SM_{model.Name}.fbx";
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError($"[WeaponModels] Model not found: {path}");
                return false;
            }

            importer.globalScale        = 1f;
            importer.useFileScale       = true;
            importer.importNormals      = ModelImporterNormals.Import;
            importer.importTangents     = ModelImporterTangents.None;
            importer.meshCompression    = ModelImporterMeshCompression.Off;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.animationType      = ModelImporterAnimationType.None;
            importer.importAnimation    = false;
            importer.importCameras      = false;
            importer.importLights       = false;
            importer.addCollider        = false;
            importer.isReadable         = false;
            importer.SaveAndReimport();

            model.Mesh = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().FirstOrDefault();
            int subMeshes = model.Accent == Accent.None ? 1 : 2;
            if (model.Mesh == null || model.Mesh.subMeshCount != subMeshes)
            {
                Debug.LogError($"[WeaponModels] {path}: expected a mesh with {subMeshes} submesh(es), " +
                               $"got {(model.Mesh == null ? "none" : model.Mesh.subMeshCount.ToString())}. Prefabs were not changed.");
                return false;
            }

            var bounds = model.Mesh.bounds;
            if ((bounds.min - model.Min).magnitude > 0.004f || (bounds.max - model.Max).magnitude > 0.004f)
            {
                Debug.LogError($"[WeaponModels] {path}: bounds {bounds.min:F3}..{bounds.max:F3} differ from " +
                               $"the expected {model.Min:F3}..{model.Max:F3}. Prefabs were not changed.");
                return false;
            }
            return true;
        }

        // ── Materials ────────────────────────────────────────

        internal static Material[] BuildMaterials(Model model)
        {
            var body = BuildMaterial(model, "", Color.black, 0f);
            if (model.Accent == Accent.None) return new[] { body };

            // WeaponView drives the emission colour of the barrel from its heat, so it starts black.
            var accent = model.Accent == Accent.Barrel
                ? BuildMaterial(model, "_Barrel", Color.black, 1f)
                : BuildMaterial(model, "_Glow", model.Glow, 1.5f);

            // The accent is always the smaller submesh, whichever order the importer kept.
            bool accentFirst = model.Mesh.GetIndexCount(0) < model.Mesh.GetIndexCount(1);
            return accentFirst ? new[] { accent, body } : new[] { body, accent };
        }

        static Material BuildMaterial(Model model, string suffix, Color emission, float brightness)
        {
            string path = $"{model.MaterialFolder}/M_{model.Name}{suffix}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;

            material = new Material(Shader.Find("ExtractShaders/VibeCharacterShader"));
            material.SetTexture("_Texture", AssetDatabase.LoadAssetAtPath<Texture2D>($"{model.ModelFolder}/T_{model.Name}_BaseColor.png"));
            material.SetFloat("_Saturate", 1.1f);
            // The shader averages the plain and the tinted colour, so a neutral tint needs full strength.
            material.SetColor("_Color2", Color.white);
            material.SetFloat("_ColorStreng", 1f);
            material.SetColor("_ColorEmission", emission);
            material.SetFloat("_BrightnessEmission", brightness);
            CopyXRay(material);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static void CopyXRay(Material target)
        {
            var source = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialRoot}/Module_Mat_BallisticRound.mat");
            if (source == null) return;

            foreach (var name in new[] { "_XRayAlpha", "_XRayRimPower", "_XRayRimStrength" })
                if (source.HasProperty(name) && target.HasProperty(name)) target.SetFloat(name, source.GetFloat(name));
            if (source.HasProperty("_XRayColor") && target.HasProperty("_XRayColor"))
                target.SetColor("_XRayColor", source.GetColor("_XRayColor"));
        }

        // ── Prefabs ──────────────────────────────────────────

        static void UpdatePrefab(Model model)
        {
            bool created = false;
            if (model.CopyFrom != null && AssetDatabase.LoadAssetAtPath<GameObject>(model.PrefabPath) == null)
                created = AssetDatabase.CopyAsset($"{ModuleRoot}/{model.CopyFrom}.prefab", model.PrefabPath);

            var materials = BuildMaterials(model);
            var root = PrefabUtility.LoadPrefabContents(model.PrefabPath);
            try
            {
                root.name = model.Name;
                var filters = root.GetComponentsInChildren<MeshFilter>(true);
                model.Before = created ? "—" : filters.Sum(f => Triangles(f.sharedMesh)).ToString();

                string holderName = model.Name.StartsWith("Module_Payload") ? "PayloadBaseMesh"
                    : model.Name == Magazine ? Magazine : "DeliveryBarrelMesh";
                var holder = filters.First(f => f.name == holderName);
                bool firstTime = holder.sharedMesh != model.Mesh;

                foreach (var filter in filters)
                    if (filter != holder) UnityEngine.Object.DestroyImmediate(filter.gameObject);

                holder.sharedMesh = model.Mesh;
                holder.GetComponent<MeshRenderer>().sharedMaterials = materials;

                if (model.Name == Magazine)
                {
                    if (firstTime) holder.transform.localScale = Vector3.one * MagazineScale;
                    var box = holder.GetComponent<BoxCollider>();
                    box.center = model.Mesh.bounds.center;
                    box.size   = model.Mesh.bounds.size;
                }
                else
                {
                    holder.transform.localPosition = Vector3.zero;
                    holder.transform.localRotation = Quaternion.identity;
                    holder.transform.localScale    = Vector3.one;
                }

                if (model.Name == Laser) MoveLaserGrip(root.transform);
                if (model.Name == PistolBarrel && created)
                {
                    var muzzle = root.transform.Find("MuzzlePoint");
                    muzzle.localPosition = new Vector3(0f, muzzle.localPosition.y, model.Max.z + 0.01f);
                }

                PrefabUtility.SaveAsPrefabAsset(root, model.PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // The placeholder hand target sat in front of the grip. Both bodies now share one grip shape.
        static void MoveLaserGrip(Transform root)
        {
            var grip = root.Find("KickGroup/RightHandGrip");
            if ((grip.localPosition - new Vector3(0f, -0.05f, 0.05f)).magnitude > 0.001f) return;

            var source = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModuleRoot}/{Ballistic}.prefab")
                .transform.Find("KickGroup/RightHandGrip");
            grip.localPosition = source.localPosition;
            grip.localRotation = source.localRotation;
        }

        static void WirePistol()
        {
            var payload = new SerializedObject(AssetDatabase.LoadAssetAtPath<PayloadCoreDefinition>(BallisticPath));
            var overrides = payload.FindProperty("_modelOverrides");

            int index = 0;
            while (index < overrides.arraySize
                   && overrides.GetArrayElementAtIndex(index).FindPropertyRelative("DeliveryId").stringValue != "SingleAction")
                index++;
            if (index == overrides.arraySize) overrides.arraySize++;

            var entry = overrides.GetArrayElementAtIndex(index);
            entry.FindPropertyRelative("DeliveryId").stringValue = "SingleAction";
            entry.FindPropertyRelative("BasePrefab").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<GameObject>($"{ModuleRoot}/{PistolBase}.prefab");
            entry.FindPropertyRelative("BarrelPrefab").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<GameObject>($"{ModuleRoot}/{PistolBarrel}.prefab");
            payload.ApplyModifiedProperties();
        }

        internal static int Triangles(Mesh mesh)
        {
            if (mesh == null) return 0;
            long indices = 0;
            for (int i = 0; i < mesh.subMeshCount; i++) indices += mesh.GetIndexCount(i);
            return (int)(indices / 3);
        }

        // ── Import history ───────────────────────────────────

        [Serializable] class Batch { public string title; public string notes; public List<Item> items = new List<Item>(); }

        [Serializable]
        class Item
        {
            public string action, prefab, source, size, before;
            public int after, materials;
            public string texture, colliders, note;
        }

        // Written once: finished batches are never overwritten. See docs/ai/ArtPipeline.md.
        internal static void WriteHistory(Model[] models, string slug, string title, string generator)
        {
            if (Directory.GetDirectories(HistoryRoot, "*-" + slug).Length > 0) return;

            string folder = $"{HistoryRoot}/{DateTime.Now:yyyy-MM-dd}-{slug}";
            var pictures = new Dictionary<string, byte[]>();
            var batch = new Batch
            {
                title = title,
                notes = "Моделі зроблено в Blender. Перевірено розміри, осі та кількість підсіток. Хват і вигляд у Play Mode не перевірено.",
            };

            foreach (var model in models)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(model.PrefabPath);
                pictures[$"{model.Name}-angled.png"] = Render(prefab, new Vector3(20f, -125f, 0f));
                pictures[$"{model.Name}-top.png"]    = Render(prefab, new Vector3(60f, -90f, 0f));

                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{model.ModelFolder}/T_{model.Name}_BaseColor.png");
                var size = model.Mesh.bounds.size * (model.Name == Magazine ? MagazineScale : model.Scale);
                batch.items.Add(new Item
                {
                    action    = model.CopyFrom != null || model.Before == "—" ? "Додано" : "Оновлено",
                    prefab    = model.PrefabPath,
                    source    = $"SM_{model.Name}.fbx",
                    size      = FormattableString.Invariant($"{size.x:F3} × {size.y:F3} × {size.z:F3} м"),
                    before    = model.Before,
                    after     = Triangles(model.Mesh),
                    materials = model.Mesh.subMeshCount,
                    texture   = $"Base Color · {texture.width} × {texture.height}",
                    colliders = model.Name == Magazine ? "BoxCollider" : model.Colliders,
                    note      = $"Геометрію та текстуру створено скриптом {generator}.",
                });
            }

            Directory.CreateDirectory(folder);
            foreach (var picture in pictures) File.WriteAllBytes($"{folder}/{picture.Key}", picture.Value);
            File.WriteAllText($"{folder}/batch.json", JsonUtility.ToJson(batch, true));
            Debug.Log($"[WeaponModels] History batch written to {folder}. Run: python {HistoryRoot}/build.py");
        }

        static byte[] Render(GameObject prefab, Vector3 angles)
        {
            var preview = new PreviewRenderUtility();
            try
            {
                var instance = preview.InstantiatePrefabInScene(prefab);
                var bounds = instance.GetComponentInChildren<MeshRenderer>().bounds;

                var camera = preview.camera;
                camera.orthographic     = true;
                camera.orthographicSize = bounds.extents.magnitude * 0.85f;
                camera.nearClipPlane    = 0.01f;
                camera.farClipPlane     = 10f;
                camera.clearFlags       = CameraClearFlags.SolidColor;
                camera.backgroundColor  = new Color(0.70f, 0.68f, 0.64f);
                camera.transform.rotation = Quaternion.Euler(angles);
                camera.transform.position = bounds.center - camera.transform.forward * 3f;
                preview.ambientColor = new Color(0.45f, 0.45f, 0.45f);
                preview.lights[0].intensity = 1.3f;
                preview.lights[0].transform.rotation = Quaternion.Euler(angles.x + 30f, angles.y + 25f, 0f);

                preview.BeginStaticPreview(new Rect(0, 0, 768, 512));
                preview.Render(true);
                var image = preview.EndStaticPreview();
                var png = image.EncodeToPNG();
                UnityEngine.Object.DestroyImmediate(image);
                return png;
            }
            finally
            {
                preview.Cleanup();
            }
        }
    }
}
