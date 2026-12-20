using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace LevelDesign.Editor
{
    [Serializable]
    public sealed class AssetCatalogEntry
    {
        public string guid, name, path, category, top, angled;
        public Vector3 sizeMeters;
    }

    [Serializable]
    public sealed class AssetCatalogExporter
    {
        public List<AssetCatalogEntry> entries = new List<AssetCatalogEntry>();
        public static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "../AssetCatalog"));

        internal static bool IsPrefab(string path) =>
            path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase);

        public static List<string> Resolve(IEnumerable<string> sources)
        {
            var paths = new SortedSet<string>(StringComparer.Ordinal);
            foreach (string guid in sources)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetDatabase.IsValidFolder(path))
                {
                    foreach (string child in AssetDatabase.FindAssets("t:Prefab", new[] { path }))
                    {
                        string childPath = AssetDatabase.GUIDToAssetPath(child);
                        if (IsPrefab(childPath)) paths.Add(childPath);
                    }
                }
                else if (IsPrefab(path)) paths.Add(path);
            }
            return paths.ToList();
        }

        public static IEnumerator Export(IEnumerable<string> sources, string folder, Action<int, int> progress)
        {
            var paths = Resolve(sources);
            Directory.CreateDirectory(folder);
            using var writer = new FileStream(Path.Combine(folder, ".export.lock"), FileMode.OpenOrCreate,
                FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
            string stage = Path.Combine(folder, ".stage-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            try
            {
                var catalog = new AssetCatalogExporter();
                using (var preview = new AssetCatalogPreview())
                {
                    foreach (string path in paths)
                    {
                        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                        if (!prefab) throw new IOException("Cannot load prefab: " + path);
                        var entry = new AssetCatalogEntry { guid = AssetDatabase.AssetPathToGUID(path), path = path,
                            name = prefab.name, category = Path.GetFileName(Path.GetDirectoryName(path)) };
                        preview.Capture(prefab, entry, (view, bytes) =>
                        {
                            using var hash = SHA256.Create();
                            string digest = BitConverter.ToString(hash.ComputeHash(bytes), 0, 12).Replace("-", "");
                            string file = $"{entry.guid}-{view}-{digest}.png";
                            if (!File.Exists(Path.Combine(folder, "previews", file))) File.WriteAllBytes(Path.Combine(stage, file), bytes);
                            if (view == "top") entry.top = "previews/" + file;
                            else entry.angled = "previews/" + file;
                        });
                        catalog.entries.Add(entry);
                        progress?.Invoke(catalog.entries.Count, paths.Count);
                        yield return null;
                    }
                }
                File.WriteAllText(Path.Combine(stage, "catalog.json"), JsonUtility.ToJson(catalog, true));
                File.WriteAllText(Path.Combine(stage, "index.html"), catalog.Html());
                string previews = Directory.CreateDirectory(Path.Combine(folder, "previews")).FullName;
                foreach (string file in Directory.GetFiles(stage, "*.png")) File.Move(file, Path.Combine(previews, Path.GetFileName(file)));
                void Publish(string name)
                {
                    string target = Path.Combine(folder, name), source = Path.Combine(stage, name);
                    if (File.Exists(target)) File.Replace(source, target, Path.Combine(stage, name + ".previous"));
                    else File.Move(source, target);
                }
                Publish("catalog.json");
                try { Publish("index.html"); }
                catch
                {
                    string previous = Path.Combine(stage, "catalog.json.previous"), target = Path.Combine(folder, "catalog.json");
                    if (File.Exists(previous)) File.Replace(previous, target, null);
                    else File.Delete(target);
                    throw;
                }
            }
            finally { Directory.Delete(stage, true); }
        }

        string Html()
        {
            var html = new StringBuilder("<!doctype html><html lang='uk'><meta charset='utf-8'><meta name='viewport' content='width=device-width,initial-scale=1'><title>Каталог префабів</title><style>body{font:16px system-ui;background:#192020;color:#eff4eb;margin:3vw}main{display:grid;grid-template-columns:repeat(auto-fill,minmax(min(100%,340px),1fr));gap:20px}article{background:#273131;padding:14px;border-radius:8px;overflow-wrap:anywhere}figure{display:inline-block;margin:0;width:50%}img{width:100%;display:block}figcaption,small{color:#c4d1cb}p{margin:.6em 0}</style><h1>Каталог префабів</h1><p style='margin:0 0 24px'><a style='color:#94e1c7' href='imports/index.html'>Історія імпортів →</a></p><main>");
            foreach (var e in entries)
            {
                html.Append("<article><h2>").Append(WebUtility.HtmlEncode(e.name)).Append("</h2>");
                if (!string.IsNullOrEmpty(e.top))
                {
                    foreach (var view in new[] { (e.top, "Зверху"), (e.angled, "Під кутом") })
                        html.Append($"<figure><a href='{view.Item1}'><img loading='lazy' alt='{view.Item2}' src='{view.Item1}'></a><figcaption>{view.Item2}</figcaption></figure>");
                    html.Append(FormattableString.Invariant($"<p>X × Y × Z: {e.sizeMeters.x:0.##} × {e.sizeMeters.y:0.##} × {e.sizeMeters.z:0.##} м</p>"));
                }
                else html.Append("<p>Немає видимої геометрії</p>");
                html.Append("<small>").Append(WebUtility.HtmlEncode(e.path)).Append("</small></article>");
            }
            return html.Append("</main></html>").ToString();
        }
    }
}
