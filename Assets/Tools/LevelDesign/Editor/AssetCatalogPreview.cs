using System;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LevelDesign.Editor
{
    internal sealed class AssetCatalogPreview : IDisposable
    {
        readonly PreviewRenderUtility preview = new PreviewRenderUtility();

        public AssetCatalogPreview()
        {
            preview.camera.orthographic = true;
            preview.camera.clearFlags = CameraClearFlags.SolidColor;
            preview.camera.backgroundColor = new Color32(46, 50, 55, 255);
            preview.ambientColor = Color.gray;
            preview.lights[0].intensity = 1.35f;
            preview.lights[0].transform.rotation = Quaternion.Euler(45, -35, 0);
            preview.lights[1].intensity = 0.65f;
            preview.lights[1].transform.rotation = Quaternion.Euler(35, 145, 0);
        }

        public void Capture(GameObject prefab, AssetCatalogEntry entry, Action<string, byte[]> save)
        {
            var instance = preview.InstantiatePrefabInScene(prefab);
            try
            {
                instance.transform.position = Vector3.zero;
                instance.SetActive(true);
                foreach (var light in instance.GetComponentsInChildren<Light>()) light.enabled = false;
                foreach (var lod in instance.GetComponentsInChildren<LODGroup>()) lod.ForceLOD(0);
                Bounds bounds = default;
                bool found = false;
                foreach (var renderer in instance.GetComponentsInChildren<Renderer>())
                {
                    if (!renderer.enabled || renderer.forceRenderingOff || renderer.bounds.size == Vector3.zero) continue;
                    if (found) bounds.Encapsulate(renderer.bounds);
                    else bounds = renderer.bounds;
                    found = true;
                }
                if (!found) return;
                entry.sizeMeters = bounds.size;
                save("top", Render(bounds, Quaternion.Euler(90, 0, 0)));
                save("angled", Render(bounds, Quaternion.Euler(35, 45, 0)));
            }
            finally { Object.DestroyImmediate(instance); }
        }

        byte[] Render(Bounds bounds, Quaternion rotation)
        {
            var camera = preview.camera;
            float radius = Mathf.Max(0.05f, bounds.extents.magnitude);
            camera.transform.SetPositionAndRotation(bounds.center - rotation * Vector3.forward * (2 * radius + 1), rotation);
            camera.nearClipPlane = 0.01f;
            camera.farClipPlane = radius * 4 + 2;
            float Span(Vector3 axis) => Vector3.Dot(bounds.extents, new Vector3(Mathf.Abs(axis.x), Mathf.Abs(axis.y), Mathf.Abs(axis.z)));
            camera.orthographicSize = 1.12f * Mathf.Max(0.01f, Span(camera.transform.right), Span(camera.transform.up));
            preview.BeginStaticPreview(new Rect(0, 0, 384, 384));
            Texture2D image = null;
            try { preview.Render(true); }
            finally { image = preview.EndStaticPreview(); }
            try { return image.EncodeToPNG(); }
            finally { Object.DestroyImmediate(image); }
        }

        public void Dispose() => preview.Cleanup();
    }
}
