using Constants;
using Session;
using State;
using UnityEngine;

namespace Systems.Bot
{
    /// <summary>Steering and checks shared by the boss ability nodes.</summary>
    public static class BotAbilityMoves
    {
        const int MaxCorners = 32;
        const float RepathInterval = 0.5f;
        const float RepathDistance = 1.5f;
        const float SniperEnterMargin = 0.03f;
        const float LaneStep = 0.5f;
        const float LaneSampleRadius = 0.3f;
        const float LaneSideTolerance = 0.15f;

        public static Vector3 FlatDirection(Vector3 from, Vector3 to, Vector3 fallback)
        {
            var direction = to - from;
            direction.y = 0f;
            return direction.sqrMagnitude > 0.0001f ? direction.normalized : fallback;
        }

        public static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = b.y = 0f;
            return Vector3.Distance(a, b);
        }

        public static Vector3 Turn(Vector3 current, Vector3 wanted, float degreesPerSecond, float deltaTime) =>
            Vector3.RotateTowards(current, wanted, degreesPerSecond * Mathf.Deg2Rad * deltaTime, 0f);

        /// <summary>
        /// An attack may start only against a noticed, visible target while the boss itself is on
        /// the player's screen, so its warning can be seen.
        /// </summary>
        public static bool CanStartAttack(BotEntityState bot, in RaidContext ctx, in BotTypeConfig config)
        {
            var bb = bot.Blackboard;
            return bb.HasTarget && bb.IsAlert && bb.CanSeeTarget && IsFree(bot)
                   && IsInView(bot.Position, bb.IsInsideEngagementView, in ctx, in config);
        }

        /// <summary>A roll or a medkit in progress is finished first: healing is a moment to punish.</summary>
        public static bool IsFree(BotEntityState bot) =>
            !bot.IsRolling && bot.Blackboard.HealCastEndTime < 0f;

        /// <summary>
        /// Whether a ranged bot at this point may fight: it must be on the player's screen. One rule for
        /// walking in, starting an attack and firing. Regular bots keep off the edge, a sniper uses all of
        /// the screen. "alreadyInside" picks the wider exit border, so camera motion does not flicker combat.
        /// </summary>
        public static bool IsInView(Vector3 position, bool alreadyInside, in RaidContext ctx,
            in BotTypeConfig config)
        {
            var engagement = ctx.BotEngagementConfig;
            if (!engagement.Enabled || ctx.CombatViewport == null) return true;

            bool sniper = config.Has(BotBehaviorFlags.Snipe);
            float margin = sniper ? SniperEnterMargin : engagement.ViewportEnterMargin;
            if (alreadyInside) margin = sniper ? 0f : Mathf.Min(engagement.ViewportExitMargin, margin);
            return ctx.CombatViewport.IsInside(position + Vector3.up * BotConstants.PlayerEyeHeight, margin);
        }

        public static bool IsReloading(BotEntityState bot) =>
            bot.Weapon != null && bot.Weapon.Phase == WeaponPhase.Reloading;

        /// <summary>Walks along the NavMesh. Returns true on arrival.</summary>
        public static bool MoveTo(BotEntityState bot, in RaidContext ctx, float now, Vector3 target,
            float speed, float arriveDistance)
        {
            if (FlatDistance(bot.Position, target) <= arriveDistance)
            {
                bot.DesiredVelocity = Vector3.zero;
                return true;
            }

            var ability = bot.Ability;
            var steer = target;
            if (ctx.NavMesh != null)
            {
                if (ability.PathCornerCount == 0 || now >= ability.PathRefreshTime
                    || FlatDistance(ability.PathTarget, target) > RepathDistance)
                {
                    ability.PathCorners ??= new Vector3[MaxCorners];
                    ability.PathCornerCount = ctx.NavMesh.CalculatePath(bot.Position, target, ability.PathCorners);
                    ability.PathCornerIndex = ability.PathCornerCount > 1 ? 1 : 0;
                    ability.PathTarget = target;
                    ability.PathRefreshTime = now + RepathInterval;
                }

                while (ability.PathCornerIndex < ability.PathCornerCount - 1
                       && FlatDistance(bot.Position, ability.PathCorners[ability.PathCornerIndex])
                       <= BotConstants.ChaseCornerArrivalDistance)
                    ability.PathCornerIndex++;
                if (ability.PathCornerIndex < ability.PathCornerCount)
                    steer = ability.PathCorners[ability.PathCornerIndex];
            }

            bot.DesiredVelocity = FlatDirection(bot.Position, steer, Vector3.zero) * speed;
            return false;
        }

        /// <summary>
        /// Straight walkable run from a point. Returns true when something solid ends it
        /// before the full distance.
        /// </summary>
        public static bool TraceLane(in RaidContext ctx, Vector3 from, Vector3 direction, float distance,
            out Vector3 end)
        {
            end = from + direction * distance;
            if (ctx.NavMesh == null) return false;

            end = from;
            for (float step = LaneStep; step <= distance; step += LaneStep)
            {
                var wanted = from + direction * step;
                wanted.y = end.y;
                if (!ctx.NavMesh.SamplePosition(wanted, LaneSampleRadius, out var point)
                    || FlatDistance(point, wanted) > LaneSideTolerance)
                    return true;
                end = point;
            }
            return false;
        }
    }
}
