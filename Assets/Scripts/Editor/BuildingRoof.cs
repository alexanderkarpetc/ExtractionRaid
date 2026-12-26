using System.Collections.Generic;
using UnityEngine;
using View;
using Shape = View.BuildingPlan.RoofShape;
using static LevelDesign.BuildingSurfaces;

namespace LevelDesign
{
    // Roof vertices are local to the top of the walls. Keeping every part on
    // the same renderer lets Scene Visibility and camera fading hide them together.
    public sealed class BuildingRoof
    {
        const float Eps = .00001f;
        readonly BuildingPlan plan;
        readonly List<Vector3> vertices = new();
        readonly List<Vector2> uv = new();
        readonly BuildingPaintAtlas atlas = new();
        readonly List<Material> finishes = new();
        readonly List<List<int>> triangles = new();
        readonly int cover, edge, end;
        readonly float slope;
        public Material[] Materials => finishes.ToArray();

        public BuildingRoof(BuildingPlan plan, Material fallback)
        {
            this.plan = plan;
            var main = plan.roof ? plan.roof : fallback;
            cover = Slot(main);
            edge = Slot(plan.roofEdge ? plan.roofEdge : main);
            if (plan.roofShape == Shape.Gable || plan.roofShape == Shape.Shed)
                end = Slot(plan.roofEnd ? plan.roofEnd : plan.outside ? plan.outside : main);
            slope = Mathf.Tan(plan.roofPitch*Mathf.Deg2Rad);
        }

        int Slot(Material material)
        {
            int slot = finishes.IndexOf(material);
            if (slot >= 0) return slot;
            finishes.Add(material);
            triangles.Add(new List<int>());
            return finishes.Count-1;
        }

        static Vector3 Point(Vector2 v, float height) => new(v.x,height,v.y);
        static float Cross(Vector2 a, Vector2 b) => a.x*b.y-a.y*b.x;

        // Each face is convex. Project in metres on its own plane for tiled textures.
        void Face(int slot, Vector3 along, params Vector3[] points)
        {
            int n = vertices.Count;
            var normal = Vector3.zero;
            for (int i = 2; i < points.Length; i++)
            {
                var cross = Vector3.Cross(points[i-1]-points[0],points[i]-points[0]);
                if (cross.sqrMagnitude < 1e-14f) continue;
                normal = cross/cross.magnitude;
                triangles[slot].Add(n);
                triangles[slot].Add(n+i-1);
                triangles[slot].Add(n+i);
            }
            if (normal == Vector3.zero) return;
            var across = Vector3.Cross(normal,along).normalized;
            foreach (var v in points)
            {
                vertices.Add(v);
                uv.Add(new Vector2(Vector3.Dot(v,along),Vector3.Dot(v,across))/plan.tile);
            }
            atlas.Add(uv,n);
        }

        void Side(int slot, Vector2 a, Vector2 b, float bottomA, float bottomB, float heightA, float heightB)
        {
            Face(slot,Point(b-a,0).normalized,Point(a,heightA),Point(a,bottomA),Point(b,bottomB),Point(b,heightB));
        }

        static List<Vector2> Offset(List<Vector2> ring,float amount)
        {
            var shifted = new List<Vector2>();
            for (int i = 0; i < ring.Count; i++)
            {
                var a = (ring[i]-ring[(i+ring.Count-1)%ring.Count]).normalized;
                var b = (ring[(i+1)%ring.Count]-ring[i]).normalized;
                var miter = Vector2.Perpendicular(a+b)/Mathf.Max(Eps,1+Vector2.Dot(a,b));
                shifted.Add(ring[i]+amount*miter);
            }
            return shifted;
        }

        static bool Intersects(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            if (Mathf.Max(a.x,b.x)<Mathf.Min(c.x,d.x) || Mathf.Max(c.x,d.x)<Mathf.Min(a.x,b.x) ||
                Mathf.Max(a.y,b.y)<Mathf.Min(c.y,d.y) || Mathf.Max(c.y,d.y)<Mathf.Min(a.y,b.y)) return false;
            return Cross(b-a,c-a)*Cross(b-a,d-a)<=0 && Cross(d-c,a-c)*Cross(d-c,b-c)<=0;
        }

