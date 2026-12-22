using System.IO;
using UnityEditor;
using UnityEngine;
using View.Audio.Ambience;

namespace Editor.Audio
{
    /// <summary>Creates Resources/Configs/Audio/InteriorZoneConfig with defaults.</summary>
    static class InteriorZoneConfigCreator
    {
        const string AssetPath = "Assets/Resources/" + InteriorZoneConfig.ResourcesPath + ".asset";

        [MenuItem("Raid/Audio/Create Interior Zone Config")]
        static void Create()
        {
            var config = AssetDatabase.LoadAssetAtPath<InteriorZoneConfig>(AssetPath);
            if (config == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(AssetPath)!);
                config = ScriptableObject.CreateInstance<InteriorZoneConfig>();
                AssetDatabase.CreateAsset(config, AssetPath);
                AssetDatabase.SaveAssetIfDirty(config);
                Debug.Log($"[InteriorZones] Created {AssetPath}.");
            }
            else
            {
                Debug.Log($"[InteriorZones] {AssetPath} already exists; left unchanged.");
            }
            Selection.activeObject = config;
        }
    }
}
