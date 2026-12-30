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
            Lightmapping.bakeCompleted += QueueLightingUV;
            Lightmapping.lightingDataUpdated += Queue;
            Lightmapping.lightingDataCleared += Queue;
            EditorSceneManager.sceneSaving += (scene,_) => Sync(scene);
            Undo.undoRedoPerformed += Queue;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.ExitingEditMode) Sync(default);
                if (state == PlayModeStateChange.EnteredEditMode) Queue();
            };
            Queue();
        }

        static void QueueLightingUV()
        {
            EditorApplication.update -= UpdateLightingUV;
            EditorApplication.update += UpdateLightingUV;
        }

        [MenuItem("Tools/Level Design/Обновить UV освещения декалей")]
        static void UpdateLightingUV()
        {
            EditorApplication.update -= UpdateLightingUV;
            if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer ||
                PrefabStageUtility.GetCurrentPrefabStage() != null) return;
            var geometry = new System.Collections.Generic.Dictionary<Mesh,DecalGeometry>();
            foreach (var group in Object.FindObjectsByType<SurfaceDecalBatch>(
                         FindObjectsInactive.Include,FindObjectsSortMode.None))
            {
                var scene = group.gameObject.scene;
                if (!scene.isLoaded || EditorSceneManager.IsPreviewScene(scene) || !group.receiver ||
                    !group.receiver.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh ||
                    !group.TryGetComponent<MeshFilter>(out var decal) || !decal.sharedMesh ||
                    group.stamps.Count == 0 || group.slot < 0 || group.slot >= filter.sharedMesh.subMeshCount) continue;
                var mesh = filter.sharedMesh;
                if (mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord1) &&
                    !decal.sharedMesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord2))
                {
                    if (!geometry.TryGetValue(mesh,out var geo))
                        geometry.Add(mesh,geo = new DecalGeometry(mesh));
                    DecalPainter.Rebuild(group,geo);
                }
                group.SyncLightmap();
            }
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
                group.SyncLightmap();
            }
        }
    }
}
