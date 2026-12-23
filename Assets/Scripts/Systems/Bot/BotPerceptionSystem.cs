using System.Collections.Generic;
using Adapters;
using Constants;
using Session;
using State;
using UnityEngine;

namespace Systems.Bot
{
    public static class BotPerceptionSystem
    {
        /// <summary>
        /// Alerts bots that were hit this tick. Bleed ticks are skipped: the hit that caused the
        /// bleed already alerted the bot, and later ticks say nothing about where the shooter is.
        /// </summary>
        public static void ProcessDamageAlerts(RaidState state, IReadOnlyList<RaidEvent> events)
        {
            for (int e = 0; e < events.Count; e++)
            {
                var evt = events[e];
                if (evt.Type != RaidEventType.EntityDamaged || (evt.KillerId.Value & 2) != 0) continue;

                for (int i = 0; i < state.Bots.Count; i++)
                {
                    if (state.Bots[i].Id != evt.Id) continue;
                    state.Bots[i].Blackboard.WasDamaged = true;
                    state.Bots[i].Blackboard.LastDamageTime = state.ElapsedTime;
                    break;
                }
            }
        }

        public static void Tick(RaidState state, in RaidContext ctx)
        {
            for (int i = 0; i < state.Bots.Count; i++)
            {
                var bot = state.Bots[i];
                if (bot.IsRemote || bot.IsDormant) continue;
                var bb = bot.Blackboard;

                bb.PerceptionTimer -= ctx.DeltaTime;
                if (bb.PerceptionTimer > 0f)
                    continue;
                bb.PerceptionTimer = BotConstants.PerceptionTickInterval;

                if (!BotConstants.TryGetConfig(bot.TypeId, out var config))
                    continue;

                bool hasCandidate = TryPickCandidate(state, bot, in config, in ctx, out var player);
                if (!hasCandidate || !state.HealthMap.TryGetValue(bot.Id, out var botHp) || !botHp.IsAlive)
                {
                    bb.CanSeeTarget = false;
                    if (bb.HasTarget)
                    {
                        bb.TimeSinceTargetSeen += BotConstants.PerceptionTickInterval;
                        ExpireTargetMemory(bot, bb, in config);
                    }
                    continue;
                }

                bool alerted = bb.WasDamaged;
                bb.WasDamaged = false;
                bool arena = state.Arena != null;
                float visionRange = VisionRange(state, in config);

                var toPlayer = player.Position - bot.Position;
                toPlayer.y = 0f;
                var dist = toPlayer.magnitude;

                // ── Vision geometry ──────────────────────────────────────────
                bool inVisionRange = dist <= visionRange;
                bool inVisionAngle = false;
                float angleToPlayer = 180f;

                if (inVisionRange && bot.FacingDirection.sqrMagnitude > 0.001f)
                {
                    angleToPlayer = Vector3.Angle(bot.FacingDirection, toPlayer);
                    inVisionAngle = angleToPlayer <= config.VisionAngle * 0.5f;
                }

                // 360° close-presence sense — someone standing right next to you is
                // noticed regardless of facing (still requires line of sight).
                bool closeSense = visionRange > 0f && dist <= BotConstants.CloseSenseRadius;
                bool inCone = (inVisionRange && inVisionAngle) || closeSense;

                bool hasLineOfSight = false;
                if (inCone)
                {
                    var eyePos = bot.Position + Vector3.up * 1.5f;
                    var targetPos = player.Position + Vector3.up * 1f;

                    hasLineOfSight = ctx.Physics == null
                        || !ctx.Physics.IsLineOfSightBlocked(
                            eyePos, targetPos, BotConstants.VisionBlockingMask);
                }

                bool visible = inCone && hasLineOfSight;

                // ── Graduated awareness ─────────────────────────────────────
                // Distant/peripheral targets take time to register; close targets are
                // instant. Awareness decays when sight breaks instead of vanishing.
                if (visible)
                {
                    float instantRadius = visionRange * BotConstants.VisionInstantFraction;
                    if (dist <= instantRadius || closeSense)
                    {
                        bb.VisionAwareness01 = 1f;
                    }
                    else
                    {
                        float distT = Mathf.InverseLerp(instantRadius, visionRange, dist);
                        float detectTime = Mathf.Lerp(
                            BotConstants.VisionDetectTimeMin, BotConstants.VisionDetectTimeMax, distT);
                        if (angleToPlayer > config.VisionAngle * 0.5f * BotConstants.PeripheralAngleFraction)
                            detectTime *= BotConstants.PeripheralDetectTimeMult;
                        if (bb.HasTarget)
                            detectTime *= BotConstants.CombatDetectTimeMult;

                        bb.VisionAwareness01 += BotConstants.PerceptionTickInterval / Mathf.Max(0.01f, detectTime);
                    }
                }
                else
                {
                    bb.VisionAwareness01 -= BotConstants.VisionAwarenessDecayPerSec * BotConstants.PerceptionTickInterval;
                }
                bb.VisionAwareness01 = Mathf.Clamp01(bb.VisionAwareness01);

                bool seen = visible && bb.VisionAwareness01 >= 1f;

                // ── Hearing: noise tiers + gunshots ─────────────────────────
                float noiseRadius = MovementNoiseRadius(player, config.HearingRange);

                bool gunshot = false;
                if (config.HearingRange > 0f && player.LastFireTime > 0f
                    && state.ElapsedTime - player.LastFireTime <= BotConstants.GunshotRecencyWindow)
                {
                    gunshot = true;
                    noiseRadius = Mathf.Max(noiseRadius, arena
                        ? ArenaConstants.BotGunshotHearingRange : BotConstants.GunshotHearingRange);
                }

                bool heard = noiseRadius > 0f && dist <= noiseRadius;
                bool detected = seen || heard || alerted;

                if (detected)
                {
                    bool freshAcquire = !bb.HasTarget;

                    bb.TargetEId = player.Id;
                    bb.HasTarget = true;
                    bb.CanSeeTarget = seen;
                    bb.DistanceToTarget = dist;
                    bb.TimeSinceTargetSeen = 0f;

                    if (seen)
                    {
                        // Exact fix only comes from eyes-on. Re-appearing after a break
                        // resets aim settle — the bot has to re-acquire its aim.
                        if (state.ElapsedTime - bb.LastCanSeeTime >= BotConstants.AimSettleResetUnseenTime)
                            bb.AimSettle01 = 0f;
                        bb.LastCanSeeTime = state.ElapsedTime;
                        bb.LastKnownTargetPos = player.Position;
                    }
                    else
                    {
                        // Heard/damage contact = fuzzy localization, not a GPS pin.
                        float err = alerted
                            ? BotConstants.DamagePosError
                            : dist * (gunshot ? (arena ? ArenaConstants.BotGunshotPosErrorFraction
                                                      : BotConstants.GunshotPosErrorFraction)
                                              : BotConstants.HeardPosErrorFraction);
                        var offset2 = Random.insideUnitCircle * err;
                        var fuzzed = player.Position + new Vector3(offset2.x, 0f, offset2.y);
                        // Clamp to the navmesh so the fuzz never points inside a wall —
                        // chase would path to an unreachable spot and grind on geometry.
                        if (ctx.NavMesh != null && ctx.NavMesh.SamplePosition(fuzzed, 2f, out var onMesh))
                            fuzzed = onMesh;
                        bb.LastKnownTargetPos = fuzzed;
                    }

                    if (bb.CanSeeTarget)
                        bb.GrenadeThrowDelayTimer = -1f;

                    if (freshAcquire)
                    {
                        bb.ReactionJitter   = Random.Range(BotConstants.ReactionJitterMin, BotConstants.ReactionJitterMax);
                        bb.StrafeDirection  = Random.value < 0.5f ? -1 : 1;
                        bb.StrafeChangeTime = state.ElapsedTime + Random.Range(BotConstants.ShootStrafeMinDuration, BotConstants.ShootStrafeMaxDuration);
                        bb.AimSwaySeed      = Random.Range(0f, 1000f);
                    }
                }
                else
                {
                    bb.CanSeeTarget = false;
                    if (bb.HasTarget)
                    {
                        bb.TimeSinceTargetSeen += BotConstants.PerceptionTickInterval;
                        ExpireTargetMemory(bot, bb, in config);
                    }
                }
            }
        }

