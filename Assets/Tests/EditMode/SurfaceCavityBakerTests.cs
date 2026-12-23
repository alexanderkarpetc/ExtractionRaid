using System;
using NUnit.Framework;
using SurfaceCavity.EditorTools;
using UnityEngine;

namespace Tests.EditMode
{
    public class SurfaceCavityBakerTests
    {
        [Test]
        public void Bake_PreservesThinBranchAndDistances()
        {
            const int size = 32;
            var pixels = new Color32[size * size];
            for (int y = 8; y <= 12; y++)
            for (int x = 8; x <= 12; x++)
                pixels[y * size + x] = Color.white;
            for (int x = 13; x <= 23; x++)
                pixels[10 * size + x] = Color.white;

            Texture2D sdf = SurfaceCavityBaker.Bake(pixels, size);
            try
            {
                float Distance(int x, int y) => (sdf.GetPixel(x, y).r * 255 - 128) * size / 480;
                Assert.That(Distance(10, 10), Is.EqualTo(2.5f).Within(0.01f));
                Assert.That(Distance(20, 10), Is.EqualTo(0.5f).Within(0.01f));
                Assert.That(Distance(20, 11), Is.EqualTo(-0.5f).Within(0.01f));
                Assert.That(Distance(10, 20), Is.LessThan(0));
            }
            finally { UnityEngine.Object.DestroyImmediate(sdf); }
        }

        [TestCase(-1)]
        [TestCase(0)]
        [TestCase(15)]
        public void Bake_RejectsEmptyOrClippedMask(int index)
        {
            var pixels = new Color32[16];
            if (index >= 0) pixels[index] = Color.white;
            Assert.Throws<ArgumentException>(() => SurfaceCavityBaker.Bake(pixels, 4));
        }
    }
}
