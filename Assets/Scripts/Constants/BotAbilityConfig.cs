using System;
using UnityEngine;

namespace Constants
{
    /// <summary>
    /// Tuning of boss abilities. A section only matters when its behavior flag is set on the bot type.
    /// Plain data, no asset references.
    /// </summary>
    [Serializable]
    public class BotAbilityConfig
    {
        public static readonly BotAbilityConfig Default = new();

        [Header("Squad")]
        [Tooltip("While its escort is alive the boss backs away from targets closer than this. 0 = off.")]
        [Min(0f)] public float KeepDistance = 0f;
        [Tooltip("Seconds between orders (Squad Orders flag).")]
        public Vector2 OrderInterval = new(6f, 9f);
        [Tooltip("Aggression once the whole escort is dead: longer bursts, shorter pauses, faster footwork.")]
        [Min(0.1f)] public float EnragedAggression = 1.6f;

        [Header("Snipe")]
        [Min(0.1f)] public float SnipeAimTime = 1.4f;
        [Tooltip("The aim stops following the target for the last part of the aim time. This is the window to dodge.")]
        [Min(0f)] public float SnipeLockTime = 0.35f;
        [Tooltip("Degrees per second the laser follows the target with.")]
        [Min(1f)] public float SnipeTurnRate = 70f;
        [Tooltip("How far ahead of a walking target the laser goes. 1 = hits a target that keeps its course after the lock, 0 = aims at its body.")]
        [Range(0f, 1f)] public float SnipeLead = 1f;
        [Tooltip("Shots from one spot. The first has the full aim time, the others only the follow-up time.")]
        [Min(1)] public int SnipeShots = 1;
        [Tooltip("Aim time of the shots after the first, lock included.")]
        [Min(0.1f)] public float SnipeFollowUpTime = 0.65f;
        [Min(0f)] public float SnipePause = 0.5f;
        [Min(0f)] public float RelocateTime = 3f;
        [Tooltip("A target closer than this gets a grenade and the sniper runs. Needs carried grenades.")]
        [Min(0f)] public float PanicDistance = 5f;
        [Min(0f)] public float PanicCooldown = 9f;

        [Header("Charge (a dash up to the target, no damage)")]
        [Min(0f)] public float ChargeWindup = 0.3f;
        [Min(1f)] public float ChargeSpeed = 13f;
        [Tooltip("The dash ends this far from the target.")]
        [Min(0.5f)] public float ChargeStopDistance = 3f;
        [Min(0f)] public float ChargeMinDistance = 6f;
        [Min(1f)] public float ChargeMaxDistance = 16f;
        [Min(0f)] public float ChargeCooldown = 4f;
        [Tooltip("Below this share of health the cooldown is halved.")]
        [Range(0f, 1f)] public float ChargeRushBelowHp = 0.45f;

        [Header("Barrage")]
        [Min(0.1f)] public float BarrageSpinUp = 1.1f;
        [Min(0.1f)] public float BarrageTime = 4.5f;
        [Tooltip("Degrees per second. Low enough to be outrun at close range.")]
        [Min(1f)] public float BarrageTurnRate = 30f;
        [Range(0.01f, 1f)] public float BarrageAccuracy = 0.35f;
        [Min(0f)] public float BarrageWalkSpeed = 1f;
        [Min(0f)] public float BarrageVentTime = 3.5f;
        [Min(0f)] public float BarrageCooldown = 4f;

        [Header("Grenade volley (uses carried grenades)")]
        [Min(1)] public int VolleyCount = 3;
        [Min(0f)] public float VolleyInterval = 0.45f;
        [Min(0f)] public float VolleySpread = 3f;
        [Min(0f)] public float VolleyCooldown = 14f;
        [Range(0f, 1f)] public float VolleyBelowHp = 0.6f;

        [Header("Rally (calls the first escort type)")]
        [Tooltip("Shares of health at which reinforcements are called, in falling order.")]
        public float[] RallyBelowHp = { 0.66f, 0.33f };
        [Min(0)] public int RallyCount = 3;
        [Min(0f)] public float RallyTime = 1.4f;

        [Header("Heal leader")]
        [Tooltip("Health per second given to the boss.")]
        [Min(0f)] public float HealLeaderRate = 3f;
        [Min(1f)] public float HealLeaderRange = 7f;
        [Tooltip("Hitting the medic stops the healing for this long.")]
        [Min(0f)] public float HealLeaderPause = 3f;
    }

    /// <summary>So many bots of a type that spawn with their leader.</summary>
    public readonly struct EscortRule
    {
        public readonly string TypeId;
        public readonly int Count;

        public EscortRule(string typeId, int count)
        {
            TypeId = typeId;
            Count = Mathf.Max(0, count);
        }
    }
}
