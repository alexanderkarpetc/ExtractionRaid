using UnityEngine;

namespace View.Audio.Ambience
{
    /// <summary>
    /// Box volume that sets the acoustic type inside it. Manual zones are authored by designers and
    /// take priority over Generated building interior volumes. Rotation and scale of the transform apply.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AmbienceZone : MonoBehaviour
    {
        public AcousticZoneType Type = AcousticZoneType.IndoorSmall;
        public AmbienceZoneOrigin Origin = AmbienceZoneOrigin.Manual;
        [Tooltip("Higher wins when zones of the same origin overlap.")]
        public int Priority;
        public Vector3 Center;
        public Vector3 Size = new(8f, 4f, 8f);

        public AmbienceZoneHit Hit => new(Type, Origin, Priority);

        public bool Contains(Vector3 worldPoint)
        {
            var local = transform.InverseTransformPoint(worldPoint) - Center;
            var half = Size * 0.5f;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
        }

        void OnDrawGizmos() => Draw(0.08f);
        void OnDrawGizmosSelected() => Draw(0.25f);

        void Draw(float fillAlpha)
        {
            var color = Type switch
            {
                AcousticZoneType.IndoorSmall => new Color(0.95f, 0.75f, 0.2f),
                AcousticZoneType.IndoorLarge => new Color(0.95f, 0.45f, 0.15f),
                AcousticZoneType.Underground => new Color(0.55f, 0.4f, 0.9f),
                _ => new Color(0.3f, 0.8f, 0.4f),
            };
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(color.r, color.g, color.b, Origin == AmbienceZoneOrigin.Manual ? fillAlpha : fillAlpha * 0.5f);
            Gizmos.DrawCube(Center, Size);
            Gizmos.color = color;
            Gizmos.DrawWireCube(Center, Size);
        }
    }
}
