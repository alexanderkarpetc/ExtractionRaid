using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using View;

namespace LevelDesign
{
    public sealed partial class BuildingPlanEditor
    {
        static void UpdateSurfaces(BuildingPlan p, bool continuingDrag)
        {
            bool shaped = p.createRoof && p.roofShape != BuildingPlan.RoofShape.Flat;
            Mesh Buffer(MeshFilter part) => continuingDrag && part && part.transform.parent == p.transform
                ? part.sharedMesh : null;
            var buffer = Buffer(p.floorPart ? p.floorPart : p.roofPart);
            var slab = p.createFloor || (p.createRoof && !shaped) ? BuildingSurfaces.Build(p,buffer) : null;
            var builder = shaped ? new BuildingRoof(p,DefaultSurface) : null;
            var roofBuffer = Buffer(p.roofPart);
            var cover = shaped ? builder.Build(roofBuffer == slab ? null : roofBuffer) : slab;
            var floor = UpdatePart(p, p.floorPart, p.createFloor ? slab : null, p.floor, true);
            var roof = UpdatePart(p, p.roofPart, p.createRoof ? cover : null, p.roof, false,builder);
            Undo.RecordObject(p,Change);
            p.floorPart = floor;
            p.roofPart = roof;
            SyncRoofVisibility(p);
        }

        public static void SyncRoofVisibility(BuildingPlan p, bool useOutline = false)
        {
            var renderer = p.roofPart ? p.roofPart.GetComponent<MeshRenderer>() : null;
            var view = p.GetComponent<BunkerRoofView>();
            if (!view && !renderer) return;
            if (!view)
            {
                view = Undo.AddComponent<BunkerRoofView>(p.gameObject);
                useOutline = true;
            }
            Undo.RecordObject(view,Change);
            view.SetBuildingRoof(renderer,renderer ? BuildingSurfaces.Contours(p) : new List<List<Vector2>>(),
                p.height,useOutline);
            if (renderer) SyncRoofDecals(p,view);
        }

        static void SyncRoofDecals(BuildingPlan p, BunkerRoofView view)
        {
            var renderers = new List<Renderer>();
            void Collect(Transform parent)
            {
                // Generated roof decals are siblings of Roof. Props normally own their decals.
                foreach (Transform child in parent)
                    if (child.TryGetComponent<SurfaceDecalBatch>(out var batch) &&
                        view.Owns(batch.receiver) && child.TryGetComponent<Renderer>(out var r) &&
                        !renderers.Contains(r)) renderers.Add(r);
            }
            Collect(p.transform);
            using var so = new SerializedObject(view);
            var extras = so.FindProperty("_roof");
            for (int i=0;i<extras.arraySize;i++)
                if (extras.GetArrayElementAtIndex(i).objectReferenceValue is Renderer extra) Collect(extra.transform);
            var decals = so.FindProperty("_decalRenderers");
            decals.arraySize = renderers.Count;
            for (int i=0;i<renderers.Count;i++) decals.GetArrayElementAtIndex(i).objectReferenceValue = renderers[i];
            so.ApplyModifiedProperties();
        }

        static MeshFilter UpdatePart(BuildingPlan p, MeshFilter part, Mesh mesh, Material finish, bool floor, BuildingRoof builder = null)
        {
            if (part && part.transform.parent != p.transform) part = null;
            if (!mesh)
            {
                if (part) Undo.DestroyObjectImmediate(part.gameObject);
                return null;
            }
            if (!part)
            {
                var go = new GameObject(floor ? "Floor" : "Roof", typeof(MeshFilter), typeof(MeshRenderer));
                go.layer = LayerMask.NameToLayer(floor ? "Ground" : "Bunker_Ceiling");
                if (floor) go.AddComponent<MeshCollider>();
                Undo.RegisterCreatedObjectUndo(go,Change);
                Undo.SetTransformParent(go.transform,p.transform,Change);
                part = go.GetComponent<MeshFilter>();
            }
            var renderer = part.GetComponent<MeshRenderer>();
            if (!renderer) renderer = Undo.AddComponent<MeshRenderer>(part.gameObject);
            var tr = part.transform;
            Undo.RecordObjects(new Object[] { tr, part, renderer }, Change);
            float elevation = floor ? .005f : p.height + (builder == null ? BuildingSurfaces.Depth : 0);
            tr.SetLocalPositionAndRotation(Vector3.up * elevation, Quaternion.identity);
            tr.localScale = Vector3.one;
            part.sharedMesh = mesh;
            renderer.sharedMaterials = builder?.Materials ?? new[] { finish ? finish : DefaultSurface };
            if (floor)
            {
                var collider = part.GetComponent<MeshCollider>();
                if (!collider) collider = Undo.AddComponent<MeshCollider>(part.gameObject);
                Undo.RecordObject(collider,Change);
                if (collider.sharedMesh == mesh) collider.sharedMesh = null;
                collider.sharedMesh = mesh;
            }
            return part;
        }
    }

