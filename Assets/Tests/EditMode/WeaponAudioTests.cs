using Adapters;
using NUnit.Framework;
using View.Audio;

namespace Tests.EditMode
{
    public class WeaponAudioTests
    {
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
