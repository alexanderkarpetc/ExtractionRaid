using System.Collections.Generic;
using UnityEngine;
using View;
using static UnityEngine.Vector3;

namespace LevelDesign
{
    public sealed partial class BuildingGeometry
    {
        const float Epsilon = .0001f;
        readonly List<Vector3[]> footprints = new();
        Vector3[] footprint;
        bool joinedStart, joinedFinish;
        float startShift, finishShift;

        public static Vector3 XZ(Vector2 point) => new(point.x, 0, point.y);
        public static Vector2 Planar(Vector3 point) => new(point.x, point.z);

        public static void ConvertToSegments(BuildingPlan p)
        {
            if (p.freeform) return;
            for (int i = 0; i < p.walls.Count; i++)
            {
                var w = p.walls[i];
                var strip = new Strip(p, i);
                // Meet on the centre lines, keeping opening coordinates relative to the midpoint.
                float half = (strip.normal.z != 0 ? p.width : p.depth) / 2 - p.thickness/2;
                w.start = Planar(strip.origin - strip.axis*half);
                w.finish = Planar(strip.origin + strip.axis*half);
                w.partition = i >= 4;
            }
            p.freeform = true;
        }

        static string CheckSegment(BuildingPlan p, List<Part> parts, int i)
        {
            var line = parts[i].strip;
            int number = parts[i].owner+1;
            float t = p.thickness/2;
            float a = Join(p,parts,line,i,-1,out _);
            float b = Join(p,parts,line,i,1,out _);
            if (Mathf.Abs(b-a) >= 2*line.half-Epsilon)
                return $"Стена {number} слишком короткая для этого угла. Удлините её или уменьшите толщину.";
            foreach (var o in parts[i].openings)
                if (o.center-o.width/2 <= -line.half+Mathf.Abs(a) ||
                    o.center+o.width/2 >= line.half-Mathf.Abs(b))
                    return $"Проём стены {number} заходит на угол.";
            for (int j = 0; j < parts.Count; j++)
            {
                if (i == j) continue;
                var other = parts[j].strip;
                var delta = other.origin-line.origin;
                float cosine = Mathf.Abs(Dot(line.axis,other.axis));
                float sine = Mathf.Abs(Dot(line.normal,other.axis));
                if (sine < Epsilon && Mathf.Abs(Dot(delta,line.normal)) < p.thickness-Epsilon &&
                    Mathf.Abs(Dot(delta,line.axis)) < line.half+other.half-Epsilon)
                    return $"Стены {number} и {parts[j].owner+1} накладываются.";
                // Separating axes of the opening rectangle and the other wall.
                foreach (var o in parts[i].openings)
                {
                    var d = delta-line.axis*o.center;
                    float r = o.width/2;
                    if (Mathf.Abs(Dot(d,line.axis)) < r+other.half*cosine+t*sine-Epsilon &&
                        Mathf.Abs(Dot(d,line.normal)) < t+other.half*sine+t*cosine-Epsilon &&
                        Mathf.Abs(Dot(d,other.axis)) < other.half+r*cosine+t*sine-Epsilon &&
                        Mathf.Abs(Dot(d,other.normal)) < t+r*sine+t*cosine-Epsilon)
                        return $"Стена {parts[j].owner+1} перекрывает проём стены {number}.";
                }
            }
            return null;
        }

        // The two faces meet the neighbouring segment on the angle bisector.
        // A T junction ends inside the other wall. Unconnected ends get a cap.
        static float Join(BuildingPlan plan, List<Part> parts, Strip s, int index, float sign, out bool joined)
        {
            var end = s.origin + s.axis*(sign*s.half);
            joined = false;
            float shift = 0;
            for (int j = 0; j < parts.Count; j++)
            {
                if (j == index) continue;
                var other = parts[j].strip;
                var d = end-other.origin;
                float x = Dot(d,other.axis);
                if (Mathf.Abs(Dot(d,other.normal)) > Epsilon || Mathf.Abs(x) > other.half+Epsilon) continue;
                joined = true;
                if (Mathf.Abs(x) < other.half-Epsilon) return 0;
                var away = -Mathf.Sign(x)*other.axis;
                float denom = 1+sign*Dot(s.axis,away);
                if (denom > Epsilon)
                    shift = -sign*plan.thickness*.5f*Dot(s.normal,away)/denom;
            }
            return shift;
        }

