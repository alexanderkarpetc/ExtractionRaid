using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Splines;

namespace LevelDesign.Editor.Tests
{
    public sealed class CableBuilderTests
    {
        [TestCase(false, TangentMode.Linear)]
        [TestCase(true, TangentMode.AutoSmooth)]
        public void CreateCableBuildsAnOpenTubeBetweenWorldPoints(bool smooth, TangentMode expectedMode)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            SplineExtrude cable = null;
            try
            {
                var start = new Vector3(15f, 2f, -10f);
                var end = new Vector3(15f, 4f, -10f);
                cable = CableBuilderWindow.CreateCable(scene, start, end, 0.04f, 12f, null, smooth);

                Assert.That(cable.gameObject.scene, Is.EqualTo(scene));
                Assert.That(cable.Spline.Closed, Is.False);
                Assert.That(cable.Spline.Count, Is.EqualTo(2));
                Assert.That(cable.Spline.GetTangentMode(0), Is.EqualTo(expectedMode));
                Assert.That(cable.transform.TransformPoint((Vector3)cable.Spline[0].Position), Is.EqualTo(start));
                Assert.That(cable.transform.TransformPoint((Vector3)cable.Spline[1].Position), Is.EqualTo(end));
                Assert.That(cable.Radius, Is.EqualTo(0.02f).Within(0.0001f));
                Assert.That(cable.GetComponent<MeshRenderer>().sharedMaterial, Is.Not.Null);
                var mesh = cable.GetComponent<MeshFilter>().sharedMesh;
                Assert.That(mesh.vertexCount, Is.GreaterThan(0));
                Assert.That(mesh.bounds.size.y, Is.EqualTo(2f).Within(0.001f));
                Assert.That(mesh.bounds.size.x, Is.EqualTo(0.04f).Within(0.001f));
                Assert.That(cable.targetMesh, Is.Null);
            }
            finally
            {
                if (cable) Undo.ClearUndo(cable.gameObject);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }
    }
}

