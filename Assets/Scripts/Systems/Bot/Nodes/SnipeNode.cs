using Constants;
using Session;
using State;
using Systems.Bot.BT;
using UnityEngine;

namespace Systems.Bot.Nodes
{
    /// <summary>
    /// Sniper: a laser runs ahead of a walking target, locks for a moment and fires. After a quick
    /// series the sniper runs to another spot. Keeping the course gets hit; a roll, a stop or a turn after the lock does not.
    /// A target that gets too close receives a grenade instead.
    /// </summary>
    public sealed class SnipeNode : IBTNode
    {
        const int SpotAttempts = 14;
        const float SpotMinRadius = 6f;
        const float SpotMaxRadius = 12f;
        const float SpotMinTargetDistance = 7f;
        const float ClearSightBonus = 6f;
        const float LostSightGrace = 0.6f;
        const int LeadSteps = 6;

        static readonly Vector3[] PathScratch = new Vector3[32];

        public string Name => "Snipe";

        public BTStatus Tick(BotEntityState bot, RaidState state, in RaidContext ctx, in BotTypeConfig config)
        {
            var ability = bot.Ability;
            var bb = bot.Blackboard;
            float now = state.ElapsedTime;
            if (!bb.HasTarget && ability.Phase != BotAbilityPhase.None)
                ability.Phase = BotAbilityPhase.None;

            switch (ability.Phase)
            {
                case BotAbilityPhase.Aim:
                    return this.Traced(bot, Aim(bot, state, in ctx, in config));
                case BotAbilityPhase.Relocate:
                    return this.Traced(bot, Relocate(bot, now, in ctx, in config));
                case BotAbilityPhase.None:
                    return this.Traced(bot, TryStart(bot, state, in ctx, in config));
                default:
                    return this.Traced(bot, BTStatus.Failure);
            }
        }

        static BTStatus TryStart(BotEntityState bot, RaidState state, in RaidContext ctx, in BotTypeConfig config)
        {
            float now = state.ElapsedTime;
            var ability = bot.Ability;
            var bb = bot.Blackboard;
            if (!BotAbilityMoves.CanStartAttack(bot, in ctx, in config)) return BTStatus.Failure;

            float distance = BotAbilityMoves.FlatDistance(bot.Position, bb.LastKnownTargetPos);
            if (distance < config.Abilities.PanicDistance && now >= ability.NextPanicTime)
            {
                ability.NextPanicTime = now + config.Abilities.PanicCooldown;
                if (bb.GrenadesRemaining > 0)
                {
                    bot.WantsToThrowGrenade = true;
                    bot.GrenadeThrowTarget = bb.LastKnownTargetPos;
                }
                StartRelocate(bot, now, in ctx, in config);
                return BTStatus.Running;
            }

            if (now < ability.NextAbilityTime || distance > config.EngageRange || BotAbilityMoves.IsReloading(bot))
                return BTStatus.Failure;

            ability.Enter(BotAbilityPhase.Aim, now, config.Abilities.SnipeAimTime);
            ability.ShotsLeft = config.Abilities.SnipeShots;
            ability.Direction = bot.FacingDirection.sqrMagnitude > 0.0001f
                ? bot.FacingDirection
                : BotAbilityMoves.FlatDirection(bot.Position, bb.LastKnownTargetPos, Vector3.forward);
            return Aim(bot, state, in ctx, in config);
        }

        static BTStatus Aim(BotEntityState bot, RaidState state, in RaidContext ctx, in BotTypeConfig config)
        {
            float now = state.ElapsedTime;
            var ability = bot.Ability;
            var bb = bot.Blackboard;
            float remaining = ability.PhaseEndTime - now;
            if (remaining > config.Abilities.SnipeLockTime)
            {
                // Breaking the line of sight before the lock cancels the shot.
                if (!bb.CanSeeTarget && now - bb.LastCanSeeTime > LostSightGrace)
                {
                    ability.Phase = BotAbilityPhase.None;
                    ability.NextAbilityTime = now + config.Abilities.SnipePause;
                    return BTStatus.Failure;
                }
                var aimPoint = LeadPoint(bot, state, in ctx, in config);
                ability.Direction = BotAbilityMoves.Turn(ability.Direction,
                    BotAbilityMoves.FlatDirection(bot.Position, aimPoint, ability.Direction),
                    config.Abilities.SnipeTurnRate, ctx.DeltaTime);
            }

            float distance = BotAbilityMoves.FlatDistance(bot.Position, bb.LastKnownTargetPos);
            bot.DesiredVelocity = Vector3.zero;
            bot.DesiredFacing = ability.Direction;
            bot.DesiredAimPoint = bot.Position + ability.Direction * Mathf.Max(1f, distance);
            ability.Telegraph = BotTelegraph.AimLine;
            ability.TelegraphEnd = bot.Position + ability.Direction * (distance + 1.5f);
            ability.TelegraphProgress = 1f - Mathf.Clamp01(remaining / Mathf.Max(0.01f, ability.PhaseEndTime - ability.PhaseStartTime));
            bb.DebugStatus = "Snipe (aim)";

            if (remaining > 0f) return BTStatus.Running;

            bb.EffectiveAccuracy = Mathf.Clamp01(config.Accuracy);
            bot.WantsToFire = true;
            ability.ShotsLeft--;
            // The round of this shot leaves the magazine later this tick.
            if (ability.ShotsLeft > 0 && bb.CanSeeTarget && bot.Weapon != null && bot.Weapon.AmmoInMagazine > 1)
            {
                ability.Enter(BotAbilityPhase.Aim, now, config.Abilities.SnipeFollowUpTime);
                return BTStatus.Running;
            }
            StartRelocate(bot, now, in ctx, in config);
            return BTStatus.Running;
        }

