using System;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace LevelDesign.Editor.Tests
{
    public sealed class MapCaptureTests
    {
        [TestCase(512, 256, 8192, 4096)]
        [TestCase(256, 512, 4096, 8192)]
        public void LayoutPreservesExtentAndSharedTileEdges(int w, int h, int pixelsX, int pixelsZ)
        {
            var layout = new MapCaptureLayout(new Rect(-400, 27, w, h), 8192, "test");
            Assert.That(layout.width, Is.EqualTo(pixelsX));
            Assert.That(layout.height, Is.EqualTo(pixelsZ));
            var first = layout.WorldRect(0, 0, 1024, 1024);
            var next = layout.WorldRect(1024, 1024, pixelsX - 1024, pixelsZ - 1024);
            Assert.That(next.min, Is.EqualTo(first.max));
            Assert.That(next.max, Is.EqualTo(new Vector2(-400 + w, 27 + h)));
        }

        [Test]
        public void EmptyBoundsRejected()
        {
            Assert.Throws<ArgumentException>(() => new MapCaptureLayout(new Rect(), 8192, "test"));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void SharedReferenceContainsOnlyTheCompletedBundle(bool overview)
        {
            string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            var source = Directory.CreateDirectory(Path.Combine(root, "capture")).FullName;
            try
            {
                var layout = new MapCaptureLayout(new Rect(0, 0, 100, 100), 8, "Assets/Scenes/Level_01.unity");
                layout.sectorSize = 100;
                layout.sectorId = overview ? "" : "D1";
                File.WriteAllText(Path.Combine(source, "map.json"), JsonUtility.ToJson(layout));
                File.WriteAllBytes(Path.Combine(source, "map.png"), new byte[] { 1, 2 });
                File.WriteAllText(Path.Combine(source, "notes.txt"), "local");
                string refs = Path.Combine(root, "References");
                if (overview)
                {
                    Assert.Throws<FileNotFoundException>(() => MapCapture.ShareExport(source, refs));
                    Assert.That(Directory.GetFileSystemEntries(Path.Combine(refs, "Level_01")), Is.Empty);
                    File.WriteAllText(Path.Combine(source, "sectors.svg"), "<svg/>");
                }
                string shared = MapCapture.ShareExport(source, refs);
                Assert.That(shared, Is.EqualTo(Path.Combine(refs, "Level_01", "capture")));
                Assert.That(File.Exists(Path.Combine(shared, "sectors.svg")), Is.EqualTo(overview));
                Assert.That(File.Exists(Path.Combine(shared, "notes.txt")), Is.False);
                Assert.That(File.ReadAllBytes(Path.Combine(shared, "map.png")), Is.EqualTo(new byte[] { 1, 2 }));
                Assert.Throws<IOException>(() => MapCapture.ShareExport(source, refs));
            }
            finally { Directory.Delete(root, true); }
        }

        [Test]
        public void SectorsFollowOverviewAndClipPartialEdges()
        {
            var grid = new MapSectorGrid(new Rect(-500, -470, 2700, 970), 100);
            Assert.That(grid.Columns, Is.EqualTo(27));
            Assert.That(grid.Rows, Is.EqualTo(10));
            Assert.That(grid.Id(26), Is.EqualTo("AA1"));
            int b4 = 3 * grid.Columns + 1;
            Assert.That(grid.Id(b4), Is.EqualTo("B4"));
            Assert.That(grid.Bounds(b4), Is.EqualTo(new Rect(-400, 100, 100, 100)));
            Assert.That(grid.DisplayRect(b4, new Rect(10, 20, 2700, 970)),
                Is.EqualTo(new Rect(110, 320, 100, 100)));
            Assert.That(grid.Bounds(grid.Count - 1), Is.EqualTo(new Rect(2100, -470, 100, 70)));
            var layout = new MapCaptureLayout(grid.Bounds(b4), 4096, "fixture");
            Assert.That(layout.width, Is.EqualTo(4096));
            Assert.That(layout.WorldRect(0, 0, layout.width, layout.height), Is.EqualTo(grid.Bounds(b4)));
        }

        [TestCase(true, true, false)]
        [TestCase(true, false, true)]
        [TestCase(false, true, false)]
        public void FogOverrideIsLimitedToCapture(bool initial, bool disableFog, bool expected)
        {
            bool original = RenderSettings.fog;
            bool? during = null;
            void Observe(ScriptableRenderContext context, Camera camera)
            {
                if (camera.name == "Map Capture Camera") during = RenderSettings.fog;
            }
            var layout = new MapCaptureLayout(new Rect(0, 0, 1, 1), 8, "test");
            var render = MapCapture.Render(layout, 0, _ => { }, _ => { }, disableFog);
            RenderPipelineManager.beginCameraRendering += Observe;
            try
            {
                Unsupported.SetRenderSettingsUseFogNoDirty(initial);
                Assert.That(render.MoveNext(), Is.True);
                Assert.That(during, Is.EqualTo(expected));
                Assert.That(RenderSettings.fog, Is.EqualTo(initial));
            }
            finally
            {
                ((IDisposable)render).Dispose();
                RenderPipelineManager.beginCameraRendering -= Observe;
                Unsupported.SetRenderSettingsUseFogNoDirty(original);
            }
        }

        [Test]
        public void ExportContainsOrientedContiguousGeometryAndMatchingMetadata()
        {
            // Two tiles plus a two-pixel edge tile. Use distant geometry and an isolated layer.
            var layout = new MapCaptureLayout(new Rect(-8000, 9000, 32, 8), 2050, "fixture");
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            var decoded = new Texture2D(2, 2);
            string folder = Path.Combine(Path.GetTempPath(), "MapCaptureTest-" + Guid.NewGuid().ToString("N"));
            try
            {
                ground.layer = 31;
                ground.transform.position = new Vector3(-7984, 2, 9006);
                ground.transform.localScale = new Vector3(34, 1, 4);
                material.SetColor("_BaseColor", Color.red);
                ground.GetComponent<Renderer>().sharedMaterial = material;
                string output = null;
                var grid = new MapSectorGrid(new Rect(-8000, 9000, 32, 8), 8);
                var render = MapCapture.Render(layout, 1 << 31, _ => { },
                    image => output = MapCapture.Save(folder, layout, image, grid));
                while (render.MoveNext()) { }
                var metadata = JsonUtility.FromJson<MapCaptureLayout>(File.ReadAllText(Path.Combine(output, "map.json")));
                Assert.That(decoded.LoadImage(File.ReadAllBytes(Path.Combine(output, "map.png"))), Is.True);
                Assert.That(decoded.width, Is.EqualTo(metadata.width));
                Assert.That(decoded.height, Is.EqualTo(metadata.height));
                Assert.That(metadata.maxZ, Is.EqualTo(9008));
                string overview = File.ReadAllText(Path.Combine(output, "sectors.svg"));
                Assert.That(overview, Does.Contain("map.png").And.Contain(">D1</text>"));
                foreach (int x in new[] { 0, 1023, 1024, 2047, 2048, 2049 })
                {
                    Assert.That(decoded.GetPixel(x, decoded.height * 3 / 4).r, Is.GreaterThan(0.8f));
                    Assert.That(decoded.GetPixel(x, decoded.height / 4).r, Is.LessThan(0.1f));
                }
            }
            finally
            {
                Object.DestroyImmediate(ground);
                Object.DestroyImmediate(material);
                Object.DestroyImmediate(decoded);
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }
    }
}
