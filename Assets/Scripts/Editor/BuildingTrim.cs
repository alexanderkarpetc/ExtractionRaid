using System.Collections.Generic;
using UnityEngine;
using View;
using Band = View.BuildingPlan.Band;
using Opening = View.BuildingPlan.Opening;

namespace LevelDesign
{
    // Every profile runs along U. The eight bands are numbered from the top of the image.
    public sealed class BuildingTrim
    {
        sealed class Surface
        {
            readonly List<Vector3> points = new();
            readonly List<Vector2> uv = new();
            readonly List<Vector2> lightUV = new();
            readonly BuildingPaintAtlas charts = new();
            public readonly List<int> sheets = new();
            readonly List<List<int>> groups = new();
            List<int> indices;

            public void Select(int sheet)
            {
                int slot = sheets.IndexOf(sheet);
                if (slot < 0)
                {
                    slot = sheets.Count;
                    sheets.Add(sheet);
                    groups.Add(new List<int>());
                }
                indices = groups[slot];
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float length, float low, float high, float u = 0)
            {
                int n = points.Count;
                points.Add(a); points.Add(b); points.Add(c); points.Add(d);
                float width = Vector3.Distance(a,d), height = Vector3.Distance(a,b);
                lightUV.Add(Vector2.zero); lightUV.Add(new Vector2(0,height));
                lightUV.Add(new Vector2(width,height)); lightUV.Add(new Vector2(width,0));
                charts.Add(lightUV,n);
                uv.Add(new(u,low)); uv.Add(new(u,high)); uv.Add(new(u+length,high)); uv.Add(new(u+length,low));
                indices.Add(n); indices.Add(n+1); indices.Add(n+2);
                indices.Add(n); indices.Add(n+2); indices.Add(n+3);
            }

            public void Cap(Vector3[] ring, Vector3 offset, bool reverse, Vector2[] coords)
            {
                int n = points.Count;
                var x = (ring[1]-ring[0]).normalized;
                var y = (ring[3]-ring[2]).normalized;
                for (int i = 0; i < 8; i++)
                {
                    var delta = ring[i]-ring[0];
                    lightUV.Add(new Vector2(Vector3.Dot(delta,x),Vector3.Dot(delta,y)));
                    points.Add(ring[i]+offset);
                    uv.Add(coords[i]);
                    if (i < 2) continue;
                    indices.Add(n);
                    indices.Add(n+i-(reverse ? 0 : 1));
                    indices.Add(n+i-(reverse ? 1 : 0));
                }
                charts.Add(lightUV,n);
            }

            public Mesh Build(string name, Mesh buffer)
            {
                if (points.Count == 0) return null;
                var mesh = buffer ? buffer : new Mesh { name = name };
                mesh.Clear();
                if (points.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(points);
                mesh.SetUVs(0,uv);
                charts.Write(mesh,lightUV,false);
                mesh.subMeshCount = groups.Count;
                for (int i = 0; i < groups.Count; i++) mesh.SetTriangles(groups[i],i);
                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
                return mesh;
            }
        }

        readonly Surface profiles = new(), panes = new();
        readonly Vector3[] ring = new Vector3[8];
        readonly Vector2[] capUV = new Vector2[8];
        readonly BuildingPlan plan;
        BuildingGeometry.Strip strip;
        Vector3 origin;
        float openingPhase;
        int railIndex;

        public BuildingTrim(BuildingPlan plan)
        {
            this.plan = plan;
            if (!plan.trimEnabled) return;
            panes.Select(0);
            foreach (var part in BuildingGeometry.Parts(plan))
            {
                int i = part.owner;
                strip = part.strip;
                var openings = part.openings;
                for (int j = 0; j < openings.Count; j++)
                {
                    var o = openings[j];
                    if (o.trimMode == BuildingPlan.TrimMode.None) continue;
                    // Stable on rebuild and while dragging. Do not consume Unity's random state.
                    openingPhase = i*.75487767f + (part.openingIndex+j)*.56984029f;
                    railIndex = 0;
                    float room = strip.half-Mathf.Abs(o.center)-o.width/2;
                    if (!plan.freeform && (i == 0 || i == 2)) room -= plan.thickness;
                    foreach (var other in openings)
                        if (other != o)
                            room = Mathf.Min(room,(Mathf.Abs(o.center-other.center)-(o.width+other.width)/2)*.5f);
                    Frame(o,Mathf.Max(0,room-.002f));
                }
            }
        }

