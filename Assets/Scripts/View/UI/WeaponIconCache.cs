using System;
using System.Collections.Generic;
using System.IO;
using Adapters;
using Cysharp.Threading.Tasks;
using UnityEngine.Experimental.Rendering;
using State;
using UnityEngine;
using Object = UnityEngine.Object;

namespace View.UI
{
    // App owns one cache across scene changes. Only displayed assemblies enter the queue.
    public sealed class WeaponIconCache : IDisposable
    {
        // Increment when a prefab, material or the studio lighting/framing changes.
        const string Version = "v2";
        public static string Folder => Path.Combine(Application.persistentDataPath, "WeaponIcons", Version);
        readonly ICoreDefinitionRegistry _registry;
        readonly Dictionary<string, Picture> _pictures = new();
        readonly Queue<Picture> _pending = new();
        bool _disk = true, _busy, _disposed;

        public WeaponIconCache(ICoreDefinitionRegistry registry) => _registry = registry;

        public sealed class Picture
        {
            internal string Key;
            internal WeaponConfiguration Build;
            public Texture2D Icon { get; internal set; }
            public Texture2D Shadow { get; internal set; }
            internal Action Ready;
            internal bool Pending;
        }

        public static string VisualKey(WeaponConfiguration build, Func<string, bool> visible)
        {
            string key = build.Payload.DefinitionId + "/" + build.Delivery.DefinitionId;
            if (build.Attachments == null) return key;
            List<string> parts = null;
            foreach (var mod in build.Attachments)
            {
                if (!visible(mod.DefinitionId)) continue;
                parts ??= new List<string>();
                parts.Add((int)mod.Slot + ":" + mod.DefinitionId);
            }
            if (parts == null) return key;
            parts.Sort(StringComparer.Ordinal);
            return key + "/" + string.Join("/", parts);
        }

        bool Visible(string id) => _registry != null && !string.IsNullOrEmpty(id) &&
            _registry.TryGetAttachment(id, out var def) && def && def.ModelPrefab;

        public Picture Request(WeaponConfiguration build)
        {
            if (_disposed || string.IsNullOrEmpty(build.Payload.DefinitionId) ||
                string.IsNullOrEmpty(build.Delivery.DefinitionId)) return null;
            string key = VisualKey(build, Visible);
            if (_pictures.TryGetValue(key, out var existing)) return existing;
            // Attachment installation replaces the array. Keep a snapshot until this job runs.
            if (build.Attachments != null) build.Attachments = (AttachmentInstance[])build.Attachments.Clone();
            var picture = new Picture { Key = key, Build = build, Pending = true };
            _pictures.Add(key, picture);
            _pending.Enqueue(picture);
            return picture;
        }

        public void Tick()
        {
            if (_disposed || _busy || !_pending.TryDequeue(out var picture)) return;
            _busy = true;
            Process(picture).Forget();
        }

        async UniTask Process(Picture picture)
        {
            try
            {
                string name = Hash128.Compute(picture.Key).ToString();
                string path = Path.Combine(Folder, name + ".png");
                var icon = Read(path);
                if (!icon)
                {
                    var build = picture.Build;
                    if (_registry == null || !_registry.TryGetPayload(build.Payload.DefinitionId, out var payload) ||
                        !_registry.TryGetDelivery(build.Delivery.DefinitionId, out var delivery)) return;
                    var source = WeaponPreviewElement.RenderIcon(payload, delivery, build.Attachments, _registry);
                    if (source == null) return;

                    // The worker only sees the pixel array. Texture objects stay on Unity's thread.
                    string error = null;
                    var pixels = await UniTask.RunOnThreadPool(() =>
                    {
                        var result = FrameIcon(source);
                        if (result != null && _disk) error = Write(path, result);
                        return result;
                    });
                    if (_disposed || pixels == null) return;
                    if (error != null)
                    {
                        _disk = false;
                        Debug.LogWarning("Weapon icons will stay in memory only: " + error);
                    }
                    icon = new Texture2D(256, 256, TextureFormat.RGBA32, false);
                    icon.SetPixels32(pixels);
                }
                picture.Icon = icon;
                icon.name = "WeaponIcon_" + name;
                icon.wrapMode = TextureWrapMode.Clamp;
                picture.Shadow = MakeShadow(icon);
                icon.Apply(false, true);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"Weapon icon {picture.Key}: {ex.Message}");
            }
            finally
            {
                _busy = false;
                picture.Pending = false;
                picture.Build = default;
                var ready = picture.Ready;
                picture.Ready = null;
                if (picture.Icon) ready?.Invoke();
            }
        }

