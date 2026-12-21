using NUnit.Framework;
using View.Audio.Ambience;

namespace Tests.EditMode
{
    /// <summary>Zone priority (Manual > Generated > roof > scene default) and switch hysteresis.</summary>
    [TestFixture]
    public class AmbienceZoneResolverTests
    {
        static AmbienceZoneHit Hit(AcousticZoneType type, AmbienceZoneOrigin origin, int priority = 0) =>
            new(type, origin, priority);

        [Test]
        public void NoZonesNoRoof_ReturnsSceneDefault()
        {
            var result = AmbienceZoneResolver.Resolve(new AmbienceZoneHit[0], false,
                AcousticZoneType.IndoorSmall, AcousticZoneType.Outdoor);
            Assert.AreEqual(AcousticZoneType.Outdoor, result);
        }

        [Test]
        public void RoofAbove_WithoutZones_ReturnsRoofType()
        {
            var result = AmbienceZoneResolver.Resolve(null, true,
                AcousticZoneType.IndoorSmall, AcousticZoneType.Outdoor);
            Assert.AreEqual(AcousticZoneType.IndoorSmall, result);
        }

        [Test]
        public void GeneratedZone_BeatsRoof()
        {
            var zones = new[] { Hit(AcousticZoneType.IndoorLarge, AmbienceZoneOrigin.Generated) };
            var result = AmbienceZoneResolver.Resolve(zones, true,
                AcousticZoneType.IndoorSmall, AcousticZoneType.Outdoor);
            Assert.AreEqual(AcousticZoneType.IndoorLarge, result);
        }

        [Test]
        public void ManualZone_BeatsGeneratedEvenWithLowerPriority()
        {
            var zones = new[]
            {
                Hit(AcousticZoneType.IndoorLarge, AmbienceZoneOrigin.Generated, 100),
                Hit(AcousticZoneType.Underground, AmbienceZoneOrigin.Manual, -5),
            };
            var result = AmbienceZoneResolver.Resolve(zones, true,
                AcousticZoneType.IndoorSmall, AcousticZoneType.Outdoor);
            Assert.AreEqual(AcousticZoneType.Underground, result);
        }

        [Test]
        public void SameTier_HigherPriorityWins()
        {
            var zones = new[]
            {
                Hit(AcousticZoneType.IndoorLarge, AmbienceZoneOrigin.Manual, 1),
                Hit(AcousticZoneType.IndoorSmall, AmbienceZoneOrigin.Manual, 3),
                Hit(AcousticZoneType.Outdoor, AmbienceZoneOrigin.Manual, 2),
            };
            var result = AmbienceZoneResolver.Resolve(zones, false,
                AcousticZoneType.IndoorSmall, AcousticZoneType.Underground);
            Assert.AreEqual(AcousticZoneType.IndoorSmall, result);
        }

        [Test]
        public void Tracker_FirstUpdateIsImmediate()
        {
            var tracker = new AcousticTypeTracker();
            Assert.AreEqual(AcousticZoneType.Underground, tracker.Update(AcousticZoneType.Underground, 0f, 0.5f));
        }

        [Test]
        public void Tracker_SwitchesOnlyAfterHold()
        {
            var tracker = new AcousticTypeTracker();
            tracker.Update(AcousticZoneType.Outdoor, 0f, 0.5f);
            Assert.AreEqual(AcousticZoneType.Outdoor, tracker.Update(AcousticZoneType.IndoorSmall, 1.0f, 0.5f));
            Assert.AreEqual(AcousticZoneType.Outdoor, tracker.Update(AcousticZoneType.IndoorSmall, 1.4f, 0.5f));
            Assert.AreEqual(AcousticZoneType.IndoorSmall, tracker.Update(AcousticZoneType.IndoorSmall, 1.5f, 0.5f));
        }

        [Test]
        public void Tracker_FlickerResetsHold()
        {
            var tracker = new AcousticTypeTracker();
            tracker.Update(AcousticZoneType.Outdoor, 0f, 0.5f);
            tracker.Update(AcousticZoneType.IndoorSmall, 1.0f, 0.5f);
            tracker.Update(AcousticZoneType.Outdoor, 1.3f, 0.5f);
            Assert.AreEqual(AcousticZoneType.Outdoor, tracker.Update(AcousticZoneType.IndoorSmall, 1.6f, 0.5f));
            Assert.AreEqual(AcousticZoneType.Outdoor, tracker.Update(AcousticZoneType.IndoorSmall, 2.0f, 0.5f));
            Assert.AreEqual(AcousticZoneType.IndoorSmall, tracker.Update(AcousticZoneType.IndoorSmall, 2.2f, 0.5f));
        }
    }
}
