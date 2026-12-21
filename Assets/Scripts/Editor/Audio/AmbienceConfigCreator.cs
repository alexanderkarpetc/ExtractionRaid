using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using View.Audio.Ambience;

namespace Editor.Audio
{
    /// <summary>
    /// Raid → Audio → Create Ambience Config: writes Resources/Configs/Audio/AmbienceConfig.asset
    /// with the default layers and their clips assigned, so every value is tunable in the Inspector.
    /// Running it again only fills empty clip slots; tuned values are never overwritten.
    /// </summary>
    static class AmbienceConfigCreator
    {
        const string AssetPath = "Assets/Resources/" + AmbienceConfig.ResourcesPath + ".asset";

        [MenuItem("Raid/Audio/Create Ambience Config")]
        static void Create()
        {
            var config = AssetDatabase.LoadAssetAtPath<AmbienceConfig>(AssetPath);
            bool isNew = config == null;
            if (isNew)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(AssetPath)!);
                config = ScriptableObject.CreateInstance<AmbienceConfig>();
                AssetDatabase.CreateAsset(config, AssetPath);
            }

            int assigned = 0, missing = 0;
            foreach (var layer in config.Layers)
            {
                if (layer.Clips != null && layer.Clips.Length > 0 && layer.Clips.All(c => c != null)) continue;
                layer.Clips = layer.ClipPaths
                    .Select(p => Resources.Load<AudioClip>(p))
                    .Where(c => c != null)
                    .ToArray();
                assigned += layer.Clips.Length;
                missing += layer.ClipPaths.Length - layer.Clips.Length;
            }

            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssetIfDirty(config); // not SaveAssets: leave other unsaved assets alone
            Selection.activeObject = config;
            Debug.Log($"[AmbienceConfigCreator] {(isNew ? "Created" : "Updated")} {AssetPath}: {assigned} clips assigned" +
                      (missing > 0 ? $", {missing} not found under Resources (check Audio/Environment)." : "."));
        }
    }
}
