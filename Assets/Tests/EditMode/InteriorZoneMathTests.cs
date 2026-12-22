using NUnit.Framework;
using UnityEngine;
using View.Audio.Ambience;

namespace Tests.EditMode
{
    /// <summary>Generated building interiors: name rules and footprint-to-zone conversion.</summary>
    [TestFixture]
    public class InteriorZoneMathTests
    {
        [Test]
        public void MatchRule_UsesDefaults_AndExcludesRuins()
        {
            var config = ScriptableObject.CreateInstance<InteriorZoneConfig>();
            Assert.AreEqual(0, InteriorZoneMath.MatchRule("SM_Bld_House_02 (3)", config.Rules, config.ExcludeNameContains));
            Assert.AreEqual(1, InteriorZoneMath.MatchRule("SM_Bld_Warehouse_Brick_01", config.Rules, config.ExcludeNameContains));
            Assert.AreEqual(-1, InteriorZoneMath.MatchRule("SM_Bld_House_Burnt_01", config.Rules, config.ExcludeNameContains));
            Assert.AreEqual(-1, InteriorZoneMath.MatchRule("SM_Bld_Diner_Text_02", config.Rules, config.ExcludeNameContains));
            Assert.AreEqual(0, InteriorZoneMath.MatchRule("SM_Bld_Trailer_Damaged_01", config.Rules, config.ExcludeNameContains));
            Assert.AreEqual(0, InteriorZoneMath.MatchRule("SM_Veh_Caravan_01 (2)", config.Rules, config.ExcludeNameContains));
            Assert.AreEqual(2, InteriorZoneMath.MatchRule("SM_Bld_Bunker_Floor_Stone_01 (57)", config.Rules, config.ExcludeNameContains));
            Assert.AreEqual(-1, InteriorZoneMath.MatchRule("ER_Bush_03", config.Rules, config.ExcludeNameContains));
            Object.DestroyImmediate(config);
        }

        [Test]
        public void TryMakeZone_InsetsFootprint_PadsFloor_CapsHeight()
        {
            var local = new Bounds(new Vector3(1f, 5f, 0f), new Vector3(10f, 10f, 8f)); // y 0..10
            Assert.IsTrue(InteriorZoneMath.TryMakeZone(local, 0.5f, 2f, 80f, 6f, 0.5f, out var c, out var s));
            Assert.AreEqual(9f, s.x, 1e-4f);
            Assert.AreEqual(7f, s.z, 1e-4f);
            Assert.AreEqual(6.5f, s.y, 1e-4f);       // -0.5 .. 6
            Assert.AreEqual(2.75f, c.y, 1e-4f);
            Assert.AreEqual(1f, c.x, 1e-4f);
        }

        [Test]
        public void TryMakeZone_FlatFloor_GetsMinHeight()
        {
            var floor = new Bounds(new Vector3(0f, 0.1f, 0f), new Vector3(20f, 0.2f, 12f)); // y 0..0.2
            Assert.IsTrue(InteriorZoneMath.TryMakeZone(floor, 0f, 2f, 80f, 6f, 0.5f, out var c, out var s, 3.5f));
            Assert.AreEqual(20f, s.x, 1e-4f);
            Assert.AreEqual(4f, s.y, 1e-4f);         // -0.5 .. 3.5
            Assert.AreEqual(1.5f, c.y, 1e-4f);
        }

        [Test]
        public void TryMakeZone_RejectsTinyAndHugeFootprints()
        {
            Assert.IsFalse(InteriorZoneMath.TryMakeZone(new Bounds(Vector3.zero, new Vector3(3f, 3f, 3f)),
                0.6f, 2.5f, 80f, 6f, 0.5f, out _, out _));
            Assert.IsFalse(InteriorZoneMath.TryMakeZone(new Bounds(Vector3.zero, new Vector3(120f, 3f, 20f)),
                0.6f, 2.5f, 80f, 6f, 0.5f, out _, out _));
        }
    }
}