        Texture2D Read(string path)
        {
            if (!_disk || !File.Exists(path)) return null;
            var icon = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (icon.LoadImage(File.ReadAllBytes(path)) && icon.width == 256 && icon.height == 256)
                    return icon;
            }
            catch (Exception ex) { Debug.LogWarning("Unreadable weapon icon: " + ex.Message); }
            Object.Destroy(icon);
            return null;
        }

        // Crop by the rendered silhouette, so long stocks and offset optics stay inside the slot.
        static Color32[] FrameIcon(Color32[] src)
        {
            const int size = 256;
            int width = (int)Math.Sqrt(src.Length);
            int left = width, right = -1, bottom = width, top = -1;
            for (int i = 0; i < src.Length; i++)
            {
                if (src[i].a < 128) continue;
                int x = i % width, y = i / width;
                left = Mathf.Min(left, x);
                right = Mathf.Max(right, x);
                bottom = Mathf.Min(bottom, y);
                top = Mathf.Max(top, y);
            }
            if (right <= left || top <= bottom) return null;
            float scale = Mathf.Max(right - left + 1, top - bottom + 1) / 228f;
            float cx = (left + right + 1) * .5f, cy = (bottom + top + 1) * .5f;
            var dst = new Color32[size * size];
            for (int i = 0; i < dst.Length; i++)
            {
                float x0 = cx + (i % size - size / 2) * scale, y0 = cy + (i / size - size / 2) * scale;
                float weight = 0, r = 0, g = 0, b = 0;
                for (int y = Mathf.Max(0, (int)y0); y < y0 + scale && y < width; y++)
                for (int x = Mathf.Max(0, (int)x0); x < x0 + scale && x < width; x++)
                {
                    var c = src[y * width + x];
                    if (c.a == 0) continue;
                    float w = (Mathf.Min(x + 1, x0 + scale) - Mathf.Max(x, x0)) *
                              (Mathf.Min(y + 1, y0 + scale) - Mathf.Max(y, y0));
                    weight += w;
                    r += c.r * w;
                    g += c.g * w;
                    b += c.b * w;
                }
                if (weight > 0) dst[i] = new Color32((byte)(r / weight), (byte)(g / weight),
                    (byte)(b / weight), (byte)Mathf.Min(255, Mathf.RoundToInt(255 * weight / (scale * scale))));
            }
            // A fine warm edge helps dark metal read against the graphite backpack.
            for (int i = size + 1; i < dst.Length - size - 1; i++)
            {
                if (dst[i].a == 0) continue;
                int rim = (510 - dst[i + size].a - dst[i - 1].a) / 9;
                dst[i].r = (byte)Math.Min(255, dst[i].r * 1.12f + rim);
                dst[i].g = (byte)Math.Min(255, dst[i].g * 1.1f + rim);
                dst[i].b = (byte)Math.Min(255, dst[i].b * 1.08f + rim);
            }
            return dst;
        }

        static string Write(string path, Color32[] pixels)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var png = ImageConversion.EncodeArrayToPNG(pixels, GraphicsFormat.R8G8B8A8_UNorm, 256, 256);
                File.WriteAllBytes(path, png);
                return null;
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }

        // A small soft silhouette follows the actual optic and muzzle, including on disk hits.
        public static Texture2D MakeShadow(Texture2D icon)
        {
            const int side = 64;
            var pixels = icon.GetPixels32();
            int width = icon.width;
            var mask = new Color32[side * side];
            for (int i = 0; i < mask.Length; i++)
            {
                int start = i / side * 4 * width + i % side * 4;
                int alpha = 0;
                for (int y = 0; y < 4; y++)
                    for (int x = 0; x < 4; x++) alpha += pixels[start + y * width + x].a;
                mask[i] = new Color32(3, 6, 5, (byte)(alpha / 16));
            }
            var tmp = new Color32[mask.Length];
            for (int pass = 0; pass < 4; pass++)
            {
                int stride = pass % 2 == 0 ? 1 : side;
                for (int i = 0; i < mask.Length; i++)
                {
                    int axis = i / stride % side;
                    int sum = 0;
                    for (int k = -3; k <= 3; k++)
                        if (axis + k >= 0 && axis + k < side) sum += mask[i + k * stride].a;
                    tmp[i] = new Color32(3, 6, 5, (byte)(sum / 7));
                }
                (mask, tmp) = (tmp, mask);
            }
            var shadow = new Texture2D(side, side, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            shadow.SetPixels32(mask);
            shadow.Apply(false, true);
            return shadow;
        }

        public void Dispose()
        {
            _disposed = true;
            foreach (var picture in _pictures.Values)
            {
                if (picture.Icon) Object.Destroy(picture.Icon);
                if (picture.Shadow) Object.Destroy(picture.Shadow);
            }
            _pictures.Clear();
            _pending.Clear();
        }
    }
}
