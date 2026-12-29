using Constants;
using Session;
using State;
using Systems.Bot.BT;
using UnityEngine;

namespace Systems.Bot.Nodes
{
    /// <summary>
    /// Dash that closes the distance: a short crouch, then a straight run that stops a few steps
    /// from the target. It does no damage; the gun does the work after it.
    /// </summary>
    public sealed class ChargeNode : IBTNode
    {
        const float MinLength = 2f;
        const float ArriveDistance = 0.3f;

        public string Name => "Charge";

        public BTStatus Tick(BotEntityState bot, RaidState state, in RaidContext ctx, in BotTypeConfig config)
        {
            switch (bot.Ability.Phase)
            {
                case BotAbilityPhase.None:
                    return this.Traced(bot, TryStart(bot, state, in ctx, in config));
                case BotAbilityPhase.Windup:
                    return this.Traced(bot, Windup(bot, state, in ctx, in config));
                case BotAbilityPhase.Charge:
                    return this.Traced(bot, Run(bot, state, in ctx, in config));
                default:
                    return this.Traced(bot, BTStatus.Failure);
            }
        }

        static BTStatus TryStart(BotEntityState bot, RaidState state, in RaidContext ctx, in BotTypeConfig config)
        {
            float distance = DistanceToTarget(bot);
            if (state.ElapsedTime < bot.Ability.NextAbilityTime || !BotAbilityMoves.CanStartAttack(bot, in ctx, in config)
                || distance < config.Abilities.ChargeMinDistance || distance > config.Abilities.ChargeMaxDistance)
                return BTStatus.Failure;

            bot.Ability.Enter(BotAbilityPhase.Windup, state.ElapsedTime, config.Abilities.ChargeWindup);
            return Windup(bot, state, in ctx, in config);
        }

        static BTStatus Windup(BotEntityState bot, RaidState state, in RaidContext ctx, in BotTypeConfig config)
        {
            var ability = bot.Ability;
            ability.Direction = BotAbilityMoves.FlatDirection(
                bot.Position, bot.Blackboard.LastKnownTargetPos, bot.FacingDirection);
            bot.DesiredVelocity = Vector3.zero;
            bot.DesiredFacing = ability.Direction;
            bot.Blackboard.DebugStatus = "Dash (windup)";
            if (state.ElapsedTime < ability.PhaseEndTime) return BTStatus.Running;

            BotAbilityMoves.TraceLane(in ctx, bot.Position, ability.Direction,
                Mathf.Max(0f, DistanceToTarget(bot) - config.Abilities.ChargeStopDistance), out ability.Point);
            float length = BotAbilityMoves.FlatDistance(bot.Position, ability.Point);
            // Something is in the way: walk around it.
            if (length < MinLength) return Finish(bot, state, in config);

            ability.Enter(BotAbilityPhase.Charge, state.ElapsedTime, length / config.Abilities.ChargeSpeed + 0.3f);
            return BTStatus.Running;
        }

        static BTStatus Run(BotEntityState bot, RaidState state, in RaidContext ctx, in BotTypeConfig config)
        {
            var ability = bot.Ability;
            float left = BotAbilityMoves.FlatDistance(bot.Position, ability.Point);
            // The target may have come closer meanwhile.
            if (left <= ArriveDistance || state.ElapsedTime >= ability.PhaseEndTime
                || DistanceToTarget(bot) <= config.Abilities.ChargeStopDistance)
                return Finish(bot, state, in config);

            float speed = config.Abilities.ChargeSpeed;
            if (ctx.DeltaTime > 0f) speed = Mathf.Min(speed, left / ctx.DeltaTime);
            bot.SpeedLimit = config.Abilities.ChargeSpeed;
            bot.DesiredVelocity =
                BotAbilityMoves.FlatDirection(bot.Position, ability.Point, ability.Direction) * speed;
            bot.DesiredFacing = ability.Direction;
            bot.Blackboard.DebugStatus = "Dash";
            return BTStatus.Running;
        }

        // Failure hands this very tick to the shooting branch.
        static BTStatus Finish(BotEntityState bot, RaidState state, in BotTypeConfig config)
        {
            bool wounded = state.HealthMap.TryGetValue(bot.Id, out var health)
                           && health.CurrentHp < health.MaxHp * config.Abilities.ChargeRushBelowHp;
            bot.DesiredVelocity = Vector3.zero;
            bot.Ability.Phase = BotAbilityPhase.None;
            bot.Ability.NextAbilityTime =
                state.ElapsedTime + config.Abilities.ChargeCooldown * (wounded ? 0.5f : 1f);
            return BTStatus.Failure;
        }

        static float DistanceToTarget(BotEntityState bot) =>
            BotAbilityMoves.FlatDistance(bot.Position, bot.Blackboard.LastKnownTargetPos);
    }
}
