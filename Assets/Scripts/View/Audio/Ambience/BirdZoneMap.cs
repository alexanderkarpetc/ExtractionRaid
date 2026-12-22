using System.Collections.Generic;
using UnityEngine;

namespace View.Audio.Ambience
{
    public enum BirdZoneState { Calm, Disturbed, Silent }

    /// <summary>
    /// Pure per-zone bird state on a ground-plane grid. Zones are created lazily; an untouched zone is Calm.
    /// Disturbed lasts only the frame of the disturbance (the takeoff); after it the zone is Silent until
    /// its timer ends.
    /// </summary>
    public sealed class BirdZoneMap
    {
        readonly float _size;
        readonly Dictionary<long, float> _silentUntil = new();

        public BirdZoneMap(float zoneSize) => _size = Mathf.Max(1f, zoneSize);

        public float ZoneSize => _size;

        public Vector2Int ZoneOf(Vector3 p) => new(Mathf.FloorToInt(p.x / _size), Mathf.FloorToInt(p.z / _size));

        public Vector3 Center(Vector2Int zone) => new((zone.x + 0.5f) * _size, 0f, (zone.y + 0.5f) * _size);

        public BirdZoneState StateAt(Vector3 p, float now) =>
            _silentUntil.TryGetValue(Key(ZoneOf(p)), out var until) && now < until ? BirdZoneState.Silent : BirdZoneState.Calm;

        /// <summary>
        /// Disturbs every zone whose centre is within <paramref name="radius"/> of <paramref name="at"/>.
        /// Calm zones become silent for <paramref name="silence"/> seconds and are returned in
        /// <paramref name="newlyDisturbed"/> (they take off). Already silent zones are extended by
        /// <paramref name="extend"/>, capped at <paramref name="maxSilence"/> from now, and do not take off again.
        /// </summary>
        public void Disturb(Vector3 at, float radius, float now, float silence, float extend, float maxSilence,
            List<Vector2Int> newlyDisturbed)
        {
            newlyDisturbed.Clear();
            int r = Mathf.CeilToInt(radius / _size) + 1;
            var c = ZoneOf(at);
            float sqR = radius * radius;
            for (int x = c.x - r; x <= c.x + r; x++)
            for (int z = c.y - r; z <= c.y + r; z++)
            {
                var zone = new Vector2Int(x, z);
                var center = Center(zone);
                float dx = center.x - at.x, dz = center.z - at.z;
                if (dx * dx + dz * dz > sqR && zone != c) continue;
                long key = Key(zone);
                if (_silentUntil.TryGetValue(key, out var until) && now < until)
                {
                    _silentUntil[key] = Mathf.Min(until + extend, now + maxSilence);
                    continue;
                }
                _silentUntil[key] = now + Mathf.Min(silence, maxSilence);
                newlyDisturbed.Add(zone);
            }
        }

        public void Clear() => _silentUntil.Clear();

        static long Key(Vector2Int z) => ((long)z.x << 32) ^ (uint)z.y;
    }
}