        public static float MovementNoiseRadius(PlayerEntityState player, float hearingRange) =>
            MovementNoiseRadius(new Candidate(player), hearingRange);

        static float MovementNoiseRadius(in Candidate player, float hearingRange)
        {
            float speed = player.Velocity.magnitude;
            if (speed <= 0.3f) return 0f;
            if (player.IsSprinting) return hearingRange * BotConstants.SprintNoiseMult;

            // ADS is quiet from the start of the aim transition, regardless of armor speed.
            return player.IsADS || speed < BotConstants.SneakSpeedThreshold
                ? hearingRange * BotConstants.SneakNoiseMult
                : hearingRange;
        }

        readonly struct Candidate
        {
            public readonly EId Id;
            public readonly Vector3 Position;
            public readonly Vector3 Velocity;
            public readonly bool IsSprinting;
            public readonly bool IsADS;
            public readonly float LastFireTime;

            public Candidate(PlayerEntityState player)
            {
                Id = player.Id;
                Position = player.Position;
                Velocity = player.Velocity;
                IsSprinting = player.IsSprinting;
                IsADS = player.IsADS;
                LastFireTime = player.EquippedWeapon?.LastFireTime ?? 0f;
            }

            public Candidate(BotEntityState remotePlayer)
            {
                Id = remotePlayer.Id;
                Position = remotePlayer.Position;
                Velocity = remotePlayer.Velocity;
                IsSprinting = remotePlayer.Remote.IsSprinting;
                IsADS = false; // aim state is not replicated
                LastFireTime = remotePlayer.Weapon?.LastFireTime ?? 0f;
            }
        }

