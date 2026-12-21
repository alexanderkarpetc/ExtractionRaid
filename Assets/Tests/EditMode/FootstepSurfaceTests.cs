using NUnit.Framework;
using UnityEngine;
using View.Audio;

namespace Tests.EditMode
{
    public class FootstepSurfaceTests
    {
        [TestCase("SandyGravel_TerrainLayer", FootstepSurface.Gravel)]
        [TestCase("AerialGrass_TerrainLayer", FootstepSurface.Grass)]
        [TestCase("Grass04", FootstepSurface.Grass)]
        [TestCase("T_Asphalt12", FootstepSurface.Concrete)]
        [TestCase("RoadMain(Clone)", FootstepSurface.Concrete)]
        [TestCase("Wood_Floor", FootstepSurface.Wood)]
        [TestCase("Steel_Grate", FootstepSurface.Metal)]
        [TestCase("Sand", FootstepSurface.Dirt)]
        [TestCase("Unknown", FootstepSurface.Dirt)]
        [TestCase(null, FootstepSurface.Dirt)]
        public void MapsSurfaceNames(string name, FootstepSurface expected)
        {
            Assert.AreEqual(expected, FootstepSurfaceProbe.Classify(name));
        }

        [TestCase(1f, 1f, true)]
        [TestCase(2f, 2f, true)]
        [TestCase(3f, 3f, false)]
        [TestCase(-1f, 0f, false)]
        public void FollowsFloorOutlineInsteadOfBoundingBox(float x, float z, bool expected)
        {
            var vertices = new[] { Vector3.zero, Vector3.right * 4, Vector3.forward * 4 };
            var point = new Vector3(x, 0.1f, z);
            Assert.AreEqual(expected, FootstepSurfaceProbe.ContainsXZ(point, vertices, new[] { 0, 1, 2 }));
            Assert.AreEqual(expected, FootstepSurfaceProbe.ContainsXZ(point, vertices, new[] { 2, 1, 0 }));
        }

        [TestCase(0f, 0f, 0f, true)]
        [TestCase(2f, 1.1f, 2f, true)] // Shared diagonal.
        [TestCase(3f, 1.5f, 3f, true)]
        [TestCase(4f, 2f, 1f, true)]
        [TestCase(4.01f, 2f, 1f, false)] // Shoulder.
        [TestCase(3f, 0f, 3f, false)] // Below the deck.
        [TestCase(1f, 2f, 1f, false)]
        public void ChecksHeightAtTheStepOnSlopedRoad(float x, float y, float z, bool expected)
        {
            var vertices = new[] { Vector3.zero, new Vector3(4, 2, 0),
                new Vector3(0, 0, 4), new Vector3(4, 2, 4) };
            var indices = new[] { 0, 1, 2, 2, 1, 3 };
            Assert.AreEqual(expected, FootstepSurfaceProbe.ContainsXZ(new Vector3(x, y, z), vertices, indices));
        }

        [Test]
        public void RoundedMidpointOnDiagonalRoadEdgeStaysPaved()
        {
            var a = new Vector3(-128.118011f, .02f, 65.2203751f);
            var b = new Vector3(-127.687462f, .02f, 65.44376f);
            var c = new Vector3(-126.623283f, .02f, 62.33451f);
            Assert.IsTrue(FootstepSurfaceProbe.ContainsXZ((a + b) / 2, new[] { a, b, c }, new[] { 0, 1, 2 }));
        }

        [Test]
        public void CombinesGrassLayersAndChangesAtRoadBoundary()
        {
            var layers = new[] { FootstepSurface.Grass, FootstepSurface.Concrete, FootstepSurface.Grass };
            var grass = new float[,,] { { { .3f, .4f, .3f } } };
            var road = new float[,,] { { { .1f, .6f, .3f } } };
            Assert.AreEqual(FootstepSurface.Grass, FootstepSurfaceProbe.Dominant(layers, grass));
            Assert.AreEqual(FootstepSurface.Concrete, FootstepSurfaceProbe.Dominant(layers, road));
            Assert.AreEqual(FootstepSurface.Grass, FootstepSurfaceProbe.Dominant(layers, grass));
        }
    }
}
