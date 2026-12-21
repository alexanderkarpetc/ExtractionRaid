using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using View.Audio.Ambience;

namespace Tests.EditMode
{
    /// <summary>Which ambient emitters get a voice: range, order, cap and edge hysteresis.</summary>
    [TestFixture]
    public class AmbientEmitterSelectorTests
    {
        static AmbientEmitterSelector.Candidate C(float x, float z, float range = 10f, bool active = true) =>
            new(new Vector3(x, 0f, z), range, active);

        static List<int> Select(int maxVoices, ICollection<int> playing,
            params AmbientEmitterSelector.Candidate[] candidates)
        {
            var result = new List<int>();
            AmbientEmitterSelector.Select(candidates, Vector3.zero, maxVoices, 1.1f, playing, result,
                new List<(float, int)>());
            return result;
        }

        [Test]
        public void OutOfRange_IsSkipped() =>
            CollectionAssert.AreEqual(new[] { 0 }, Select(8, null, C(5f, 0f), C(11f, 0f)));

        [Test]
        public void NearestFirst_AndCapped() =>
            CollectionAssert.AreEqual(new[] { 1, 2 }, Select(2, null, C(9f, 0f), C(1f, 0f), C(5f, 0f)));

        [Test]
        public void HeightIsIgnored() =>
            CollectionAssert.AreEqual(new[] { 0 },
                Select(8, null, new AmbientEmitterSelector.Candidate(new Vector3(3f, 50f, 0f), 5f, true)));

        [Test]
        public void Inactive_IsSkipped() =>
            CollectionAssert.IsEmpty(Select(8, null, C(1f, 0f, active: false)));

        [Test]
        public void Playing_KeepsVoiceSlightlyPastRange()
        {
            CollectionAssert.IsEmpty(Select(8, null, C(10.5f, 0f)));
            CollectionAssert.AreEqual(new[] { 0 }, Select(8, new HashSet<int> { 0 }, C(10.5f, 0f)));
        }
    }
}
