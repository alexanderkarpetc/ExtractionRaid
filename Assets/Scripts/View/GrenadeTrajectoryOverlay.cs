using Constants;
using State;
using Systems;
using UnityEngine;

namespace View
{
    public class GrenadeTrajectoryOverlay : MonoBehaviour
    {
        LineRenderer _trajectoryLine;
        LineRenderer _radiusLine;
        Vector3 _landingPoint;
        bool _hasLanding;
        float _radius;
        readonly Vector3[] _points = new Vector3[GrenadeConstants.MaxTrajectorySegments + 1];

        const int RadiusSegments = 48;

        void Awake()
        {
            _trajectoryLine = gameObject.AddComponent<LineRenderer>();
            _trajectoryLine.startWidth = 0.05f;
            _trajectoryLine.endWidth = 0.05f;
            _trajectoryLine.material = new Material(Shader.Find("Sprites/Default"));
            _trajectoryLine.positionCount = 0;
            _trajectoryLine.useWorldSpace = true;

            var radiusGo = new GameObject("ExplosionRadiusCircle");
            radiusGo.transform.SetParent(transform);
            _radiusLine = radiusGo.AddComponent<LineRenderer>();
            _radiusLine.startWidth = 0.04f;
            _radiusLine.endWidth = 0.04f;
            _radiusLine.material = new Material(Shader.Find("Sprites/Default"));
            _radiusLine.loop = true;
            _radiusLine.positionCount = 0;
            _radiusLine.useWorldSpace = true;
        }

        public void UpdateTrajectory(PlayerEntityState player)
        {
            if (player == null || !player.IsInGrenadeMode)
            {
                Hide();
                return;
            }

            var aimDir = player.AimDirection;
            if (aimDir.sqrMagnitude < 0.001f)
                aimDir = player.FacingDirection;

            var horizontalDir = new Vector3(aimDir.x, 0f, aimDir.z).normalized;

            var spec = GrenadeCatalog.Get(player.SelectedGrenade);
            _radius = spec.Radius;
            // Faint while the grenade is only in hand, solid once the throw is being held.
            SetColor(spec.Color, player.GrenadeThrowCharging ? 0.9f : 0.4f);

            var velocity = GrenadeSystem.ComputeThrowVelocity(horizontalDir, player.GrenadeTargetDistance);
            var start = GrenadeConstants.LaunchPoint(player.Position, horizontalDir);
            var pos = start;

            var points = _points;
            int count = 0;
            _hasLanding = false;

            for (int i = 0; i < GrenadeConstants.MaxTrajectorySegments; i++)
            {
                points[count++] = pos;

                var nextPos = GrenadeConstants.PositionAt(start, velocity,
                    (i + 1) * GrenadeConstants.TrajectoryTimeStep);

                // Interaction zones and other triggers do not stop a grenade.
                if (Physics.Linecast(pos, nextPos, out var hit, Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore))
                {
                    points[count++] = hit.point;
                    _landingPoint = hit.point;
                    _hasLanding = true;
                    break;
                }

                pos = nextPos;
            }

            if (!_hasLanding)
            {
                _landingPoint = points[count - 1];
                _hasLanding = true;
            }

            _trajectoryLine.positionCount = count;
            _trajectoryLine.SetPositions(points);

            UpdateRadiusCircle();
        }

        void SetColor(Color color, float alpha)
        {
            color.a = alpha;
            _trajectoryLine.startColor = color;
            color.a = alpha * 0.4f;
            _trajectoryLine.endColor = color;
            color.a = alpha * 0.6f;
            _radiusLine.startColor = color;
            _radiusLine.endColor = color;
        }

        void UpdateRadiusCircle()
        {
            if (!_hasLanding)
            {
                _radiusLine.positionCount = 0;
                return;
            }

            var radius = _radius;
            _radiusLine.positionCount = RadiusSegments;
            var center = _landingPoint + Vector3.up * 0.05f;

            for (int i = 0; i < RadiusSegments; i++)
            {
                float angle = (float)i / RadiusSegments * Mathf.PI * 2f;
                var point = center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                _radiusLine.SetPosition(i, point);
            }
        }

        public void Hide()
        {
            _hasLanding = false;
            if (_trajectoryLine != null)
                _trajectoryLine.positionCount = 0;
            if (_radiusLine != null)
                _radiusLine.positionCount = 0;
        }

        void OnDrawGizmos()
        {
            if (!_hasLanding) return;

            Gizmos.color = new Color(1f, 0.2f, 0f, 0.4f);
            Gizmos.DrawWireSphere(_landingPoint, _radius);
        }
    }
}
