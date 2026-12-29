using System.Collections.Generic;
using UnityEngine;
using View;
using static UnityEngine.Vector3;

namespace LevelDesign
{
    // All distances are local metres. Positive along a wall is up x normal.
    public sealed partial class BuildingGeometry
    {
        public readonly struct Strip
        {
            public readonly Vector3 origin, axis, normal;
            public readonly float half;
            public Strip(Vector2 start, Vector2 finish)
            {
                var a = XZ(start);
                var b = XZ(finish);
                origin = (a+b)/2;
                axis = (b-a).normalized;
                normal = Cross(axis,up);
                half = Distance(a,b)/2;
            }
            public Strip(BuildingPlan p, int i)
            {
                var w = p.walls[i];
                if (p.freeform)
                {
                    this = new Strip(w.start,w.finish);
                    return;
                }
                float x = (p.width - p.thickness) / 2, z = (p.depth - p.thickness) / 2;
                normal = i switch
                {
                    0 => forward, 1 => right, 2 => back, 3 => left,
                    _ => w.alongZ ? right : forward
                };
                axis = Cross(up, normal);
                origin = normal * (i < 4 ? (i % 2 == 0 ? z : x) : w.offset);
                half = (normal.z != 0 ? p.width : p.depth) / 2 - (i == 0 || i == 2 ? 0 : p.thickness);
            }
        }

        readonly List<Vector3> vertices = new();
        readonly List<Vector2> uv = new();
        readonly BuildingPaintAtlas paintAtlas = new();
        readonly List<List<int>> triangles = new();
        public readonly List<Material> materials = new();
        public readonly List<Bounds> boxes = new();
        readonly BuildingPlan plan;
        Strip s;
        Material front, rear, top, trim;
        float T => plan.thickness / 2;

        public BuildingGeometry(BuildingPlan plan) => this.plan = plan;

        public static string Validate(BuildingPlan p)
        {
            if (!(p.thickness >= .05f && p.height >= 1 && p.tile >= .05f &&
                  (p.freeform || Mathf.Min(p.width, p.depth) > 2 * p.thickness + .1f)))
                return "Проверьте габариты, толщину и масштаб UV.";
            for (int i = 0; i < p.walls.Count; i++)
            {
                var s = new Strip(p, i);
                var w = p.walls[i];
                if (p.freeform && !(s.half >= .05f && float.IsFinite(s.half)))
                    return "Длина стены должна быть не меньше 10 см.";
                if (!p.freeform && i >= 4 && Mathf.Abs(w.offset) + 1.5f * p.thickness >= (w.alongZ ? p.width : p.depth) / 2)
                    return $"Стена {i + 1} выходит за периметр.";
                float margin = !p.freeform && (i == 0 || i == 2) ? p.thickness : 0;
                float half = s.half;
                if (p.freeform && w.Curved)
                {
                    var curve = new Curve(w);
                    if (!(curve.radius > p.thickness*.55f && float.IsFinite(curve.length)))
                        return $"Стена {i+1}. Увеличьте радиус или уменьшите толщину.";
                    if (!curve.Fits(w,p.thickness))
                        return $"Стена {i+1}. Для рамы оставьте больше места между проёмами и до края дуги.";
                    half = curve.length/2;
                }
                float end = -half + margin;
                var openings = new List<BuildingPlan.Opening>(w.openings);
                openings.Sort((a,b) => a.center.CompareTo(b.center));
                foreach (var o in openings)
                {
                    if (!(o.width >= .1f && o.height >= .1f && o.sill >= 0 && o.sill + o.height <= p.height &&
                          o.center - o.width/2 >= end + .02f && o.center + o.width/2 <= half - margin - .02f))
                        return $"Стена {i + 1}. Проверьте размер и положение проёмов. Оставьте 2 см до края или соседнего проёма.";
                    end = o.center + o.width/2;
                }
                if (p.freeform) continue;
                for (int j = 4; j < p.walls.Count; j++)
                {
                    if (i == j) continue;
                    var other = new Strip(p, j);
                    if (Dot(s.axis, other.axis) != 0)
                    {
                        if (i >= 4 && Mathf.Abs(w.offset - p.walls[j].offset) <= p.thickness)
                            return "Параллельные перегородки пересекаются.";
                        continue;
                    }
                    float pos = Dot(other.origin, s.axis);
                    foreach (var o in openings)
                        if (Mathf.Abs(o.center - pos) < (o.width + p.thickness)/2)
                            return $"Стена {i + 1}. Проём упирается в перегородку {j + 1}.";
                }
            }
            if (p.freeform)
            {
                var parts = Parts(p);
                for (int i = 0; i < parts.Count; i++)
                {
                    var conflict = CheckSegment(p,parts,i);
                    if (conflict != null) return conflict;
                }
            }
            return BuildingRoof.Validate(p);
        }

