using UnityEngine;

namespace View.Audio.Ambience
{
    /// <summary>
    /// Hand-placed spot where random ambient sounds of <see cref="Category"/> may play
    /// (e.g. "Metal" on a custom structure). Anchors are otherwise collected automatically
    /// from scene objects by <see cref="RandomAmbienceConfig"/> rules; a marker always wins and
    /// its object is never collected a second time.
    /// </summary>
    public sealed class AmbientAnchor : MonoBehaviour
    {
        public string Category = "Metal";

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.9f);
            Gizmos.DrawWireCube(transform.position, Vector3.one * 0.6f);
        }
    }
}
