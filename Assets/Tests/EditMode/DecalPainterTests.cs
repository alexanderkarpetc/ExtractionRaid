using System.Collections.Generic;
using System.Reflection;
using LevelDesign;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using View;
using Stamp = View.SurfaceDecalBatch.Stamp;
using Style = View.SurfaceDecalBatch.Style;
using Pack = View.SurfaceDecalBatch.Pack;
using BlendMode = UnityEngine.Rendering.BlendMode;

namespace Tests.EditMode
{
    public class DecalPainterTests
    {
        static Stamp Mark(float x = 0) => new Stamp {
            point = new Vector3(x,0,0), right = Vector3.left, up = Vector3.up,
            tile = 2, tint = new Color32(100,40,20,220)
        };

        [TestCase(0,-3,EventModifiers.Shift,15)]
        [TestCase(3,0,EventModifiers.Shift,-15)]
        [TestCase(-3,0,EventModifiers.Shift | EventModifiers.Control,1)]
        [TestCase(0,3,EventModifiers.None,0)]
        [TestCase(0,3,EventModifiers.Shift | EventModifiers.Alt,0)]
        [TestCase(0,0,EventModifiers.Shift,0)]
        public void BrushWheel(float x,float y,EventModifiers modifiers,float expected)
        {
            var e = new Event { type = EventType.ScrollWheel, delta = new Vector2(x,y), modifiers = modifiers };
            Assert.AreEqual(expected,DecalPainter.WheelTurn(e));
        }

        [TestCase(1.5f,-3f,1.6f)]
        [TestCase(1.5f,3f,1.4f)]
        [TestCase(.15f,3f,.1f)]
        [TestCase(5.95f,-3f,6f)]
        [TestCase(1.5f,0f,1.5f)]
        public void BrushWheelSize(float size,float scroll,float expected)
        {
            Assert.AreEqual(expected,DecalPainter.WheelSize(size,scroll),.0001f);
        }

        [TestCase(175,15,-170)]
        [TestCase(-175,-15,170)]
        [TestCase(179,1,180)]
        [TestCase(90,-90,0)]
        public void BrushAngleWraps(float angle,float delta,float expected)
        {
            Assert.AreEqual(expected,DecalPainter.Turn(angle,delta),.001f);
        }

        [TestCase(-16.01f,-2)]
        [TestCase(-16f,-1)]
        [TestCase(0f,0)]
        [TestCase(16f,1)]
        public void SectorsUseFloor(float x,int expected)
        {
            Assert.AreEqual(new Vector2Int(expected,0),DecalGeometry.Cell(new Vector3(x,10,0)));
        }

        [Test]
        public void BrushClipsGeometryAndCarriesDissolveUV()
        {
            var source = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var geo = new DecalGeometry(source);
            var mesh = new Mesh();
            try
            {
                Assert.IsTrue(geo.Hit(new Ray(new Vector3(.25f,0,-1),Vector3.forward),
                    Matrix4x4.identity,out int slot,out var p,out var n));
                Assert.AreEqual(0,slot);
                Assert.That(Vector3.Dot(Vector3.back,n),Is.GreaterThan(.99999f));
                Assert.AreEqual(.25f,p.x,.001f);
                geo.Bake(mesh,slot,new List<Stamp>{Mark(.25f)});
                Assert.AreEqual(.75f,mesh.bounds.size.x,.001f);
                Assert.AreEqual(mesh.vertexCount,mesh.uv2.Length);
                foreach (var t in mesh.uv)
                {
                    Assert.That(t.x,Is.InRange(.5f,.75f));
                    Assert.That(t.y,Is.InRange(.75f,1f));
                }
                var behind = Mark();
                behind.point = Vector3.forward * .1f;
                geo.Bake(mesh,slot,new List<Stamp>{behind});
                Assert.AreEqual(0,mesh.triangles.Length);
            }
            finally { Object.DestroyImmediate(mesh); }
        }

        [Test]
        public void DoorwayIsNotFilledByBrush()
        {
            var source = new Mesh();
            var result = new Mesh();
            try
            {
                source.vertices = new[] {
                    new Vector3(-1,-1,0), new Vector3(-1,1,0), new Vector3(-.1f,0,0),
                    new Vector3(1,-1,0), new Vector3(.1f,0,0), new Vector3(1,1,0)
                };
                source.triangles = new[]{0,1,2,3,4,5};
                var geo = new DecalGeometry(source);
                Assert.IsFalse(geo.Hit(new Ray(Vector3.back,Vector3.forward),Matrix4x4.identity,
                    out _,out _,out _));
                geo.Bake(result,0,new List<Stamp>{Mark(-.15f)});
                var ids = result.triangles;
                var v = result.vertices;
                Assert.IsNotEmpty(ids);
                for (int j=0;j<ids.Length;j+=3)
                {
                    Assert.Greater(v[ids[j]].x * v[ids[j+1]].x,0);
                    Assert.Greater(v[ids[j]].x * v[ids[j+2]].x,0);
                }
            }
            finally { Object.DestroyImmediate(result); Object.DestroyImmediate(source); }
        }

