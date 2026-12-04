using System;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LevelDesign.Editor.Tests
{
    public sealed class AssetCatalogTests
    {
        [Test]
        public void ExportDeduplicatesNestedSourcesAndPublishesBothViews()
        {
            string name = "CatalogFixture" + Guid.NewGuid().ToString("N");
            string root = "Assets/" + name;
            string output = Path.Combine(Path.GetTempPath(), name);
            string folderGuid = AssetDatabase.CreateFolder("Assets", name);
            try
            {
                AssetDatabase.CreateFolder(root, "Props");
                string path = root + "/Props/Box.prefab";
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                try
                {
                    box.transform.localScale = new Vector3(1, 2, 3);
                    PrefabUtility.SaveAsPrefabAsset(box, path);
                }
                finally { Object.DestroyImmediate(box); }
                string guid = AssetDatabase.AssetPathToGUID(path);
                var sources = new[] { guid, folderGuid };
                CollectionAssert.AreEqual(new[] { path }, AssetCatalogExporter.Resolve(sources));
                var export = AssetCatalogExporter.Export(sources, output, null);
                while (export.MoveNext()) { }
                var catalog = JsonUtility.FromJson<AssetCatalogExporter>(File.ReadAllText(Path.Combine(output, "catalog.json")));
                Assert.That(catalog.entries.Count, Is.EqualTo(1));
                var entry = catalog.entries[0];
                Assert.That(entry.guid, Is.EqualTo(guid));
                Assert.That(entry.category, Is.EqualTo("Props"));
                Assert.That(entry.sizeMeters, Is.EqualTo(new Vector3(1, 2, 3)));
                var html = File.ReadAllText(Path.Combine(output, "index.html"));
                Assert.That(html, Does.Contain(entry.top).And.Contain(entry.angled));
                var top = File.ReadAllBytes(Path.Combine(output, entry.top));
                var angled = File.ReadAllBytes(Path.Combine(output, entry.angled));
                Assert.That(top, Is.Not.EqualTo(angled));
                var png = new Texture2D(2, 2);
                try
                {
                    Assert.That(png.LoadImage(top), Is.True);
                    Assert.That(png.GetPixel(0, 0), Is.Not.EqualTo(png.GetPixel(png.width / 2, png.height / 2)));
                }
                finally { Object.DestroyImmediate(png); }
                var update = AssetCatalogExporter.Export(Array.Empty<string>(), output, null);
                while (update.MoveNext()) { }
                Assert.That(File.ReadAllText(Path.Combine(output, "index.html")), Does.Not.Contain(entry.top));
            }
            finally
            {
                AssetDatabase.DeleteAsset(root);
                if (Directory.Exists(output)) Directory.Delete(output, true);
            }
        }
    }
}
