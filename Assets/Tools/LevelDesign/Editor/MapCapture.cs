using System;
using System.Collections;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace LevelDesign.Editor
{
    [Serializable]
    public sealed class MapCaptureLayout
    {
        public string scene;
        public string sectorId;
        public float sectorSize;
        public float minX, minZ, maxX, maxZ;
        public int width, height;
        public string pixelOrigin = "top-left";
        public string rightAxis = "+X", upAxis = "+Z";

        public MapCaptureLayout(Rect area, int longEdge, string scene)
        {
            if (!(area.width > 0 && area.height > 0) || longEdge < 1 ||
                !float.IsFinite(area.xMax) || !float.IsFinite(area.yMax) ||
                !float.IsFinite(area.xMin) || !float.IsFinite(area.yMin))
                throw new ArgumentException("Enter finite, increasing X/Z bounds.");
            this.scene = scene;
            minX = area.xMin;
            maxX = area.xMax;
            minZ = area.yMin;
            maxZ = area.yMax;
            float longest = Mathf.Max(area.width, area.height);
            width = Mathf.Max(1, Mathf.RoundToInt(area.width / longest * longEdge));
            height = Mathf.Max(1, Mathf.RoundToInt(area.height / longest * longEdge));
        }

        // RenderTexture and ReadPixels both start at the lower left.
        public Rect WorldRect(int x, int y, int w, int h)
        {
            float dx = (maxX - minX) / width;
            float dz = (maxZ - minZ) / height;
            return new Rect(minX + x * dx, minZ + y * dz, w * dx, h * dz);
        }
    }

    public static class MapCapture
    {
        public static string ReferenceRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "../LevelDesign/References"));

        public static string ShareExport(string exportFolder, string referenceRoot)
        {
            var source = new DirectoryInfo(exportFolder);
            string metadata = Path.Combine(source.FullName, "map.json");
            var layout = JsonUtility.FromJson<MapCaptureLayout>(File.ReadAllText(metadata));
            string scene = Path.GetFileNameWithoutExtension(layout?.scene);
            if (string.IsNullOrWhiteSpace(scene) || scene.TrimEnd(' ', '.') != scene ||
                scene.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || layout.width <= 0 || layout.height <= 0)
                throw new InvalidDataException("Select a completed map export containing map.json and map.png.");

            string parent = Directory.CreateDirectory(Path.Combine(referenceRoot, scene)).FullName;
            string destination = Path.Combine(parent, source.Name);
            if (Directory.Exists(destination)) throw new IOException("A reference with this export name already exists: " + destination);
            string stage = Directory.CreateDirectory(Path.Combine(parent, ".sharing-" + Guid.NewGuid().ToString("N"))).FullName;
            try
            {
                File.Copy(metadata, Path.Combine(stage, "map.json"));
                File.Copy(Path.Combine(source.FullName, "map.png"), Path.Combine(stage, "map.png"));
                string grid = Path.Combine(source.FullName, "sectors.svg");
                if (File.Exists(grid) || (string.IsNullOrEmpty(layout.sectorId) && layout.sectorSize > 0))
                    File.Copy(grid, Path.Combine(stage, "sectors.svg"));
                Directory.Move(stage, destination);
                return destination;
            }
            finally
            {
                if (Directory.Exists(stage)) Directory.Delete(stage, true);
            }
        }

        public static IEnumerator Render(MapCaptureLayout layout, int layers,
            Action<float> progress, Action<Texture2D> complete, bool disableSceneFog = false)
        {
            const int tileSize = 1024;
            // Discard a border so screen-space sampling has neighbours at internal seams.
            const int border = 32;
            int tileWidth = Mathf.Min(tileSize, layout.width);
            int tileHeight = Mathf.Min(tileSize, layout.height);
            var owner = EditorUtility.CreateGameObjectWithHideFlags("Map Capture Camera",
                HideFlags.HideAndDontSave, typeof(Camera));
            RenderTexture target = null;
            Texture2D image = null;
            try
            {
                var camera = owner.GetComponent<Camera>();
                camera.enabled = false;
                camera.orthographic = true;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.cullingMask = layers;
                camera.allowHDR = false;
                camera.allowMSAA = false;
                camera.useOcclusionCulling = false;
                var pipelineCamera = camera.GetUniversalAdditionalCameraData();
                pipelineCamera.renderPostProcessing = false;
                pipelineCamera.renderShadows = false;
                camera.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                var range = VerticalRange(layout, layers);
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = range.y - range.x + 4f;
                image = new Texture2D(layout.width, layout.height, TextureFormat.RGB24, false);
                target = RenderTexture.GetTemporary(tileWidth + 2 * border, tileHeight + 2 * border,
                    24, RenderTextureFormat.ARGB32);
                camera.targetTexture = target;
                var request = new RenderPipeline.StandardRequest { destination = target };
                if (!RenderPipeline.SupportsRenderRequest(camera, request))
                    throw new InvalidOperationException("The active render pipeline does not support map capture.");

                for (int y = 0; y < layout.height; y += tileHeight)
                for (int x = 0; x < layout.width; x += tileWidth)
                {
                    // Keep edge tiles at the same scale and crop their unused pixels.
                    var world = layout.WorldRect(x - border, y - border, target.width, target.height);
                    camera.aspect = world.width / world.height;
                    camera.orthographicSize = world.height * 0.5f;
                    camera.transform.position = new Vector3(world.center.x, range.y + 2f, world.center.y);
                    var previous = RenderTexture.active;
                    int w = Mathf.Min(tileWidth, layout.width - x);
                    int h = Mathf.Min(tileHeight, layout.height - y);
                    bool suppressFog = disableSceneFog && RenderSettings.fog;
                    try
                    {
                        if (suppressFog) Unsupported.SetRenderSettingsUseFogNoDirty(false);
                        RenderPipeline.SubmitRenderRequest(camera, request);
                        RenderTexture.active = target;
                        image.ReadPixels(new Rect(border, border, w, h), x, y, false);
                    }
                    finally
                    {
                        if (suppressFog) Unsupported.SetRenderSettingsUseFogNoDirty(true);
                        RenderTexture.active = previous;
                    }
                    progress((y * layout.width + (x + w) * h) / (float)(layout.width * layout.height));
                    yield return null;
                }
                complete(image);
            }
            finally
            {
                Object.DestroyImmediate(owner);
                if (target) RenderTexture.ReleaseTemporary(target);
                if (image) Object.DestroyImmediate(image);
            }
        }

        static Vector2 VerticalRange(MapCaptureLayout layout, int layers)
        {
            var range = new Vector2(float.PositiveInfinity, float.NegativeInfinity);
            void Include(Bounds bounds, GameObject go)
            {
                if ((layers & (1 << go.layer)) == 0 || bounds.max.x < layout.minX ||
                    bounds.min.x > layout.maxX || bounds.max.z < layout.minZ || bounds.min.z > layout.maxZ) return;
                range.x = Mathf.Min(range.x, bounds.min.y);
                range.y = Mathf.Max(range.y, bounds.max.y);
            }
            foreach (var renderer in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                if (renderer.enabled) Include(renderer.bounds, renderer.gameObject);
            foreach (var terrain in Terrain.activeTerrains)
                if (terrain.terrainData) Include(TerrainBounds(terrain), terrain.gameObject);
            return float.IsPositiveInfinity(range.x) ? Vector2.zero : range;
        }

        internal static Bounds TerrainBounds(Terrain terrain)
        {
            var bounds = terrain.terrainData.bounds;
            bounds.center += terrain.GetPosition();
            return bounds;
        }

        public static string Save(string folder, MapCaptureLayout layout, Texture2D image, MapSectorGrid overview = null)
        {
            Directory.CreateDirectory(folder);
            string id = Guid.NewGuid().ToString("N");
            string staging = Path.Combine(folder, ".map-" + id);
            string prefix = string.IsNullOrEmpty(layout.sectorId) ? "Map" : "Sector-" + layout.sectorId;
            string output = Path.Combine(folder, $"{prefix}-{DateTime.Now:yyyyMMdd-HHmmss}-{id.Substring(0, 8)}");
            Directory.CreateDirectory(staging);
            try
            {
                File.WriteAllBytes(Path.Combine(staging, "map.png"), image.EncodeToPNG());
                if (overview != null)
                    File.WriteAllText(Path.Combine(staging, "sectors.svg"), overview.OverviewSvg(layout.width, layout.height));
                File.WriteAllText(Path.Combine(staging, "map.json"), JsonUtility.ToJson(layout, true));
                Directory.Move(staging, output);
                return output;
            }
            finally
            {
                if (Directory.Exists(staging)) Directory.Delete(staging, true);
            }
        }
    }
}
