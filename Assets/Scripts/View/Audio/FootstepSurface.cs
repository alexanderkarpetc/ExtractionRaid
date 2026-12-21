using System;
using System.Collections.Generic;
using ExtractionRaid.View.Authoring;
using LegacyRoads = Barmetler.RoadSystem;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace View.Audio
{
    public enum FootstepSurface { Dirt, Grass, Gravel, Concrete, Wood, Metal }

    public sealed class FootstepSurfaceProbe
    {
        readonly int _mask = LayerMask.GetMask("Ground", "Default", "PropsStatic", "NonXRay", "NavigationObstacle");
        TerrainData _terrain;
        FootstepSurface[] _layers;
        ImpactSurfaceType[] _impactLayers;
        MeshRenderer _stationFloor;

        const float HeightTolerance = 0.45f;
        Scene _scene;
        readonly List<(MeshRenderer Renderer, Vector3[] Vertices, int[] Triangles)> _pavement = new();
        readonly List<LegacyRoads.Intersection> _junctions = new();

        // Static road surfaces and the station floor can be rendered directly over Terrain
        // without a collider. Cache their world-space triangles once per map.
        bool CacheMesh(Component owner)
        {
            if (owner == null || !owner.TryGetComponent<MeshFilter>(out var filter) ||
                !owner.TryGetComponent<MeshRenderer>(out var renderer)) return false;
            var mesh = filter.sharedMesh;
            if (mesh == null || !mesh.isReadable) return false;

            var vertices = mesh.vertices;
            var matrix = filter.transform.localToWorldMatrix;
            for (int i = 0; i < vertices.Length; i++)
                vertices[i] = matrix.MultiplyPoint3x4(vertices[i]);
            _pavement.Add((renderer, vertices, mesh.triangles));
            return true;
        }

        void CachePavement(Scene scene)
        {
            _scene = scene;
            _pavement.Clear();
            _junctions.Clear();
            var floor = GameObject.Find("CampInterior/10 | Station floor");
            _stationFloor = floor != null ? floor.GetComponent<MeshRenderer>() : null;
            if (floor != null) CacheMesh(floor.transform);

            foreach (var road in UnityEngine.Object.FindObjectsByType<SplatRoad>(FindObjectsSortMode.None))
                if (road.useSplatMaps) CacheMesh(road); // Exclude painted line overlays.
            foreach (var crossing in UnityEngine.Object.FindObjectsByType<RoadIntersection>(FindObjectsSortMode.None))
                CacheMesh(crossing);
            foreach (var road in UnityEngine.Object.FindObjectsByType<LegacyRoads.RoadMeshGenerator>(FindObjectsSortMode.None))
                CacheMesh(road);
            foreach (var junction in UnityEngine.Object.FindObjectsByType<LegacyRoads.Intersection>(FindObjectsSortMode.None))
            {
                bool found = false;
                foreach (var filter in junction.GetComponentsInChildren<MeshFilter>())
                    found |= CacheMesh(filter);
                // Legacy four-way crossings may have empty MeshFilters in the saved map.
                if (!found && junction.AnchorPoints.Length == 4) _junctions.Add(junction);
            }
        }

        string PavementAt(Vector3 position)
        {
            var scene = SceneManager.GetActiveScene();
            if (_scene != scene) CachePavement(scene);
            foreach (var (renderer, vertices, triangles) in _pavement)
            {
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                if (renderer.bounds.SqrDistance(position) > HeightTolerance * HeightTolerance) continue;
                if (ContainsXZ(position, vertices, triangles))
                    return renderer == _stationFloor ? "concrete" : "asphalt";
            }

            foreach (var junction in _junctions)
            {
                if (junction == null || !junction.isActiveAndEnabled) continue;
                var offset = junction.transform.InverseTransformPoint(position);
                if (Mathf.Abs(offset.y) <= HeightTolerance && Mathf.Abs(offset.x) <= junction.Radius &&
                    Mathf.Abs(offset.z) <= junction.Radius) return "asphalt";
            }
            return null;
        }

        public FootstepSurface Sample(Vector3 position)
        {
            if (PavementAt(position) != null) return FootstepSurface.Concrete;
            if (!Physics.Raycast(position + Vector3.up * 0.45f, Vector3.down, out var hit,
                    1.5f, _mask, QueryTriggerInteraction.Ignore))
                return FootstepSurface.Dirt;

            var collider = hit.collider;
            var marker = collider.GetComponentInParent<ImpactSurface>();
            if (marker != null) return Classify(marker.SurfaceId);
            if (collider is TerrainCollider terrain && terrain.terrainData != null)
            {
                var weights = TerrainWeights(terrain, hit.point);
                return weights == null ? FootstepSurface.Dirt : Dominant(_layers, weights);
            }

            var physics = collider.sharedMaterial;
            var renderer = collider.GetComponentInParent<Renderer>();
            var material = renderer != null ? renderer.sharedMaterial : null;
            return Identify(physics != null ? physics.name : null)
                ?? Identify(material != null ? material.name : null)
                ?? Classify(collider.name);
        }

        // Interpolate the actual road height so a slope or an overpass cannot mask ground below.
        public static bool ContainsXZ(Vector3 point, Vector3[] vertices, int[] triangles)
        {
            float Side(Vector3 a, Vector3 b) =>
                (b.x - a.x) * (point.z - a.z) - (b.z - a.z) * (point.x - a.x);

            // World coordinates can round a point on a shared edge just outside either mesh.
            bool Inside(float side, Vector3 a, Vector3 b) =>
                side >= 0 || -side <= 0.0001f * (Mathf.Abs(b.x - a.x) + Mathf.Abs(b.z - a.z));

            for (int i = 0; i < triangles.Length; i += 3)
            {
                var a = vertices[triangles[i]];
                var b = vertices[triangles[i + 1]];
                var c = vertices[triangles[i + 2]];
                if ((point.x < a.x && point.x < b.x && point.x < c.x) ||
                    (point.x > a.x && point.x > b.x && point.x > c.x) ||
                    (point.z < a.z && point.z < b.z && point.z < c.z) ||
                    (point.z > a.z && point.z > b.z && point.z > c.z)) continue;
                float ab = Side(a, b), bc = Side(b, c), ca = Side(c, a);
                float area = ab + bc + ca;
                if (Mathf.Abs(area) < 0.00001f) continue;
                float sign = area > 0 ? 1f : -1f;
                if (Inside(sign * ab, a, b) && Inside(sign * bc, b, c) && Inside(sign * ca, c, a))
                {
                    float y = (bc * a.y + ca * b.y + ab * c.y) / area;
                    if (Mathf.Abs(point.y - y) <= HeightTolerance) return true;
                }
            }
            return false;
        }

        public string TerrainImpact(TerrainCollider terrain, Vector3 point)
        {
            var pavement = PavementAt(point);
            if (pavement != null) return pavement;
            var weights = TerrainWeights(terrain, point);
            if (weights == null) return "dirt";
            Span<float> totals = stackalloc float[SurfaceAudioClassifier.Count];
            totals.Clear();
            int best = (int)ImpactSurfaceType.Dirt;
            for (int i = 0; i < _impactLayers.Length; i++)
            {
                int index = (int)_impactLayers[i];
                totals[index] += weights[0, 0, i];
                if (totals[index] > totals[best]) best = index;
            }
            return SurfaceAudioClassifier.Id((ImpactSurfaceType)best);
        }

        float[,,] TerrainWeights(TerrainCollider terrain, Vector3 point)
        {
            var data = terrain.terrainData;
            if (data == null || data.alphamapLayers == 0) return null;
            if (_terrain != data || _layers.Length != data.alphamapLayers)
            {
                _terrain = data;
                var layers = data.terrainLayers;
                _layers = Array.ConvertAll(layers,
                    layer => Classify(layer != null ? layer.name : null));
                _impactLayers = Array.ConvertAll(layers, layer =>
                    SurfaceAudioClassifier.Identify(layer != null ? layer.name : null) ?? ImpactSurfaceType.Dirt);
            }

            var local = terrain.transform.InverseTransformPoint(point);
            int x = Mathf.Clamp((int)(local.x / data.size.x * data.alphamapWidth), 0, data.alphamapWidth - 1);
            int z = Mathf.Clamp((int)(local.z / data.size.z * data.alphamapHeight), 0, data.alphamapHeight - 1);
            return data.GetAlphamaps(x, z, 1, 1);
        }

        public static FootstepSurface Dominant(FootstepSurface[] layers, float[,,] weights)
        {
            // Several painted terrain layers can represent the same acoustic surface.
            Span<float> totals = stackalloc float[(int)FootstepSurface.Metal + 1];
            totals.Clear();
            for (int i = 0; i < layers.Length; i++)
                totals[(int)layers[i]] += weights[0, 0, i];
            int best = 0;
            for (int i = 1; i < totals.Length; i++)
                if (totals[i] > totals[best]) best = i;
            return (FootstepSurface)best;
        }

        public static FootstepSurface Classify(string name) => Identify(name) ?? FootstepSurface.Dirt;

        static FootstepSurface? Identify(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            bool Has(string part) => name.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;
            if (Has("grass") || Has("turf")) return FootstepSurface.Grass;
            if (Has("gravel") || Has("pebble")) return FootstepSurface.Gravel;
            if (Has("wood") || Has("plank") || Has("timber")) return FootstepSurface.Wood;
            if (Has("metal") || Has("steel") || Has("iron") || Has("grate")) return FootstepSurface.Metal;
            if (Has("dirt") || Has("soil") || Has("sand") || Has("mud")) return FootstepSurface.Dirt;
            if (Has("concrete") || Has("asphalt") || Has("road") || Has("stone") ||
                Has("pavement") || Has("floor") || Has("tile")) return FootstepSurface.Concrete;
            return null;
        }
    }
}
