using System.IO;
using UnityEditor;
using UnityEngine;
using View.Audio.Ambience;

namespace Editor.Audio
{
    /// <summary>Creates Resources/Configs/Audio/AcousticsConfig (stage 7 occlusion and reverb) with defaults.</summary>
    static class AcousticsConfigCreator
    {
        const string AssetPath = "Assets/Resources/" + AcousticsConfig.ResourcesPath + ".asset";

        [MenuItem("Raid/Audio/Create Acoustics Config")]
        static void Create()
        {
            var config = AssetDatabase.LoadAssetAtPath<AcousticsConfig>(AssetPath);
            if (config == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(AssetPath)!);
                config = ScriptableObject.CreateInstance<AcousticsConfig>();
                AssetDatabase.CreateAsset(config, AssetPath);
                AssetDatabase.SaveAssetIfDirty(config);
                Debug.Log($"[Acoustics] Created {AssetPath}.");
            }
            else
            {
                Debug.Log($"[Acoustics] {AssetPath} already exists; left unchanged.");
            }
            Selection.activeObject = config;
        }
    }
}