        public Mesh Build(Material fallback, Mesh buffer = null)
        {
            vertices.Clear();
            uv.Clear();
            paintAtlas.Clear();
            materials.Clear();
            triangles.Clear();
            boxes.Clear();
            footprints.Clear();
            var parts = Parts(plan);
            for (int i = 0; i < parts.Count; i++)
            {
                var part = parts[i];
                s = part.strip;
                var w = plan.walls[part.owner];
                rear = w.back ? w.back : plan.inside ? plan.inside : fallback;
                front = w.front ? w.front : (plan.freeform ? w.partition : i >= 4) ? (plan.inside ? plan.inside : fallback) :
                    plan.outside ? plan.outside : fallback;
                top = plan.cap ? plan.cap : rear;
                trim = plan.reveal ? plan.reveal : top;

                // X strips own the corners and crossings. Cut Z strips back
                // so that the horizontal surfaces never overlap.
                var cuts = new List<BuildingPlan.Opening>(part.openings);
                if (!plan.freeform && i >= 4 && w.alongZ)
                    for (int j = 4; j < plan.walls.Count; j++)
                        if (!plan.walls[j].alongZ)
                            cuts.Add(new BuildingPlan.Opening { center = -plan.walls[j].offset, width = plan.thickness, height = plan.height });
                cuts.Sort((a,b) => a.center.CompareTo(b.center));
                if (plan.freeform) PrepareSegment(parts,i);
                float start = -s.half;
                foreach (var o in cuts)
                {
                    float a = o.center - o.width/2, b = o.center + o.width/2, high = o.sill + o.height;
                    Solid(start, a, 0, plan.height);
                    Solid(a, b, 0, o.sill);
                    Solid(a, b, high, plan.height);
                    if (part.openings.Contains(o))
                    {
                        End(a, o.sill, high, true, trim);
                        End(b, o.sill, high, false, trim);
                    }
                    start = b;
                }
                Solid(start, s.half, 0, plan.height);
                if (plan.freeform)
                {
                    if (!joinedStart) End(-s.half, 0, plan.height, false, front);
                    if (!joinedFinish) End(s.half, 0, plan.height, true, front);
                    footprints.Add(footprint);
                }
                else if (i == 0 || i == 2)
                {
                    End(-s.half, 0, plan.height, false, front);
                    End(s.half, 0, plan.height, true, front);
                }
            }
            var mesh = buffer ? buffer : new Mesh { name = "Building walls" };
            mesh.Clear();
            if (vertices.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.subMeshCount = materials.Count;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            paintAtlas.Write(mesh,uv);
            for (int i = 0; i < materials.Count; i++) mesh.SetTriangles(triangles[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            return mesh;
        }

        Vector3 Point(float x, float y, float z) => s.origin + s.axis*x + up*y + s.normal*z;

        void Solid(float a, float b, float low, float high)
        {
            if (high <= low || b <= a) return;
            if (plan.freeform)
            {
                SegmentSolid(a,b,low,high);
                return;
            }
            var bounds = new Bounds(Point(a, low, -T), zero);
            bounds.Encapsulate(Point(b, high, T));
            boxes.Add(bounds);
            var dx = s.axis * (b-a);
            var dy = up * (high-low);
            var dz = s.normal * plan.thickness;
            Quad(Point(a, low, T), dx, dy, front);
            Quad(Point(b, low, -T), -dx, dy, rear);
            Quad(Point(a, high, T), dx, -dz, high == plan.height ? top : trim, true);
            Quad(Point(a, low, -T), dx, dz, trim, true);
        }

        void End(float x, float low, float high, bool positive, Material material)
        {
            float z = positive ? T : -T;
            Quad(Point(x, low, z), -2*z*s.normal, up*(high-low), material);
        }

        List<int> Slot(Material material)
        {
            int slot = materials.IndexOf(material);
            if (slot < 0)
            {
                slot = materials.Count;
                materials.Add(material);
                triangles.Add(new List<int>());
            }
            return triangles[slot];
        }

        void Quad(Vector3 a, Vector3 u, Vector3 v, Material material, bool horizontal = false, float? startU = null)
        {
            int n = vertices.Count;
            var tangent = u.normalized;
            void Vertex(Vector3 point)
            {
                vertices.Add(point);
                float x = startU.HasValue ? startU.Value+Dot(point-a,tangent) : Dot(point,tangent);
                uv.Add((horizontal ? new Vector2(point.x, point.z) : new Vector2(x, point.y)) / plan.tile);
            }
            Vertex(a);
            Vertex(a+u);
            Vertex(a+u+v);
            Vertex(a+v);
            paintAtlas.Add(uv,n);
            Slot(material).AddRange(new[] { n,n+1,n+2, n,n+2,n+3 });
        }
    }
}
