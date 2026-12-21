using System.Collections.Generic;
using UnityEngine;

namespace View.Audio.Ambience
{
    /// <summary>Pure choice of which emitters get a voice: nearest first, within range, capped.</summary>
    public static class AmbientEmitterSelector
    {
        public readonly struct Candidate
        {
            public readonly Vector3 Position;
            public readonly float MaxDistance;
            public readonly bool Active;

            public Candidate(Vector3 position, float maxDistance, bool active)
            {
                Position = position;
                MaxDistance = maxDistance;
                Active = active;
            }
        }

        /// <summary>
        /// Fills result with candidate indices, nearest first, at most maxVoices. Distance is measured
        /// on the ground plane (top-down camera). Indices in currentlyPlaying stay eligible up to
        /// keepFactor x MaxDistance.
        /// </summary>
        public static void Select(IReadOnlyList<Candidate> candidates, Vector3 listener, int maxVoices,
            float keepFactor, ICollection<int> currentlyPlaying, List<int> result, List<(float, int)> scratch)
        {
            result.Clear();
            scratch.Clear();
            if (candidates == null || maxVoices <= 0) return;
            for (int i = 0; i < candidates.Count; i++)
            {
                var c = candidates[i];
                if (!c.Active) continue;
                float dx = c.Position.x - listener.x, dz = c.Position.z - listener.z;
                float sq = dx * dx + dz * dz;
                float range = c.MaxDistance;
                if (currentlyPlaying != null && currentlyPlaying.Contains(i)) range *= keepFactor;
                if (sq > range * range) continue;
                scratch.Add((sq, i));
            }
            scratch.Sort((a, b) => a.Item1.CompareTo(b.Item1));
            for (int i = 0; i < scratch.Count && result.Count < maxVoices; i++)
                result.Add(scratch[i].Item2);
        }
    }
}
