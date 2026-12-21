using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using View;

namespace Tests.EditMode
{
    public class GameObjectActiveTweenerTests
    {
        GameObject _host;
        GameObject _target;
        GameObjectActiveTweener _tweener;

        [SetUp]
        public void SetUp()
        {
            _host = new GameObject();
            _target = new GameObject();
            _tweener = _host.AddComponent<GameObjectActiveTweener>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_host);
            Object.DestroyImmediate(_target);
        }

        void Configure(bool activeOnForward, float duration, float switchAt = 0.5f)
        {
            using var settings = new SerializedObject(_tweener);
            settings.FindProperty("_target").objectReferenceValue = _target;
            settings.FindProperty("_activeOnForward").boolValue = activeOnForward;
            settings.FindProperty("_duration").floatValue = duration;
            settings.FindProperty("_switchAt").floatValue = switchAt;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        [TestCase("_proximityTweeners")]
        [TestCase("_activationTweeners")]
        [TestCase("_deactivationTweeners")]
        public void OutlineListAcceptsBothComponents(string field)
        {
            _host.SetActive(false);
            var outline = _host.AddComponent<InteractableOutlineTarget>();
            var material = _host.AddComponent<MaterialPropertyTweener>();
            using var settings = new SerializedObject(outline);
            var list = settings.FindProperty(field);
            list.arraySize = 2;
            list.GetArrayElementAtIndex(0).objectReferenceValue = material;
            list.GetArrayElementAtIndex(1).objectReferenceValue = _tweener;
            settings.ApplyModifiedPropertiesWithoutUndo();
            settings.Update();
            list = settings.FindProperty(field);
            Assert.AreEqual(material, list.GetArrayElementAtIndex(0).objectReferenceValue);
            Assert.AreEqual(_tweener, list.GetArrayElementAtIndex(1).objectReferenceValue);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void InstantPlaybackSwitchesInBothDirections(bool activeOnForward)
        {
            Configure(activeOnForward, 0f);
            _tweener.PlayForward();
            Assert.AreEqual(activeOnForward, _target.activeSelf);
            _tweener.PlayReverse();
            Assert.AreEqual(!activeOnForward, _target.activeSelf);
            Assert.IsFalse(_tweener.IsPlaying);
        }

        [Test]
        public void ReversingPreservesProgressAndCrossesThreshold()
        {
            Configure(true, 1f, 0.7f);
            _tweener.RestartForward();
            Assert.IsFalse(_target.activeSelf);
            _tweener.SetNormalized(0.7f);
            Assert.IsTrue(_target.activeSelf);
            _tweener.PlayReverse();
            Assert.AreEqual(0.7f, _tweener.NormalizedTime);
            _tweener.SetNormalized(0.69f);
            Assert.IsFalse(_target.activeSelf);
            _tweener.Stop();
            Assert.IsFalse(_tweener.IsPlaying);
        }
    }
}