        // Narrow recesses and small courtyards can collapse when an offset grows.
        public static string Validate(BuildingPlan p)
        {
            if (!p.createRoof || p.roofShape == Shape.Flat) return null;
            bool parapet = p.roofShape == Shape.Parapet;
            if (!(p.roofThickness > 0 && (parapet ? p.parapetHeight > 0 :
                p.roofPitch > 0 && p.roofPitch < 85 && p.roofOverhang >= 0)))
                return "Проверьте толщину, угол и размеры крыши.";
            float amount = parapet ? -p.thickness : p.roofOverhang;
            var segments = new List<(Vector2 a,Vector2 b,int ring,int index)>();
            var contours = Contours(p);
            string message = parapet ? "Парапет не помещается. Уменьшите толщину стен." :
                "Свесы пересекаются. Уменьшите вылет или проверьте контур.";
            for (int r = 0; r < contours.Count; r++)
            {
                var ring = contours[r];
                var outline = Offset(ring,amount);
                for (int i = 0; i < ring.Count; i++)
                {
                    int j = (i+1)%ring.Count;
                    var a = outline[i];
                    var b = outline[j];
                    if (Vector2.Dot(b-a,(ring[j]-ring[i]).normalized) <= Eps) return message;
                    foreach (var s in segments)
                    {
                        if (s.ring == r && (s.index+1 == i || j == s.index)) continue;
                        if (Intersects(a,b,s.a,s.b)) return message;
                    }
                    segments.Add((a,b,r,i));
                }
            }
            return null;
        }

        public Mesh Build(Mesh buffer = null)
        {
            vertices.Clear();
            uv.Clear();
            atlas.Clear();
            foreach (var list in triangles) list.Clear();
            var rings = Contours(plan);
            foreach (var outer in rings)
            {
                if (SignedArea(outer) >= 0) continue;
                var group = new List<List<Vector2>> { outer };
                foreach (var hole in rings)
                {
                    if (SignedArea(hole) <= 0 || !Contains(outer,hole[0])) continue;
                    if (!rings.Exists(inner => inner != outer && SignedArea(inner)<0 &&
                        Contains(outer,inner[0]) && Contains(inner,hole[0]))) group.Add(hole);
                }
                BuildSection(group);
            }
            if (vertices.Count == 0) return null;
            var mesh = buffer ? buffer : new Mesh { name = "Building roof" };
            mesh.Clear();
            if (vertices.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,uv);
            atlas.Write(mesh,uv);
            mesh.subMeshCount = triangles.Count;
            for (int i = 0; i < triangles.Count; i++) mesh.SetTriangles(triangles[i],i);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            return mesh;
        }

        void BuildSection(List<List<Vector2>> walls)
        {
            bool parapet = plan.roofShape == Shape.Parapet;
            bool hip = plan.roofShape == Shape.Hip;
            var rings = parapet ? walls : walls.ConvertAll(r => Offset(r,plan.roofOverhang));
            var axis = plan.roofAlongX ? Vector2.right : Vector2.up;
            if (plan.roofReverse && plan.roofShape == Shape.Shed) axis = -axis;
            float min = float.PositiveInfinity, max = float.NegativeInfinity;
            foreach (var v in rings[0])
            {
                float d = Vector2.Dot(axis,v);
                min = Mathf.Min(min,d);
                max = Mathf.Max(max,d);
            }
            float ridge = (min+max)*.5f;
            float thickness = plan.roofThickness;
            float Rise(Vector2 v)
            {
                if (hip || parapet) return 0;
                float d = Vector2.Dot(axis,v);
                return slope*(plan.roofShape == Shape.Shed ? d-min : Mathf.Min(d-min,max-d));
            }
            void EdgeSegment(Vector2 a, Vector2 b, bool infill)
            {
                float x = Rise(a), y = Rise(b);
                if (infill) Side(end,a,b,0,0,x,y);
                else Side(edge,a,b,x,y,x+thickness,y+thickness);
            }
            void Rim(List<Vector2> ring, bool infill)
            {
                for (int i = 0; i < ring.Count; i++)
                {
                    var a = ring[i];
                    var b = ring[(i+1)%ring.Count];
                    float x = Vector2.Dot(a,axis)-ridge, y = Vector2.Dot(b,axis)-ridge;
                    if (plan.roofShape == Shape.Gable && x*y < 0)
                    {
                        var mid = Vector2.Lerp(a,b,x/(x-y));
                        EdgeSegment(a,mid,infill);
                        a = mid;
                    }
                    EdgeSegment(a,b,infill);
                }
            }
            foreach (var ring in rings) Rim(ring,false);
            if (!hip && !parapet) foreach (var ring in walls) Rim(ring,true);
            if (parapet)
            {
                foreach (var ring in walls)
                {
                    var inner = Offset(ring,-plan.thickness);
                    float h = thickness+plan.parapetHeight;
                    for (int i = 0; i < ring.Count; i++)
                    {
                        int j = (i+1)%ring.Count;
                        Side(edge,ring[i],ring[j],thickness,thickness,h,h);
                        Side(edge,inner[j],inner[i],thickness,thickness,h,h);
                        Face(edge,Point(ring[j]-ring[i],0).normalized,Point(ring[i],h),Point(ring[j],h),
                            Point(inner[j],h),Point(inner[i],h));
                    }
                }
            }

            var distances = hip ? HipPlanes(rings) : null;
            void Panel(List<Vector2> polygon, Vector2 gradient, System.Func<Vector2,float> height)
            {
                if (polygon.Count < 3) return;
                var along = gradient.sqrMagnitude < Eps ? Vector3.right : Point(Vector2.Perpendicular(gradient),0).normalized;
                var points = polygon.ConvertAll(v => Point(v,thickness+height(v)));
                Face(cover,along,points.ToArray());
                if (hip) return;
                points.Reverse();
                Face(edge,along,points.ConvertAll(v => v-Vector3.up*thickness).ToArray());
            }
            Tessellate(rings,(a,b,c) =>
            {
                if (Mathf.Abs(Cross(b-a,c-a)) < Eps*Eps) return;
                var poly = new List<Vector2> { a,b,c };
                if (hip)
                {
                    Face(edge,Vector3.right,Point(c,0),Point(b,0),Point(a,0));
                    foreach (var patch in HipPatches(poly,distances))
                        Panel(patch.polygon,patch.plane.axis,v => Mathf.Max(0,patch.plane.At(v))*slope);
                }
                else if (plan.roofShape == Shape.Gable)
                {
                    var split = new Plane2(axis,-ridge);
                    Panel(Clip(poly,split),axis,Rise);
                    Panel(Clip(poly,-split),-axis,Rise);
                }
                else Panel(poly,parapet ? Vector2.zero : axis,Rise);
            });
        }

