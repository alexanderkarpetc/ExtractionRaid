using System.Collections.Generic;

namespace View.Audio.Ambience
{
    /// <summary>Plain data view of an <see cref="AmbienceZone"/> that contains the listener.</summary>
    public readonly struct AmbienceZoneHit
    {
        public readonly AcousticZoneType Type;
        public readonly AmbienceZoneOrigin Origin;
        public readonly int Priority;

        public AmbienceZoneHit(AcousticZoneType type, AmbienceZoneOrigin origin, int priority)
        {
            Type = type;
            Origin = origin;
            Priority = priority;
        }
    }

    /// <summary>
    /// Picks the acoustic type for a listener position. Order:
    /// 1. explicit (Manual) AmbienceZone, 2. generated building interior volume,
    /// 3. roof raycast fallback, 4. scene default (Outdoor in raids, Underground in the hideout).
    /// Higher Priority wins inside the same tier.
    /// </summary>
    public static class AmbienceZoneResolver
    {
        public static AcousticZoneType Resolve(
            IReadOnlyList<AmbienceZoneHit> containingZones,
            bool roofAbove,
            AcousticZoneType roofType,
            AcousticZoneType sceneDefault)
        {
            if (TryPick(containingZones, AmbienceZoneOrigin.Manual, out var manual)) return manual;
            if (TryPick(containingZones, AmbienceZoneOrigin.Generated, out var generated)) return generated;
            if (roofAbove) return roofType;
            return sceneDefault;
        }

        static bool TryPick(IReadOnlyList<AmbienceZoneHit> zones, AmbienceZoneOrigin origin, out AcousticZoneType type)
        {
            type = default;
            if (zones == null) return false;
            bool found = false;
            int best = int.MinValue;
            for (int i = 0; i < zones.Count; i++)
            {
                var zone = zones[i];
                if (zone.Origin != origin) continue;
                if (found && zone.Priority <= best) continue;
                best = zone.Priority;
                type = zone.Type;
                found = true;
            }
            return found;
        }
    }

    /// <summary>
    /// Debounces the resolved type so standing on the edge of a roof or zone does not flicker the mix.
    /// A new candidate must stay stable for <c>holdSeconds</c> before it becomes current.
    /// </summary>
    public sealed class AcousticTypeTracker
    {
        bool _initialized;
        AcousticZoneType _candidate;
        float _candidateSince;

        public AcousticZoneType Current { get; private set; }

        public AcousticZoneType Update(AcousticZoneType candidate, float now, float holdSeconds)
        {
            if (!_initialized)
            {
                _initialized = true;
                Current = _candidate = candidate;
                _candidateSince = now;
                return Current;
            }

            if (candidate != _candidate)
            {
                _candidate = candidate;
                _candidateSince = now;
            }

            if (_candidate != Current && now - _candidateSince >= holdSeconds)
                Current = _candidate;
            return Current;
        }

        public void Reset() => _initialized = false;
    }
}