    // Walk the exterior of each connected component, then fill horizontal
    // bands by parity. This supports concave outlines and nested courtyards.
    public static class BuildingSurfaces
    {
        public const float Depth = .1f;
        const float Epsilon = .00001f;

        internal static List<List<Vector2>> Contours(BuildingPlan p)
        {
            var loops = new List<List<Vector2>>();
            if (!p.freeform)
            {
                float x = p.width/2, z = p.depth/2;
                loops.Add(new List<Vector2> { new(-x,-z), new(-x,z), new(x,z), new(x,-z) });
                return loops;
            }

            var links = new Dictionary<Vector2,List<Vector2>>();
            void Link(Vector2 a, Vector2 b)
            {
                if (!links.TryGetValue(a,out var list)) links.Add(a,list = new List<Vector2>());
                list.Add(b);
            }
            foreach (var w in BuildingGeometry.Parts(p))
            {
                if (p.walls[w.owner].partition) continue;
                Link(w.start,w.finish);
                Link(w.finish,w.start);
            }
            foreach (var pair in links)
            {
                float Angle(Vector2 v) => Mathf.Atan2(v.y-pair.Key.y,v.x-pair.Key.x);
                pair.Value.Sort((a,b) => Angle(a).CompareTo(Angle(b)));
            }

            var visited = new HashSet<(Vector2,Vector2)>();
            foreach (var pair in links)
            foreach (var next in pair.Value)
            {
                var a = pair.Key;
                var b = next;
                var path = new List<Vector2>();
                while (visited.Add((a,b)))
                {
                    path.Add(a);
                    var exits = links[b];
                    int turn = (exits.IndexOf(a)+exits.Count-1)%exits.Count;
                    a = b;
                    b = exits[turn];
                }
                if (path.Count < 3) continue;
                // Split at repeated vertices to discard out-and-back branches.
                path.Add(path[0]);
                var stack = new List<Vector2>();
                foreach (var point in path)
                {
                    int k = stack.IndexOf(point);
                    if (k >= 0)
                    {
                        var ring = stack.GetRange(k,stack.Count-k);
                        if (ring.Count >= 3 && SignedArea(ring) < -Epsilon) loops.Add(ring);
                        stack.RemoveRange(k,stack.Count-k);
                    }
                    stack.Add(point);
                }
            }
            var outlines = new List<List<Vector2>>();
            foreach (var ring in loops)
            {
                bool hole = false;
                foreach (var other in loops)
                    if (other != ring && Contains(other,ring[0])) hole = !hole;
                var outline = new List<Vector2>();
                for (int i = 0; i < ring.Count; i++)
                {
                    var v = ring[i];
                    var incoming = (v-ring[(i+ring.Count-1)%ring.Count]).normalized;
                    var outgoing = (ring[(i+1)%ring.Count]-v).normalized;
                    var bisector = Vector2.Perpendicular(incoming+outgoing);
                    float scale = 1+Vector2.Dot(incoming,outgoing);
                    outline.Add(v + bisector*((hole ? -.5f : .5f)*p.thickness/Mathf.Max(scale,Epsilon)));
                }
                if (hole) outline.Reverse();
                outlines.Add(outline);
            }
            return outlines;
        }

