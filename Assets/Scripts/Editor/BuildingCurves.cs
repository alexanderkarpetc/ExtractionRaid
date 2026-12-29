using System.Collections.Generic;
using UnityEngine;
using View;
using Wall = View.BuildingPlan.Wall;
using Opening = View.BuildingPlan.Opening;

namespace LevelDesign
{
    public sealed partial class BuildingGeometry
    {
        // Signed sagitta relative to the left of the directed chord.
        public readonly struct Curve
        {
            public readonly Vector2 center, a, b;
            public readonly float radius, length, sweep;
            readonly int detail;

            public Curve(Wall w)
            {
                a = w.circle ? w.finish : w.start;
                b = w.finish;
                detail = Mathf.Clamp(w.detail,16,64);
                if (w.circle)
                {
                    center = w.start;
                    radius = (a-center).magnitude;
                    sweep = -2*Mathf.PI;
                }
                else
                {
                    var d = b-a;
                    center = (a+b)/2 + Vector2.Perpendicular(d.normalized)*(w.bend/2-d.sqrMagnitude/(8*w.bend));
                    radius = (a-center).magnitude;
                    sweep = -4*Mathf.Atan(2*w.bend/d.magnitude);
                }
                length = radius*Mathf.Abs(sweep);
            }

            public Vector2 At(float distance)
            {
                if (distance <= 0) return a;
                if (distance >= length) return b;
                float angle = Mathf.Sign(sweep)*distance/radius;
                var d = a-center;
                float halfSin = Mathf.Sin(angle/2);
                return a+d*(-2*halfSin*halfSin)+Vector2.Perpendicular(d)*Mathf.Sin(angle);
            }

            public Vector2 Tangent(float distance) =>
                Vector2.Perpendicular((At(distance)-center).normalized)*Mathf.Sign(sweep);

            // Reserve a planar chord for each rigid frame and its casing.
            public float HalfSpan(Opening o,float thickness)
            {
                float half = o.width/2+Mathf.Max(.14f,thickness*.6f);
                return half >= radius ? float.PositiveInfinity : radius*Mathf.Asin(half/radius);
            }

            public bool Fits(Wall w,float thickness)
            {
                float last = 0;
                if (w.openings.Count == 0) return true;
                foreach (var o in Ordered(w))
                {
                    float x = length/2+o.center;
                    float r = HalfSpan(o,thickness);
                    if (!(x-r >= last+.05f && x+r <= length-.05f)) return false;
                    last = x+r;
                }
                return true;
            }

            public int Steps(float span) => Mathf.Max(1,Mathf.CeilToInt(span/(2*Mathf.PI*radius)*detail-.00001f));
        }

        static List<Opening> Ordered(Wall w)
        {
            var cuts = new List<Opening>(w.openings);
            cuts.Sort((a,b) => a.center.CompareTo(b.center));
            return cuts;
        }

        internal sealed class Part
        {
            public int owner, openingIndex;
            public Vector2 start, finish;
            public Strip strip;
            public List<Opening> openings;
            public bool curved;
        }

        internal static List<Part> Parts(BuildingPlan p)
        {
            var result = new List<Part>();
            for (int i = 0; i < p.walls.Count; i++)
            {
                var w = p.walls[i];
                if (!p.freeform || !w.Curved)
                {
                    result.Add(new Part { owner=i, start=w.start, finish=w.finish,
                        strip=new Strip(p,i), openings=w.openings });
                    continue;
                }
                var curve = new Curve(w);
                float last = 0;
                var from = curve.a;
                void Add(Vector2 to, Opening opening = null)
                {
                    var part = new Part { owner=i, start=from, finish=to, strip=new Strip(from,to),
                        curved=true, openings=new List<Opening>() };
                    if (opening != null)
                    {
                        part.openingIndex = w.openings.IndexOf(opening);
                        part.openings.Add(new Opening { width=opening.width, height=opening.height,
                            sill=opening.sill, kind=opening.kind, custom=opening.custom, trimMode=opening.trimMode });
                    }
                    result.Add(part);
                    from = to;
                }
                void BendTo(float end)
                {
                    int count = Mathf.Max(last == 0 && end == curve.length ? 2 : 1,curve.Steps(end-last));
                    for (int k = 1; k < count; k++) Add(curve.At(last+(end-last)*k/count));
                    Add(curve.At(end));
                }
                if (w.openings.Count > 0)
                foreach (var o in Ordered(w))
                {
                    float x = curve.length/2+o.center;
                    float span = curve.HalfSpan(o,p.thickness);
                    BendTo(x-span);
                    last = x+span;
                    Add(curve.At(last),o);
                }
                BendTo(curve.length);
            }
            return result;
        }

        public static bool RoundCorner(BuildingPlan p, Vector2 corner, float radius, int detail, bool apply, out Wall arc)
        {
            arc = null;
            if (!p.freeform || !(radius > p.thickness*.55f)) return false;
            var pair = p.walls.FindAll(w => !w.circle && (w.start == corner || w.finish == corner));
            if (pair.Count != 2 || pair[0].Curved || pair[1].Curved || pair[0].partition != pair[1].partition) return false;
            if (pair[0].start == corner && pair[1].finish == corner) pair.Reverse();
            var a = pair[0];
            var b = pair[1];
            Vector2 Away(Wall w) => (w.start == corner ? w.finish : w.start)-corner;
            var u = Away(a);
            var v = Away(b);
            float angle = Vector2.Angle(u,v);
            if (angle < 2 || angle > 178) return false;
            float half = angle*Mathf.Deg2Rad/2;
            float cut = radius/Mathf.Tan(half);
            if (cut > Mathf.Min(u.magnitude,v.magnitude)-.1f) return false;
            var from = corner+u.normalized*cut;
            var to = corner+v.normalized*cut;
            float sign = Mathf.Sign(Vector2.Dot(Vector2.Perpendicular(to-from),corner-from));
            if (radius*(1-Mathf.Sin(half)) <= .0001f) return false;
            arc = new Wall { start=from, finish=to, bend=sign*radius*(1-Mathf.Sin(half)),
                detail=detail, partition=a.partition, front=a.finish==corner ? a.front : a.back,
                back=a.finish==corner ? a.back : a.front };
            if (!apply) return true;
            void Shorten(Wall w, Vector2 point)
            {
                bool first = w.start == corner;
                foreach (var o in w.openings) o.center += (first ? -1 : 1)*cut/2;
                if (first) w.start = point;
                else w.finish = point;
            }
            Shorten(a,from);
            Shorten(b,to);
            p.walls.Add(arc);
            return true;
        }
    }
}
