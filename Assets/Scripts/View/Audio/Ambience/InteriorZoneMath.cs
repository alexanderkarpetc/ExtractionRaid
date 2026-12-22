using System;
using UnityEngine;

namespace View.Audio.Ambience
{
    /// <summary>Pure helpers for generated interior zones, kept out of the presenter so they can be tested.</summary>
    public static class InteriorZoneMath
    {
        /// <summary>
        /// Rule index for an object name, or -1. Excludes win over includes. A rule's NameContains entries
        /// are matched case-insensitively; the first matching rule wins.
        /// </summary>
        public static int MatchRule(string name, InteriorZoneConfig.Rule[] rules, string[] exclude)
        {
            if (string.IsNullOrEmpty(name) || rules == null) return -1;
            if (ContainsAny(name, exclude)) return -1;
            for (int i = 0; i < rules.Length; i++)
                if (rules[i] != null && ContainsAny(name, rules[i].NameContains)) return i;
            return -1;
        }

        public static bool ContainsAny(string name, string[] parts)
        {
            if (string.IsNullOrEmpty(name) || parts == null) return false;
            foreach (var p in parts)
                if (!string.IsNullOrEmpty(p) && name.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        /// <summary>
        /// Turns a building's local bounds into a zone box: XZ shrunk by <paramref name="inset"/> on each side,
        /// bottom lowered by <paramref name="floorPad"/>, height capped. False when the footprint is too small
        /// or too large to be a building.
        /// </summary>
        public static bool TryMakeZone(Bounds local, float inset, float minSide, float maxSide, float maxHeight,
            float floorPad, out Vector3 center, out Vector3 size, float minHeight = 0f)
        {
            center = default;
            size = default;
            float sx = local.size.x - 2f * inset, sz = local.size.z - 2f * inset;
            if (local.size.x > maxSide || local.size.z > maxSide) return false;
            if (sx < minSide || sz < minSide) return false;
            float bottom = local.min.y - floorPad;
            float top = Mathf.Min(Mathf.Max(local.max.y, local.min.y + minHeight), local.min.y + Mathf.Max(maxHeight, minHeight));
            if (top <= bottom) top = bottom + 1f;
            size = new Vector3(sx, top - bottom, sz);
            center = new Vector3(local.center.x, (top + bottom) * 0.5f, local.center.z);
            return true;
        }
    }
}
