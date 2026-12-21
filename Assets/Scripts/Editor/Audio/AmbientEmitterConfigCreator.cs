using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using View.Audio.Ambience;

namespace Editor.Audio
{
    /// <summary>
    /// Raid → Audio → Create Ambient Emitter Config: writes Resources/Configs/Audio/AmbientEmitterConfig.asset
    /// with the default rules and their clips assigned, so every value is tunable in the Inspector.
    /// Running it again only fills empty clip slots; tuned values are never overwritten.
    /// </summary>
    static class AmbientEmitterConfigCreator
    {
        const string AssetPath = "Assets/Resources/" + AmbientEmitterConfig.ResourcesPath + ".asset";

        [MenuItem("Raid/Audio/Create Ambient Emitter Config")]
        static void Create()
        {
            var config = AssetDatabase.LoadAssetAtPath<AmbientEmitterConfig>(AssetPath);
            bool isNew = config == null;
            if (isNew)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(AssetPath)!);
                config = ScriptableObject.CreateInstance<AmbientEmitterConfig>();
                AssetDatabase.CreateAsset(config, AssetPath);
            }

            int assigned = 0, missing = 0;
            foreach (var rule in config.Rules)
            {
                if (rule.Clips != null && rule.Clips.Length > 0 && rule.Clips.All(c => c != null)) continue;
                rule.Clips = rule.ClipPaths
                    .Select(p => Resources.Load<AudioClip>(p))
                    .Where(c => c != null)
                    .ToArray();
                assigned += rule.Clips.Length;
                missing += rule.ClipPaths.Length - rule.Clips.Length;
            }

            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssetIfDirty(config); // not SaveAssets: leave other unsaved assets alone
            Selection.activeObject = config;
            Debug.Log($"[AmbientEmitterConfigCreator] {(isNew ? "Created" : "Updated")} {AssetPath}: {assigned} clips assigned" +
                      (missing > 0 ? $", {missing} not found under Resources (check Audio/Environment/Emitters)." : "."));
        }
    }
}
