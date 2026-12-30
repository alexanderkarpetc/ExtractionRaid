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
        public enum DrawTool { Line, Arc, Circle, Round }
        public sealed class DrawingSession
        {
            public bool drawing, interior, paused;
            public float step = .5f;
            public Vector2? start, first, arcEnd, corner;
            public DrawTool tool;
            public int detail = 32;
            public int chainStart, index;
        }

        [NonSerialized] public DrawingSession editorSession;

        // Serialized in groups of eight, top to bottom within each sheet.
        public enum Band
        {
            Oak = 0, Walnut, Ivory, Teal, Olive, Graphite, Oxide, Rubber,
            WoodBlue = 8, WoodSage, WoodOchre, WoodRed, WoodGreen, WoodPink, WoodTeal, WoodSand,
            MetalZinc = 16, MetalIvory, MetalOlive, MetalYellow, MetalBlue, MetalCopper, MetalBrass, MetalBlack,
            DamagedSteel = 24, CrackedWood, RottenWood, MossyWood, PeelingWood, CharredWood, Rust, GreyWood
        }
        public enum TrimMode { Inherit, Custom, None }
        public enum OpeningKind { Auto, Door, Window }

        [Serializable]
        public class TrimStyle
        {
            public Band door = Band.Walnut, window = Band.Teal, casing = Band.Ivory, stool = Band.Oak;
            public float frameWidth = .075f, casingWidth = .085f, sillProjection = .10f;
            public bool front = true, back = true, sill = true, glass = true, seal = true;
            public int columns = 2, rows = 1;
        }

        [Serializable]
        public class Opening
        {
            public float center, width = 1.2f, height = 2.15f, sill;
            public OpeningKind kind;
            public TrimMode trimMode;
            public TrimStyle custom = new();
            public bool IsWindow => kind == OpeningKind.Window || (kind == OpeningKind.Auto && sill > 0);
        }

        [Serializable]
        public class Wall
        {
            public Vector2 start, finish;
            // Circles use start as centre and finish as the texture seam.
            public bool circle;
            public float bend;
            public int detail = 32;
            public bool Curved => circle || Mathf.Abs(bend) > .0001f;
            public bool partition;
            public bool alongZ;
            public float offset;
            public Material front, back;
            public List<Opening> openings = new();
        }

        public float width = 10, depth = 8, height = 3, thickness = .28f, tile = 1;
        public Material outside, inside, cap, reveal;
        public Material floor, roof;
        public enum RoofShape { Flat, Parapet, Shed, Gable, Hip }
        public RoofShape roofShape;
        public float roofPitch = 30, roofOverhang = .25f, roofThickness = .12f, parapetHeight = .45f;
        public bool roofAlongX, roofReverse;
        public Material roofEdge, roofEnd;
        public bool trimEnabled = true, trimCollisions = true;
        public Material trimMaterial, glassMaterial;
        public float trimRepeat = 1.6f;
        public bool trimKeepAspect = true, trimRandomU;
        public float trimScaleU = 1, trimScaleV = 1;
        public float trimOffsetU, trimOffsetV;
        public TrimStyle trimStyle = new();
        [HideInInspector] public MeshFilter trimPart, glassPart;
        public bool createFloor = true, createRoof = true;
        public bool bakeLighting = true;
        [HideInInspector] public MeshFilter floorPart, roofPart;
        public bool freeform;
        [HideInInspector] public MeshCollider wallMesh;
        public List<Wall> walls = new() { new(), new(), new(), new() };
        [HideInInspector] public List<BoxCollider> generated = new();
#endif
    }
}
