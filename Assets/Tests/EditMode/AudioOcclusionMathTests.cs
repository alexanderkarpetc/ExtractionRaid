using NUnit.Framework;
using View.Audio.Ambience;

namespace Tests.EditMode
{
    /// <summary>Stage 7 occlusion: obstacle classification, how hits combine, floors and smoothing.</summary>
    [TestFixture]
    public class AudioOcclusionMathTests
    {
        static AcousticsConfig.ObstacleType[] Types() => AcousticsConfig.DefaultObstacles();

        static int IndexOf(string id)
        {
            var types = Types();
            for (int i = 0; i < types.Length; i++)
                if (types[i].Id == id) return i;
            return -1;
        }

        [Test]
        public void Classify_ByNameCaseInsensitive_ElseDefault()
        {
            var types = Types();
            Assert.AreEqual(IndexOf("Thin"), AudioOcclusionMath.Classify(types, "ER_Fence_Section_03", 0, null));
            Assert.AreEqual(IndexOf("Thick"), AudioOcclusionMath.Classify(types, "sm_bld_bunker_wall", 0, null));
            Assert.AreEqual(IndexOf("Foliage"), AudioOcclusionMath.Classify(types, "TreeMaple_02", 0, null));
            Assert.AreEqual(IndexOf("Wall"), AudioOcclusionMath.Classify(types, "SM_Bld_House_01", 0, null));
        }

        [Test]
        public void Classify_ByLayer()
        {
            var types = new[]
            {
                new AcousticsConfig.ObstacleType { Id = "Glass", LayerNames = new[] { "Glass" }, Gain = 0.9f },
                new AcousticsConfig.ObstacleType { Id = "Wall" },
            };
            var masks = new[] { 1 << 9, 0 };
            Assert.AreEqual(0, AudioOcclusionMath.Classify(types, "Pane", 9, masks));
            Assert.AreEqual(1, AudioOcclusionMath.Classify(types, "Pane", 3, masks));
        }

        [Test]
        public void Combine_NoHits_IsOpen()
        {
            AudioOcclusionMath.Combine(Types(), new int[4], 0, 3, 0.2f, 500f, out float gain, out float cutoff);
            Assert.AreEqual(1f, gain, 1e-5f);
            Assert.AreEqual(AudioOcclusionMath.OpenCutoffHz, cutoff, 1e-3f);
        }

        [Test]
        public void Combine_GainsMultiply_CutoffLowest_WithFloors()
        {
            int wall = IndexOf("Wall"), thin = IndexOf("Thin"), thick = IndexOf("Thick");
            AudioOcclusionMath.Combine(Types(), new[] { wall, thin }, 2, 3, 0.2f, 500f, out float gain, out float cutoff);
            Assert.AreEqual(0.55f * 0.8f, gain, 1e-4f);
            Assert.AreEqual(1500f, cutoff, 1e-3f);

            AudioOcclusionMath.Combine(Types(), new[] { thick, thick, thick, thick }, 4, 3, 0.2f, 800f, out gain, out cutoff);
            Assert.AreEqual(0.2f, gain, 1e-4f);      // 0.4^3 = 0.064 -> floor
            Assert.AreEqual(800f, cutoff, 1e-3f);    // 700 -> floor
        }

        [Test]
        public void Approach_ConvergesAndIsFrameRateIndependent()
        {
            float a = 0f, b = 0f;
            for (int i = 0; i < 10; i++) a = AudioOcclusionMath.Approach(a, 1f, 0.2f, 0.02f);
            for (int i = 0; i < 20; i++) b = AudioOcclusionMath.Approach(b, 1f, 0.2f, 0.01f);
            Assert.AreEqual(a, b, 1e-4f);
            Assert.Greater(AudioOcclusionMath.Approach(0f, 1f, 0.2f, 0.2f), 0.94f);
            Assert.AreEqual(5000f, AudioOcclusionMath.ApproachCutoff(22000f, 5000f, 0.2f, 10f), 1f);
        }
    }
}