        float? frontU, rearU;
        void PrepareSegment(List<Part> parts,int i)
        {
            startShift = Join(plan,parts,s,i,-1,out joinedStart);
            finishShift = Join(plan,parts,s,i,1,out joinedFinish);
            bool connected = i > 0 && parts[i-1].owner == parts[i].owner;
            if (!parts[i].curved) frontU = rearU = null;
            else if (!connected) frontU = rearU = 0;
            else
            {
                frontU += Distance(footprint[0],footprint[1]);
                rearU -= Distance(footprint[2],footprint[3]);
            }
            footprint = Outline(-s.half,s.half);
        }

        Vector3[] Outline(float a, float b)
        {
            float l = a == -s.half ? startShift : 0;
            float r = b == s.half ? finishShift : 0;
            return new[] { Point(a+l,0,T), Point(b+r,0,T), Point(b-r,0,-T), Point(a-l,0,-T) };
        }

        void SegmentSolid(float a, float b, float low, float high)
        {
            var shape = Outline(a,b);
            var dy = up*(high-low);
            Quad(shape[0]+up*low, shape[1]-shape[0], dy, front, startU:frontU+Distance(footprint[0],shape[0]));
            Quad(shape[2]+up*low, shape[3]-shape[2], dy, rear, startU:rearU-Distance(footprint[3],shape[2]));
            var pieces = new List<List<Vector3>> { new(shape) };
            foreach (var earlier in footprints)
            {
                // A distant facet cannot clip this section. Avoid allocating a
                // polygon list for every pair of segments on a large circle.
                if (Separated(shape,earlier)) continue;
                var next = new List<List<Vector3>>();
                foreach (var piece in pieces) Subtract(piece,earlier,next);
                pieces = next;
            }
            foreach (var piece in pieces)
            {
                Horizontal(piece,high,true,high == plan.height ? top : trim);
                Horizontal(piece,low,false,trim);
            }
        }

        static bool Separated(Vector3[] face, Vector3[] other)
        {
            var min = face[0];
            var max = min;
            var lo = other[0];
            var hi = lo;
            for (int i = 1; i < 4; i++)
            {
                min = Min(min,face[i]);
                max = Max(max,face[i]);
                lo = Min(lo,other[i]);
                hi = Max(hi,other[i]);
            }
            return max.x <= lo.x || max.z <= lo.z || hi.x <= min.x || hi.z <= min.z;
        }

        // Subtract a convex footprint to prevent coplanar faces at crossings.
        // Each edge releases the outside fragment, the inside goes to the next edge.
        static void Subtract(List<Vector3> poly, Vector3[] clip, List<List<Vector3>> result)
        {
            // Avoid slicing distant walls along the infinite extensions of clip edges.
            for (int i = 0; i < clip.Length; i++)
            {
                var origin = clip[i];
                var normal = Cross(up,clip[(i+1)%clip.Length]-origin).normalized;
                if (poly.Exists(v => Dot(normal,v-origin)>Epsilon)) continue;
                result.Add(poly);
                return;
            }
            for (int i = 0; i < clip.Length; i++)
            {
                var a = clip[i];
                var inward = Cross(up,clip[(i+1)%clip.Length]-a).normalized;
                float Side(Vector3 v)
                {
                    float d = Dot(inward,v-a);
                    return Mathf.Abs(d) < Epsilon ? 0 : d;
                }
                if (!poly.Exists(v => Side(v)>0)) { result.Add(poly); return; }
                if (!poly.Exists(v => Side(v)<0)) continue;
                var inside = new List<Vector3>();
                var outside = new List<Vector3>();
                var prev = poly[poly.Count-1];
                float last = Side(prev);
                foreach (var v in poly)
                {
                    float d = Side(v);
                    if (last*d < 0)
                    {
                        var hit = Lerp(prev,v,last/(last-d));
                        inside.Add(hit);
                        outside.Add(hit);
                    }
                    if (d >= 0) inside.Add(v);
                    if (d <= 0) outside.Add(v);
                    prev = v;
                    last = d;
                }
                result.Add(outside);
                poly = inside;
            }
        }

        void Horizontal(List<Vector3> poly, float y, bool above, Material material)
        {
            int n = vertices.Count;
            var indices = Slot(material);
            foreach (var v in poly)
            {
                vertices.Add(v + up*y);
                uv.Add(Planar(v)/plan.tile);
            }
            paintAtlas.Add(uv,n);
            for (int i = 2; i < poly.Count; i++)
            {
                indices.Add(n);
                indices.Add(n+i-(above ? 1 : 0));
                indices.Add(n+i-(above ? 0 : 1));
            }
        }
    }
}
