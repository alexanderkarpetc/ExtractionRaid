using UnityEngine;

namespace View
{
    // The renderer and mesh are the entire runtime representation.
    [DisallowMultipleComponent]
    public sealed class SurfaceDecalBatch : MonoBehaviour
    {
#if UNITY_EDITOR
        // Zero keeps existing prototype groups on their original atlas and blend.
        public enum Style { Prototype, Multiply, AlphaBlend }
        [HideInInspector] public Style style;
        // Existing non-prototype batches use the first atlas.
        public enum Pack { ArchitecturalWear = 0, CombatTraces = 1 }
        [HideInInspector] public Pack pack;

        [System.Serializable]
        public struct Stamp
        {
            public Vector3 point, right, up;
            public int tile;
            public Color32 tint;
        }

        public MeshRenderer receiver;
        public Material source;
        public int slot;
        public Vector2Int cell;
        public System.Collections.Generic.List<Stamp> stamps = new();
#endif
    }
}
