using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Splines;

namespace LevelDesign.Editor.Tests
{
    public sealed class CableBuilderTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public void RibbonFollowsLocalKnotsAndSwitchesBackToMesh(bool smooth)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            var start = new Vector3(7f, 3f, 2f);
            var delta = Vector3.right * 2f;
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            try
            {
                var cable = CableBuilderWindow.CreateCable(scene, start, start + delta, .04f, 8f, null, smooth, true);
                var mesh = cable.GetComponent<MeshRenderer>();
                var line = cable.GetComponentInChildren<LineRenderer>();
                Assert.That(line.alignment, Is.EqualTo(LineAlignment.View));
                Assert.That(line.useWorldSpace, Is.False);
                Assert.That(line.widthMultiplier, Is.EqualTo(.04f));
                Assert.That(line.sharedMaterial, Is.EqualTo(mesh.sharedMaterial));
                Assert.That(line.GetPosition(0), Is.EqualTo(Vector3.zero));
                Assert.That(line.GetPosition(line.positionCount - 1), Is.EqualTo(delta));
                if (smooth) Assert.That(line.positionCount, Is.GreaterThan(2));
                else Assert.That(line.positionCount, Is.EqualTo(2));
                Assert.That(cable.enabled || mesh.enabled, Is.False);
                Assert.That(cable.GetComponent<MeshFilter>().sharedMesh, Is.Null);

                Undo.IncrementCurrentGroup();
                CableBuilderWindow.SetRibbon(cable, false);
                Undo.FlushUndoRecordObjects();
                Assert.That(cable.enabled && mesh.enabled, Is.True);
                Assert.That(cable.GetComponent<MeshFilter>().sharedMesh.vertexCount, Is.Positive);
                Assert.That(line.enabled, Is.False);
                Undo.PerformUndo();
                Assert.That(line.enabled, Is.True);
                Assert.That(cable.enabled || mesh.enabled, Is.False);
                Assert.That(cable.GetComponentInChildren<LineRenderer>().widthMultiplier, Is.EqualTo(.04f));
                Undo.PerformRedo();
                Assert.That(line.enabled, Is.False);
                Assert.That(cable.enabled && mesh.enabled, Is.True);
                CableBuilderWindow.SetRibbon(cable, true);
                Assert.That(line.enabled, Is.True);
                Assert.That(cable.GetComponentInChildren<LineRenderer>().GetPosition(0), Is.EqualTo(Vector3.zero));
                Assert.That(cable.Spline.Count, Is.EqualTo(2));
            }
            finally
            {
                Undo.RevertAllDownToGroup(group);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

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