        public IReadOnlyList<int> Sheets => profiles.sheets;
        public Mesh Profiles(Mesh buffer = null) => profiles.Build("Opening trim",buffer);
        public Mesh Glass(Mesh buffer = null) => panes.Build("Window glass",buffer);

        Vector3 Point(float x, float y, float z) => origin+strip.axis*x+Vector3.up*y+strip.normal*z;

        // Show the full repeat in the picker, including the same gutters as the mesh.
        public static Rect BandPreview(Band band) => new(0,(7-(int)band%8+.06f)/8,1,.88f/8);

        // Square atlas. Both axes use UV units per metre. Fit wide faces inside
        // the safe band, reducing both densities together when the lock is on.
        public static Rect ProfileUV(BuildingPlan p, Band band, float length, float across, float phase = 0)
        {
            var bounds = BandPreview(band);
            float safeHeight = bounds.height;
            float repeat = Mathf.Max(.1f,p.trimRepeat);
            float u = Mathf.Max(.01f,p.trimScaleU)/repeat;
            float v = p.trimKeepAspect ? u : Mathf.Max(.01f,p.trimScaleV)/repeat;
            if (p.trimKeepAspect && across*u > safeHeight) u = safeHeight/across;
            float span = Mathf.Min(safeHeight,across*v);
            float shift = Mathf.Clamp01(.5f+.5f*p.trimOffsetV)*(safeHeight-span);
            return new Rect(p.trimOffsetU+phase,bounds.y+shift,length*u,span);
        }

        // Extrude an octagon with small bevels so the top edges catch light in the raid camera.
        void Rail(bool vertical, float from, float to, float center, float z, float width, float depth, Band band)
        {
            if (to-from < .0001f || width < .0001f || depth < .0001f) return;
            profiles.Select((int)band/8);
            var start = vertical ? Point(center,from,z) : Point(from,center,z);
            var run = (vertical ? Vector3.up : strip.axis)*(to-from);
            var side = vertical ? -strip.axis : Vector3.up;
            float a = width/2, b = depth/2;
            float bevel = Mathf.Min(.005f,.35f*Mathf.Min(a,b));
            Vector3 Corner(float u, float v) => start+side*u+strip.normal*v;
            ring[0] = Corner(-a+bevel,-b);
            ring[1] = Corner(a-bevel,-b);
            ring[2] = Corner(a,-b+bevel);
            ring[3] = Corner(a,b-bevel);
            ring[4] = Corner(a-bevel,b);
            ring[5] = Corner(-a+bevel,b);
            ring[6] = Corner(-a,b-bevel);
            ring[7] = Corner(-a,-b+bevel);
            float phase = plan.trimRandomU ? Mathf.Repeat(openingPhase+(++railIndex)*.61803399f,1) : 0;
            for (int i = 0; i < 8; i++)
            {
                var x = ring[i];
                var y = ring[(i+1)%8];
                var rect = ProfileUV(plan,band,to-from,Vector3.Distance(x,y),phase);
                profiles.Quad(x,y,y+run,x+run,rect.width,rect.yMin,rect.yMax,rect.x);
            }
            // Project the actual bevelled end section instead of mapping it to a circle.
            var cap = ProfileUV(plan,band,Mathf.Max(width,depth),Mathf.Min(width,depth),phase);
            for (int i = 0; i < ring.Length; i++)
            {
                var local = ring[i]-start;
                float horizontal = Vector3.Dot(local,side)/width;
                float verticalUV = Vector3.Dot(local,strip.normal)/depth;
                var point = width >= depth ? new Vector2(horizontal,verticalUV) : new Vector2(verticalUV,-horizontal);
                capUV[i] = cap.center + Vector2.Scale(point,cap.size);
            }
            profiles.Cap(ring,Vector3.zero,true,capUV);
            profiles.Cap(ring,run,false,capUV);
        }

