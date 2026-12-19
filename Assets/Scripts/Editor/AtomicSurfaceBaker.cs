using System.IO;
using UnityEditor;
using UnityEngine;

namespace Editor
{
    // Rebuild after editing the three Amplify graphs. No material instances per cell at runtime.
    internal static class AtomicSurfaceBaker
    {
        const string Output = "Assets/Resources/UI/Atomic/Surfaces/";

        [MenuItem("Raid/UI/Bake Atomic surfaces")]
        public static void Bake()
        {
            Directory.CreateDirectory(Output);
            BakeSurface("Panel", "Graphite", 1180, 880, 26);
            BakeSurface("Panel", "Shadow", 256, 256, 26, 1, 48);
            BakeSurface("Slot", "Empty", 112, 112, 11);
            BakeSurface("Slot", "Filled", 112, 112, 11, 1);
            BakeSurface("Slot", "Selected", 112, 112, 11, 2);
            BakeSurface("Slot", "GoldGlow", 132, 132, 11, 2, 10);
            BakeSurface("Button", "Rest", 166, 52, 14);
            BakeSurface("Button", "Lit", 166, 52, 14, 1);
            BakeSurface("Button", "Halo", 192, 78, 14, 1, 13);
            BakeSurface("Button", "Over", 166, 52, 14, 0, 0, 1);
            BakeSurface("Button", "Down", 166, 52, 14, 0, 0, 0, 1);
            Texture("Falloff", 128, 128, (x,y) =>
                new Color(1,1,1,Mathf.Max(0, Mathf.Exp(-5*(x*x+y*y))-.007f)));
            Texture("Rule", 256, 2, (x,y) => new Color(.88f,.84f,.68f,.3f*(1-Mathf.Pow(x,4))));
            Texture("Meter", 8, 48, (x,y) =>
            {
                float t = Mathf.Clamp01(.55f + y*.26f + .35f*Mathf.Exp(-40*(y-.6f)*(y-.6f)));
                return Color.Lerp(new Color(.25f,.48f,.41f), Color.white, t);
            });
            Texture("Segments", 400, 12, (x,y) =>
                new Color(.03f,.08f,.07f,Mathf.Repeat((x+1)*5,1) < .042f ? .42f : 0));
            BakeItemShadows();
            AssetDatabase.Refresh();
        }

        static void BakeSurface(string graph, string name, int w, int h, int radius,
            float state = 0, int padding = 0, float hover = 0, float press = 0)
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>($"Assets/Shaders/Atomic/UI_{graph}.shader");
            if (!shader || ShaderUtil.ShaderHasError(shader)) throw new System.InvalidOperationException(graph);
            var material = new Material(shader);
            var previous = RenderTexture.active;
            var target = RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
            var output = new Texture2D(w,h,TextureFormat.RGBA32,false,true);
            try
            {
                material.SetVector("_Size",new Vector4(w,h,0,0));
                material.SetFloat("_Radius",radius);
                material.SetFloat("_State",state);
                material.SetFloat("_Padding",padding);
                material.SetFloat("_Hover",hover);
                material.SetFloat("_Press",press);
                Graphics.Blit(Texture2D.whiteTexture,target,material);
                RenderTexture.active = target;
                output.ReadPixels(new Rect(0,0,w,h),0,0);
                Write(name,output);
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(output);
                Object.DestroyImmediate(material);
            }
        }

        static void Texture(string name, int w, int h, System.Func<float,float,Color> draw)
        {
            var tex = new Texture2D(w,h,TextureFormat.RGBA32,false,true);
            for (int y=0;y<h;y++)
                for (int x=0;x<w;x++)
                    tex.SetPixel(x,y,draw((x+.5f)*2/w-1,(y+.5f)*2/h-1));
            Write(name,tex);
            Object.DestroyImmediate(tex);
        }

        static void BakeItemShadows()
        {
            Directory.CreateDirectory(Output + "Shadows");
            foreach (var path in Directory.GetFiles("Assets/Resources/UI/Atomic", "*.png"))
            {
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path.Replace('\\','/'));
                if (!tex || tex.name is "cat" or "realcat" or "atom" or "bolt" or "heart" or "pack"
                    or "journal" or "sort" or "tools" or "active" or "cell" or "filled" or "selected"
                    or "panel" or "energy" or "health") continue;
                BakeSilhouette(tex, tex.name, new Rect(0,0,tex.width,tex.height));
            }
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath("Assets/Resources/UI/IconsAtlas/MedIcon.png"))
                if (obj is Sprite icon) BakeSilhouette(icon.texture,icon.name,icon.rect);
        }

        // The small alpha masks are shared by all instances of each icon.
        static void BakeSilhouette(Texture2D source, string key, Rect crop)
        {
            float scale = 96f / Mathf.Max(crop.width, crop.height);
            int width = Mathf.Max(1, Mathf.RoundToInt(crop.width * scale));
            int height = Mathf.Max(1, Mathf.RoundToInt(crop.height * scale));
            var target = RenderTexture.GetTemporary(width,height,0);
            var prev = RenderTexture.active;
            var mask = new Texture2D(width,height,TextureFormat.RGBA32,false);
            try
            {
                var dimensions = new Vector2(source.width,source.height);
                Graphics.Blit(source,target,crop.size / dimensions,crop.position / dimensions);
                RenderTexture.active = target;
                mask.ReadPixels(new Rect(0,0,width,height),0,0);
                var pixels = mask.GetPixels32();
                var tmp = new Color32[pixels.Length];
                for (int pass=0; pass<6; pass++)
                {
                    bool horizontal = pass%2 == 0;
                    for (int i=0; i<pixels.Length; i++)
                    {
                        int axis = horizontal ? i%width : i/width;
                        int sum = 0;
                        for (int k=-4;k<=4;k++)
                            if (axis+k>=0 && axis+k<(horizontal ? width : height))
                                sum += pixels[i+(horizontal ? k : k*width)].a;
                        tmp[i] = new Color32(3,6,5,(byte)(sum/9));
                    }
                    (tmp,pixels) = (pixels,tmp);
                }
                mask.SetPixels32(pixels);
                mask.Apply();
                Write("Shadows/"+key,mask);
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(mask);
            }
        }

        static void Write(string name, Texture2D texture)
        {
            string path = Output + name + ".png";
            File.WriteAllBytes(path, texture.EncodeToPNG());
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }
    }
}
