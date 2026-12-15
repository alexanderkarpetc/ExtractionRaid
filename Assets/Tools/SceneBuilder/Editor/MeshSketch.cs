using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SceneBuilder.Editor
{
    // Collects boxes and flat faces into one mesh with a submesh per material.
    internal sealed class MeshSketch
    {
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector3> normals = new List<Vector3>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<Material> materials = new List<Material>();
        readonly List<List<int>> triangles = new List<List<int>>();

        internal Material[] Materials => materials.ToArray();

        // Quad corner, corner + e1, corner + e1 + e2, corner + e2, visible from the side the normal points to.
        internal void Face(Vector3 corner, Vector3 e1, Vector3 e2, Vector3 normal, Material material, Vector2 uv, Vector2 uv1, Vector2 uv2)
        {
            if (!material) return;
            int slot = materials.IndexOf(material);
            if (slot < 0)
            {
                slot = materials.Count;
                materials.Add(material);
                triangles.Add(new List<int>());
            }
            int n = vertices.Count;
            vertices.Add(corner); vertices.Add(corner + e1); vertices.Add(corner + e1 + e2); vertices.Add(corner + e2);
            uvs.Add(uv); uvs.Add(uv + uv1); uvs.Add(uv + uv1 + uv2); uvs.Add(uv + uv2);
            for (int i = 0; i < 4; i++) normals.Add(normal);
            triangles[slot].AddRange(Vector3.Dot(Vector3.Cross(e1, e2), normal) > 0f
                ? new[] { n, n + 1, n + 2, n, n + 2, n + 3 }
                : new[] { n, n + 2, n + 1, n, n + 3, n + 2 });
        }

        // Texture scale is 2 m per tile.
        internal void Box(Vector3 center, Vector3 size, Material material, Quaternion rotation)
        {
            Vector3[] axes = { rotation * Vector3.right, rotation * Vector3.up, rotation * Vector3.forward };
            for (int axis = 0; axis < 3; axis++)
            {
                int a = (axis + 1) % 3, b = (axis + 2) % 3;
                Vector3 e1 = axes[a] * size[a], e2 = axes[b] * size[b];
                foreach (float sign in new[] { -1f, 1f })
                    Face(center + axes[axis] * (sign * size[axis] / 2f) - (e1 + e2) / 2f, e1, e2, axes[axis] * sign, material,
                        Vector2.zero, new Vector2(size[a] / 2f, 0), new Vector2(0, size[b] / 2f));
            }
        }

        internal void Box(float x, float bottom, float z, float width, float height, float depth, Material material) =>
            Box(new Vector3(x, bottom + height / 2f, z), new Vector3(width, height, depth), material, Quaternion.identity);

        internal Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = triangles.Count;
            for (int i = 0; i < triangles.Count; i++) mesh.SetTriangles(triangles[i], i);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        internal static GameObject Spawn(string name, Mesh mesh, Material[] materials)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(SceneKit.group);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterials = materials;
            return go;
        }

        internal GameObject ToObject(string name, bool collider = false)
        {
            if (vertices.Count == 0) return null;
            var mesh = ToMesh(name);
            var go = Spawn(name, mesh, Materials);
            if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }
    }
}
