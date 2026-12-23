using NUnit.Framework;
using UnityEngine;

namespace ExtractionRaid.Editor.SplatMap.Tests
{
    public class PaintMaterialTests
    {
        [Test]
        public void PainterRestoresSelectedSlotAndIgnoresOtherMaterialUVs()
        {
            var go = new GameObject("Paint test",typeof(MeshFilter),typeof(MeshRenderer));
            var mesh = new Mesh { vertices = new[] { Vector3.zero,Vector3.right,Vector3.up,
                Vector3.forward,Vector3.forward+Vector3.right,Vector3.forward+Vector3.up } };
            var other = new Material(Shader.Find("Hidden/InternalErrorShader"));
            var splat = new Material(Shader.Find("ExtractShaders/SplatRGBA"));
            var window = ScriptableObject.CreateInstance<SplatMapPainterWindow>();
            var renderer = go.GetComponent<MeshRenderer>();
            try
            {
                mesh.subMeshCount = 2;
                mesh.SetTriangles(new[] { 0,1,2 },0);
                mesh.SetTriangles(new[] { 3,4,5 },1);
                mesh.uv = new[] { Vector2.one*8,Vector2.one*9,Vector2.one*10,Vector2.zero,Vector2.right,Vector2.up };
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                renderer.sharedMaterials = new[] { other,splat };
                window.SetTarget(renderer);
                window.BeginMap(false);
                Assert.IsTrue(SplatMapPainterWindow.HasOpenMapFor(renderer));
                Assert.AreSame(other,renderer.sharedMaterials[0]);
                Assert.AreNotSame(splat,renderer.sharedMaterials[1]);
                Assert.IsNotNull(renderer.sharedMaterials[1].GetTexture("_SplatMap"));
                window.DiscardChanges();
                window.SetTarget(renderer,0);
                Assert.AreSame(other,renderer.sharedMaterials[0]);
                Assert.AreSame(splat,renderer.sharedMaterials[1]);
            }
            finally
            {
                Object.DestroyImmediate(window);
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(mesh);
                Object.DestroyImmediate(other);
                Object.DestroyImmediate(splat);
            }
        }

        [Test]
        public void PaintCoordinatesRequireExplicitAtlasMarker()
        {
            var mesh = new Mesh { vertices = new[] { Vector3.zero }, uv = new[] { Vector2.one*6 } };
            var material = new Material(Shader.Find("ExtractShaders/SplatRGBA"));
            try
            {
                mesh.SetUVs(4,new[] { new Vector3(.2f,.4f,0) });
                Assert.AreEqual(Vector2.one*6,PaintMaterial.UV(mesh,material)[0]);
                mesh.SetUVs(4,new[] { new Vector3(.2f,.4f,-1) });
                Assert.AreEqual(new Vector2(.2f,.4f),PaintMaterial.UV(mesh,material)[0]);
            }
            finally
            {
                Object.DestroyImmediate(mesh);
                Object.DestroyImmediate(material);
            }
        }

        [TestCase(0, 0.1f)]
        [TestCase(1, 0.3f)]
        [TestCase(2, 0.6f)]
        [TestCase(3, 0.8f)]
        public void ExistingMaskUsesSelectedChannel(float channel, float expected)
        {
            Assert.That(PaintMaterial.Grayscale(new Color(0.1f, 0.3f, 0.6f, 0.8f), channel),
                Is.EqualTo(new Color(expected, expected, expected, 1)));
        }

        [Test]
        public void RoadMaskUsesIndependentUVAndPreservesBlendSettings()
        {
            var shader = Shader.Find("ExtractionRaid/Road Marking Unlit");
            Assert.That(shader, Is.Not.Null);
            var material = new Material(shader);
            var mesh = new Mesh();
            try
            {
                mesh.vertices = new[] { Vector3.zero };
                mesh.uv = new[] { new Vector2(0, 10) };
                mesh.uv2 = new[] { new Vector2(0, 1) };
                material.SetFloat("_UseRoadMaskUV", 1);
                material.SetFloat("_MaskChannel", 3);
                material.SetFloat("_SrcBlend", 1);
                material.SetFloat("_DstBlend", 1);
                material.SetFloat("_DepthOffset", -2);
                PaintMaterial.Configure(material, true);
                Assert.That(PaintMaterial.UV(mesh, material)[0], Is.EqualTo(new Vector2(0, 1)));
                Assert.That(material.GetFloat("_MaskChannel"), Is.Zero);
                Assert.That(material.GetFloat("_SrcBlend"), Is.EqualTo(1));
                Assert.That(material.GetFloat("_DstBlend"), Is.EqualTo(1));
                Assert.That(material.GetFloat("_DepthOffset"), Is.EqualTo(-2));
                material.SetFloat("_UseRoadMaskUV", 0);
                Assert.That(PaintMaterial.UV(mesh, material)[0], Is.EqualTo(new Vector2(0, 10)));
            }
            finally { Object.DestroyImmediate(material); Object.DestroyImmediate(mesh); }
        }
    }
}
