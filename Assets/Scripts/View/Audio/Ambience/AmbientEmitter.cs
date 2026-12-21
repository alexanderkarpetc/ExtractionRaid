using UnityEngine;

namespace View.Audio.Ambience
{
    /// <summary>
    /// Hand-placed positional ambience source. Sound, range and volume come from the
    /// AmbientEmitterConfig rule named by EmitterId. An object with this marker is never
    /// matched by name rules a second time.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AmbientEmitter : MonoBehaviour
    {
        public string EmitterId = "Fluorescent";
        [Range(0f, 2f)] public float VolumeScale = 1f;
        [Tooltip("Overrides the rule's MaxDistance when above 0.")]
        [Min(0f)] public float MaxDistanceOverride;

        void OnDrawGizmosSelected()
        {
            float radius = MaxDistanceOverride > 0f ? MaxDistanceOverride : 8f;
            Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, radius);
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.9f);
            Gizmos.DrawSphere(transform.position, 0.25f);
        }
    }
}
