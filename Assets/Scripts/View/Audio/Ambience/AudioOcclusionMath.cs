using UnityEngine;

namespace View.Audio.Ambience
{
    /// <summary>Pure occlusion helpers: which obstacle type a hit is, how hits combine, and smoothing.</summary>
    public static class AudioOcclusionMath
    {
        public const float OpenCutoffHz = 22000f;

        /// <summary>
        /// Index of the obstacle type for a collider: first type whose name or layer matches, otherwise
        /// the first type with no name and no layer rules (the default), otherwise -1.
        /// </summary>
        public static int Classify(AcousticsConfig.ObstacleType[] types, string objectName, int layer, int[] layerMasks)
        {
            if (types == null) return -1;
            int fallback = -1;
            for (int i = 0; i < types.Length; i++)
            {
                var t = types[i];
                if (t == null) continue;
                bool hasRules = false;
                if (t.NameContains is { Length: > 0 })
                {
                    hasRules = true;
                    foreach (var part in t.NameContains)
                        if (!string.IsNullOrEmpty(part) && objectName != null &&
                            objectName.IndexOf(part, System.StringComparison.OrdinalIgnoreCase) >= 0) return i;
                }
                if (t.LayerNames is { Length: > 0 })
                {
                    hasRules = true;
                    int mask = layerMasks != null && i < layerMasks.Length ? layerMasks[i] : 0;
                    if (mask != 0 && (mask & (1 << layer)) != 0) return i;
                }
                if (!hasRules && fallback < 0) fallback = i;
            }
            return fallback;
        }

        /// <summary>
        /// Combines hit obstacle types: gains multiply, cutoff is the lowest; at most <paramref name="maxObstacles"/>
        /// count, and the result never goes below the floors.
        /// </summary>
        public static void Combine(AcousticsConfig.ObstacleType[] types, int[] hitTypes, int hitCount, int maxObstacles,
            float minGain, float minCutoff, out float gain, out float cutoff)
        {
            gain = 1f;
            cutoff = OpenCutoffHz;
            int used = 0;
            for (int i = 0; i < hitCount && used < maxObstacles; i++)
            {
                int index = hitTypes[i];
                if (types == null || index < 0 || index >= types.Length || types[index] == null) continue;
                gain *= Mathf.Clamp01(types[index].Gain);
                cutoff = Mathf.Min(cutoff, types[index].CutoffHz);
                used++;
            }
            gain = Mathf.Max(gain, Mathf.Clamp01(minGain));
            cutoff = Mathf.Clamp(cutoff, minCutoff, OpenCutoffHz);
        }

        /// <summary>Frame-rate independent exponential approach: about 95% of the way after <paramref name="seconds"/>.</summary>
        public static float Approach(float current, float target, float seconds, float deltaTime)
        {
            if (seconds <= 0f) return target;
            float k = 1f - Mathf.Exp(-3f * deltaTime / seconds);
            return current + (target - current) * k;
        }

        /// <summary>Cutoff is smoothed in log space so opening a door sounds even, not sudden at the top.</summary>
        public static float ApproachCutoff(float current, float target, float seconds, float deltaTime)
        {
            float a = Mathf.Log(Mathf.Max(10f, current)), b = Mathf.Log(Mathf.Max(10f, target));
            return Mathf.Exp(Approach(a, b, seconds, deltaTime));
        }
    }
}
