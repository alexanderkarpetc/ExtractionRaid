using LevelDesign;
using ExtractionRaid.Editor.SplatMap;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using View;

namespace Tests.EditMode
{
    public class BuildingPlanTests
    {
        BuildingPlan p;
        BuildingGeometry geometry;
        Mesh mesh;
        int group;

        [SetUp]
        public void SetUp()
        {
            Undo.IncrementCurrentGroup();
            group = Undo.GetCurrentGroup();
            p = new GameObject("Building test").AddComponent<BuildingPlan>();
            Undo.RegisterCreatedObjectUndo(p.gameObject, "Temporary building");
            geometry = new BuildingGeometry(p);
        }

        [TearDown]
        public void TearDown()
        {
            var slab = p.floorPart ? p.floorPart.sharedMesh : p.roofPart ? p.roofPart.sharedMesh : null;
            Undo.FlushUndoRecordObjects();
            Undo.RevertAllDownToGroup(group);
            if (p) Object.DestroyImmediate(p.gameObject);
            if (mesh) Object.DestroyImmediate(mesh);
            if (slab) Object.DestroyImmediate(slab);
        }

        static float TopArea(Mesh slab)
        {
            var points = slab.vertices;
            var indices = slab.triangles;
            float area = 0;
            for (int i = 0; i < indices.Length; i+=3)
            {
                var a = points[indices[i]];
                var b = points[indices[i+1]];
                var c = points[indices[i+2]];
                if (a.y == 0 && b.y == 0 && c.y == 0)
                    area += Vector3.Cross(b-a,c-a).y/2;
            }
            return area;
        }

