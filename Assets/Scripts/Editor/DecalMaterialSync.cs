using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using View;

namespace LevelDesign
{
    // Derived renderer bindings follow the receiver, including Undo/Redo of its material.
    [InitializeOnLoad]
    internal sealed class DecalMaterialSync : AssetPostprocessor
    {
        static DecalMaterialSync()
        {
            ObjectChangeEvents.changesPublished += Changed;
            EditorSceneManager.sceneOpened += (_,_) => Queue();
            EditorSceneManager.sceneSaving += (scene,_) => Sync(scene);
            Undo.undoRedoPerformed += Queue;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.ExitingEditMode) Sync(default);
                if (state == PlayModeStateChange.EnteredEditMode) Queue();
            };
            Queue();
        }

        static void Changed(ref ObjectChangeEventStream changes)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            for (int i = 0; i < changes.length; i++)
            {
                switch (changes.GetEventType(i))
                {
                    case ObjectChangeKind.ChangeAssetObjectProperties:
                        changes.GetChangeAssetObjectPropertiesEvent(i,out var asset);
                        if (EditorUtility.EntityIdToObject(asset.instanceId) is not Material) continue;
                        break;
                    case ObjectChangeKind.ChangeGameObjectOrComponentProperties:
                        changes.GetChangeGameObjectOrComponentPropertiesEvent(i,out var component);
                        if (EditorUtility.EntityIdToObject(component.instanceId) is not MeshRenderer r ||
                            r.TryGetComponent<SurfaceDecalBatch>(out _)) continue;
                        break;
                    default: continue;
                }
                Queue();
                return;
            }
        }

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] from)
        {
            foreach (var path in imported)
                if (path.EndsWith(".mat",System.StringComparison.OrdinalIgnoreCase))
                {
                    Queue();
                    return;
                }
        }

        static void Queue()
        {
            EditorApplication.update -= Flush;
            EditorApplication.update += Flush;
        }

        static void Flush()
        {
            EditorApplication.update -= Flush;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            // Wait for the inspector slider to settle before creating a shared material.
            if (GUIUtility.hotControl != 0 || EditorApplication.isUpdating || EditorApplication.isCompiling)
            {
                Queue();
                return;
            }
            Sync(default);
        }

        static void Sync(Scene only)
        {
            if (EditorApplication.isPlaying || BuildPipeline.isBuildingPlayer) return;
            foreach (var group in Object.FindObjectsByType<SurfaceDecalBatch>(
                         FindObjectsInactive.Include,FindObjectsSortMode.None))
            {
                var scene = group.gameObject.scene;
                if (!scene.isLoaded || (only.IsValid() && scene != only) ||
                    EditorSceneManager.IsPreviewScene(scene) || PrefabStageUtility.GetPrefabStage(group.gameObject) != null)
                    continue;
                if (DecalPainter.SyncMaterial(group)) EditorSceneManager.MarkSceneDirty(scene);
            }
        }
    }
}
