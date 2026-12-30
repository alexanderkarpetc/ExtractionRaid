using System.Collections.Generic;
using UnityEngine;

namespace LevelDesign
{
    // One island per flat wall face. All coplanar slab triangles on the same
    // side share an island so strokes remain continuous across the entire floor.
    internal sealed class BuildingPaintAtlas
    {
        struct Island
        {
            public int first, end, stride;
            public Vector2 min, size;
        }

        readonly List<Island> islands = new();

        public void Clear() => islands.Clear();

        public void Add(List<Vector2> uv, int first, int stride = 1)
        {
            if (first >= uv.Count) return;
            var min = uv[first];
            var max = min;
            for (int i = first + stride; i < uv.Count; i += stride)
            {
                min = Vector2.Min(min,uv[i]);
                max = Vector2.Max(max,uv[i]);
            }
            islands.Add(new Island { first = first, end = uv.Count, stride = stride, min = min, size = max-min });
        }

        public void Write(Mesh mesh, List<Vector2> uv, bool paint = true)
        {
            if (islands.Count == 0) return;
            islands.Sort((a,b) =>
            {
                int byHeight = b.size.y.CompareTo(a.size.y);
                return byHeight != 0 ? byHeight : a.first.CompareTo(b.first);
            });
            float area = 0, longest = 0;
            foreach (var face in islands)
            {
                area += face.size.x*face.size.y;
                longest = Mathf.Max(longest,face.size.x,face.size.y);
            }
            float width = Mathf.Max(longest,Mathf.Sqrt(area));
            // Keep the original paint layout byte-for-byte. Lightmaps need independent
            // gutters and uniform texel density along both axes.
            if (paint) mesh.SetUVs(4,Pack(uv,width,width/512f,true));
            var packed = Pack(uv,width,width/128f,false);
            mesh.SetUVs(1,System.Array.ConvertAll(packed,p => (Vector2)p));
        }

        Vector3[] Pack(List<Vector2> uv,float width,float pad,bool paint)
        {
            width += 2*pad;
            float x = 0, y = 0, row = 0;
            var result = new Vector3[uv.Count];
            foreach (var face in islands)
            {
                float span = face.size.x+2*pad;
                if (x > 0 && x+span > width)
                {
                    y += row;
                    row = x = 0;
                }
                var offset = new Vector2(x+pad,y+pad)-face.min;
                for (int i = face.first; i < face.end; i += face.stride)
                    result[i] = uv[i]+offset;
                row = Mathf.Max(row,face.size.y+2*pad);
                x += span;
            }
            float height = y+row;
            if (!paint) width = height = Mathf.Max(width,height);
            for (int i = 0; i < result.Length; i++)
                result[i] = new Vector3(result[i].x/width,result[i].y/height,-1);
            return result;
        }
    }
}
