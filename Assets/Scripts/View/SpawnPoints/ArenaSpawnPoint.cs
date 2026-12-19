using UnityEngine;

namespace View.SpawnPoints
{
    public enum ArenaPointKind { Blue, Red, Bot, Crate }

    /// <summary>Placed by Raid → Arena → Build Playable Scene; move freely afterwards.</summary>
    public class ArenaSpawnPoint : MonoBehaviour
    {
        public ArenaPointKind kind;

        void OnDrawGizmos()
        {
            Gizmos.color = kind switch
            {
                ArenaPointKind.Blue => Constants.ArenaConstants.BlueColor,
                ArenaPointKind.Red => Constants.ArenaConstants.RedColor,
                ArenaPointKind.Crate => Color.yellow,
                _ => Color.gray,
            };
            Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.5f, 0.5f);
        }
    }
}
