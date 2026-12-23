using Adapters;
using NUnit.Framework;
using View.Audio;

namespace Tests.EditMode
{
    public class WeaponAudioTests
    {
        [Test]
        public void ShotReflectionsKeepBurstsBelowSingleShots()
        {
            float burst = GameAudioPresenter.ShotReverbMix(State.FiringPattern.Auto);
            float pistol = GameAudioPresenter.ShotReverbMix(State.FiringPattern.Single);
            float shotgun = GameAudioPresenter.ShotReverbMix(State.FiringPattern.Scatter);
            Assert.That(burst, Is.InRange(0.01f, 1f));
            Assert.That(pistol, Is.GreaterThan(burst));
            Assert.That(shotgun, Is.InRange(pistol, 1.1f));
        }

        [TestCase("body:0.00", true)]
        [TestCase("head:1.00", true)]
        [TestCase("body", true)]
        [TestCase("head", true)]
        [TestCase("surface", false)]
        [TestCase("metal", false)]
        public void CharacterImpactsKeepTheirOriginalAudioPath(string id, bool character)
        {
            Assert.AreEqual(character, GameAudioPresenter.IsCharacterImpact(id));
        }

        [TestCase("ER_WoodenCrate_A", "wood")]
        [TestCase("ER_ConcreteWall_A", "concrete")]
        [TestCase("ER_Sedan_A", "metal")]
        [TestCase("Abandoned sedan", "metal")]
        [TestCase("East parked car", "metal")]
        [TestCase("Parked patrol car", "metal")]
        [TestCase("ER_MetroPassengerCar_A", "metal")]
        [TestCase("ER_SwitcherLocomotive_A", "metal")]
        [TestCase("ER_RedCarpet_A", "fabric")]
        [TestCase("Cardboard", "paper")]
        [TestCase("Retaining wall", "concrete")]
        [TestCase("Old stone wall", "stone")]
        [TestCase("ER_RoadGuardrail_A", "metal")]
        [TestCase("ER_BrickWallDebris_A", "brick")]
        [TestCase("SM_Rock_01", "stone")]
        [TestCase("T_Asphalt18", "asphalt")]
        [TestCase("RoadIntersection", "asphalt")]
        [TestCase("SandyGravel_TerrainLayer", "gravel")]
        [TestCase("AerialGrass_TerrainLayer", "grass")]
        [TestCase("ER_SandbagBarricade_A", "dirt")]
        [TestCase("ER_CarTire_Damaged_A", "rubber")]
        [TestCase("ER_MilitaryTent_A", "fabric")]
        [TestCase("ER_TrafficCone_A", "plastic")]
        [TestCase("ER_Puddle_A", "water")]
        [TestCase("WindowGlass", "glass")]
        [TestCase("ER_BrokenTilePile_A", "ceramic")]
        [TestCase("ER_BookPile_A", "paper")]
        [TestCase("Environment", "surface")]
        public void EnvironmentNamesSelectImpactMaterial(string name, string id)
        {
            var type = SurfaceAudioClassifier.Identify(name) ?? View.ImpactSurfaceType.Default;
            Assert.AreEqual(id, SurfaceAudioClassifier.Id(type));
        }

        [Test]
        public void PelletImpactsStayGroupedUntilDespawnAndKeepOneSecondaryMaterial()
        {
            var tracker = new ShotgunImpactTracker();
            var buffer = new RaidEventBuffer();
            for (int i = 1; i <= 7; i++)
                buffer.ProjectileSpawned(new State.EId(i), default, default, 1f, "Ballistic");
            buffer.WeaponFired(default, default, default, "Ballistic", 1f, State.FiringPattern.Scatter);
            buffer.ProjectileSpawned(new State.EId(8), default, default, 1f, "Ballistic");
            buffer.WeaponFired(default, default, default, "Ballistic", 1f, State.FiringPattern.Scatter);
            foreach (var e in buffer.All) tracker.Track(e);

            Assert.AreEqual(1f, tracker.ImpactGain(new State.EId(4), "stone", out bool grouped));
            Assert.IsTrue(grouped);
            tracker.Track(new RaidEvent { Type = RaidEventType.ProjectileDespawned, Id = new State.EId(4) });
            Assert.AreEqual(0f, tracker.ImpactGain(new State.EId(1), "stone", out _));
            Assert.AreEqual(0.45f, tracker.ImpactGain(new State.EId(2), "metal", out _));
            Assert.AreEqual(0f, tracker.ImpactGain(new State.EId(3), "wood", out _));
            Assert.AreEqual(1f, tracker.ImpactGain(new State.EId(8), "stone", out _));
            tracker.ImpactGain(new State.EId(4), "stone", out grouped);
            Assert.IsFalse(grouped);
        }

