using NUnit.Framework;
using State;
using Systems;
using Tests.EditMode.Fakes;
using UnityEngine;

namespace Tests.EditMode
{
    public class CleanerRobotSystemTests
    {
        [Test]
        public void RandomRouteVisitsEachStopOnceBetweenCharges()
        {
            var previousRandom = Random.state;
            try
            {
                Random.InitState(42);
                var stops = new[] { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };
                var robot = new CleanerRobotState { Forward = Vector3.forward, Stops = (Vector3[])stops.Clone(),
                    RouteMode = CleanerRouteMode.Random };
                var nav = new FakeNavMeshAdapter();
                var visited = new System.Collections.Generic.List<Vector3>();
                bool reordered = false;
                int charges = 0;
                for (int tick = 0; tick < 3000 && charges < 2; tick++)
                {
                    var previous = robot.Phase;
                    CleanerRobotSystem.Tick(robot, nav, 0.1f);
                    if (previous == robot.Phase) continue;
                    if (robot.Phase == CleanerPhase.Clean) visited.Add(robot.Position);
                    if (robot.Phase != CleanerPhase.Charge) continue;
                    CollectionAssert.AreEquivalent(stops, visited);
                    reordered |= !System.Linq.Enumerable.SequenceEqual(stops, visited);
                    visited.Clear();
                    charges++;
                }
                Assert.AreEqual(2, charges);
                Assert.IsTrue(reordered);
            }
            finally { Random.state = previousRandom; }
        }

        [Test]
        public void OffsetChildTurnsAroundItsOwnDock()
        {
            var holder = new GameObject("Cleaner holder");
            try
            {
                var body = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
                body.SetParent(holder.transform);
                body.localPosition = new Vector3(6.51f, 0.29f, 0.51f);
                var dock = body.position;
                var view = holder.AddComponent<View.CleanerRobotView>();
                var state = view.Bind(new FakeNavMeshAdapter());
                Assert.AreEqual(dock, state.Dock);
                var rotation = body.rotation;
                state.Forward = Quaternion.AngleAxis(90f, Vector3.up) * state.Forward;
                view.SyncPose();
                Assert.AreEqual(dock, body.position);
                Assert.That(Quaternion.Angle(rotation, body.rotation), Is.EqualTo(90f).Within(0.01f));
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }
        }

        [Test]
        public void TurnsBeforeDriving()
        {
            var robot = new CleanerRobotState { Stops = new[] { Vector3.right }, Forward = Vector3.forward };
            var nav = new FakeNavMeshAdapter();
            CleanerRobotSystem.Tick(robot, nav, 0.1f);
            CleanerRobotSystem.Tick(robot, nav, 0.1f);
            Assert.AreEqual(Vector3.zero, robot.Position);
            Assert.That(Vector3.Angle(Vector3.forward, robot.Forward), Is.EqualTo(9f).Within(0.01f));
        }

        [Test]
        public void SkipsUnreachableStopWithoutLeavingDock()
        {
            var robot = new CleanerRobotState { Stops = new[] { Vector3.right }, Forward = Vector3.forward };
            CleanerRobotSystem.Tick(robot, new FakeNavMeshAdapter { Traversable = false }, 0.1f);
            Assert.AreEqual(Vector3.zero, robot.Position);
            Assert.AreEqual(CleanerPhase.Return, robot.Phase);
        }

        [Test]
        public void CleansAtStopThenChargesAtDockAndStartsAgain()
        {
            var robot = new CleanerRobotState { Stops = new[] { Vector3.right }, Forward = Vector3.forward };
            var nav = new FakeNavMeshAdapter();
            foreach (var phase in new[] { CleanerPhase.Clean, CleanerPhase.Return, CleanerPhase.Charge, CleanerPhase.Travel })
            {
                for (int i = 0; i < 200 && robot.Phase != phase; i++)
                    CleanerRobotSystem.Tick(robot, nav, 0.1f);
                Assert.AreEqual(phase, robot.Phase);
                if (phase == CleanerPhase.Clean) Assert.AreEqual(Vector3.right, robot.Position);
                if (phase == CleanerPhase.Charge) Assert.AreEqual(robot.Dock, robot.Position);
            }
        }
    }
}
