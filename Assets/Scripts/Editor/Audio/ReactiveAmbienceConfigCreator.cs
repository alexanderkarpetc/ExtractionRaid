using System.IO;
using UnityEditor;
using UnityEngine;
using View.Audio.Ambience;

namespace Editor.Audio
{
    /// <summary>Creates Resources/Configs/Audio/ReactiveAmbienceConfig (stage 8) with defaults.</summary>
    static class ReactiveAmbienceConfigCreator
    {
        const string AssetPath = "Assets/Resources/" + ReactiveAmbienceConfig.ResourcesPath + ".asset";

        [MenuItem("Raid/Audio/Create Reactive Ambience Config")]
        static void Create()
        {
            var config = AssetDatabase.LoadAssetAtPath<ReactiveAmbienceConfig>(AssetPath);
            if (config == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(AssetPath)!);
                config = ScriptableObject.CreateInstance<ReactiveAmbienceConfig>();
                AssetDatabase.CreateAsset(config, AssetPath);
                AssetDatabase.SaveAssetIfDirty(config);
                Debug.Log($"[ReactiveAmbience] Created {AssetPath}.");
            }
            else
            {
                Debug.Log($"[ReactiveAmbience] {AssetPath} already exists; left unchanged.");
            }
            Selection.activeObject = config;
        }
    }
}
