using System;
using System.Collections.Generic;
using UnityEngine;

namespace View
{
    [DisallowMultipleComponent, RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class BuildingPlan : MonoBehaviour
    {
#if UNITY_EDITOR
        // Unity can recreate the custom inspector as the component list changes.
        // Keep the current tool gesture on this instance, outside scene data and Undo.
        public sealed class DrawingSession
        {
            public bool drawing, interior, paused;
            public float step = .5f;
            public Vector2? start, first;
            public int chainStart, index;
        }

        [NonSerialized] public DrawingSession editorSession;

        [Serializable]
        public class Opening
        {
            public float center, width = 1.2f, height = 2.15f, sill;
        }

        [Serializable]
        public class Wall
        {
            public Vector2 start, finish;
            public bool partition;
            public bool alongZ;
            public float offset;
            public Material front, back;
            public List<Opening> openings = new();
        }

        public float width = 10, depth = 8, height = 3, thickness = .28f, tile = 1;
        public Material outside, inside, cap, reveal;
        public Material floor, roof;
        public bool createFloor = true, createRoof = true;
        [HideInInspector] public MeshFilter floorPart, roofPart;
        public bool freeform;
        [HideInInspector] public MeshCollider wallMesh;
        public List<Wall> walls = new() { new(), new(), new(), new() };
        [HideInInspector] public List<BoxCollider> generated = new();
#endif
    }
}
