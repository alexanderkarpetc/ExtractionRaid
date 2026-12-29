using UnityEngine;

namespace Dev
{
    public class ViewCheatsRaidShadowsSection : ScriptableObject
    {
        public enum MapSize { QualityDefault = 0, Size256 = 256, Size512 = 512, Size1024 = 1024, Size2048 = 2048, Size4096 = 4096 }

        [Tooltip("Level_01 scenery shadow caster radius around the player in metres. Zero disables real-time shadows.")]
        [Range(0f, 50f)] public float Radius = 12f;
        [Range(1, 4)] public int Cascades = 1;
        [Tooltip("Main light shadow atlas in pixels. Quality Default follows the selected graphics preset.")]
        public MapSize ShadowMapResolution = MapSize.QualityDefault;
    }
}
