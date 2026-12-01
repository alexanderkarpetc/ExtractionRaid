using System.Collections.Generic;
using State;
using UnityEngine;

namespace View
{
    [DisallowMultipleComponent]
    public class CleanerRobotView : MonoBehaviour
    {
        [Tooltip("Floor markers in cleaning order. The initial robot position is its dock.")]
        [SerializeField] Transform[] stops;
        [Tooltip("Random visits each stop once per charging cycle.")]
        [SerializeField] CleanerRouteMode routeMode = CleanerRouteMode.Random;
        [Tooltip("Moving model root. Optional for a model on this object or a single child model.")]
        [SerializeField] Transform modelRoot;
        Transform body;
        [Tooltip("Model nose in local yaw degrees: +Z = 0, +X = 90, -X = -90.")]
        [SerializeField] float noseYaw = 90f;
        float pivotHeight;
        CleanerRobotState robot;

        public CleanerRobotState Bind(Adapters.INavMeshAdapter nav)
        {
            var positions = new List<Vector3>();
            if (stops != null)
                foreach (var stop in stops)
                    if (stop != null) positions.Add(stop.position);
            body = modelRoot != null ? modelRoot : transform;
            if (modelRoot == null && transform.childCount == 1 && !TryGetComponent<Renderer>(out _) &&
                transform.GetChild(0).GetComponentInChildren<Renderer>() != null)
                body = transform.GetChild(0);
            var floor = body.position;
            if (nav == null || !nav.SamplePosition(floor, 0.5f, out floor))
            {
                Debug.LogWarning("Cleaner dock is outside the NavMesh.", this);
                return null;
            }
            pivotHeight = body.position.y - floor.y;
            robot = new CleanerRobotState
            {
                Dock = floor, Position = floor,
                Forward = Quaternion.Euler(0f, body.eulerAngles.y + noseYaw, 0f) * Vector3.forward,
                Stops = positions.ToArray(), RouteMode = routeMode
            };
            return robot;
        }

        void LateUpdate() => SyncPose();

        public void SyncPose()
        {
            if (robot != null)
                body.SetPositionAndRotation(robot.Position + Vector3.up * pivotHeight,
                    Quaternion.LookRotation(robot.Forward) * Quaternion.Euler(0f, -noseYaw, 0f));
        }
    }
}
