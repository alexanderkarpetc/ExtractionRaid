using System.Collections.Generic;
using UnityEngine;

namespace View.Audio.Ambience
{
    /// <summary>
    /// Ground-plane (XZ) spatial hash of static points such as bush pivots or tree anchors,
    /// so "is the player inside a bush" stays cheap on maps with thousands of them.
    /// </summary>
    public sealed class PlanarPointGrid
    {
        readonly float _cell;
        readonly Dictionary<long, List<Vector3>> _cells = new();

        public int Count { get; private set; }

        public PlanarPointGrid(float cellSize = 4f) => _cell = Mathf.Max(0.5f, cellSize);

        public void Clear()
        {
            _cells.Clear();
            Count = 0;
        }

        public void Add(Vector3 p)
        {
            long key = Key(Cell(p.x), Cell(p.z));
            if (!_cells.TryGetValue(key, out var list)) _cells[key] = list = new List<Vector3>();
            list.Add(p);
            Count++;
        }

        /// <summary>Nearest point within <paramref name="radius"/> on the ground plane; false when none.</summary>
        public bool Nearest(Vector3 at, float radius, out Vector3 nearest)
        {
            nearest = default;
            float best = radius * radius;
            bool found = false;
            int r = Mathf.CeilToInt(radius / _cell);
            int cx = Cell(at.x), cz = Cell(at.z);
            for (int x = cx - r; x <= cx + r; x++)
            for (int z = cz - r; z <= cz + r; z++)
            {
                if (!_cells.TryGetValue(Key(x, z), out var list)) continue;
                foreach (var p in list)
                {
                    float dx = p.x - at.x, dz = p.z - at.z, sq = dx * dx + dz * dz;
                    if (sq <= best) { best = sq; nearest = p; found = true; }
                }
            }
            return found;
        }

        /// <summary>How many points lie within <paramref name="radius"/>, stopping early at <paramref name="stopAt"/>.</summary>
        public int CountWithin(Vector3 at, float radius, int stopAt = int.MaxValue)
        {
            int count = 0;
            float sqR = radius * radius;
            int r = Mathf.CeilToInt(radius / _cell);
            int cx = Cell(at.x), cz = Cell(at.z);
            for (int x = cx - r; x <= cx + r; x++)
            for (int z = cz - r; z <= cz + r; z++)
            {
                if (!_cells.TryGetValue(Key(x, z), out var list)) continue;
                foreach (var p in list)
                {
                    float dx = p.x - at.x, dz = p.z - at.z;
                    if (dx * dx + dz * dz <= sqR && ++count >= stopAt) return count;
                }
            }
            return count;
        }

        int Cell(float v) => Mathf.FloorToInt(v / _cell);
        static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;
    }
}
