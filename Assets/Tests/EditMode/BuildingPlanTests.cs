using LevelDesign;
using ExtractionRaid.Editor.SplatMap;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using View;
using Shape = View.BuildingPlan.RoofShape;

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
            var trim = p.trimPart ? p.trimPart.sharedMesh : null;
            var glass = p.glassPart ? p.glassPart.sharedMesh : null;
            var roof = p.roofPart ? p.roofPart.sharedMesh : null;
            var slab = p.floorPart ? p.floorPart.sharedMesh : p.roofPart ? p.roofPart.sharedMesh : null;
            Undo.FlushUndoRecordObjects();
            Undo.RevertAllDownToGroup(group);
            if (p) Object.DestroyImmediate(p.gameObject);
            if (mesh) Object.DestroyImmediate(mesh);
            if (slab) Object.DestroyImmediate(slab);
            if (roof) Object.DestroyImmediate(roof);
            if (trim) Object.DestroyImmediate(trim);
            if (glass) Object.DestroyImmediate(glass);
        }

        [Test]
        public void DoorTrimLeavesPassageClearAndFollowsWallDepth()
        {
            p.thickness = .48f;
            p.walls[0].openings.Add(new BuildingPlan.Opening());
            BuildingPlanEditor.Bake(p);
            mesh = p.GetComponent<MeshFilter>().sharedMesh;
            Assert.IsFalse(p.glassPart);
            var collider = p.trimPart.GetComponent<MeshCollider>();
            Assert.AreSame(p.trimPart.sharedMesh,collider.sharedMesh);
            Assert.Greater(collider.sharedMesh.bounds.size.z,p.thickness);
            bool Hit(float x,float y) => collider.Raycast(new Ray(new Vector3(x,y,5),Vector3.back),out _,3);
            Assert.False(Hit(0,.01f));
            Assert.False(Hit(0,1.8f));
            Assert.True(Hit(.56f,1));
            Assert.True(Hit(0,2.12f));
        }

        [Test]
        public void DiagonalWindowUsesSinglePaneAndCorrectLocalAxes()
        {
            p.freeform = true;
            p.walls.Clear();
            var w = Segment(-2,-2,2,2);
            w.openings.Add(new BuildingPlan.Opening { width=2, height=1.4f, sill=.8f });
            p.trimStyle.columns=3;
            p.trimStyle.rows=2;
            BuildingPlanEditor.Bake(p);
            mesh = p.GetComponent<MeshFilter>().sharedMesh;
            var s = new BuildingGeometry.Strip(p,0);
            var glass = p.glassPart.sharedMesh;
            Assert.AreEqual(4,glass.vertexCount);
            Assert.IsNull(p.glassPart.GetComponent<Collider>());
            foreach (var point in glass.vertices)
            {
                Assert.AreEqual(0,Vector3.Dot(point-s.origin,s.normal),.0001f);
                Assert.IsTrue(point.y > .8f && point.y < 2.2f);
            }
            var trim = p.trimPart.GetComponent<MeshCollider>();
            Assert.True(trim.Raycast(new Ray(Vector3.up*1.5f+s.normal,-s.normal),out _,2));
            Assert.False(trim.Raycast(new Ray(Vector3.up*1.25f+s.normal,-s.normal),out _,2));
        }

        [Test]
        public void TrimKeepsEqualDensityOnBevelsWideFacesAndEndCaps()
        {
            p.walls[0].openings.Add(new BuildingPlan.Opening());
            mesh = new BuildingTrim(p).Profiles();
            var pos = mesh.vertices;
            var uv = mesh.uv;
            // The first rail contains eight quads, then two eight-vertex end caps.
            for (int i = 0; i < 32; i += 4)
            {
                float along = Vector2.Distance(uv[i],uv[i+3])/Vector3.Distance(pos[i],pos[i+3]);
                float across = Vector2.Distance(uv[i],uv[i+1])/Vector3.Distance(pos[i],pos[i+1]);
                Assert.AreEqual(along,across,.0001f);
                if (i == 0) Assert.AreEqual(1/p.trimRepeat,across,.0001f);
            }
            for (int i = 32; i < 40; i++)
            {
                int j = i == 39 ? 32 : i+1;
                Assert.AreEqual(Vector3.Distance(pos[i],pos[j])/p.trimRepeat,Vector2.Distance(uv[i],uv[j]),.00001f);
            }
        }

        [Test]
        public void IndependentScalesAndOffsetsStayInBand()
        {
            p.trimKeepAspect = false;
            p.trimRepeat = 2;
            p.trimScaleU = 3;
            p.trimScaleV = .5f;
            p.trimOffsetU = -.25f;
            p.trimOffsetV = 1;
            var rect = BuildingTrim.ProfileUV(p,BuildingPlan.Band.Teal,2,.08f);
            Assert.AreEqual(-.25f,rect.x);
            Assert.AreEqual(3,rect.width);
            Assert.AreEqual(.02f,rect.height,.00001f);
            Assert.AreEqual(4.94f/8,rect.yMax,.00001f);
            p.trimOffsetV = -1;
            p.trimScaleV = 20;
            foreach (BuildingPlan.Band band in System.Enum.GetValues(typeof(BuildingPlan.Band)))
            {
                rect = BuildingTrim.ProfileUV(p,band,2,.5f);
                Assert.AreEqual((7.06f-(int)band%8)/8,rect.yMin,.00001f);
                Assert.AreEqual((7.94f-(int)band%8)/8,rect.yMax,.00001f);
                Assert.AreEqual(3,rect.width);
            }
        }

        [Test]
        public void PaletteShowsOneFullRepeatWithinEachOfThe32Bands()
        {
            var bands = System.Enum.GetValues(typeof(BuildingPlan.Band));
            Assert.AreEqual(32,bands.Length);
            foreach (BuildingPlan.Band band in bands)
            {
                var area = BuildingTrim.BandPreview(band);
                int row = (int)band%8;
                Assert.AreEqual(0,area.xMin);
                Assert.AreEqual(1,area.xMax);
                Assert.Greater(area.yMin,(7-row)/8f);
                Assert.Less(area.yMax,(8-row)/8f);
                Assert.AreEqual(.11f,area.height,.00001f);
            }
        }

        [Test]
        public void MixedTrimUsesOneSlotPerSheetAndKeepsGlassSeparate()
        {
            p.walls[0].openings.Add(new BuildingPlan.Opening { sill=.8f,height=1 });
            p.trimStyle.window = BuildingPlan.Band.MetalCopper;
            p.trimStyle.casing = BuildingPlan.Band.WoodBlue;
            p.trimStyle.stool = BuildingPlan.Band.Rust;
            BuildingPlanEditor.Bake(p);
            mesh = p.GetComponent<MeshFilter>().sharedMesh;
            var renderer = p.trimPart.GetComponent<MeshRenderer>();
            var materials = renderer.sharedMaterials;
            Assert.AreEqual(4,materials.Length);
            var profiles = p.trimPart.sharedMesh;
            Assert.AreEqual(4,profiles.subMeshCount);
            var uv = profiles.uv;
            var names = new[] { "Metal","PaintedWood","Draft","Damaged" };
            var rows = new[] { 5,0,7,6 };
            for (int i = 0; i < names.Length; i++)
            {
                Assert.AreEqual("T_OpeningTrim_"+names[i]+"_BaseColor",materials[i].mainTexture.name);
                var indices = profiles.GetTriangles(i);
                Assert.IsNotEmpty(indices);
                foreach (int index in indices)
                    Assert.That(uv[index].y,Is.InRange((7f-rows[i])/8,(8f-rows[i])/8));
            }
            Assert.AreEqual(1,p.glassPart.sharedMesh.subMeshCount);
            p.trimStyle = new BuildingPlan.TrimStyle();
            BuildingPlanEditor.Bake(p);
            Assert.AreEqual(1,renderer.sharedMaterials.Length);
            Assert.AreEqual(1,p.trimPart.sharedMesh.subMeshCount);
        }

        [Test]
        public void RandomTrimPhaseIsStableAndDoesNotAffectGlass()
        {
            p.walls[0].openings.Add(new BuildingPlan.Opening { sill=.8f,height=1 });
            p.trimRandomU = true;
            var trim = new BuildingTrim(p);
            mesh = trim.Profiles();
            var before = mesh.uv;
            var glass = trim.Glass();
            try
            {
                Assert.AreNotEqual(before[0].x,before[48].x);
                var pane = glass.uv;
                new BuildingTrim(p).Profiles(mesh);
                CollectionAssert.AreEqual(before,mesh.uv);
                p.trimOffsetV = 1;
                p.trimOffsetU = .3f;
                new BuildingTrim(p).Glass(glass);
                CollectionAssert.AreEqual(pane,glass.uv);
            }
            finally { Object.DestroyImmediate(glass); }
        }

        [Test]
        public void CustomTrimUsesSelectedBandAndRepeatsAlongU()
        {
            var o = new BuildingPlan.Opening { width=2,trimMode=BuildingPlan.TrimMode.Custom };
            o.custom.front = o.custom.back = o.custom.seal = false;
            o.custom.door = BuildingPlan.Band.Oxide;
            p.walls[1].openings.Add(o);
            p.trimRepeat = .5f;
            mesh = new BuildingTrim(p).Profiles();
            var uv = mesh.uv;
            Assert.IsTrue(System.Array.Exists(uv,v => Mathf.Abs(v.x-4)<.0001f));
            foreach (var v in uv) Assert.That(v.y,Is.InRange(.126f,.249f));
            o.trimMode = BuildingPlan.TrimMode.None;
            Assert.IsNull(new BuildingTrim(p).Profiles());
        }

        [Test]
        public void WindowAtFloorLevelCanDisableGlassAndUndoTrimRemoval()
        {
            var o = new BuildingPlan.Opening { kind=BuildingPlan.OpeningKind.Window };
            p.walls[0].openings.Add(o);
            p.trimStyle.glass = false;
            p.trimCollisions = false;
            p.createFloor = p.createRoof = false;
            BuildingPlanEditor.Bake(p);
            mesh = p.GetComponent<MeshFilter>().sharedMesh;
            Assert.IsFalse(p.glassPart);
            Assert.IsNull(p.trimPart.GetComponent<Collider>());
            var old = p.trimPart.sharedMesh;
            Assert.Greater(old.bounds.size.z,p.thickness+.1f);
            Undo.FlushUndoRecordObjects();
            Undo.IncrementCurrentGroup();
            int edit = Undo.GetCurrentGroup();
            Undo.RecordObject(p,"Hide trim");
            p.trimEnabled = false;
            BuildingPlanEditor.Bake(p);
            var changed = p.GetComponent<MeshFilter>().sharedMesh;
            Assert.IsFalse(p.trimPart);
            Undo.FlushUndoRecordObjects();
            Undo.RevertAllDownToGroup(edit);
            Assert.AreSame(old,p.trimPart.sharedMesh);
            Object.DestroyImmediate(changed);
        }

        static float RoofAreaXZ(Mesh roof)
        {
            var vertices = roof.vertices;
            var indices = roof.triangles;
            float area = 0;
            for (int i = 0; i < indices.Length; i+=3)
            {
                var a = vertices[indices[i]];
                var b = vertices[indices[i+1]];
                var c = vertices[indices[i+2]];
                var normal = Vector3.Cross(b-a,c-a);
                Assert.Greater(normal.sqrMagnitude,0);
                area += Mathf.Max(0,normal.y/2);
            }
            return area;
        }

        [TestCase(Shape.Flat)]
        [TestCase(Shape.Parapet)]
        [TestCase(Shape.Shed)]
        [TestCase(Shape.Gable)]
        [TestCase(Shape.Hip)]
        public void LightmapChartsAreSeparateFromPaintAndTextureUVs(Shape shape)
        {
            p.roofShape = shape;
            p.walls[0].openings.Add(new BuildingPlan.Opening { height = 1.5f, sill = .7f });
            BuildingPlanEditor.Bake(p);
            mesh = p.GetComponent<MeshFilter>().sharedMesh;
            foreach (var part in new[] { p.GetComponent<MeshFilter>(), p.floorPart, p.roofPart, p.trimPart })
            {
                Assert.True(GameObjectUtility.AreStaticEditorFlagsSet(part.gameObject,StaticEditorFlags.ContributeGI));
                Assert.AreEqual(ReceiveGI.Lightmaps,part.GetComponent<MeshRenderer>().receiveGI);
                var surface = part.sharedMesh;
                var uv = surface.uv2;
                Assert.AreEqual(surface.vertexCount,uv.Length);
                Assert.AreEqual(surface.vertexCount,surface.uv.Length);
                if (part != p.trimPart)
                    Assert.True(surface.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord4));
                var indices = surface.triangles;
                var centers = new System.Collections.Generic.HashSet<Vector2>();
                foreach (var v in uv)
                    Assert.True(v.x > 0 && v.x < 1 && v.y > 0 && v.y < 1);
                for (int i = 0; i < indices.Length; i += 3)
                {
                    var a = uv[indices[i]];
                    var b = uv[indices[i+1]];
                    var c = uv[indices[i+2]];
                    Assert.Positive(Vector3.Cross(b-a,c-a).sqrMagnitude,part.name);
                    Assert.True(centers.Add((a+b+c)/3),part.name);
                }
            }
            Assert.False(GameObjectUtility.AreStaticEditorFlagsSet(p.glassPart.gameObject,StaticEditorFlags.ContributeGI));
        }

        [TestCase(Shape.Parapet)]
        [TestCase(Shape.Shed)]
        [TestCase(Shape.Gable)]
        [TestCase(Shape.Hip)]
        public void RoofShapeLeavesFloorFlatAndUsesIndependentPaintUVs(Shape shape)
        {
            p.roofShape = shape;
            p.roofPitch = 45;
            p.roofOverhang = .25f;
            BuildingPlanEditor.Bake(p);
            mesh = p.GetComponent<MeshFilter>().sharedMesh;
            var roof = p.roofPart.sharedMesh;
            Assert.AreNotSame(roof,p.floorPart.sharedMesh);
            Assert.AreEqual(80,TopArea(p.floorPart.sharedMesh),.001f);
            Assert.AreEqual(shape == Shape.Parapet ? 10 : 10.5f,roof.bounds.size.x,.001f);
            float rise = shape == Shape.Parapet ? p.parapetHeight : shape == Shape.Shed ? 8.5f : 4.25f;
            Assert.AreEqual(rise+p.roofThickness,roof.bounds.max.y,.001f);
            Assert.AreEqual(p.height,p.roofPart.GetComponent<MeshRenderer>().bounds.min.y,.001f);
            Assert.IsNull(p.roofPart.GetComponent<Collider>());
            if (shape != Shape.Parapet) Assert.AreEqual(10.5f*8.5f,RoofAreaXZ(roof),.001f);
            var atlas = new System.Collections.Generic.List<Vector3>();
            roof.GetUVs(4,atlas);
            Assert.AreEqual(roof.vertexCount,atlas.Count);
            foreach (var v in atlas)
            {
                Assert.That(v.x,Is.InRange(0f,1f));
                Assert.That(v.y,Is.InRange(0f,1f));
                Assert.AreEqual(-1,v.z);
            }
        }

        [Test]
        public void SwitchingRoofRestoresFlatMeshAndSlotsOnUndo()
        {
            var shader = Shader.Find("Hidden/InternalErrorShader");
            p.roof = new Material(shader);
            p.roofEdge = new Material(shader);
            p.roofEnd = new Material(shader);
            Mesh cover = null, floor = null, walls = null;
            try
            {
                BuildingPlanEditor.Bake(p);
                mesh = p.GetComponent<MeshFilter>().sharedMesh;
                var original = p.roofPart.sharedMesh;
                var renderer = p.roofPart.GetComponent<MeshRenderer>();
                Undo.FlushUndoRecordObjects();
                Undo.IncrementCurrentGroup();
                int edit = Undo.GetCurrentGroup();
                Undo.RecordObject(p,"Switch roof");
                p.roofShape = Shape.Gable;
                BuildingPlanEditor.Bake(p);
                walls = p.GetComponent<MeshFilter>().sharedMesh;
                cover = p.roofPart.sharedMesh;
                floor = p.floorPart.sharedMesh;
                Assert.AreEqual(3,cover.subMeshCount);
                CollectionAssert.AreEqual(new[] { p.roof,p.roofEdge,p.roofEnd },renderer.sharedMaterials);
                Assert.AreEqual(p.height,p.roofPart.transform.localPosition.y);
                Undo.FlushUndoRecordObjects();
                Undo.RevertAllDownToGroup(edit);
                Assert.AreEqual(Shape.Flat,p.roofShape);
                Assert.AreSame(original,p.floorPart.sharedMesh);
                Assert.AreSame(original,p.roofPart.sharedMesh);
                Assert.AreEqual(1,renderer.sharedMaterials.Length);
                Assert.AreEqual(p.height+BuildingSurfaces.Depth,p.roofPart.transform.localPosition.y);
            }
            finally
            {
                foreach (var item in new Object[] { p.roof,p.roofEdge,p.roofEnd,cover,floor,walls })
                    if (item) Object.DestroyImmediate(item);
            }
        }

        [Test]
        public void GableRotatesRidgeAndShedReversesHighSide()
        {
            p.createFloor = false;
            p.roofPitch = 45;
            p.roofOverhang = 0;
            p.roofAlongX = true;
            p.roofShape = Shape.Gable;
            mesh = new BuildingRoof(p,null).Build();
            Assert.AreEqual(5+p.roofThickness,mesh.bounds.max.y,.001f);
            p.roofShape = Shape.Shed;
            foreach (bool reverse in new[] { false,true })
            {
                p.roofReverse = reverse;
                new BuildingRoof(p,null).Build(mesh);
                foreach (var point in mesh.vertices)
                    if (point.y > 10) Assert.AreEqual(reverse ? -5 : 5,point.x,.001f);
                Assert.AreEqual(10+p.roofThickness,mesh.bounds.max.y,.001f);
            }
        }

        [TestCase(Shape.Gable)]
        [TestCase(Shape.Shed)]
        [TestCase(Shape.Hip)]
        public void FreeRoofRespectsReentrantCornerAndCourtyard(Shape shape)
        {
            p.freeform = true;
            p.walls.Clear();
            p.roofShape = shape;
            p.roofOverhang = .2f;
            Segment(0,0,8,0);
            Segment(8,0,8,4);
            Segment(8,4,4,4);
            Segment(4,4,4,7);
            Segment(4,7,0,7);
            Segment(0,7,0,0);
            Segment(1,1,3,1);
            Segment(3,1,3,3);
            Segment(3,3,1,3);
            Segment(1,3,1,1);
            Assert.IsNull(BuildingGeometry.Validate(p));
            mesh = new BuildingRoof(p,null).Build();
            float extra = p.thickness+2*p.roofOverhang;
            Assert.AreEqual((8+extra)*(7+extra)-12-(2-extra)*(2-extra),RoofAreaXZ(mesh),.002f);
            p.roofOverhang = 1;
            Assert.IsNotNull(BuildingGeometry.Validate(p));
        }

        [Test]
        public void HipFollowsDiagonalEdgesAndDoesNotSpanOpenLines()
        {
            p.freeform = true;
            p.walls.Clear();
            p.roofShape = Shape.Hip;
            p.roofPitch = 45;
            Segment(0,0,3,0);
            Segment(3,0,0,4);
            Assert.IsNull(new BuildingRoof(p,null).Build());
            Segment(0,4,0,0);
            mesh = new BuildingRoof(p,null).Build();
            float radius = 1+p.thickness/2+p.roofOverhang;
            Assert.AreEqual(radius+p.roofThickness,mesh.bounds.max.y,.001f);
            Assert.AreEqual(6*radius*radius,RoofAreaXZ(mesh),.001f);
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

        BuildingPlanEditor BeginDrawing(BuildingPlan.DrawTool tool)
        {
            p.freeform = true;
            p.walls.Clear();
            BuildingPlanEditor.Bake(p);
            var editor = (BuildingPlanEditor)UnityEditor.Editor.CreateEditor(p);
            p.editorSession.tool = tool;
            return editor;
        }

        [TestCase(Shape.Flat)]
        [TestCase(Shape.Parapet)]
        [TestCase(Shape.Shed)]
        [TestCase(Shape.Gable)]
        [TestCase(Shape.Hip)]
        public void CircleRemainsOneWallWithFramesGlassAndRoof(Shape shape)
        {
            p.roofShape = shape;
            var editor = BeginDrawing(BuildingPlan.DrawTool.Circle);
            try
            {
                editor.PlacePoint(Vector2.zero);
                editor.PlacePoint(new Vector2(4,0));
                Assert.AreEqual(1,p.walls.Count);
                var w = p.walls[0];
                Assert.True(w.circle);
                w.openings.Add(new BuildingPlan.Opening());
                w.openings.Add(new BuildingPlan.Opening { center=4,sill=.9f,height=1.2f });
                Assert.IsNull(BuildingGeometry.Validate(p));
                BuildingPlanEditor.Bake(p);
                mesh = p.wallMesh.sharedMesh;
                Assert.AreSame(mesh,p.GetComponent<MeshFilter>().sharedMesh);
                Assert.IsTrue(p.floorPart && p.roofPart && p.trimPart && p.glassPart);
                Assert.Greater(p.floorPart.sharedMesh.bounds.size.x,7.8f);
                Assert.Greater(p.roofPart.sharedMesh.bounds.size.z,8);
                var visibility = p.GetComponent<BunkerRoofView>();
                Assert.True(visibility.ContainsLocal(Vector3.zero));
                Assert.False(visibility.ContainsLocal(new Vector3(3.7f,1,3.7f)));
                Assert.IsTrue(mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord4));
                Assert.IsFalse(p.wallMesh.Raycast(new Ray(Vector3.up,Vector3.left),out _,6));
                Assert.IsTrue(p.wallMesh.Raycast(new Ray(Vector3.up,Vector3.right),out _,6));
            }
            finally { Object.DestroyImmediate(editor); }
        }

        [TestCase(16)]
        [TestCase(24)]
        [TestCase(32)]
        [TestCase(64)]
        public void CircleHasContinuousOuterUVAndAdjustableDetail(int detail)
        {
            p.freeform = true;
            p.walls.Clear();
            p.walls.Add(new BuildingPlan.Wall { circle=true, finish=new Vector2(5,0), detail=detail });
            Assert.IsNull(BuildingGeometry.Validate(p));
            mesh = geometry.Build(null);
            var vertices = mesh.vertices;
            var uv = mesh.uv;
            var normals = mesh.normals;
            int count = 0;
            float last = 0;
            for (int i = 0; i < vertices.Length; i++)
            {
                if (vertices[i].y > 0 || Vector3.Dot(normals[i],vertices[i]) < 4) continue;
                Assert.AreEqual(last,uv[i].x,.0001f);
                last = uv[i+1].x;
                count++;
                i++;
            }
            Assert.AreEqual(detail,count);
            Assert.Greater(last,31);
        }

        [Test]
        public void ArcCanCloseAgainstStraightChord()
        {
            var editor = BeginDrawing(BuildingPlan.DrawTool.Arc);
            try
            {
                editor.PlacePoint(new Vector2(-3,0));
                editor.PlacePoint(new Vector2(3,0));
                editor.PlacePoint(new Vector2(0,3));
                Assert.AreEqual(1,p.walls.Count);
                var curve = new BuildingGeometry.Curve(p.walls[0]);
                Assert.AreEqual(3*Mathf.PI,curve.length,.0001f);
                Assert.AreEqual(3,curve.At(curve.length/2).y,.0001f);
                Assert.True(editor.CanCloseContour);
                editor.CloseContour();
                Assert.AreEqual(2,p.walls.Count);
                Assert.IsTrue(p.floorPart && p.roofPart);
                mesh = p.wallMesh.sharedMesh;
                Assert.Greater(mesh.bounds.max.z,3);
            }
            finally { Object.DestroyImmediate(editor); }
        }

        [Test]
        public void SwitchingToolsPreservesChainAndPartitionsDoNotGenerateSlabs()
        {
            var editor = BeginDrawing(BuildingPlan.DrawTool.Line);
            try
            {
                editor.PlacePoint(Vector2.zero);
                editor.PlacePoint(new Vector2(0,6));
                editor.SelectTool(BuildingPlan.DrawTool.Arc);
                editor.PlacePoint(new Vector2(6,6));
                editor.PlacePoint(new Vector2(3,8));
                editor.SelectTool(BuildingPlan.DrawTool.Line);
                editor.PlacePoint(new Vector2(6,0));
                editor.CloseContour();
                Assert.AreEqual(4,p.walls.Count);
                Assert.IsTrue(p.walls[1].Curved);
                Assert.IsTrue(p.floorPart && p.roofPart);
                var bounds = p.floorPart.sharedMesh.bounds;
                Assert.Greater(bounds.max.z,8);
                p.editorSession.interior = true;
                editor.SelectTool(BuildingPlan.DrawTool.Circle);
                editor.PlacePoint(new Vector2(3,3));
                editor.PlacePoint(new Vector2(4,3));
                Assert.True(p.walls[4].partition);
                Assert.AreEqual(bounds,p.floorPart.sharedMesh.bounds);
                mesh = p.wallMesh.sharedMesh;
            }
            finally { Object.DestroyImmediate(editor); }
        }

        [Test]
        public void TightCurvesAndOpeningsAcrossSeamAreRejected()
        {
            p.freeform = true;
            p.walls.Clear();
            var wall = new BuildingPlan.Wall { circle=true, finish=Vector2.right*.1f };
            p.walls.Add(wall);
            Assert.IsNotNull(BuildingGeometry.Validate(p));
            wall.finish = Vector2.right*3;
            wall.openings.Add(new BuildingPlan.Opening { center=3*Mathf.PI-.65f });
            Assert.IsNotNull(BuildingGeometry.Validate(p));
            wall.openings[0].center = 0;
            Assert.IsNull(BuildingGeometry.Validate(p));
        }

        [Test]
        public void RoundingPreservesOpeningPositionAndRejectsOversizeCut()
        {
            p.walls[0].openings.Add(new BuildingPlan.Opening());
            BuildingGeometry.ConvertToSegments(p);
            var editor = (BuildingPlanEditor)UnityEditor.Editor.CreateEditor(p);
            try
            {
                p.editorSession.drawing = true;
                p.editorSession.tool = BuildingPlan.DrawTool.Round;
                var corner = p.walls[0].finish;
                editor.PlacePoint(corner);
                editor.PlacePoint(corner+Vector2.right*4.6f);
                Assert.AreEqual(4,p.walls.Count);
                Assert.AreEqual(corner,p.walls[0].finish);
                editor.PlacePoint(corner);
                editor.PlacePoint(corner+Vector2.right*2);
                Assert.AreEqual(5,p.walls.Count);
                Assert.AreEqual(2,new BuildingGeometry.Curve(p.walls[4]).radius,.0001f);
                var line = new BuildingGeometry.Strip(p,0);
                Assert.AreEqual(0,(line.origin+line.axis*p.walls[0].openings[0].center).x,.0001f);
                Assert.IsTrue(p.floorPart && p.roofPart);
                mesh = p.wallMesh.sharedMesh;
            }
            finally { Object.DestroyImmediate(editor); }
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
            var visibility = p.GetComponent<BunkerRoofView>();
            Assert.True(visibility.ContainsLocal(Vector3.one));
            Undo.FlushUndoRecordObjects();
            Undo.IncrementCurrentGroup();
            int edit = Undo.GetCurrentGroup();
            Undo.RecordObject(p,"Open contour");
            p.walls.Remove(last);
            BuildingPlanEditor.Bake(p);
            var opened = p.GetComponent<MeshFilter>().sharedMesh;
            Assert.IsFalse(p.floorPart);
            Assert.IsFalse(p.roofPart);
            Assert.False(visibility.ContainsLocal(Vector3.one));
            Undo.FlushUndoRecordObjects();
            Undo.RevertAllDownToGroup(edit);
            Assert.True(visibility.ContainsLocal(Vector3.one));
            Assert.AreSame(slab,p.floorPart.sharedMesh);
            Assert.AreSame(slab,p.roofPart.sharedMesh);
            Object.DestroyImmediate(opened);
        }

        [Test]
        public void RoofUsesLocalOutlineAndKeepsManualObjectsAndZones()
        {
            BuildingPlanEditor.Bake(p);
            mesh = p.GetComponent<MeshFilter>().sharedMesh;
            var view = p.GetComponent<BunkerRoofView>();
            Assert.AreEqual(BunkerRoofView.Detection.Outline,view.Mode);
            Assert.True(view.Owns(p.roofPart.GetComponent<Renderer>()));
            Assert.False(view.Owns(p.floorPart.GetComponent<Renderer>()));
            var outside = new Vector3(p.width/2+.3f,1,0);
            Assert.False(view.ContainsLocal(outside));
            Assert.True(view.ContainsLocal(outside,true));
            Assert.False(view.ContainsLocal(outside+Vector3.right,true));
            Assert.False(view.ContainsLocal(Vector3.up*(p.height+.1f)));
            Assert.False(view.ContainsLocal(Vector3.down));
            var prop = new GameObject("Roof prop").AddComponent<MeshRenderer>();
            Undo.RegisterCreatedObjectUndo(prop.gameObject,"Temporary roof prop");
            Undo.SetTransformParent(prop.transform,p.transform,"Attach temporary roof prop");
            using (var so = new SerializedObject(view))
            {
                var parts = so.FindProperty("_roof");
                parts.arraySize = 1;
                parts.GetArrayElementAtIndex(0).objectReferenceValue = prop;
                var rooms = so.FindProperty("_localZones");
                rooms.arraySize = 1;
                rooms.GetArrayElementAtIndex(0).boundsValue = new Bounds(Vector3.right*20,Vector3.one);
                so.FindProperty("_detection").enumValueIndex = (int)BunkerRoofView.Detection.OutlineAndManual;
                so.ApplyModifiedProperties();
            }
            p.width += 2;
            BuildingPlanEditor.SyncRoofVisibility(p);
            Assert.True(view.ContainsLocal(outside));
            Assert.True(view.ContainsLocal(Vector3.right*20));
            Assert.True(view.Owns(prop));
            Assert.AreEqual(BunkerRoofView.Detection.OutlineAndManual,view.Mode);
            using var manual = new SerializedObject(view);
            manual.FindProperty("_detection").enumValueIndex = (int)BunkerRoofView.Detection.Manual;
            manual.ApplyModifiedProperties();
            Assert.False(view.ContainsLocal(Vector3.zero));
            Assert.True(view.ContainsLocal(Vector3.right*20));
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
            BuildingPlanEditor.Bake(p);
            var view = p.GetComponent<BunkerRoofView>();
            Assert.True(view.ContainsLocal(new Vector3(1,1,4)));
            Assert.True(view.ContainsLocal(new Vector3(5,1,1)));
            Assert.False(view.ContainsLocal(new Vector3(5,1,4)));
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
            BuildingPlanEditor.Bake(p);
            var view = p.GetComponent<BunkerRoofView>();
            Assert.False(view.ContainsLocal(Vector3.zero));
            Assert.True(view.ContainsLocal(Vector3.right*2));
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
