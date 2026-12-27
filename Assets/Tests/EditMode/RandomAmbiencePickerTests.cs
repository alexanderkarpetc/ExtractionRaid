using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using View.Audio.Ambience;

namespace Tests.EditMode
{
    /// <summary>Random ambience placement (only at anchors in the distance ring), clip rotation and type filter.</summary>
    [TestFixture]
    public class RandomAmbiencePickerTests
    {
        readonly List<int> _scratch = new();

        [Test]
        public void PickAnchor_OnlyInsideRing()
        {
            var anchors = new[] { new Vector3(2, 0, 0), new Vector3(20, 0, 0), new Vector3(60, 0, 0) };
            for (float r = 0f; r < 1f; r += 0.1f)
                Assert.AreEqual(1, RandomAmbiencePicker.PickAnchor(anchors, Vector3.zero, 8f, 35f, r, _scratch));
        }

        [Test]
        public void PickAnchor_NoneInRing_ReturnsMinusOne()
        {
            var anchors = new[] { new Vector3(2, 0, 0) };
            Assert.AreEqual(-1, RandomAmbiencePicker.PickAnchor(anchors, Vector3.zero, 8f, 35f, 0.5f, _scratch));
            Assert.AreEqual(-1, RandomAmbiencePicker.PickAnchor(null, Vector3.zero, 8f, 35f, 0.5f, _scratch));
        }

        [Test]
        public void PickAnchor_IgnoresHeight()
        {
            var anchors = new[] { new Vector3(10, 80, 0) };
            Assert.AreEqual(0, RandomAmbiencePicker.PickAnchor(anchors, Vector3.zero, 8f, 35f, 0.99f, _scratch));
        }

        [Test]
        public void NextClip_NeverRepeatsWhenThereIsAChoice()
        {
            for (int prev = 0; prev < 4; prev++)
                for (float r = 0f; r < 1f; r += 0.05f)
                {
                    int next = RandomAmbiencePicker.NextClip(4, prev, r);
                    Assert.AreNotEqual(prev, next);
                    Assert.That(next, Is.InRange(0, 3));
                }
            Assert.AreEqual(0, RandomAmbiencePicker.NextClip(1, 0, 0.7f));
            Assert.AreEqual(-1, RandomAmbiencePicker.NextClip(0, -1, 0.7f));
        }

        [Test]
        public void TypeAllowed_FiltersByAcousticType()
        {
            var outdoorOnly = new[] { AcousticZoneType.Outdoor };
            Assert.IsTrue(RandomAmbiencePicker.TypeAllowed(outdoorOnly, AcousticZoneType.Outdoor));
            Assert.IsFalse(RandomAmbiencePicker.TypeAllowed(outdoorOnly, AcousticZoneType.Underground));
            Assert.IsTrue(RandomAmbiencePicker.TypeAllowed(null, AcousticZoneType.Underground));
        }
    }

    [TestFixture]
    public class AmbienceAnchorSnapshotTests
    {
        [Test]
        public void ActiveTrees_AreSharedUntilTheRaidIsDisposed()
        {
            var config = ScriptableObject.CreateInstance<RandomAmbienceConfig>();
            config.Anchors = System.Array.Empty<RandomAmbienceConfig.AnchorRule>();
            var presenter = new RandomAmbiencePresenter(config, null);
            var tree = new GameObject("Test tree");
            try
            {
                tree.AddComponent<AmbientAnchor>().Category = "Tree";
                tree.transform.position = new Vector3(2001, 17, -371);
                var first = presenter.PrepareAnchors();
                CollectionAssert.Contains(first, tree.transform.position);
                tree.SetActive(false);
                Assert.AreSame(first, presenter.PrepareAnchors());
                presenter.Dispose();
                CollectionAssert.DoesNotContain(presenter.PrepareAnchors(), tree.transform.position);
            }
            finally
            {
                presenter.Dispose();
                Object.DestroyImmediate(tree);
                Object.DestroyImmediate(config);
            }
        }
    }
}
