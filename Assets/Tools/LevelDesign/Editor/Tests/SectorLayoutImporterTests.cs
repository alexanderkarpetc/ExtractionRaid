using System;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace LevelDesign.Editor.Tests
{
    public sealed class SectorLayoutImporterTests
    {
        [TestCase("D1")]
        [TestCase("D1-2")]
        public void ImportValidatesTheWholeLayoutAndReplacesOnlyItsGroupWithUndo(string sector)
        {
            var scene = SceneManager.GetActiveScene();
            string sceneId = string.IsNullOrEmpty(scene.path) ? scene.name : scene.path;
            var area = new Rect(-9000, 8750, 100, 100);
            string folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
            string file = Path.Combine(folder, "layout.json");
            string asset = AssetDatabase.GenerateUniqueAssetPath("Assets/LayoutFixture.prefab");
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            GameObject imported = null;
            try
            {
                PrefabUtility.SaveAsPrefabAsset(floor, asset);
                string guid = AssetDatabase.AssetPathToGUID(asset);
                floor.layer = 31;
                floor.transform.position = new Vector3(-8950, 5, 8800);
                floor.transform.localScale = new Vector3(100, 2, 100);
                var map = new MapCaptureLayout(area, 4096, sceneId) { sectorId = sector, sectorSize = 100 };
                File.WriteAllText(Path.Combine(folder, "map.json"), JsonUtility.ToJson(map));
                void Write(string rows) => File.WriteAllText(file, $"{{\"scene\":\"{sceneId}\",\"sector\":\"{sector}\",\"objects\":[{rows}]}}");
                string Row(string extra) => $"{{\"prefabGuid\":\"{guid}\",\"right\":12,\"down\":8{extra}}}";
                GameObject Import(bool replace) => SectorLayoutImporter.Import(file, scene, sector, area, 100, 1 << 31, _ => replace);
                Write(Row(",\"rotationY\":30"));
                imported = Import(true);
                var instance = imported.GetComponentsInChildren<MeshRenderer>()[0];
                Assert.That(PrefabUtility.IsPartOfPrefabInstance(instance), Is.True);
                Assert.That(instance.bounds.min.y, Is.EqualTo(6).Within(0.001));
                Assert.That(instance.transform.position.x, Is.EqualTo(-8988));
                Assert.That(instance.transform.position.z, Is.EqualTo(8842));
                Assert.That(instance.transform.eulerAngles.y, Is.EqualTo(30).Within(0.001));
                Write(Row("") + "," + Row(",\"y\":\"bad\""));
                Assert.Throws<InvalidDataException>(() => Import(true));
                Assert.That(imported.GetComponentsInChildren<MeshRenderer>(), Has.Length.EqualTo(1));
                Write(Row(",\"y\":20"));
                Assert.That(Import(false), Is.Null);
                imported = Import(true);
                Assert.That(imported.GetComponentInChildren<MeshRenderer>().transform.position.y, Is.EqualTo(20));
                Undo.PerformUndo();
                imported = GameObject.Find("Layout_" + sector);
                Assert.That(imported.GetComponentInChildren<MeshRenderer>().bounds.min.y, Is.EqualTo(6).Within(0.001));
                Assert.That(floor, Is.Not.Null);
            }
            finally
            {
                if (imported) Object.DestroyImmediate(imported);
                Object.DestroyImmediate(floor);
                AssetDatabase.DeleteAsset(asset);
                Directory.Delete(folder, true);
            }
        }
    }
}
