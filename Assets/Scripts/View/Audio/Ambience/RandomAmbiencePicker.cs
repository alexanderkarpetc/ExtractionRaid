using System.Collections.Generic;
using UnityEngine;

namespace View.Audio.Ambience
{
    /// <summary>Pure helpers for random ambience: where an event may play and which clip comes next.</summary>
    public static class RandomAmbiencePicker
    {
        /// <summary>
        /// Picks a random anchor whose ground-plane distance from the listener is within [min, max].
        /// Returns -1 when none qualifies. <paramref name="random01"/> supplies a value in [0, 1).
        /// </summary>
        public static int PickAnchor(IReadOnlyList<Vector3> anchors, Vector3 listener, float minDistance, float maxDistance,
            float random01, List<int> scratch)
        {
            scratch.Clear();
            if (anchors == null) return -1;
            float minSq = minDistance * minDistance, maxSq = maxDistance * maxDistance;
            for (int i = 0; i < anchors.Count; i++)
            {
                float dx = anchors[i].x - listener.x, dz = anchors[i].z - listener.z;
                float sq = dx * dx + dz * dz;
                if (sq >= minSq && sq <= maxSq) scratch.Add(i);
            }
            if (scratch.Count == 0) return -1;
            int pick = Mathf.Min(scratch.Count - 1, (int)(random01 * scratch.Count));
            return scratch[pick];
        }

        /// <summary>Random clip index that differs from the previous one whenever there is a choice.</summary>
        public static int NextClip(int count, int previous, float random01)
        {
            if (count <= 0) return -1;
            if (count == 1) return 0;
            if (previous < 0 || previous >= count) return Mathf.Min(count - 1, (int)(random01 * count));
            int pick = Mathf.Min(count - 2, (int)(random01 * (count - 1)));
            return pick >= previous ? pick + 1 : pick;
        }

        public static bool TypeAllowed(AcousticZoneType[] allowed, AcousticZoneType current)
        {
            if (allowed == null || allowed.Length == 0) return true;
            foreach (var t in allowed)
                if (t == current) return true;
            return false;
        }
    }
}