        internal static float SignedArea(List<Vector2> ring)
        {
            float sum = 0;
            for (int i = 0; i < ring.Count; i++)
            {
                var a = ring[i];
                var b = ring[(i+1)%ring.Count];
                sum += a.x*b.y-b.x*a.y;
            }
            return sum/2;
        }

        internal static bool Contains(List<Vector2> ring, Vector2 point)
        {
            bool inside = false;
            for (int i = 0; i < ring.Count; i++)
            {
                var a = ring[i];
                var b = ring[(i+1)%ring.Count];
                if ((a.y > point.y) != (b.y > point.y) &&
                    point.x < a.x+(point.y-a.y)*(b.x-a.x)/(b.y-a.y)) inside = !inside;
            }
            return inside;
        }

        public static Mesh Build(BuildingPlan p, Mesh buffer = null)
        {
            var rings = Contours(p);
            if (rings.Count == 0) return null;
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var atlas = new BuildingPaintAtlas();
            var triangles = new List<int>();
            var down = Vector3.down*Depth;
            foreach (var ring in rings)
            for (int i = 0; i < ring.Count; i++)
            {
                var a = ring[i];
                var b = ring[(i+1)%ring.Count];
                var x = BuildingGeometry.XZ(a);
                var y = BuildingGeometry.XZ(b);
                int n = vertices.Count;
                vertices.AddRange(new[] { x,x+down,y+down,y });
                float length = Vector2.Distance(a,b)/p.tile;
                uv.AddRange(new[] { Vector2.zero, Vector2.down*Depth/p.tile,
                    new Vector2(length,-Depth/p.tile), new Vector2(length,0) });
                atlas.Add(uv,n);
                triangles.AddRange(new[] { n,n+1,n+2,n,n+2,n+3 });
            }

            void Face(Vector2 a, Vector2 b, Vector2 c)
            {
                if (Mathf.Abs(Vector2.Dot(Vector2.Perpendicular(b-a),c-a)) < Epsilon*Epsilon) return;
                int n = vertices.Count;
                foreach (var v in new[] { a,b,c })
                {
                    var point = BuildingGeometry.XZ(v);
                    vertices.Add(point);
                    vertices.Add(point+down);
                    uv.Add(v/p.tile);
                    uv.Add(v/p.tile);
                }
                triangles.AddRange(new[] { n,n+2,n+4,n+1,n+5,n+3 });
            }

            int horizontal = uv.Count;
            Tessellate(rings,Face);
            var mesh = buffer ? buffer : new Mesh { name = "Building slab" };
            mesh.Clear();
            if (vertices.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,uv);
            atlas.Add(uv,horizontal,2);
            atlas.Add(uv,horizontal+1,2);
            atlas.Write(mesh,uv);
            mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            return mesh;
        }

        internal static void Tessellate(List<List<Vector2>> rings, System.Action<Vector2,Vector2,Vector2> Face)
        {
            var levels = new SortedSet<float>();
            var edges = new List<(Vector2 a,Vector2 b)>();
            foreach (var ring in rings)
            for (int i = 0; i < ring.Count; i++)
            {
                levels.Add(ring[i].y);
                edges.Add((ring[i],ring[(i+1)%ring.Count]));
            }
            var cuts = new List<(Vector2 bottom, Vector2 top)>();
            float low = levels.Min;
            foreach (float high in levels)
            {
                if (high <= low) continue;
                cuts.Clear();
                foreach (var (a,b) in edges)
                {
                    if (Mathf.Min(a.y,b.y)>low || Mathf.Max(a.y,b.y)<high) continue;
                    float X(float z) => Mathf.Lerp(a.x,b.x,(z-a.y)/(b.y-a.y));
                    cuts.Add((new Vector2(X(low),low),new Vector2(X(high),high)));
                }
                cuts.Sort((a,b) => (a.bottom.x+a.top.x).CompareTo(b.bottom.x+b.top.x));
                for (int i = 1; i < cuts.Count; i+=2)
                {
                    var left = cuts[i-1];
                    var right = cuts[i];
                    Face(left.bottom,left.top,right.top);
                    Face(left.bottom,right.top,right.bottom);
                }
                low = high;
            }
        }
    }
}
