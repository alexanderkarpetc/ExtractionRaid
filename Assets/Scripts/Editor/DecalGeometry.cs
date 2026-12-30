using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using Stamp = View.SurfaceDecalBatch.Stamp;

namespace LevelDesign
{
    // Cached in receiver space. No physics proxies or changes to Read/Write.
    public sealed class DecalGeometry
    {
        readonly Vector3[] vertices;
        readonly Vector2[] uv;
        readonly Vector2[] lightmap;
        readonly int[][] indices;
        readonly List<Vector3> positions = new();
        readonly List<Vector2> atlas = new(), masks = new();
        readonly List<Vector2> lighting = new();
        readonly List<Color32> colors = new();
        readonly List<int> triangles = new();
        readonly List<Stamp> hover = new(1);
        readonly Dictionary<int,int[]> adjacency = new();
        readonly List<int> pending = new();
        readonly HashSet<int> visited = new();
        readonly Vertex[] a = new Vertex[10], b = new Vertex[10];

        struct Vertex
        {
            public Vector3 pos;
            public Vector2 mask, light;
            public Vector3 brush;
        }

        public DecalGeometry(Mesh mesh)
        {
            using var data = UnityEditor.MeshUtility.AcquireReadOnlyMeshData(mesh);
            var d = data[0];
            using var v = new NativeArray<Vector3>(d.vertexCount, Allocator.Temp);
            using var t = new NativeArray<Vector2>(d.vertexCount, Allocator.Temp);
            d.GetVertices(v);
            if (mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0)) d.GetUVs(0, t);
            vertices = v.ToArray();
            uv = t.ToArray();
            if (mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord1))
            {
                d.GetUVs(1,t);
                lightmap = t.ToArray();
            }
            indices = new int[d.subMeshCount][];
            for (int i = 0; i < indices.Length; ++i)
            {
                var sub = d.GetSubMesh(i);
                if (sub.topology != MeshTopology.Triangles) throw new System.ArgumentException("Expected triangles");
                using var buffer = new NativeArray<int>(sub.indexCount, Allocator.Temp);
                d.GetIndices(buffer, i);
                indices[i] = buffer.ToArray();
            }
        }

        public static Vector2Int Cell(Vector3 p) => new(Mathf.FloorToInt(p.x / 16), Mathf.FloorToInt(p.z / 16));

        public bool Hit(Ray world, Matrix4x4 local, out int slot, out Vector3 point, out Vector3 normal)
        {
            var o = local.MultiplyPoint3x4(world.origin);
            var dir = local.MultiplyVector(world.direction);
            float nearest = float.PositiveInfinity;
            point = normal = default;
            slot = -1;
            for (int s = 0; s < indices.Length; s++)
            {
                var ids = indices[s];
                for (int i = 0; i < ids.Length; i += 3)
                {
                    var p = vertices[ids[i]];
                    var u = vertices[ids[i+1]] - p;
                    var v = vertices[ids[i+2]] - p;
                    var h = Vector3.Cross(dir, v);
                    float det = Vector3.Dot(u, h);
                    if (det <= 1e-9f) continue;
                    var offset = o - p;
                    float x = Vector3.Dot(offset, h) / det;
                    if (x < 0 || x > 1) continue;
                    var q = Vector3.Cross(offset, u);
                    float y = Vector3.Dot(dir, q) / det;
                    if (y < 0 || x + y > 1) continue;
                    float distance = Vector3.Dot(v, q) / det;
                    if (distance < 0 || distance >= nearest) continue;
                    nearest = distance;
                    slot = s;
                    point = world.GetPoint(distance);
                    normal = local.transpose.MultiplyVector(Vector3.Cross(u, v)).normalized;
                }
            }
            return slot >= 0;
        }

        static int Clip(Vertex[] input, int count, Vertex[] output, int axis, int sign)
        {
            int n = 0;
            var prev = input[count - 1];
            float d = .5f - sign * prev.brush[axis];
            for (int i = 0; i < count; i++)
            {
                var next = input[i];
                float e = .5f - sign * next.brush[axis];
                if ((d < 0) != (e < 0))
                {
                    float t = d / (d - e);
                    output[n++] = new Vertex {
                        pos = Vector3.Lerp(prev.pos, next.pos, t),
                        mask = Vector2.Lerp(prev.mask, next.mask, t),
                        light = Vector2.Lerp(prev.light, next.light, t),
                        brush = Vector3.Lerp(prev.brush, next.brush, t)
                    };
                }
                if (e >= 0) output[n++] = next;
                prev = next;
                d = e;
            }
            return n;
        }

        public void BakePreview(Mesh mesh, int slot, Stamp stamp, Matrix4x4 localToWorld)
        {
            hover.Clear();
            hover.Add(stamp);
            Bake(mesh,slot,hover,localToWorld.determinant > 0,localToWorld);
        }

        // Match positions, not indices: UV seams and hard normals split mesh vertices.
        // Only traverse oppositely directed shared edges within the hit material slot.
        int[] Neighbours(int slot)
        {
            if (adjacency.TryGetValue(slot,out var links)) return links;
            var ids = indices[slot];
            links = new int[ids.Length];
            System.Array.Fill(links,-1);
            var edges = new Dictionary<(Vector3,Vector3),int>();
            for (int i = 0; i < ids.Length; i += 3)
            for (int k = 0; k < 3; k++)
            {
                var from = vertices[ids[i+k]];
                var to = vertices[ids[i+(k+1)%3]];
                if (edges.TryGetValue((to,from),out int other))
                {
                    links[i+k] = other - other%3;
                    links[other] = i;
                    edges.Remove((to,from));
                }
                else edges[(from,to)] = i+k;
            }
            adjacency.Add(slot,links);
            return links;
        }

        // Recover the triangle under the saved centre after a rebuild. Never start
        // a second island merely because another sheet is within projection depth.
        int Seed(int[] ids, Vector3 point, Vector3 normal)
        {
            int seed = -1;
            float best = .0005f;
            for (int i = 0; i < ids.Length; i += 3)
            {
                var origin = vertices[ids[i]];
                var u = vertices[ids[i+1]]-origin;
                var v = vertices[ids[i+2]]-origin;
                var face = Vector3.Cross(u,v);
                float det = Vector3.Dot(normal,face);
                if (det <= 1e-12f) continue;
                var offset = point-origin;
                float distance = Mathf.Abs(Vector3.Dot(offset,face)/det);
                if (distance >= best) continue;
                float x = Vector3.Dot(normal,Vector3.Cross(offset,v))/det;
                float y = Vector3.Dot(normal,Vector3.Cross(u,offset))/det;
                if (x < -.00001f || y < -.00001f || x+y > 1.00001f) continue;
                seed = i;
                best = distance;
            }
            return seed;
        }

        public void Bake(Mesh mesh, int slot, List<Stamp> stamps, bool flipU = false, Matrix4x4? localToWorld = null)
        {
            positions.Clear(); atlas.Clear(); masks.Clear(); colors.Clear(); triangles.Clear();
            lighting.Clear();
            var ids = indices[slot];
            var world = localToWorld ?? Matrix4x4.identity;
            var local = world.inverse;
            foreach (var stamp in stamps)
            {
                var normal = Vector3.Cross(stamp.right, stamp.up).normalized;
                bool volume = stamp.depth > 0;
                var worldNormal = Vector3.Cross(world.MultiplyVector(stamp.right),world.MultiplyVector(stamp.up)).normalized;
                float minDot = Mathf.Cos(Mathf.Clamp(stamp.maxAngle,0,89)*Mathf.Deg2Rad);
                int[] links = null;
                if (volume)
                {
                    int seed = Seed(ids,stamp.point,normal);
                    if (seed < 0) continue;
                    links = Neighbours(slot);
                    pending.Clear();
                    visited.Clear();
                    pending.Add(seed);
                    visited.Add(seed);
                }
                var frame = Matrix4x4.identity;
                frame.SetColumn(0, stamp.right);
                frame.SetColumn(1, stamp.up);
                frame.SetColumn(2, volume ? local.MultiplyVector(worldNormal * (2*stamp.depth)) : normal);
                var inv = frame.inverse;
                var center = new Vector2(stamp.tile % 4 + .5f, 3.5f - stamp.tile / 4) * .25f;
                for (int j = 0; j < (volume ? pending.Count : ids.Length/3); j++)
                {
                    int i = volume ? pending[j] : j*3;
                    if (volume)
                    {
                        var origin = vertices[ids[i]];
                        var cross = Vector3.Cross(world.MultiplyVector(vertices[ids[i+1]]-origin),
                            world.MultiplyVector(vertices[ids[i+2]]-origin));
                        if (Vector3.Dot(cross,worldNormal) < (minDot-.00001f)*cross.magnitude) continue;
                    }
                    int count = 0;
                    for (int k = 0; k < 3; k++)
                    {
                        int id = ids[i+k];
                        var relative = inv.MultiplyVector(vertices[id] - stamp.point);
                        if (!volume && Mathf.Abs(relative.z) > .002f) break;
                        a[count++] = new Vertex { pos = vertices[id], brush = relative, mask = uv[id],
                            light = lightmap == null ? default : lightmap[id] };
                    }
                    if (count != 3) continue;
                    var r = a[1].brush - a[0].brush;
                    var u = a[2].brush - a[0].brush;
                    if (r.x * u.y <= r.y * u.x) continue;
                    for (int axis = 0; axis < (volume ? 3 : 2) && count >= 3; axis++)
                    {
                        count = Clip(a, count, b, axis, 1);
                        if (count >= 3) count = Clip(b, count, a, axis, -1);
                    }
                    if (count < 3) continue;
                    if (volume)
                    {
                        for (int k = 0; k < 3; k++)
                        {
                            int next = links[i+k];
                            if (next >= 0 && visited.Add(next)) pending.Add(next);
                        }
                    }
                    int start = positions.Count;
                    for (int k = 0; k < count; k++)
                    {
                        positions.Add(a[k].pos);
                        Vector2 uv = a[k].brush;
                        if (flipU) uv.x = -uv.x;
                        atlas.Add(center + uv * (479f / 2048));
                        masks.Add(a[k].mask);
                        if (lightmap != null) lighting.Add(a[k].light);
                        colors.Add(stamp.tint);
                        if (k < 2 || Vector3.Cross(a[k-1].pos-a[0].pos, a[k].pos-a[0].pos).sqrMagnitude < 1e-16f) continue;
                        triangles.Add(start); triangles.Add(start+k-1); triangles.Add(start+k);
                    }
                }
            }
            mesh.Clear(false);
            mesh.indexFormat = positions.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(positions);
            mesh.SetUVs(0, atlas);
            mesh.SetUVs(1, masks);
            if (lightmap != null) mesh.SetUVs(2,lighting);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
        }
    }
}