        public static float Width(Opening o, BuildingPlan.TrimStyle style) =>
            Mathf.Min(Mathf.Max(.01f,style.frameWidth),.24f*Mathf.Min(o.width,o.height));

        void Frame(Opening o, float room)
        {
            var style = o.trimMode == BuildingPlan.TrimMode.Custom ? o.custom : plan.trimStyle;
            bool window = o.IsWindow;
            var band = window ? style.window : style.door;
            origin = strip.origin + strip.axis*o.center + Vector3.up*o.sill;
            float half = o.width/2, h = o.height, t = plan.thickness;
            float f = Width(o,style);
            float x = half-f, bottom = window ? f : 0, top = h-f;
            float depth = window ? Mathf.Min(t*.85f,.105f) : t+.008f;
            Rail(false,-half,half,h-f/2,0,f,depth,band);
            if (window) Rail(false,-half,half,f/2,0,f,depth,band);
            for (int sign = -1; sign <= 1; sign+=2)
            {
                Rail(true,bottom,top,sign*(half-f/2),0,f,depth,band);
                if (!(sign > 0 ? style.front : style.back)) continue;
                float overlap = f*.35f;
                float casing = Mathf.Min(room+overlap,style.casingWidth);
                float header = Mathf.Min(casing,plan.height-o.sill-h+overlap);
                float outer = half-overlap+casing;
                float z = sign*(t/2+.014f);
                Rail(false,-outer,outer,h-overlap+header/2,z,header,.029f,style.casing);
                float baseY = 0;
                if (window && style.sill) baseY = .006f;
                else if (window)
                {
                    float lower = Mathf.Min(casing,o.sill+overlap);
                    Rail(false,-outer,outer,overlap-lower/2,z,lower,.029f,style.casing);
                    baseY = overlap;
                }
                for (int edge = -1; edge <= 1; edge+=2)
                    Rail(true,baseY,h-overlap,edge*(outer-casing/2),z,casing,.029f,style.casing);
            }
            if (style.seal)
            {
                float bead = Mathf.Min(.012f,f*.22f);
                float z = window ? depth*.22f : 0;
                float sealDepth = window ? depth*.35f : .026f;
                Rail(false,-x,x,top-bead/2,z,bead,sealDepth,Band.Rubber);
                if (window) Rail(false,-x,x,bottom+bead/2,z,bead,sealDepth,Band.Rubber);
                for (int side = -1; side <= 1; side+=2)
                    Rail(true,bottom+(window ? bead : 0),top-bead,side*(x-bead/2),z,bead,sealDepth,Band.Rubber);
            }
            if (!window) return;
            if (style.sill)
            {
                float ext = Mathf.Min(room,style.casingWidth+.025f);
                float projection = Mathf.Max(.01f,style.sillProjection);
                float height = Mathf.Min(.045f,o.sill+.006f);
                Rail(false,-half-ext,half+ext,.006f-height/2,0,height,t+2*projection,style.stool);
            }
            int columns = Mathf.Clamp(style.columns,1,6), rows = Mathf.Clamp(style.rows,1,4);
            float dx = 2*x/columns, dy = (top-bottom)/rows;
            float bar = Mathf.Min(f*.65f,.35f*Mathf.Min(dx,dy));
            for (int col = 0; col < columns; col++)
            {
                float left = -x+dx*col;
                if (col > 0) Rail(true,bottom,top,left,0,bar,depth*.82f,band);
                for (int row = 1; row < rows; row++)
                    Rail(false,left+(col == 0 ? 0 : bar/2),left+dx-(col == columns-1 ? 0 : bar/2),
                        bottom+dy*row,0,bar,depth*.82f,band);
            }
            if (style.glass)
                panes.Quad(Point(-x,top,0),Point(-x,bottom,0),Point(x,bottom,0),Point(x,top,0),1,1,0);
        }
    }
}
