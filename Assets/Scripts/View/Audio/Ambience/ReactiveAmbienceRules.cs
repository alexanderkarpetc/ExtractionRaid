using System;

namespace View.Audio.Ambience
{
    /// <summary>Pure decisions for reactive ambience, kept out of the presenter so they can be tested.</summary>
    public static class ReactiveAmbienceRules
    {
        /// <summary>True when a name matches any include and no exclude (case-insensitive).</summary>
        public static bool NameMatches(string name, string[] include, string[] exclude)
        {
            if (string.IsNullOrEmpty(name) || include == null) return false;
            bool hit = false;
            foreach (var part in include)
                if (!string.IsNullOrEmpty(part) && name.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0) { hit = true; break; }
            if (!hit) return false;
            if (exclude != null)
                foreach (var part in exclude)
                    if (!string.IsNullOrEmpty(part) && name.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0) return false;
            return true;
        }

        /// <summary>
        /// Bush rustle step. Entering a bush while moving rustles at once; inside, every
        /// <paramref name="everyMeters"/> of movement rustles again. Returns the updated distance accumulator.
        /// </summary>
        public static bool ShouldRustle(bool inBush, bool wasInBush, float speed, float minSpeed, float movedMeters,
            float everyMeters, ref float accumulated)
        {
            if (!inBush || speed < minSpeed)
            {
                if (!inBush) accumulated = 0f;
                return false;
            }
            if (!wasInBush)
            {
                accumulated = 0f;
                return true;
            }
            accumulated += movedMeters;
            if (accumulated < everyMeters) return false;
            accumulated -= everyMeters;
            return true;
        }

        public static bool SurfaceIn(string surface, string[] list)
        {
            if (string.IsNullOrEmpty(surface) || list == null) return false;
            foreach (var s in list)
                if (!string.IsNullOrEmpty(s) && surface.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }
    }
}
