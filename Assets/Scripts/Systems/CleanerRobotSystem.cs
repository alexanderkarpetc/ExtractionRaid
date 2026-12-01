using Adapters;
using State;
using UnityEngine;

namespace Systems
{
    public static class CleanerRobotSystem
    {
        public static void Tick(CleanerRobotState robot, INavMeshAdapter nav, float dt)
        {
            if (robot == null || robot.Stops.Length == 0 || dt <= 0f) return;
            dt = Mathf.Min(dt, 0.1f);
            if (robot.Remaining > 0f)
            {
                if (robot.Phase == CleanerPhase.Clean)
                    robot.Forward = Quaternion.AngleAxis(90f * Mathf.Min(dt, robot.Remaining), Vector3.up) * robot.Forward;
                robot.Remaining = Mathf.Max(0, robot.Remaining - dt);
                if (robot.Remaining > 0f) return;
            }

            if (robot.Phase == CleanerPhase.Clean)
            {
                NextStop(robot);
                return;
            }
            if (robot.Phase == CleanerPhase.Charge)
            {
                robot.Stop = 0;
                robot.Phase = CleanerPhase.Travel;
            }

            bool returning = robot.Phase == CleanerPhase.Return;
            if (!returning && robot.RouteMode == CleanerRouteMode.Random && !robot.StopSelected)
            {
                // The prefix has already been visited or skipped this cycle.
                int chosen = Random.Range(robot.Stop, robot.Stops.Length);
                (robot.Stops[robot.Stop], robot.Stops[chosen]) = (robot.Stops[chosen], robot.Stops[robot.Stop]);
                robot.StopSelected = true;
            }
            Vector3 target = returning ? robot.Dock : robot.Stops[robot.Stop];
            if (robot.Count == 0)
            {
                if (nav == null || !nav.SamplePosition(target, 0.35f, out var end) ||
                    !nav.SamplePosition(robot.Position, 0.35f, out var start) ||
                    (robot.Count = nav.CalculatePath(start, end, robot.Corners, requireComplete: true)) <= 0 ||
                    Vector3.Distance(robot.Corners[robot.Count - 1], end) > 0.1f)
                {
                    robot.Count = 0;
                    if (!returning) NextStop(robot);
                    robot.Remaining = 1f;
                    return;
                }
                robot.Corner = 0;
            }

            Vector3 corner = robot.Corners[robot.Corner];
            Vector3 direction = Vector3.ProjectOnPlane(corner - robot.Position, Vector3.up);
            if (direction.sqrMagnitude > 0.0001f)
            {
                robot.Forward = Vector3.RotateTowards(robot.Forward, direction.normalized,
                    90f * Mathf.Deg2Rad * dt, 0f);
                if (Vector3.Angle(robot.Forward, direction) > 1f) return;
            }
            robot.Position = Vector3.MoveTowards(robot.Position, corner, 0.7f * dt);
            if (robot.Position != corner || ++robot.Corner < robot.Count) return;

            robot.Count = 0;
            robot.Phase = returning ? CleanerPhase.Charge : CleanerPhase.Clean;
            robot.Remaining = returning ? 8f : 4f;
        }

        static void NextStop(CleanerRobotState robot)
        {
            robot.Stop++;
            robot.StopSelected = false;
            robot.Phase = robot.Stop < robot.Stops.Length ? CleanerPhase.Travel : CleanerPhase.Return;
        }
    }
}
