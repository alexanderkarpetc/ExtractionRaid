using NUnit.Framework;
using View.Audio;

namespace Tests.EditMode
{
    public class FootstepAudioTests
    {
        [TestCase(false, 0f, 0.68f, 0.5f)]
        [TestCase(false, 0.5f, 0.459f, 0.65f)]
        [TestCase(false, 1f, 0.238f, 0.8f)]
        [TestCase(true, 0f, 0.9f, 0.32f)]
        [TestCase(true, 0.5f, 0.9f, 0.32f)] // Sprint starts while leaving ADS.
        public void FootstepMix_BlendsWalkOnly(bool sprint, float blend, float gain, float interval)
        {
            var mix = GameAudioPresenter.FootstepMix(sprint, blend);
            Assert.AreEqual(gain, mix.Gain, 0.0001f);
            Assert.AreEqual(interval, mix.Interval, 0.0001f);
        }
    }
}