        [TestCase("Ballistic", State.FiringPattern.Auto)]
        [TestCase("Ballistic", State.FiringPattern.Single)]
        [TestCase("Laser", State.FiringPattern.Scatter)]
        public void OtherShotsDoNotJoinNextShotgunVolley(string payload, State.FiringPattern pattern)
        {
            var tracker = new ShotgunImpactTracker();
            var buffer = new RaidEventBuffer();
            var id = new State.EId(1);
            buffer.ProjectileSpawned(id, default, default, 1f, payload);
            buffer.WeaponFired(default, default, default, payload, 1f, pattern);
            buffer.WeaponFired(default, default, default, "Ballistic", 1f, State.FiringPattern.Scatter);
            foreach (var e in buffer.All) tracker.Track(e);
            Assert.AreEqual(1f, tracker.ImpactGain(id, "wood", out bool grouped));
            Assert.IsFalse(grouped);
        }

        [TestCase(0f, 0f)]
        [TestCase(12f, 0f)]
        [TestCase(27f, 0.5f)]
        [TestCase(42f, 1f)]
        [TestCase(55f, 1f)]
        public void ShotsBlendFromNearToDistant(float distance, float expected)
        {
            Assert.AreEqual(expected, GameAudioPresenter.DistantShotBlend(distance), 0.0001f);
        }

        [TestCase(3.39f, 3.75f, 0.904f)]
        [TestCase(3f, 2.5f, 1.2f)]
        [TestCase(3f, 0f, 1f)]
        [TestCase(3f, 1f, 1.5f)]
        [TestCase(3f, 6f, 0.8f)]
        public void ReloadPitchFitsDurationWithinPlaybackLimits(float length, float duration, float expected)
        {
            Assert.AreEqual(expected, GameAudioPresenter.ReloadPitch(length, duration), 0.0001f);
        }

        [TestCase(2f)]
        [TestCase(2.75f)]
        [TestCase(3f)]
        public void RifleReloadFitsBaseDurations(float duration)
        {
            const float clipLength = 2.48f;
            float pitch = GameAudioPresenter.ReloadPitch(clipLength, duration);
            Assert.AreEqual(duration, clipLength / pitch, 0.001f);
        }

        [TestCase(State.FiringPattern.Single)]
        [TestCase(State.FiringPattern.Auto)]
        [TestCase(State.FiringPattern.Scatter)]
        public void LaserTrimLeavesChargeAudibleWithoutStackingFullGain(State.FiringPattern pattern)
        {
            float light = GameAudioPresenter.LocalLaserTrim(pattern, 0.2f);
            float full = GameAudioPresenter.LocalLaserTrim(pattern, 1f);
            Assert.AreEqual(light, GameAudioPresenter.LocalLaserTrim(pattern, 0.7f));
            Assert.Less(full, GameAudioPresenter.LocalLaserTrim(pattern, 0.85f));
            Assert.AreEqual(full, GameAudioPresenter.LocalLaserTrim(pattern, 1.1f));
            var tap = GameAudioPresenter.LaserShotMix(pattern, 0.2f);
            var charged = GameAudioPresenter.LaserShotMix(pattern, 1f);
            Assert.Greater(charged.Gain * full, tap.Gain * light);
            Assert.Less((charged.Gain + charged.Power) * full, 3.1f);
        }

        [TestCase(State.FiringPattern.Single, 0.88f, 1.58f)]
        [TestCase(State.FiringPattern.Auto, 0.8f, 1.12f)]
        [TestCase(State.FiringPattern.Scatter, 1.44f, 1f)]
        public void ReloadTrimMatchesClipFamily(State.FiringPattern pattern, float ballistic, float laser)
        {
            Assert.AreEqual(ballistic, GameAudioPresenter.ReloadTrim(pattern, false));
            Assert.AreEqual(laser, GameAudioPresenter.ReloadTrim(pattern, true));
        }