        [TestCase(Style.Multiply,Pack.ArchitecturalWear)]
        [TestCase(Style.AlphaBlend,Pack.ArchitecturalWear)]
        [TestCase(Style.Multiply,Pack.CombatTraces)]
        [TestCase(Style.AlphaBlend,Pack.CombatTraces)]
        public void SyncFollowsReceiverWithoutChangingSharedMaterialOrGeometry(Style style,Pack pack)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            var source = new Material(Shader.Find("ExtractShaders/EnvironmentPropDither"));
            var replacement = new Material(source);
            var materials = new List<Material>();
            Material Resolve(Material wall,Style mode,Pack page)
            {
                Assert.AreEqual(style,mode);
                Assert.AreEqual(pack,page);
                var result = DecalPainter.MaterialFor(wall,mode,page);
                materials.Add(result);
                return result;
            }
            try
            {
                var wall = new GameObject("Receiver");
                SceneManager.MoveGameObjectToScene(wall,scene);
                var receiver = wall.AddComponent<MeshRenderer>();
                source.SetFloat("_DitherEnabled",0);
                receiver.sharedMaterial = source;
                var decal = new GameObject("Stamp");
                SceneManager.MoveGameObjectToScene(decal,scene);
                var group = decal.AddComponent<SurfaceDecalBatch>();
                group.receiver = receiver;
                group.source = source;
                group.style = style;
                group.pack = pack;
                group.stamps.Add(Mark());
                var filter = decal.AddComponent<MeshFilter>();
                var mesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                filter.sharedMesh = mesh;
                var renderer = decal.AddComponent<MeshRenderer>();
                var original = Resolve(source,style,pack);
                renderer.sharedMaterial = original;
                Assert.IsFalse(DecalPainter.SyncMaterial(group,Resolve));
                source.SetFloat("_DitherEnabled",1);
                Assert.IsTrue(DecalPainter.SyncMaterial(group,Resolve));
                Assert.AreEqual(1f,renderer.sharedMaterial.GetFloat("_DitherEnabled"));
                Assert.AreEqual(0f,original.GetFloat("_DitherEnabled"));
                replacement.SetFloat("_DitherTextureEnabled",1);
                replacement.SetTexture("_DitherTexture",Texture2D.blackTexture);
                replacement.SetTextureScale("_DitherTexture",new Vector2(2,3));
                receiver.sharedMaterial = replacement;
                Assert.IsTrue(DecalPainter.SyncMaterial(group,Resolve));
                Assert.AreSame(replacement,group.source);
                Assert.AreSame(Texture2D.blackTexture,renderer.sharedMaterial.GetTexture("_DitherTexture"));
                replacement.SetTextureOffset("_DitherTexture",Vector2.right);
                Assert.IsTrue(DecalPainter.SyncMaterial(group,Resolve));
                Assert.AreEqual(Vector2.right,renderer.sharedMaterial.GetTextureOffset("_DitherTexture"));
                Assert.IsFalse(DecalPainter.SyncMaterial(group,Resolve));
                Assert.AreSame(mesh,filter.sharedMesh);
                Assert.AreEqual(1,group.stamps.Count);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
                foreach (var mat in materials) Object.DestroyImmediate(mat);
                Object.DestroyImmediate(source);
                Object.DestroyImmediate(replacement);
            }
        }

