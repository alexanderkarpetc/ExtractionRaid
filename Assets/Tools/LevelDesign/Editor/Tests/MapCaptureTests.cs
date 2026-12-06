using System;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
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
        public void LoadOverviewRestoresGridAndAvailableRenderSettings(bool legacy)
        {
            string source = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
            var window = ScriptableObject.CreateInstance<MapCaptureWindow>();
            var image = new Texture2D(4096, 32);
            var scene = SceneManager.GetActiveScene();
            string originalName = scene.name;
            try
            {
                if (string.IsNullOrEmpty(originalName)) scene.name = "MapOverviewTest";
                var layout = new MapCaptureLayout(new Rect(-16, 23, 128, 1), 4096,
                    string.IsNullOrEmpty(scene.path) ? scene.name : scene.path);
                layout.sectorSize = 8;
                layout.hasRenderSettings = !legacy;
                layout.layerMask = 123;
                layout.disableSceneFog = false;
                var settings = new SerializedObject(window);
                int originalMask = settings.FindProperty("layers").intValue;
                bool originalFog = settings.FindProperty("disableSceneFog").boolValue;
                File.WriteAllBytes(Path.Combine(source, "map.png"), image.EncodeToPNG());
                File.WriteAllText(Path.Combine(source, "map.json"), JsonUtility.ToJson(layout));
                window.LoadOverview(source);
                settings.Update();
                Assert.That(settings.FindProperty("minXZ").vector2Value, Is.EqualTo(new Vector2(-16, 23)));
                Assert.That(settings.FindProperty("maxXZ").vector2Value, Is.EqualTo(new Vector2(112, 24)));
                Assert.That(settings.FindProperty("sectorSize").floatValue, Is.EqualTo(8));
                Assert.That(settings.FindProperty("resolution").intValue, Is.EqualTo(4096));
                Assert.That(settings.FindProperty("layers").intValue, Is.EqualTo(legacy ? originalMask : 123));
                Assert.That(settings.FindProperty("disableSceneFog").boolValue, Is.EqualTo(legacy && originalFog));
                layout.sectorId = "B2";
                File.WriteAllText(Path.Combine(source, "map.json"), JsonUtility.ToJson(layout));
                Assert.Throws<InvalidDataException>(() => window.LoadOverview(source));
            }
            finally
            {
                Object.DestroyImmediate(window);
                Object.DestroyImmediate(image);
                if (string.IsNullOrEmpty(originalName)) scene.name = originalName;
                Directory.Delete(source, true);
            }
        }

        [Test]
        public void ExportsGoToTheSharedSceneFolder()
        {
            Assert.That(MapCapture.SceneFolder("Level_01"), Is.EqualTo(Path.GetFullPath(
                Path.Combine(Application.dataPath, "../LevelDesign/References/Level_01"))));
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

        [TestCase(1, -400, 150)]
        [TestCase(2, -350, 150)]
        [TestCase(3, -400, 100)]
        [TestCase(4, -350, 100)]
        public void SubsectorsUseTopLeftNumberingAndKeepTheirParentId(int part, float x, float z)
        {
            var grid = new MapSectorGrid(new Rect(-500, -500, 1000, 1000), 100);
            const int b4 = 31;
            Assert.That(grid.SubsectorId(b4, part), Is.EqualTo("B4-" + part));
            Assert.That(grid.SubsectorBounds(b4, part), Is.EqualTo(new Rect(x, z, 50, 50)));
            var capture = new MapCaptureLayout(grid.SubsectorBounds(b4, part), 4096, "fixture");
            Assert.That(capture.width, Is.EqualTo(4096));
            Assert.That(capture.height, Is.EqualTo(4096));
            Assert.That(capture.maxX - capture.minX, Is.EqualTo(50));
            Assert.Throws<ArgumentOutOfRangeException>(() => grid.SubsectorBounds(b4, 5));
        }

        [Test]
        public void ClippedSectorSplitsIntoFourEqualRectangles()
        {
            var grid = new MapSectorGrid(new Rect(-10, 20, 130, 170), 100);
            var parent = grid.Bounds(3);
            float sum = 0;
            for (int i = 1; i <= 4; i++)
            {
                var part = grid.SubsectorBounds(3, i);
                Assert.That(part.size, Is.EqualTo(parent.size * 0.5f));
                Assert.That(part.xMin, Is.GreaterThanOrEqualTo(parent.xMin));
                Assert.That(part.yMin, Is.GreaterThanOrEqualTo(parent.yMin));
                Assert.That(part.xMax, Is.LessThanOrEqualTo(parent.xMax));
                Assert.That(part.yMax, Is.LessThanOrEqualTo(parent.yMax));
                sum += part.width * part.height;
            }
            Assert.That(sum, Is.EqualTo(parent.width * parent.height));
        }

        [Test]
        public void SubsectorExportIncludesParentAndWorldBounds()
        {
            var grid = new MapSectorGrid(new Rect(-500, -500, 1000, 1000), 100);
            var layout = new MapCaptureLayout(grid.SubsectorBounds(3, 2), 64, "fixture")
            {
                sectorId = grid.SubsectorId(3, 2), parentSectorId = grid.Id(3),
                subsectorIndex = 2, sectorSize = grid.Size
            };
            string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            var render = MapCapture.Render(layout, 0, _ => { }, image =>
            {
                string output = MapCapture.Save(folder, layout, image);
                var saved = JsonUtility.FromJson<MapCaptureLayout>(File.ReadAllText(Path.Combine(output, "map.json")));
                Assert.That(Path.GetFileName(output), Does.StartWith("Sector-D1-2-"));
                Assert.That(saved.parentSectorId, Is.EqualTo("D1"));
                Assert.That(saved.subsectorIndex, Is.EqualTo(2));
                Assert.That(saved.minX, Is.EqualTo(-150));
                Assert.That(saved.maxZ, Is.EqualTo(500));
                Assert.That(saved.width, Is.EqualTo(64));
                Assert.That(saved.sectorSize, Is.EqualTo(100));
                Assert.That(saved.sectorId, Is.EqualTo("D1-2"));
            }, true);
            try { while (render.MoveNext()) { } }
            finally
            {
                ((IDisposable)render).Dispose();
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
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
