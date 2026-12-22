using UnityEngine;

namespace Dev
{
    /// <summary>
    /// Camera-space engagement gate. Bots approach the visible play area before ranged combat;
    /// hysteresis keeps camera motion from toggling fire every frame at the screen edge.
    /// </summary>
    public class DevCheatsBotEngagementSection : ScriptableObject
    {
        [Tooltip("Require ranged bots to enter the camera viewport before they can fire.")]
        public bool Enabled = true;

        [Tooltip("Normalized inset required before a bot starts ranged combat.")]
        [Range(0f, 0.49f)] public float ViewportEnterMargin = 0.12f;

        [Tooltip("Smaller inset used after entry; creates hysteresis near the screen edge.")]
        [Range(0f, 0.49f)] public float ViewportExitMargin = 0.05f;

        [Header("Dormancy")]
        [Tooltip("Suspend AI, animation and physics of idle bots far from the player. Never applies in the arena.")]
        public bool DormancyEnabled = true;

        [Tooltip("Idle bots farther than this fall asleep. Keep well above gunshot hearing range; sleeping bots cannot be hit by bullets.")]
        [Min(0f)] public float DormancySleepDistance = 70f;

        [Tooltip("Sleeping bots closer than this wake up. Below the sleep distance, so bots do not flicker at the edge.")]
        [Min(0f)] public float DormancyWakeDistance = 60f;
    }
}
