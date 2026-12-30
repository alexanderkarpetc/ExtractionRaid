using UnityEngine;

namespace View
{
    // The lightmap index is scene-dependent and can change on load or after baking.
    [DisallowMultipleComponent]
    public sealed class SurfaceDecalBatch : MonoBehaviour
    {
        [HideInInspector] public MeshRenderer receiver;

        void OnEnable() => SyncLightmap();
        void Start() => SyncLightmap();

        public void SyncLightmap()
        {
            if (!TryGetComponent<MeshRenderer>(out var renderer)) return;
            int index = receiver ? receiver.lightmapIndex : -1;
            bool mapped = index >= 0 && index < 65534 && TryGetComponent<MeshFilter>(out var filter) &&
                filter.sharedMesh && filter.sharedMesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord2);
            var scaleOffset = mapped ? receiver.lightmapScaleOffset : new Vector4(1,1,0,0);
            if (!mapped) index = -1;
            if (renderer.lightmapIndex != index) renderer.lightmapIndex = index;
            if (renderer.lightmapScaleOffset != scaleOffset) renderer.lightmapScaleOffset = scaleOffset;
        }

#if UNITY_EDITOR
        // Zero keeps existing prototype groups on their original atlas and blend.
        public enum Style { Prototype, Multiply, AlphaBlend }
        [HideInInspector] public Style style;
        // Existing non-prototype batches use the first atlas.
        public enum Pack { ArchitecturalWear = 0, CombatTraces = 1, IndustrialMarkings = 2, GroundTraces = 3, BloodAndSpills = 4 }
        [HideInInspector] public Pack pack;

        [System.Serializable]
        public struct Stamp
        {
            public Vector3 point, right, up;
            // Zero depth keeps pre-projection stamps planar when rebuilding a batch.
            public float depth, maxAngle;
            public int tile;
            public Color32 tint;
        }

        public Material source;
        public int slot;
        public Vector2Int cell;
        public System.Collections.Generic.List<Stamp> stamps = new();
#endif
    }
}
