using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace SurfaceCavity.EditorTools
{
    public static class SurfaceCavityBaker
    {
        [MenuItem("Raid/Surface Cavity/Bake Shape from PNG")]
        static void BakeShape()
        {
            string path = EditorUtility.OpenFilePanel("White = opening, black = ground", "", "png");
            if (string.IsNullOrEmpty(path)) return;

            var input = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            try
            {
                if (!input.LoadImage(File.ReadAllBytes(path)) || input.width != input.height)
                    throw new ArgumentException("Choose a square black and white PNG.");
                var shape = Bake(input.GetPixels32(), input.width);
                string dest = EditorUtility.SaveFilePanelInProject("Save cavity shape",
                    Path.GetFileNameWithoutExtension(path) + "_SDF", "asset", "Save the linear shape texture.");
                if (string.IsNullOrEmpty(dest))
                {
                    UnityEngine.Object.DestroyImmediate(shape);
                    return;
                }

                AssetDatabase.CreateAsset(shape, AssetDatabase.GenerateUniqueAssetPath(dest));
                Selection.activeObject = shape;
            }
            catch (ArgumentException ex)
            {
                EditorUtility.DisplayDialog("Surface Cavity", ex.Message, "OK");
            }
            finally { UnityEngine.Object.DestroyImmediate(input); }
        }

        public static Texture2D Bake(Color32[] pixels, int size)
        {
            if (size < 4 || size > 2048 || pixels.Length != size * size)
                throw new ArgumentException("Use a square mask, 4 to 2048 pixels per side.");

            bool Inside(int i) => pixels[i].r >= 128 && pixels[i].a >= 128;
            var distance = new float[pixels.Length];
            bool found = false;
            for (int i = 0; i < pixels.Length; ++i)
            {
                bool border = i < size || i >= pixels.Length - size || i % size == 0 || i % size == size - 1;
                if (Inside(i))
                {
                    if (border) throw new ArgumentException("Leave a black margin around the opening.");
                    found = true;
                }
                distance[i] = size;
            }
            if (!found) throw new ArgumentException("Mask has no white opening.");

            // Two chamfer sweeps. The contour runs halfway between unlike pixels.
            void Relax(int i, int j, float cost)
            {
                float d = Inside(i) == Inside(j) ? distance[j] + cost : cost * 0.5f;
                distance[i] = Mathf.Min(distance[i], d);
            }

            for (int step = 1; step >= -1; step -= 2)
            {
                for (int i = step > 0 ? 0 : pixels.Length - 1; i >= 0 && i < pixels.Length; i += step)
                {
                    int x = i % size;
                    if (x - step >= 0 && x - step < size) Relax(i, i - step, 1);
                    int j = i - step * size;
                    if (j < 0 || j >= pixels.Length) continue;
                    Relax(i, j, 1);
                    if (x > 0) Relax(i, j - 1, 1.414214f);
                    if (x < size - 1) Relax(i, j + 1, 1.414214f);
                }
            }

            // Same normalization as GroundPit_A. R16 retains narrow branches.
            var data = new ushort[pixels.Length];
            for (int i = 0; i < pixels.Length; ++i)
            {
                float signed = (Inside(i) ? 1 : -1) * distance[i] / size;
                data[i] = (ushort)Mathf.RoundToInt(65535 * Mathf.Clamp01((128 + 480 * signed) / 255));
            }
            var result = new Texture2D(size, size, TextureFormat.R16, false, true)
            {
                filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
            };
            result.SetPixelData(data, 0);
            result.Apply(false, false);
            return result;
        }
    }
}
