using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LevelDesign.Editor
{
    public sealed class SceneGeometryAnalyzer
    {
        public sealed class MeshRow
        {
            public Mesh Mesh;
            public long Triangles;
            public readonly List<Renderer> Instances = new();
            public int WithLod, Casters;
            public long Total => Triangles * Instances.Count;
        }

        public sealed class LightRow
        {
            public Light Light;
            public readonly List<Light> Neighbours = new();
        }

        public readonly List<MeshRow> Meshes = new();
        public readonly List<LightRow> LocalLights = new();
        public long Triangles { get; private set; }
        public int WithoutLod { get; private set; }
        public int ShadowLights { get; private set; }
        public int DirectionalLights { get; private set; }

        public SceneGeometryAnalyzer(IEnumerable<Renderer> renderers, IEnumerable<LODGroup> groups,
            IEnumerable<Light> lights)
        {
            var lodMembers = new HashSet<Renderer>();
            foreach (var group in groups)
                if (group.enabled && group.gameObject.activeInHierarchy)
                    foreach (var level in group.GetLODs())
                        lodMembers.UnionWith(level.renderers);

            var rows = new Dictionary<Mesh, MeshRow>();
            foreach (var renderer in renderers)
            {
                if (!renderer.enabled || !renderer.gameObject.activeInHierarchy || renderer.forceRenderingOff)
                    continue;
                Mesh mesh = renderer switch
                {
                    SkinnedMeshRenderer skin => skin.sharedMesh,
                    MeshRenderer mr when mr.TryGetComponent(out MeshFilter filter) => filter.sharedMesh,
                    _ => null
                };
                if (!mesh) continue;

                if (!rows.TryGetValue(mesh, out var row))
                {
                    row = new MeshRow { Mesh = mesh, Triangles = CountTriangles(mesh) };
                    rows.Add(mesh, row);
                    Meshes.Add(row);
                }
                row.Instances.Add(renderer);
                Triangles += row.Triangles;
                if (lodMembers.Contains(renderer)) row.WithLod++;
                else WithoutLod++;
                if (renderer.shadowCastingMode != ShadowCastingMode.Off) row.Casters++;
            }

            foreach (var light in lights)
            {
                if (!light.isActiveAndEnabled || light.lightmapBakeType == LightmapBakeType.Baked ||
                    light.intensity <= 0 || light.cullingMask == 0) continue;
                if (light.type == LightType.Directional) DirectionalLights++;
                else if (light.type == LightType.Point || light.type == LightType.Spot)
                    AddLocalLight(light);
                else continue;
                if (light.shadows != LightShadows.None) ShadowLights++;
            }
            LocalLights.Sort((a, b) => b.Neighbours.Count.CompareTo(a.Neighbours.Count));
        }

        void AddLocalLight(Light light)
        {
            var row = new LightRow { Light = light };
            foreach (var other in LocalLights)
            {
                Light b = other.Light;
                if ((light.cullingMask & b.cullingMask) == 0) continue;
                float range = light.range + b.range;
                if ((light.transform.position - b.transform.position).sqrMagnitude > range * range)
                    continue;
                row.Neighbours.Add(b);
                other.Neighbours.Add(light);
            }
            LocalLights.Add(row);
        }

        static long CountTriangles(Mesh mesh)
        {
            long count = 0;
            for (int i = 0; i < mesh.subMeshCount; i++)
            {
                long indices = mesh.GetIndexCount(i);
                switch (mesh.GetTopology(i))
                {
                    case MeshTopology.Triangles: count += indices / 3; break;
                    case MeshTopology.Quads: count += indices / 4 * 2; break;
                }
            }
            return count;
        }
    }
}