        [TestCase(0f, 0.68f, 1.12f, 0f)]
        [TestCase(0.5f, 0.93f, 1.03f, 0f)]
        [TestCase(0.7f, 1.03f, 0.994f, 0f)]
        [TestCase(0.85f, 1.375f, 0.967f, 0.37f)]
        [TestCase(1f, 1.38f, 0.94f, 1.45f)]
        public void LaserBurstUsesCapturedChargeForEachPulse(float charge, float gain, float pitch, float power)
        {
            var events = new RaidEventBuffer();
            for (int i = 0; i < 2; i++)
                events.WeaponFired(default, default, default, "Laser", charge, State.FiringPattern.Auto);
            Assert.AreEqual(2, events.All.Count);
            foreach (var pulse in events.All)
            {
                Assert.AreEqual(State.FiringPattern.Auto, pulse.DeliveryPattern);
                var mix = GameAudioPresenter.LaserShotMix(pulse.DeliveryPattern, pulse.Damage);
                Assert.AreEqual(gain, mix.Gain, 0.0001f);
                Assert.AreEqual(pitch, mix.Pitch, 0.0001f);
                Assert.AreEqual(power, mix.Power, 0.0001f);
            }
        }

        [TestCase(State.FiringPattern.Single, 1.08f, 1.64f)]
        [TestCase(State.FiringPattern.Auto, 0.74f, 1.45f)]
        [TestCase(State.FiringPattern.Scatter, 1.54f, 1.54f)]
        public void FullChargeImpactStartsOnlyAtMaximum(State.FiringPattern pattern, float partial, float full)
        {
            var almost = GameAudioPresenter.LaserShotMix(pattern, 0.999f);
            var maximum = GameAudioPresenter.LaserShotMix(pattern, 1f);
            Assert.IsFalse(almost.FullCharge);
            Assert.IsTrue(maximum.FullCharge);
            Assert.AreEqual(partial * 0.299f / 0.3f, almost.Power, 0.0001f);
            Assert.AreEqual(full, maximum.Power, 0.0001f);
        }

        [TestCase(State.FiringPattern.Single, 1.98f)]
        [TestCase(State.FiringPattern.Auto, 1.38f)]
        [TestCase(State.FiringPattern.Scatter, 2.26f)]
        public void FullChargeBoostsBothShotAndImpact(State.FiringPattern pattern, float expectedGain)
        {
            var normal = GameAudioPresenter.LaserShotMix(pattern, 0.5f);
            var full = GameAudioPresenter.LaserShotMix(pattern, 1f);
            Assert.AreEqual(expectedGain, full.Gain, 0.0001f);
            Assert.Greater(full.Gain, normal.Gain);
            Assert.AreEqual(0f, normal.Power);
            Assert.Greater(full.Power, 0f);
        }

        [Test]
        public void NearbyLaserImpactsShareOneSoundPerFrame()
        {
            var hits = new System.Collections.Generic.List<UnityEngine.Vector3>();
            Assert.IsTrue(GameAudioPresenter.RegisterLaserImpact(hits, default));
            for (int i = 1; i < 7; i++)
                Assert.IsFalse(GameAudioPresenter.RegisterLaserImpact(hits, new UnityEngine.Vector3(i * 0.4f, 0, 0)));
            Assert.IsTrue(GameAudioPresenter.RegisterLaserImpact(hits, new UnityEngine.Vector3(4, 0, 0)));
            hits.Clear();
            Assert.IsTrue(GameAudioPresenter.RegisterLaserImpact(hits, default));
        }

        [Test]
        public void FullChargeTonePeaksThenSustains()
        {
            float peak = GameAudioPresenter.LaserChargeGain(1f, 0f);
            float sustained = GameAudioPresenter.LaserChargeGain(1f, 2f);
            Assert.Greater(peak, GameAudioPresenter.LaserChargeGain(0.8f, -0.1f));
            Assert.Greater(peak, sustained);
            Assert.Greater(sustained, GameAudioPresenter.LaserChargeGain(0.5f, -0.2f));
        }

        [Test]
        public void VoiceShortageDropsQuietAndFinishedSoundsBeforeFreshShots()
        {
            float freshShot = GameAudioPresenter.StealCost(0.4f, 0.05f, 1f);
            float inventory = GameAudioPresenter.StealCost(0.16f, 0.05f, 0.3f);
            float oldTail = GameAudioPresenter.StealCost(0.5f, 1.8f, 2f);
            Assert.Less(inventory, freshShot);
            Assert.Less(oldTail, freshShot);
            Assert.AreEqual(0f, GameAudioPresenter.StealCost(1f, 3f, 2f));
            Assert.AreEqual(0f, GameAudioPresenter.StealCost(1f, 0f, 0f));
        }

        [Test]
        public void ReloadEventCarriesEffectiveDuration()
        {
            var buffer = new RaidEventBuffer();
            buffer.WeaponReloadStarted("test", 2.25f);
            var started = buffer.All[0];
            Assert.AreEqual(RaidEventType.WeaponReloadStarted, started.Type);
            Assert.AreEqual("test", started.StringPayload);
            Assert.AreEqual(2.25f, started.ReloadDuration);
        }
    }
}