        readonly struct Plane2
        {
            public readonly Vector2 axis;
            readonly float offset;
            public Plane2(Vector2 axis,float offset) { this.axis = axis; this.offset = offset; }
            public float At(Vector2 v) => Vector2.Dot(axis,v)+offset;
            public static Plane2 operator -(Plane2 a) => new(-a.axis,-a.offset);
            public static Plane2 operator -(Plane2 a,Plane2 b) => new(a.axis-b.axis,a.offset-b.offset);
        }

        static List<Vector2> Clip(List<Vector2> input, Plane2 keep)
        {
            var output = new List<Vector2>();
            if (input.Count == 0) return output;
            var last = input[input.Count-1];
            float x = keep.At(last);
            foreach (var point in input)
            {
                float y = keep.At(point);
                if (x*y < 0) output.Add(Vector2.Lerp(last,point,x/(x-y)));
                if (y >= 0) output.Add(point);
                last = point;
                x = y;
            }
            return output;
        }

        // For convex footprints a hip is the minimum of the inward edge planes.
        // At reentrant corners bound each edge by its two endpoints as well.
        // This gives planar valleys on L shapes and slopes into an open courtyard.
        static List<Plane2[]> HipPlanes(List<List<Vector2>> rings)
        {
            bool convex = rings.Count == 1;
            var outer = rings[0];
            for (int i = 0; i < outer.Count && convex; i++)
                convex = Cross(outer[(i+1)%outer.Count]-outer[i],
                    outer[(i+2)%outer.Count]-outer[(i+1)%outer.Count]) <= Eps;
            var planes = new List<Plane2[]>();
            foreach (var ring in rings)
            for (int i = 0; i < ring.Count; i++)
            {
                var a = ring[i];
                var b = ring[(i+1)%ring.Count];
                var tangent = (b-a).normalized;
                var n = -Vector2.Perpendicular(tangent);
                var side = new Plane2(n,-Vector2.Dot(n,a));
                planes.Add(convex ? new[] { side } : new[] { side,-side,
                    new Plane2(-tangent,Vector2.Dot(tangent,a)),new Plane2(tangent,-Vector2.Dot(tangent,b)) });
            }
            return planes;
        }

        // Piecewise-linear lower envelope. Retain each old patch outside
        // the new edge's influence, then split the remainder by its active plane.
        static List<(List<Vector2> polygon,Plane2 plane)> HipPatches(List<Vector2> poly,List<Plane2[]> edges)
        {
            var current = new List<(List<Vector2> polygon,Plane2 plane)> { (poly,new Plane2(Vector2.zero,1e6f)) };
            foreach (var planes in edges)
            {
                var next = new List<(List<Vector2>,Plane2)>();
                foreach (var (polygon,old) in current)
                {
                    bool skip = false;
                    foreach (var plane in planes)
                    {
                        var delta = old-plane;
                        if (!polygon.Exists(v => delta.At(v)>Eps)) { skip = true; break; }
                    }
                    if (skip) { next.Add((polygon,old)); continue; }
                    var inside = polygon;
                    foreach (var plane in planes)
                    {
                        var delta = old-plane;
                        var outside = Clip(inside,-delta);
                        if (outside.Count >= 3) next.Add((outside,old));
                        inside = Clip(inside,delta);
                        if (inside.Count < 3) break;
                    }
                    if (inside.Count < 3) continue;
                    for (int i = 0; i < planes.Length; i++)
                    {
                        var region = inside;
                        for (int j = 0; j < planes.Length && region.Count >= 3; j++)
                            if (i != j) region = Clip(region,planes[i]-planes[j]);
                        if (region.Count >= 3) next.Add((region,planes[i]));
                    }
                }
                current = next;
            }
            return current;
        }
    }
}