        [Test]
        public void PaintingFacadeDoesNotChangeReverseFaceOfSameMaterial()
        {
            var material = new Material(Shader.Find("ExtractShaders/SplatRGBA"));
            try
            {
                p.freeform = true;
                p.walls.Clear();
                Segment(-2,0,2,0);
                mesh = geometry.Build(material);
                var coords = PaintMaterial.UV(mesh,material);
                const int size = 256;
                var pixels = new Color[size*size];
                var brush = new SplatSurfaceBrush(mesh.vertices,coords,mesh.triangles,size);
                var point = Vector3.up*(p.height/2)+Vector3.forward*(p.thickness/2);
                Assert.IsTrue(brush.Stamp(pixels,point,Vector3.forward,.5f,1,false,1));
                var normals = mesh.normals;
                foreach (var direction in new[] { Vector3.forward,Vector3.back })
                {
                    var center = Vector2.zero;
                    int count = 0;
                    for (int i = 0; i < normals.Length; i++)
                        if (normals[i] == direction) { center += coords[i]; count++; }
                    Assert.Positive(count);
                    center *= size/(float)count;
                    Assert.AreEqual(direction == Vector3.forward ? 1f : 0f,pixels[(int)center.y*size+(int)center.x].g);
                }
            }
            finally { Object.DestroyImmediate(material); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void PaintAtlasSeparatesWallFacesAndBothSlabSides(bool free)
        {
            p.walls[0].openings.Add(new BuildingPlan.Opening());
            if (free) BuildingGeometry.ConvertToSegments(p);
            BuildingPlanEditor.Bake(p);
            mesh = p.GetComponent<MeshFilter>().sharedMesh;
            Assert.IsTrue(System.Array.Exists(mesh.uv,v => v.x > 1 || v.x < 0));
            foreach (var surface in new[] { mesh,p.floorPart.sharedMesh,p.roofPart.sharedMesh })
            {
                var atlas = new System.Collections.Generic.List<Vector3>();
                surface.GetUVs(4,atlas);
                Assert.AreEqual(surface.vertexCount,atlas.Count);
                foreach (var uv in atlas)
                {
                    Assert.That(uv.x,Is.InRange(0f,1f));
                    Assert.That(uv.y,Is.InRange(0f,1f));
                    Assert.AreEqual(-1f,uv.z);
                }
                var centers = new System.Collections.Generic.HashSet<Vector2>();
                var indices = surface.triangles;
                for (int i = 0; i < indices.Length; i += 3)
                {
                    var a = atlas[indices[i]];
                    var b = atlas[indices[i+1]];
                    var c = atlas[indices[i+2]];
                    Assert.Positive(Vector3.Cross(b-a,c-a).sqrMagnitude);
                    Assert.True(centers.Add((a+b+c)/3));
                }
            }
        }

        [Test]
        public void DrawBuildingKeepsFirstSegmentAcrossInspectorRecreationAndEnter()
        {
            p.freeform = true;
            p.walls.Clear();
            BuildingPlanEditor.Bake(p);
            var collider = p.wallMesh;
            Assert.IsTrue(collider);
            var editor = (BuildingPlanEditor)UnityEditor.Editor.CreateEditor(p);
            try
            {
                editor.PlacePoint(Vector2.zero);
                editor.PlacePoint(new Vector2(0,4));
                Assert.AreSame(collider,p.wallMesh);
                Object.DestroyImmediate(editor);
                editor = (BuildingPlanEditor)UnityEditor.Editor.CreateEditor(p);
                editor.PlacePoint(new Vector2(5,4));
                editor.PlacePoint(new Vector2(5,0));
                Assert.AreEqual(3,p.walls.Count);
                editor.FinishChain();
                Assert.True(p.editorSession.paused);
                Assert.True(editor.CanCloseContour);
                editor.CloseContour();
                Assert.AreEqual(4,p.walls.Count);
                Assert.AreEqual(Vector2.zero,p.walls[3].finish);
                Assert.IsTrue(p.floorPart && p.roofPart);
                Assert.False(editor.CanCloseContour);
            }
            finally
            {
                mesh = p.GetComponent<MeshFilter>().sharedMesh;
                Object.DestroyImmediate(editor);
            }
        }

        [Test]
        public void ClickAfterEnterStartsSeparateChainWithoutConnectingWalls()
        {
            p.freeform = true;
            p.walls.Clear();
            var editor = (BuildingPlanEditor)UnityEditor.Editor.CreateEditor(p);
            try
            {
                editor.PlacePoint(Vector2.zero);
                editor.PlacePoint(new Vector2(0,4));
                editor.PlacePoint(new Vector2(5,4));
                editor.FinishChain();
                editor.PlacePoint(new Vector2(9,9));
                Assert.AreEqual(2,p.walls.Count);
                Assert.False(editor.CanCloseContour);
                editor.PlacePoint(new Vector2(9,11));
                Assert.AreEqual(new Vector2(9,9),p.walls[2].start);
            }
            finally
            {
                mesh = p.GetComponent<MeshFilter>().sharedMesh;
                Object.DestroyImmediate(editor);
            }
        }

        [Test]
        public void CloseContourConnectsOnlyTheActiveChainAndCannotRepeat()
        {
            p.freeform = true;
            p.walls.Clear();
            var editor = (BuildingPlanEditor)UnityEditor.Editor.CreateEditor(p);
            try
            {
                Assert.False(editor.CanCloseContour);
                editor.PlacePoint(new Vector2(1,1));
                editor.PlacePoint(new Vector2(1,5));
                editor.CloseContour();
                Assert.AreEqual(1,p.walls.Count);
                editor.PlacePoint(new Vector2(4,5));
                Assert.True(editor.CanCloseContour);
                editor.CloseContour();
                Assert.AreEqual(new Vector2(4,5),p.walls[2].start);
                Assert.AreEqual(new Vector2(1,1),p.walls[2].finish);
                Assert.IsTrue(p.floorPart && p.roofPart);
                Assert.False(editor.CanCloseContour);
                editor.CloseContour();
                Assert.AreEqual(3,p.walls.Count);
                editor.PlacePoint(new Vector2(8,8));
                editor.PlacePoint(new Vector2(9,8));
                Assert.False(editor.CanCloseContour);
            }
            finally
            {
                mesh = p.GetComponent<MeshFilter>().sharedMesh;
                Object.DestroyImmediate(editor);
            }
        }

        [Test]
        public void ClosingAndOpeningAnUnorderedOutlineUpdatesBothParts()
        {
            p.freeform = true;
            p.walls.Clear();
            Segment(4,0,0,0);
            Segment(4,4,0,4);
            Segment(4,0,4,4);
            var last = Segment(0,0,0,4);
            last.partition = true;
            Assert.IsNull(BuildingSurfaces.Build(p));
            last.partition = false;
            BuildingPlanEditor.Bake(p);
            mesh = p.GetComponent<MeshFilter>().sharedMesh;
            var slab = p.floorPart.sharedMesh;
            Assert.AreSame(slab,p.roofPart.sharedMesh);
            Assert.AreEqual(Mathf.Pow(4+p.thickness,2),TopArea(slab),.0001f);
            Undo.FlushUndoRecordObjects();
            Undo.IncrementCurrentGroup();
            int edit = Undo.GetCurrentGroup();
            Undo.RecordObject(p,"Open contour");
            p.walls.Remove(last);
            BuildingPlanEditor.Bake(p);
            var opened = p.GetComponent<MeshFilter>().sharedMesh;
            Assert.IsFalse(p.floorPart);
            Assert.IsFalse(p.roofPart);
            Undo.FlushUndoRecordObjects();
            Undo.RevertAllDownToGroup(edit);
            Assert.AreSame(slab,p.floorPart.sharedMesh);
            Assert.AreSame(slab,p.roofPart.sharedMesh);
            Object.DestroyImmediate(opened);
        }

        [Test]
        public void ConcaveOutlineExcludesNotchAndIgnoresBranches()
        {
            p.freeform = true;
            p.walls.Clear();
            Segment(0,0,6,0);
            Segment(6,0,6,2);
            Segment(6,2,2,2);
            Segment(2,2,2,5);
            Segment(2,5,0,5);
            Segment(0,5,0,0);
            Segment(6,2,8,2);
            Segment(0,0,2,2).partition = true;
            mesh = BuildingSurfaces.Build(p);
            Assert.AreEqual((6+p.thickness)*(5+p.thickness)-12,TopArea(mesh),.001f);
            Assert.AreEqual(mesh.vertexCount,mesh.uv.Length);
        }

        [Test]
        public void NestedWallsLeaveCourtyardOpen()
        {
            BuildingGeometry.ConvertToSegments(p);
            Segment(-1,-1,-1,1);
            Segment(-1,1,1,1);
            Segment(1,1,1,-1);
            Segment(1,-1,-1,-1);
            mesh = BuildingSurfaces.Build(p);
            Assert.AreEqual(p.width*p.depth-Mathf.Pow(2-p.thickness,2),TopArea(mesh),.001f);
        }

        [Test]
        public void DiagonalTriangleRespectsWallThickness()
        {
            p.freeform = true;
            p.walls.Clear();
            Segment(0,0,3,0);
            Segment(3,0,0,4);
            Segment(0,4,0,0);
            mesh = BuildingSurfaces.Build(p);
            Assert.AreEqual(6*Mathf.Pow(1+p.thickness/2,2),TopArea(mesh),.001f);
        }

        [Test]
        public void RectangleHasIndependentMaterialsAndWalkableFloorOnly()
        {
            var shader = Shader.Find("Hidden/InternalErrorShader");
            p.floor = new Material(shader);
            p.roof = new Material(shader);
            try
            {
                BuildingPlanEditor.Bake(p);
                mesh = p.GetComponent<MeshFilter>().sharedMesh;
                Assert.AreSame(p.floor,p.floorPart.GetComponent<MeshRenderer>().sharedMaterial);
                Assert.AreSame(p.roof,p.roofPart.GetComponent<MeshRenderer>().sharedMaterial);
                Assert.AreEqual(p.width*p.depth,TopArea(p.floorPart.sharedMesh),.0001f);
                Assert.AreEqual(p.height,p.roofPart.GetComponent<MeshRenderer>().bounds.min.y,.0001f);
                Assert.IsNull(p.roofPart.GetComponent<Collider>());
                Assert.AreSame(p.floorPart.sharedMesh,p.floorPart.GetComponent<MeshCollider>().sharedMesh);
                Assert.AreEqual(LayerMask.NameToLayer("Ground"),p.floorPart.gameObject.layer);
            }
            finally
            {
                Object.DestroyImmediate(p.floor);
                Object.DestroyImmediate(p.roof);
            }
        }

        [Test]
        public void FreePlanCanStartEmptyAndSnapInLocalMetres()
        {
            p.freeform = true;
            p.walls.Clear();
            BuildingPlanEditor.Bake(p);
            Assert.IsNull(p.GetComponent<MeshFilter>().sharedMesh);
            Assert.AreEqual(new Vector2(-1.5f,2), BuildingPlanEditor.Snap(p,new Vector2(-1.4f,2.1f),.5f,null,false));
            Assert.AreEqual(new Vector2(0,2), BuildingPlanEditor.Snap(p,new Vector2(-1.4f,2.1f),.5f,Vector2.zero,true));
            var w = Segment(0,0,1.86f,2);
            Assert.AreEqual(w.finish,BuildingPlanEditor.Snap(p,new Vector2(1.87f,2),.5f,null,false));
        }

        BuildingPlan.Wall Segment(float x, float z, float u, float v)
        {
            var wall = new BuildingPlan.Wall { start = new Vector2(x,z), finish = new Vector2(u,v) };
            p.walls.Add(wall);
            return wall;
        }

        [Test]
        public void ConvertedPlanPreservesEntrancePartitionAndOuterDimensions()
        {
            p.walls.Add(new BuildingPlan.Wall { alongZ = true, offset = 2 });
            p.walls[2].openings.Add(new BuildingPlan.Opening { center = .5f });
            BuildingGeometry.ConvertToSegments(p);
            Assert.IsNull(BuildingGeometry.Validate(p));
            BuildingPlanEditor.Bake(p);
            mesh = p.GetComponent<MeshFilter>().sharedMesh;
            Assert.AreSame(mesh,p.wallMesh.sharedMesh);
            Assert.AreEqual(p.width,mesh.bounds.size.x,.001f);
            Assert.AreEqual(p.depth,mesh.bounds.size.z,.001f);
            Assert.True(p.walls[4].partition);
            Assert.AreEqual(.5f,p.walls[2].openings[0].center);
            Assert.AreEqual(0,p.generated.Count);
        }

        [Test]
        public void DiagonalDoorFollowsRotatedSegment()
        {
            p.freeform = true;
            p.walls.Clear();
            Segment(-2,-2,2,2).openings.Add(new BuildingPlan.Opening());
            BuildingPlanEditor.Bake(p);
            mesh = p.GetComponent<MeshFilter>().sharedMesh;
            var strip = new BuildingGeometry.Strip(p,0);
            bool Hit(Vector3 point) => p.wallMesh.Raycast(new Ray(point+strip.normal,-strip.normal),out _,2);
            Assert.False(Hit(Vector3.up));
            Assert.True(Hit(Vector3.up + strip.axis));
            Assert.True(Hit(Vector3.up*2.5f));
        }

        [Test]
        public void ShortPartitionCanStopBeforeDoorButNotCrossIt()
        {
            p.freeform = true;
            p.walls.Clear();
            Segment(-3,0,3,0).openings.Add(new BuildingPlan.Opening());
            var w = Segment(0,3,0,1);
            Assert.IsNull(BuildingGeometry.Validate(p));
            w.finish = Vector2.zero;
            Assert.IsNotNull(BuildingGeometry.Validate(p));
            w.finish = w.start;
            Assert.IsNotNull(BuildingGeometry.Validate(p));
            w.start = new Vector2(3,0);
            w.finish = new Vector2(1,0);
            Assert.IsNotNull(BuildingGeometry.Validate(p));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void FreeWallTopDoesNotOverlapAtJunctions(bool corner)
        {
            p.freeform = true;
            p.walls.Clear();
            Segment(-2,0,2,0);
            if (corner) Segment(2,0,2,4);
            else Segment(0,-2,0,2);
            Assert.IsNull(BuildingGeometry.Validate(p));
            mesh = geometry.Build(null);
            float area = 0;
            var v = mesh.vertices;
            var t = mesh.triangles;
            for (int i = 0; i < t.Length; i += 3)
            {
                var a = v[t[i]];
                var b = v[t[i+1]];
                var c = v[t[i+2]];
                if (a.y == p.height && b.y == p.height && c.y == p.height)
                    area += Vector3.Cross(b-a,c-a).y / 2;
            }
            Assert.AreEqual(p.thickness*(corner ? 8 : 8-p.thickness),area,.0001f);
        }

        [Test]
        public void MenuCreatesAnEditableShellWithAnEntrance()
        {
            var selection = Selection.objects;
            try
            {
                Undo.IncrementCurrentGroup();
                Assert.True(EditorApplication.ExecuteMenuItem("Tools/Level Design/Building Builder"));
                var shell = Selection.activeGameObject.GetComponent<BuildingPlan>();
                Assert.IsNotNull(shell);
                mesh = shell.GetComponent<MeshFilter>().sharedMesh;
                Assert.IsTrue(mesh);
                Assert.AreEqual(1, shell.walls[2].openings.Count);
                Assert.AreEqual(6, shell.generated.Count);
                Assert.AreEqual(LayerMask.NameToLayer("NavigationObstacle"), shell.gameObject.layer);
                var inspector = UnityEditor.Editor.CreateEditor(shell);
                try { Assert.IsInstanceOf<BuildingPlanEditor>(inspector); }
                finally { Object.DestroyImmediate(inspector); }
            }
            finally { Selection.objects = selection; }
        }

        [Test]
        public void RebuildAndUndoKeepAuthoredCollidersAndRestoreOriginalMesh()
        {
            var manual = Undo.AddComponent<BoxCollider>(p.gameObject);
            BuildingPlanEditor.Bake(p);
            mesh = p.GetComponent<MeshFilter>().sharedMesh;
            Undo.FlushUndoRecordObjects();
            Undo.IncrementCurrentGroup();
            int edit = Undo.GetCurrentGroup();
            Undo.RecordObject(p, "Add opening");
            p.walls[0].openings.Add(new BuildingPlan.Opening());
            BuildingPlanEditor.Bake(p);
            var changed = p.GetComponent<MeshFilter>().sharedMesh;
            try
            {
                Assert.AreEqual(6, p.generated.Count);
                Assert.AreNotSame(mesh, changed);
                Undo.FlushUndoRecordObjects();
                Undo.RevertAllDownToGroup(edit);
                Assert.AreEqual(4, p.generated.Count);
                Assert.AreEqual(5, p.GetComponents<BoxCollider>().Length);
                Assert.IsTrue(manual);
                Assert.IsEmpty(p.walls[0].openings);
                Assert.AreSame(mesh, p.GetComponent<MeshFilter>().sharedMesh);
            }
            finally
            {
                if (changed) Object.DestroyImmediate(changed);
            }
        }

        [Test]
        public void DoorAndWindowLeaveOnlyTheRequestedGaps()
        {
            p.walls[0].openings.Add(new BuildingPlan.Opening { center = -2 });
            p.walls[0].openings.Add(new BuildingPlan.Opening { center = 2, sill = 1, height = 1 });
            BuildingPlanEditor.Bake(p);
            mesh = p.GetComponent<MeshFilter>().sharedMesh;
            Assert.AreEqual(9, p.generated.Count);
            bool Blocked(float x, float y) => p.generated.Exists(c =>
                new Bounds(c.center, c.size).Contains(new Vector3(x,y,3.9f)));
            Assert.False(Blocked(-2, .01f));
            Assert.True(Blocked(-2, 2.3f));
            Assert.True(Blocked(2, .5f));
            Assert.False(Blocked(2, 1.5f));
            Assert.True(Blocked(2, 2.5f));
            Assert.True(Blocked(0, 1));
            Assert.AreEqual(1, mesh.subMeshCount);
            Assert.IsNotNull(p.GetComponent<MeshRenderer>().sharedMaterial);
        }

        [Test]
        public void CrossedPartitionsHaveOneContinuousTopSurface()
        {
            p.walls.Add(new BuildingPlan.Wall());
            p.walls.Add(new BuildingPlan.Wall { alongZ = true });
            Assert.IsNull(BuildingGeometry.Validate(p));
            mesh = geometry.Build(null);
            var positions = mesh.vertices;
            var indices = mesh.triangles;
            float area = 0;
            for (int i = 0; i < indices.Length; i += 3)
            {
                var a = positions[indices[i]];
                var b = positions[indices[i+1]];
                var c = positions[indices[i+2]];
                if (a.y == p.height && b.y == p.height && c.y == p.height)
                    area += Vector3.Cross(b-a,c-a).y / 2;
            }
            float t = p.thickness;
            Assert.AreEqual(p.width*p.depth - (p.width-3*t)*(p.depth-3*t), area, .0001f);
            Assert.AreEqual(1, geometry.boxes.FindAll(b => b.Contains(Vector3.up)).Count);
        }

        [Test]
        public void OpeningsRejectCornersOverlapsAndCrossingPartitions()
        {
            var o = new BuildingPlan.Opening { center = 4.5f };
            p.walls[0].openings.Add(o);
            Assert.IsNotNull(BuildingGeometry.Validate(p));
            o.center = 0;
            Assert.IsNull(BuildingGeometry.Validate(p));
            p.walls[0].openings.Add(new BuildingPlan.Opening());
            Assert.IsNotNull(BuildingGeometry.Validate(p));
            p.walls[0].openings.RemoveAt(1);
            p.walls.Add(new BuildingPlan.Wall { alongZ = true });
            Assert.IsNotNull(BuildingGeometry.Validate(p));
            p.walls[4].offset = 2;
            Assert.IsNull(BuildingGeometry.Validate(p));
        }

        [Test]
        public void MaterialSlotsShareRepeatedFinishesAndRespectNormals()
        {
            var shader = Shader.Find("Hidden/InternalErrorShader");
            p.inside = new Material(shader);
            p.outside = new Material(shader);
            p.cap = new Material(shader);
            try
            {
                mesh = geometry.Build(null);
                Assert.AreEqual(3, mesh.subMeshCount);
                var normals = mesh.normals;
                var points = mesh.vertices;
                foreach (int i in mesh.GetTriangles(geometry.materials.IndexOf(p.outside)))
                    Assert.Positive(Vector3.Dot(normals[i], points[i]));
                foreach (int i in mesh.GetTriangles(geometry.materials.IndexOf(p.inside)))
                    Assert.Negative(Vector3.Dot(normals[i], points[i]));
                Assert.AreEqual(mesh.vertexCount, mesh.uv.Length);
            }
            finally
            {
                Object.DestroyImmediate(p.inside);
                Object.DestroyImmediate(p.outside);
                Object.DestroyImmediate(p.cap);
            }
        }
    }
}
