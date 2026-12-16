using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace View.Editor
{
    internal static class SlotPreviewAuthoring
    {
        const string Path = "Assets/Resources/UI/SlotMachine/SlotMachinePreview.prefab";

        [InitializeOnLoadMethod]
        static void OnLoad()
        {
            if (!System.IO.File.Exists(Path))
                EditorApplication.delayCall += Create;
        }

        [MenuItem("Tools/Slot Machine/Open Preview Prefab")]
        static void Open()
        {
            Create();
            PrefabStageUtility.OpenPrefab(Path);
        }

        static void Create()
        {
            if (System.IO.File.Exists(Path) || EditorApplication.isPlayingOrWillChangePlaymode) return;
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Resources/Environment/Prefabs/Props/Household/ER_SlotMachine_A.prefab");
            var material = AssetDatabase.LoadAssetAtPath<Material>(
                "Assets/Resources/Environment/3D/Props/Household/SlotMachine_A/M_SlotMachine_Button_A.mat");
            if (!source || !material) throw new System.InvalidOperationException("Missing slot preview assets.");
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = new GameObject("SlotMachinePreview");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
                root.AddComponent<SlotPayoutLayout>();
                var model = (GameObject)PrefabUtility.InstantiatePrefab(source, scene);
                model.transform.SetParent(root.transform, false);
                model.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                PrefabUtility.RecordPrefabInstancePropertyModifications(model.transform);
                if (model.TryGetComponent<InteractableOutlineTarget>(out var outline))
                {
                    outline.enabled = false;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(outline);
                }
                var button = model.transform.Find("SM_SlotButton").GetComponent<Renderer>();
                button.sharedMaterial = material;
                foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
                {
                    renderer.gameObject.layer = 5;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer.gameObject);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                }
                Transform Child(string name, Vector3 position)
                {
                    var child = new GameObject(name).transform;
                    child.SetParent(root.transform, false);
                    child.localPosition = position;
                    return child;
                }
                var camera = Child("Reel camera", new Vector3(-.93f, 1.76f, 3.8f)).gameObject.AddComponent<Camera>();
                camera.enabled = false;
                camera.transform.LookAt(new Vector3(-.002f, 1.323f, .17f));
                camera.fieldOfView = 20.3f;
                camera.farClipPlane = 5;
                camera.cullingMask = 1 << 5;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.magenta;
                camera.allowHDR = false;
                void AddLight(string name, Vector3 position, float range, float intensity, Color color)
                {
                    var light = Child(name, position).gameObject.AddComponent<Light>();
                    light.type = LightType.Point;
                    light.range = range;
                    light.intensity = intensity;
                    light.color = color;
                    light.cullingMask = camera.cullingMask;
                }
                AddLight("Cabinet light", new Vector3(-.45f, 1.82f, 1.48f), 4, 2.65f, new Color(1, .88f, .74f));
                AddLight("Cabinet rim", new Vector3(-1.6f, 1.68f, -.32f), 3, .84f, Color.white);
                PrefabUtility.SaveAsPrefabAsset(root, Path, out bool saved);
                if (!saved) throw new System.InvalidOperationException("Cannot save " + Path);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }
    }
}