        /// <summary>
        /// Outside the arena the only candidate is the local player. With remote players the
        /// nearest one in plain sight wins, then simply the nearest.
        /// </summary>
        static bool TryPickCandidate(RaidState state, BotEntityState bot, in BotTypeConfig config,
            in RaidContext ctx, out Candidate best)
        {
            best = default;
            bool found = state.PlayerEntity != null;
            if (found) best = new Candidate(state.PlayerEntity);
            if (state.Arena == null) return found;

            float bestDistance = float.MaxValue;
            bool bestInSight = false;
            if (found)
            {
                bestDistance = (best.Position - bot.Position).sqrMagnitude;
                bestInSight = IsInPlainSight(state, bot, best.Position, in config, in ctx);
            }

            for (int i = 0; i < state.Bots.Count; i++)
            {
                var other = state.Bots[i];
                if (!other.IsRemote || !other.Remote.IsPlayer) continue;
                if (!state.HealthMap.TryGetValue(other.Id, out var hp) || !hp.IsAlive) continue;

                float distance = (other.Position - bot.Position).sqrMagnitude;
                bool inSight = IsInPlainSight(state, bot, other.Position, in config, in ctx);
                bool better = inSight != bestInSight ? inSight : distance < bestDistance;
                if (found && !better) continue;

                best = new Candidate(other);
                bestDistance = distance;
                bestInSight = inSight;
                found = true;
            }

            return found;
        }

        /// <summary>The arena caps bot sight so bots cannot engage from beyond a player's screen.</summary>
        static float VisionRange(RaidState state, in BotTypeConfig config) =>
            state.Arena == null
                ? config.VisionRange
                : Mathf.Min(config.VisionRange, ArenaConstants.BotVisionRange);

        static bool IsInPlainSight(RaidState state, BotEntityState bot, Vector3 target,
            in BotTypeConfig config, in RaidContext ctx)
        {
            var offset = target - bot.Position;
            offset.y = 0f;
            float distance = offset.magnitude;
            if (distance > VisionRange(state, in config)) return false;
            if (distance > BotConstants.CloseSenseRadius
                && Vector3.Angle(bot.FacingDirection, offset) > config.VisionAngle * 0.5f)
                return false;

            return ctx.Physics == null || !ctx.Physics.IsLineOfSightBlocked(
                bot.Position + Vector3.up * 1.5f, target + Vector3.up, BotConstants.VisionBlockingMask);
        }

        static void ExpireTargetMemory(BotEntityState bot, BotBlackboard bb,
            in BotTypeConfig config)
        {
            if (bb.TimeSinceTargetSeen <= config.TargetMemoryDuration || bb.SearchEndTime >= 0f)
                return;

            if (!config.Has(BotBehaviorFlags.Chase))
            {
                bb.ClearTarget();
                return;
            }

            // Memory expiry ends the chase, not the whole investigation. Pin the last-known
            // position to the bot so Chase yields and SearchNode owns a full bounded search.
            bb.LastKnownTargetPos = bot.Position;
        }
    }
}
