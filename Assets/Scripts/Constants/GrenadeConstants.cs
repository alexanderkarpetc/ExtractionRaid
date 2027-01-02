using UnityEngine;

namespace Constants
{
    /// <summary>Throw ballistics shared by every grenade. Per-type numbers live in <see cref="GrenadeCatalog"/>.</summary>
    public static class GrenadeConstants
    {
        // A lobbed arc that falls faster than real gravity, so the throw feels heavy.
        public const float UpwardAngle = 45f;
        public const float GravityScale = 1.6f;
        public const float LaunchHeight = 1.2f;
        public const float LaunchForward = 0.5f;
        public const float MaxThrowRange = 18f;
        public const float MinThrowRange = 1.5f;
        public const int StartingCount = 3;

        public const float TrajectoryTimeStep = 0.05f;
        public const int MaxTrajectorySegments = 60;

        public static Vector3 Gravity => Physics.gravity * GravityScale;

        /// <summary>
        /// Computes the launch speed needed to hit a target at the given horizontal
        /// distance from the launch point, using a fixed launch angle and height offset above the target.
        /// </summary>
        public static float ComputeThrowSpeed(float horizontalDistance, float gravity)
        {
            if (horizontalDistance < 0.1f) return 0f;

            float rad = UpwardAngle * Mathf.Deg2Rad;
            float cosA = Mathf.Cos(rad);
            float tanA = Mathf.Tan(rad);
            float denom = LaunchHeight + horizontalDistance * tanA;
            if (denom <= 0.01f) return 0f;

            float vSq = gravity * horizontalDistance * horizontalDistance /
                         (2f * cosA * cosA * denom);
            return Mathf.Sqrt(Mathf.Max(0f, vSq));
        }

        public static Vector3 LaunchPoint(Vector3 throwerPosition, Vector3 horizontalDir) =>
            throwerPosition + Vector3.up * LaunchHeight + horizontalDir * LaunchForward;

        public static Vector3 PositionAt(Vector3 start, Vector3 velocity, float time) =>
            start + velocity * time + Gravity * (0.5f * time * time);
    }
}
