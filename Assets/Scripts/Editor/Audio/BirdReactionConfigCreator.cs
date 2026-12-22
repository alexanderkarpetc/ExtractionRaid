using System.IO;
using UnityEditor;
using UnityEngine;
using View.Audio.Ambience;

namespace Editor.Audio
{
    /// <summary>Creates Resources/Configs/Audio/BirdReactionConfig (stage 9) with defaults.</summary>
    static class BirdReactionConfigCreator
    {
        const string AssetPath = "Assets/Resources/" + BirdReactionConfig.ResourcesPath + ".asset";

        [MenuItem("Raid/Audio/Create Bird Reaction Config")]
        static void Create()
        {
            var config = AssetDatabase.LoadAssetAtPath<BirdReactionConfig>(AssetPath);
            if (config == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(AssetPath)!);
                config = ScriptableObject.CreateInstance<BirdReactionConfig>();
                AssetDatabase.CreateAsset(config, AssetPath);
                AssetDatabase.SaveAssetIfDirty(config);
                Debug.Log($"[BirdReaction] Created {AssetPath}.");
            }
            else
            {
                Debug.Log($"[BirdReaction] {AssetPath} already exists; left unchanged.");
            }
            Selection.activeObject = config;
        }
    }
}
