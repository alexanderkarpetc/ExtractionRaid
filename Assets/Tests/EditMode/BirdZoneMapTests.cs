using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using View.Audio.Ambience;

namespace Tests.EditMode
{
    /// <summary>Stage 9 bird zones: local disturbance, one takeoff per silence, extension cap, return to calm.</summary>
    [TestFixture]
    public class BirdZoneMapTests
    {
        readonly List<Vector2Int> _out = new();

        [Test]
        public void Shot_SilencesOnlyNearbyZones()
        {
            var map = new BirdZoneMap(40f);
            map.Disturb(new Vector3(20, 0, 20), 30f, 0f, 45f, 20f, 90f, _out);
            Assert.That(_out, Does.Contain(new Vector2Int(0, 0)));
            Assert.AreEqual(BirdZoneState.Silent, map.StateAt(new Vector3(10, 0, 10), 1f));
            Assert.AreEqual(BirdZoneState.Calm, map.StateAt(new Vector3(500, 0, 500), 1f));
        }

        [Test]
        public void SecondShot_ExtendsSilence_WithoutNewTakeoff_AndIsCapped()
        {
            var map = new BirdZoneMap(40f);
            map.Disturb(new Vector3(20, 0, 20), 1f, 0f, 30f, 20f, 40f, _out);
            Assert.AreEqual(1, _out.Count);
            map.Disturb(new Vector3(20, 0, 20), 1f, 10f, 30f, 20f, 40f, _out);
            Assert.AreEqual(0, _out.Count);                       // no second takeoff
            Assert.AreEqual(BirdZoneState.Silent, map.StateAt(new Vector3(20, 0, 20), 45f)); // 30 + 20 = 50
            map.Disturb(new Vector3(20, 0, 20), 1f, 20f, 30f, 100f, 40f, _out);
            Assert.AreEqual(BirdZoneState.Calm, map.StateAt(new Vector3(20, 0, 20), 61f));   // capped at 20 + 40
        }

        [Test]
        public void AfterSilence_ZoneIsCalm_AndCanTakeOffAgain()
        {
            var map = new BirdZoneMap(40f);
            map.Disturb(new Vector3(5, 0, 5), 1f, 0f, 30f, 20f, 90f, _out);
            Assert.AreEqual(BirdZoneState.Calm, map.StateAt(new Vector3(5, 0, 5), 31f));
            map.Disturb(new Vector3(5, 0, 5), 1f, 31f, 30f, 20f, 90f, _out);
            Assert.AreEqual(1, _out.Count);
        }

        [Test]
        public void NegativeCoordinates_MapToTheirOwnZones()
        {
            var map = new BirdZoneMap(40f);
            Assert.AreEqual(new Vector2Int(-1, -1), map.ZoneOf(new Vector3(-0.5f, 0, -39f)));
            Assert.AreEqual(new Vector3(-20, 0, -20), map.Center(new Vector2Int(-1, -1)));
        }
    }
}