        [Test]
        public void RealBrushBatchesByCellAndRegistersRoofEvenInPreviewScene()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            var source = new Material(Shader.Find("ExtractShaders/EnvironmentPropDither"));
            var preview = DecalPainter.MaterialFor(source);
            var materials = new List<Material>();
            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            try
            {
                Assert.IsNotNull(preview.mainTexture);
                Assert.IsFalse(ShaderUtil.ShaderHasError(preview.shader));
                var go = new GameObject("Decal test");
                SceneManager.MoveGameObjectToScene(go,scene);
                var mesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var receiver = go.AddComponent<MeshRenderer>();
                receiver.sharedMaterial = source;
                var roof = go.AddComponent<BunkerRoofView>();
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(BunkerRoofView).GetField("_roof", flags).SetValue(roof,new Renderer[]{receiver});
                var geo = new DecalGeometry(mesh);
                foreach (float x in new[]{.1f,.2f,-.2f})
                {
                    Assert.IsNull(DecalPainter.ApplyStamp(receiver,geo,0,Mark(x),false,preview));
                    Undo.FlushUndoRecordObjects();
                }
                Assert.AreEqual(2,go.GetComponentsInChildren<SurfaceDecalBatch>().Length);
                foreach (var style in new[]{Style.Multiply,Style.AlphaBlend})
                {
                    var material = DecalPainter.MaterialFor(source,style);
                    materials.Add(material);
                    bool alpha = style == Style.AlphaBlend;
                    Assert.AreEqual(DecalPainter.WearPath,AssetDatabase.GetAssetPath(material.mainTexture));
                    Assert.AreEqual(2048,material.mainTexture.width);
                    Assert.AreEqual(2048,material.mainTexture.height);
                    Assert.AreEqual((float)(alpha ? BlendMode.SrcAlpha : BlendMode.DstColor),material.GetFloat("_SrcBlend"));
                    Assert.AreEqual((float)(alpha ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero),material.GetFloat("_DstBlend"));
                    Assert.AreEqual(alpha,material.GetFloat("_AlphaBlend") > .5f);
                    var mark = Mark(.1f);
                    if (alpha)
                    {
                        var rotation = Quaternion.AngleAxis(37,Vector3.back);
                        mark.right = rotation * Vector3.left * 1.3f;
                        mark.up = rotation * Vector3.up * 1.3f;
                    }
                    Assert.IsNull(DecalPainter.ApplyStamp(receiver,geo,0,mark,false,material,style));
                    Undo.FlushUndoRecordObjects();
                    var batch = System.Array.Find(go.GetComponentsInChildren<SurfaceDecalBatch>(), b => b.style == style);
                    var baked = batch.GetComponent<MeshFilter>().sharedMesh;
                    var vertices = baked.vertices;
                    var uv = baked.uv;
                    Assert.IsNotEmpty(vertices);
                    var hover = new Mesh();
                    try
                    {
                        geo.BakePreview(hover,0,mark,receiver.transform.localToWorldMatrix);
                        CollectionAssert.AreEqual(vertices,hover.vertices);
                        CollectionAssert.AreEqual(uv,hover.uv);
                        CollectionAssert.AreEqual(baked.triangles,hover.triangles);
                        CollectionAssert.AreEqual(baked.colors32,hover.colors32);
                    }
                    finally { Object.DestroyImmediate(hover); }
                    for (int i = 0; i < vertices.Length; i++)
                    {
                        float u = -Vector3.Dot(vertices[i]-mark.point,mark.right)/mark.right.sqrMagnitude;
                        Assert.AreEqual(.625f + u * (479f / 2048),uv[i].x,.0001f);
                    }
                }
                var combat = DecalPainter.MaterialFor(source,Style.AlphaBlend,Pack.CombatTraces);
                materials.Add(combat);
                Assert.AreEqual(DecalPainter.CombatPath,AssetDatabase.GetAssetPath(combat.mainTexture));
                Assert.AreEqual(2048,combat.mainTexture.width);
                Assert.AreEqual(2048,combat.mainTexture.height);
                for (int i = 0; i < 2; i++)
                {
                    Assert.IsNull(DecalPainter.ApplyStamp(receiver,geo,0,Mark(.1f),false,combat,Style.AlphaBlend,Pack.CombatTraces));
                    Undo.FlushUndoRecordObjects();
                }
                var groups = go.GetComponentsInChildren<SurfaceDecalBatch>();
                Assert.AreEqual(5,groups.Length);
                Assert.AreEqual(2,System.Array.Find(groups,g=>g.pack==Pack.CombatTraces).stamps.Count);
                Assert.AreEqual(1,System.Array.Find(groups,g=>g.pack==Pack.ArchitecturalWear && g.style==Style.AlphaBlend).stamps.Count);
                foreach (float fade in new[]{.5f,1f,0f})
                {
                    typeof(BunkerRoofView).GetMethod("Apply",flags).Invoke(roof,new object[]{fade});
                    foreach (var renderer in go.GetComponentsInChildren<MeshRenderer>())
                    {
                        var block = new MaterialPropertyBlock();
                        renderer.GetPropertyBlock(block);
                        Assert.AreEqual(fade,block.GetFloat("Dither"));
                        Assert.AreEqual(fade >= 1,renderer.forceRenderingOff);
                    }
                }
                Assert.IsNull(DecalPainter.ApplyStamp(receiver,geo,0,Mark(),true,preview));
                Assert.IsEmpty(go.GetComponentsInChildren<SurfaceDecalBatch>());
                using var so = new SerializedObject(roof);
                Assert.AreEqual(0,so.FindProperty("_decalRenderers").arraySize);
                Assert.AreEqual(1,so.FindProperty("_roof").arraySize);
            }
            finally
            {
                Undo.RevertAllDownToGroup(undo);
                EditorSceneManager.ClosePreviewScene(scene);
                Object.DestroyImmediate(preview);
                foreach (var material in materials) Object.DestroyImmediate(material);
                Object.DestroyImmediate(source);
            }
        }
    }
}
