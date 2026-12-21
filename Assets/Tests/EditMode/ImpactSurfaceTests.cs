using NUnit.Framework;
using UnityEngine;
using View;
using View.Audio;

namespace Tests.EditMode
{
    public class ImpactSurfaceTests
    {
        GameObject _root;
        Collider _collider;
        PhysicsMaterial _material;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Surface root");
            var child = new GameObject("Collider child");
            child.transform.SetParent(_root.transform);
            _collider = child.AddComponent<BoxCollider>();
            _material = new PhysicsMaterial("steel");
            _collider.sharedMaterial = _material;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
            Object.DestroyImmediate(_material);
        }

        [TestCase(ImpactSurfaceType.Default, "surface")]
        [TestCase(ImpactSurfaceType.Wood, "wood")]
        [TestCase(ImpactSurfaceType.Concrete, "concrete")]
        [TestCase(ImpactSurfaceType.Metal, "metal")]
        public void ParentSurface_OverridesMaterialDetection(ImpactSurfaceType type, string expected)
        {
            _root.AddComponent<ImpactSurface>().Surface = type;
            Assert.AreEqual(expected, SurfaceAudioClassifier.Resolve(_collider));
        }

        [Test]
        public void ColliderSurface_OverridesParentSurface()
        {
            _root.AddComponent<ImpactSurface>().Surface = ImpactSurfaceType.Wood;
            _collider.gameObject.AddComponent<ImpactSurface>().Surface = ImpactSurfaceType.Concrete;
            Assert.AreEqual("concrete", SurfaceAudioClassifier.Resolve(_collider));
        }

        [TestCase("steel", "metal")]
        [TestCase("unclassified", "surface")]
        public void NoComponent_PreservesMaterialDetection(string materialName, string expected)
        {
            _material.name = materialName;
            Assert.AreEqual(expected, SurfaceAudioClassifier.Resolve(_collider));
        }

        [Test]
        public void WorldImpactsHaveDistinctClipsForEveryMaterialAndPayload()
        {
            var library = new GameAudioClipLibrary();
            var unique = new System.Collections.Generic.HashSet<AudioClip>();
            foreach (ImpactSurfaceType type in System.Enum.GetValues(typeof(ImpactSurfaceType)))
            foreach (var bank in new[] { "ballistic", "laser", "scatter" })
            {
                var id = SurfaceAudioClassifier.Id(type);
                var payload = bank == "laser" ? State.PayloadArchetypeKey.Laser : State.PayloadArchetypeKey.Ballistic;
                var clips = library.WorldImpacts(id, payload, bank == "scatter");
                Assert.AreEqual(3, clips.Length, id);
                foreach (var clip in clips)
                {
                    Assert.IsNotNull(clip, id);
                    StringAssert.StartsWith($"{id}_{bank}_", clip.name);
                    Assert.IsTrue(unique.Add(clip), clip.name);
                }
            }
        }

        [Test]
        public void BrokenOrUnknownWorldBankUsesOriginalHardSurface()
        {
            var audio = new GameAudioClipLibrary();
            Assert.IsNotEmpty(audio.HardSurfaceImpacts);
            foreach (var payload in new[] { State.PayloadArchetypeKey.Ballistic, State.PayloadArchetypeKey.Laser })
            {
                Assert.AreSame(audio.HardSurfaceImpacts, audio.WorldImpacts("unknown", payload));
                Assert.AreSame(audio.HardSurfaceImpacts, audio.WorldImpacts(null, payload));
                var metal = audio.WorldImpacts("metal", payload);
                Assert.AreNotSame(audio.HardSurfaceImpacts, metal);
                metal[0] = null;
                Assert.AreSame(audio.HardSurfaceImpacts, audio.WorldImpacts("metal", payload));
            }
        }

        [TestCase("ER_Fence_Section_Rust")]
        [TestCase("ER_Fence_SectionHole_Rust")]
        [TestCase("ER_Fence_SectionBroken_Rust")]
        [TestCase("ER_Fence_Section_Full_Rust")]
        public void CampFenceHasSolidMetalImpact(string name)
        {
            var prefab = Resources.Load<GameObject>("Environment/Prefabs/Props/Fence_Rust/" + name);
            Assert.IsNotNull(prefab);
            var box = prefab.GetComponentInChildren<BoxCollider>();
            Assert.IsNotNull(box);
            Assert.IsTrue(box.enabled && !box.isTrigger && box.size.z > 0f);
            Assert.AreEqual("metal", SurfaceAudioClassifier.ResolveAudio(box));
        }

        [Test]
        public void RifleCasingRingsOnceAtFirstWorldContact()
        {
            var casing = new GameObject("Casing");
            try
            {
                var contact = casing.AddComponent<RifleCasingContact>();
                int calls = 0;
                Vector3 point = default;
                contact.OnFirstContact = p => { calls++; point = p; };
                contact.ReportContact(_collider, Vector3.right);
                contact.ReportContact(_collider, Vector3.left);
                Assert.AreEqual(1, calls);
                Assert.AreEqual(Vector3.right, point);
            }
            finally
            {
                Object.DestroyImmediate(casing);
            }
        }

        [Test]
        public void ParkedCarBodyOverridesSharedMaterialUnlessPartIsExplicitlyMarked()
        {
            _root.name = "East parked car";
            _material.name = "Concrete";
            _root.AddComponent<ImpactSurface>().Surface = ImpactSurfaceType.Default;
            Assert.AreEqual("metal", SurfaceAudioClassifier.ResolveAudio(_collider));
            _collider.gameObject.AddComponent<ImpactSurface>().Surface = ImpactSurfaceType.Rubber;
            Assert.AreEqual("rubber", SurfaceAudioClassifier.ResolveAudio(_collider));
        }

        [Test]
        public void MaterialWinsOverNameAndExplicitMarkerWinsOverBoth()
        {
            _collider.name = "ER_WoodenCrate_A";
            Assert.AreEqual("metal", SurfaceAudioClassifier.ResolveAudio(_collider));
            _material.name = "Unclassified";
            Assert.AreEqual("wood", SurfaceAudioClassifier.ResolveAudio(_collider));
            _root.AddComponent<ImpactSurface>().Surface = ImpactSurfaceType.Plastic;
            Assert.AreEqual("plastic", SurfaceAudioClassifier.ResolveAudio(_collider));
        }

        [Test]
        public void ImportedDefaultKeepsGenericVisualsAndUsesPropAudio()
        {
            _root.name = "ER_SandbagBarricade_A";
            _root.AddComponent<ImpactSurface>().Surface = ImpactSurfaceType.Default;
            Assert.AreEqual("surface", SurfaceAudioClassifier.Resolve(_collider));
            Assert.AreEqual("dirt", SurfaceAudioClassifier.ResolveAudio(_collider));
        }

        [Test]
        public void MissingCollider_UsesGenericSurface()
        {
            Assert.AreEqual("surface", SurfaceAudioClassifier.Resolve(null));
        }
    }
}
