using UnityEngine;

namespace State
{
    public enum CleanerPhase { Travel, Clean, Return, Charge }
    public enum CleanerRouteMode { Sequential, Random }

    public class CleanerRobotState
    {
        public Vector3 Dock, Position, Forward;
        public Vector3[] Stops;
        public int Stop;
        public CleanerRouteMode RouteMode;
        public bool StopSelected;
        public CleanerPhase Phase;
        public float Remaining;
        public readonly Vector3[] Corners = new Vector3[64];
        public int Corner, Count;
    }
}
