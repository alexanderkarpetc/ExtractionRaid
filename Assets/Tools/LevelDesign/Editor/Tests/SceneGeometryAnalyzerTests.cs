using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace LevelDesign.Editor.Tests
{
    public sealed class SceneGeometryAnalyzerTests
    {
        GameObject root;
        Mesh mesh;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("Geometry test");
            mesh = new Mesh
            {
                vertices = new[] { Vector3.zero, Vector3.right, Vector3.up, Vector3.one },
                subMeshCount = 3
            };
            mesh.SetIndices(new[] { 0, 1, 2 }, MeshTopology.Triangles, 0);
            mesh.SetIndices(new[] { 0, 1, 3, 2 }, MeshTopology.Quads, 1);
            mesh.SetIndices(new[] { 0, 1 }, MeshTopology.Lines, 2);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(mesh);
        }

        T Child<T>() where T : Component
        {
            var go = new GameObject(typeof(T).Name);
            go.transform.SetParent(root.transform);
            return go.AddComponent<T>();
        }

        SceneGeometryAnalyzer Scan() => new(root.GetComponentsInChildren<Renderer>(true),
            root.GetComponentsInChildren<LODGroup>(true), root.GetComponentsInChildren<Light>(true));

        [Test]
        public void GroupsSharedGeometryAndChecksActualLodMembership()
        {
            var renderer = Child<MeshRenderer>();
            renderer.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            var skin = Child<SkinnedMeshRenderer>();
            skin.sharedMesh = mesh;
            skin.shadowCastingMode = ShadowCastingMode.Off;
            var group = root.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(.1f, new Renderer[] { renderer }) });
            var result = Scan();
            Assert.AreEqual(1, result.Meshes.Count);
            Assert.AreEqual(3, result.Meshes[0].Triangles);
            Assert.AreEqual(6, result.Triangles);
            Assert.AreEqual(1, result.Meshes[0].Casters);
            Assert.AreEqual(1, result.WithoutLod);
            group.enabled = false;
            Assert.AreEqual(2, Scan().WithoutLod);
            renderer.enabled = false;
            skin.gameObject.SetActive(false);
            Assert.IsEmpty(Scan().Meshes);
        }

        [Test]
        public void OverlapRequiresSharedLayersAndIncludesTouchingSpheres()
        {
            var a = Child<Light>();
            var b = Child<Light>();
            a.type = LightType.Point;
            b.type = LightType.Spot;
            a.lightmapBakeType = b.lightmapBakeType = LightmapBakeType.Realtime;
            a.shadows = b.shadows = LightShadows.Hard;
            a.range = b.range = 2;
            b.transform.position = Vector3.right * 4;
            var result = Scan();
            Assert.AreEqual(2, result.ShadowLights);
            foreach (var light in result.LocalLights)
                Assert.AreEqual(1, light.Neighbours.Count);
            b.transform.position += Vector3.right;
            Assert.IsEmpty(Scan().LocalLights[0].Neighbours);
            b.transform.position = Vector3.zero;
            a.cullingMask = 1;
            b.cullingMask = 2;
            Assert.IsEmpty(Scan().LocalLights[0].Neighbours);
            b.lightmapBakeType = LightmapBakeType.Baked;
            Assert.AreEqual(1, Scan().ShadowLights);
        }
    }
}