        // Where the target will be when the bullet arrives if it keeps walking as it does now.
        static Vector3 LeadPoint(BotEntityState bot, RaidState state, in RaidContext ctx, in BotTypeConfig config)
        {
            var bb = bot.Blackboard;
            var point = bb.LastKnownTargetPos;
            var player = state.PlayerEntity;
            // A roll is too short to lead: it is one of the ways to dodge.
            if (!bb.CanSeeTarget || player == null || player.Id != bb.TargetEId || player.IsRolling
                || bot.Weapon == null)
                return point;

            float bulletSpeed = bot.Weapon.Stats.ProjectileSpeed * ctx.ShootingConfig.ProjectileSpeedMultiplier;
            float flight = bulletSpeed > 0f ? BotAbilityMoves.FlatDistance(bot.Position, point) / bulletSpeed : 0f;
            float time = (config.Abilities.SnipeLockTime + flight) * config.Abilities.SnipeLead;

            // Walls stop the target the same way as in MovementSystem, so pushing into one does not fool the aim.
            var step = player.Velocity * (time / LeadSteps);
            for (int i = 0; i < LeadSteps; i++)
            {
                point += step;
                if (ctx.NavMesh != null && ctx.NavMesh.SamplePosition(point, 1f, out var onMesh)) point = onMesh;
            }
            return point;
        }

        static void StartRelocate(BotEntityState bot, float now, in RaidContext ctx, in BotTypeConfig config)
        {
            var ability = bot.Ability;
            ability.NextAbilityTime = now + config.Abilities.SnipePause;
            if (!TryPickSpot(bot, in ctx, in config, out var spot))
            {
                ability.Phase = BotAbilityPhase.None;
                return;
            }
            ability.Enter(BotAbilityPhase.Relocate, now, config.Abilities.RelocateTime);
            ability.Point = spot;
        }

        static BTStatus Relocate(BotEntityState bot, float now, in RaidContext ctx, in BotTypeConfig config)
        {
            var ability = bot.Ability;
            bot.Blackboard.DebugStatus = "Snipe (relocate)";
            bool arrived = BotAbilityMoves.MoveTo(bot, in ctx, now, ability.Point, config.ChaseSpeed,
                BotConstants.ChaseArriveDistance);
            // BotMovementSystem keeps it facing the target, so it does not lose sight while it runs.
            if (arrived || now >= ability.PhaseEndTime)
            {
                ability.Phase = BotAbilityPhase.None;
                ability.NextAbilityTime = now + config.Abilities.SnipePause;
            }
            return BTStatus.Running;
        }

        // Prefers far spots on the screen that can see the target, so the next shot comes from a new angle.
        static bool TryPickSpot(BotEntityState bot, in RaidContext ctx, in BotTypeConfig config, out Vector3 best)
        {
            best = bot.Position;
            if (ctx.NavMesh == null) return false;

            var target = bot.Blackboard.LastKnownTargetPos;
            float bestScore = float.MinValue;
            float firstAngle = Random.Range(0f, 360f);
            for (int i = 0; i < SpotAttempts; i++)
            {
                var direction = Quaternion.Euler(0f, firstAngle + 360f / SpotAttempts * i, 0f) * Vector3.forward;
                var wanted = bot.Position + direction * Random.Range(SpotMinRadius, SpotMaxRadius);
                if (!ctx.NavMesh.SamplePosition(wanted, 1.5f, out var spot)) continue;

                float distance = BotAbilityMoves.FlatDistance(spot, target);
                if (distance < SpotMinTargetDistance || distance > config.EngageRange * 0.95f) continue;
                if (!BotAbilityMoves.IsInView(spot, alreadyInside: false, in ctx, in config)) continue;
                if (ctx.NavMesh.CalculatePath(bot.Position, spot, PathScratch, requireComplete: true) == 0) continue;

                float score = distance * 0.5f + BotAbilityMoves.FlatDistance(bot.Position, spot) * 0.5f;
                if (ctx.Physics == null || !ctx.Physics.IsLineOfSightBlocked(spot + Vector3.up * 1.5f,
                        target + Vector3.up, BotConstants.VisionBlockingMask))
                    score += ClearSightBonus;
                if (score <= bestScore) continue;
                bestScore = score;
                best = spot;
            }
            return bestScore > float.MinValue;
        }
    }

    /// <summary>Between shots the sniper stands and watches the place where the target was last seen.</summary>
    public sealed class OverwatchNode : IBTNode
    {
        const float WatchTime = 4f;

        public string Name => "Overwatch";

        public BTStatus Tick(BotEntityState bot, RaidState state, in RaidContext ctx, in BotTypeConfig config)
        {
            var bb = bot.Blackboard;
            if (!bb.HasTarget || bb.DistanceToTarget > config.EngageRange
                || (!bb.CanSeeTarget && state.ElapsedTime - bb.LastCanSeeTime > WatchTime))
                return this.Traced(bot, BTStatus.Failure);

            bot.DesiredVelocity = Vector3.zero;
            bb.DebugStatus = "Overwatch";
            return this.Traced(bot, BTStatus.Running);
        }
    }
}
