using NUnit.Framework;
using UnityEngine;
using View.Audio.Ambience;

namespace Tests.EditMode
{
    /// <summary>Stage 8 reactive ambience: bush detection grid, rustle cadence, name and surface filters.</summary>
    [TestFixture]
    public class ReactiveAmbienceRulesTests
    {
        [Test]
        public void Grid_NearestAndCount_UseGroundPlaneOnly()
        {
            var grid = new PlanarPointGrid(4f);
            grid.Add(new Vector3(0, 0, 0));
            grid.Add(new Vector3(1, 30, 0));   // height ignored
            grid.Add(new Vector3(10, 0, 10));
            Assert.IsTrue(grid.Nearest(new Vector3(0.9f, 0, 0), 0.5f, out var p));
            Assert.AreEqual(1f, p.x, 1e-4f);
            Assert.IsFalse(grid.Nearest(new Vector3(5, 0, 5), 2f, out _));
            Assert.AreEqual(2, grid.CountWithin(Vector3.zero, 3f));
            Assert.AreEqual(1, grid.CountWithin(Vector3.zero, 3f, 1));
            Assert.AreEqual(3, grid.CountWithin(new Vector3(-7, 0, -7), 30f)); // spans many cells, incl. negative
        }

        [Test]
        public void Rustle_OnEnter_ThenEveryMeters_AndNotWhenStill()
        {
            float acc = 0f;
            Assert.IsTrue(ReactiveAmbienceRules.ShouldRustle(true, false, 2f, 0.8f, 0.1f, 1.4f, ref acc));
            Assert.IsFalse(ReactiveAmbienceRules.ShouldRustle(true, true, 2f, 0.8f, 1.0f, 1.4f, ref acc));
            Assert.IsTrue(ReactiveAmbienceRules.ShouldRustle(true, true, 2f, 0.8f, 0.5f, 1.4f, ref acc));
            Assert.IsFalse(ReactiveAmbienceRules.ShouldRustle(true, true, 0.1f, 0.8f, 5f, 1.4f, ref acc)); // standing
            Assert.IsFalse(ReactiveAmbienceRules.ShouldRustle(false, true, 2f, 0.8f, 1f, 1.4f, ref acc));
            Assert.AreEqual(0f, acc, 1e-5f);
        }

        [Test]
        public void NameMatches_IncludeExclude_CaseInsensitive()
        {
            var include = new[] { "Bush" };
            var exclude = new[] { "Dead_Branch" };
            Assert.IsTrue(ReactiveAmbienceRules.NameMatches("ER_Bush_03 (12)", include, exclude));
            Assert.IsTrue(ReactiveAmbienceRules.NameMatches("sm_env_bush_01", include, exclude));
            Assert.IsFalse(ReactiveAmbienceRules.NameMatches("ER_Bush_Dead_Branch", include, exclude));
            Assert.IsFalse(ReactiveAmbienceRules.NameMatches("ER_TreeMaple", include, exclude));
        }

        [Test]
        public void SurfaceIn_MatchesMasonryOnly()
        {
            var list = new[] { "concrete", "brick" };
            Assert.IsTrue(ReactiveAmbienceRules.SurfaceIn("Concrete", list));
            Assert.IsFalse(ReactiveAmbienceRules.SurfaceIn("metal", list));
            Assert.IsFalse(ReactiveAmbienceRules.SurfaceIn(null, list));
        }
    }
}
