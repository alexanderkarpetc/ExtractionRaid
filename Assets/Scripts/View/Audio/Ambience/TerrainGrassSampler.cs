using System.Collections.Generic;
using UnityEngine;

namespace View.Audio.Ambience
{
    /// <summary>
    /// Answers "is there tall grass here" from the terrain's painted detail layers (the interactive grass
    /// on Level_01 is terrain detail, not GameObjects). Only detail layers whose prototype name matches
    /// the config count; the density at the sample under the point must reach a minimum.
    /// </summary>
    public sealed class TerrainGrassSampler
    {
        sealed class Entry
        {
            public Terrain Terrain;
            public int[] Layers;
        }

        readonly List<Entry> _entries = new();

        public int LayerCount { get; private set; }

        public void Collect(string[] prototypeNameContains)
        {
            _entries.Clear();
            LayerCount = 0;
            foreach (var terrain in Terrain.activeTerrains)
            {
                var data = terrain != null ? terrain.terrainData : null;
                if (data == null || data.detailWidth <= 0) continue;
                var protos = data.detailPrototypes;
                var layers = new List<int>();
                for (int i = 0; i < protos.Length; i++)
                {
                    var p = protos[i];
                    string name = p.prototype != null ? p.prototype.name : p.prototypeTexture != null ? p.prototypeTexture.name : null;
                    if (ReactiveAmbienceRules.NameMatches(name, prototypeNameContains, null)) layers.Add(i);
                }
                if (layers.Count == 0) continue;
                _entries.Add(new Entry { Terrain = terrain, Layers = layers.ToArray() });
                LayerCount += layers.Count;
            }
        }

        public bool IsGrassAt(Vector3 position, int minDensity)
        {
            foreach (var e in _entries)
            {
                if (e.Terrain == null) continue;
                var data = e.Terrain.terrainData;
                var local = position - e.Terrain.GetPosition();
                var size = data.size;
                if (local.x < 0f || local.z < 0f || local.x >= size.x || local.z >= size.z) continue;
                int x = Mathf.Clamp((int)(local.x / size.x * data.detailWidth), 0, data.detailWidth - 1);
                int y = Mathf.Clamp((int)(local.z / size.z * data.detailHeight), 0, data.detailHeight - 1);
                foreach (int layer in e.Layers)
                    if (data.GetDetailLayer(x, y, 1, 1, layer)[0, 0] >= minDensity) return true;
                return false;
            }
            return false;
        }

        public void Clear()
        {
            _entries.Clear();
            LayerCount = 0;
        }
    }
}
