using Constants;
using Session;
using State;
using Systems.Bot.BT;
using UnityEngine;

namespace Systems.Bot.Nodes
{
    /// <summary>
    /// Escort in a fight. Takes the place the order asks for and shoots on the way. On Assault, or
    /// without a leader, it steps aside and the bot fights by itself. Medics always stay behind the leader.
    /// </summary>
    public sealed class EscortNode : IBTNode
    {
        const float GuardDistance = 2.5f;
        const float GuardSpacing = 1.8f;
        const float FlankDistance = 8f;
        const float FlankAngle = 75f;
        const float RearDistance = 3f;
        const float ArriveDistance = 0.8f;

        readonly ShootNode _shoot = new();

        public string Name => "Escort";

        public BTStatus Tick(BotEntityState bot, RaidState state, in RaidContext ctx, in BotTypeConfig config)
        {
            var leader = BotSquadSystem.FindLeader(state, bot);
            if (leader == null) return this.Traced(bot, BTStatus.Failure);

            bool medic = config.Has(BotBehaviorFlags.HealLeader);
            var order = leader.Ability?.Order ?? SquadOrder.Assault;
            if (order != SquadOrder.Flank) bot.Ability.FlankDone = false;
            if (!medic && (order == SquadOrder.Assault || bot.Ability.FlankDone))
                return this.Traced(bot, BTStatus.Failure);

            var bb = bot.Blackboard;
            // This node keeps the bot away from SearchNode, which normally ends the hunt.
            if (!bb.CanSeeTarget && bb.TimeSinceTargetSeen > config.TargetMemoryDuration)
            {
                bb.ClearTarget();
                return this.Traced(bot, BTStatus.Failure);
            }

            var target = bb.LastKnownTargetPos;
            Vector3 spot;
            if (medic) spot = RearSpot(bot, leader, target);
            else if (order == SquadOrder.Flank) spot = FlankSpot(bot, leader, target);
            else spot = Beside(leader.Position, target, GuardDistance, bot.Ability.SquadSlot);
            if (ctx.NavMesh != null && ctx.NavMesh.SamplePosition(spot, 2f, out var onMesh)) spot = onMesh;

            bool shooting = config.Has(BotBehaviorFlags.Shoot)
                            && _shoot.Tick(bot, state, in ctx, in config) != BTStatus.Failure;
            // The order owns the feet, the shooting only the trigger.
            bool arrived = BotAbilityMoves.MoveTo(bot, in ctx, state.ElapsedTime, spot, config.ChaseSpeed, ArriveDistance);

            // Nobody to shoot at from the flank: go and look until the next order.
            if (arrived && !shooting && !medic && order == SquadOrder.Flank)
            {
                bot.Ability.FlankDone = true;
                return this.Traced(bot, BTStatus.Failure);
            }
            bb.DebugStatus = medic ? "Escort (medic)" : order == SquadOrder.Flank ? "Escort (flank)" : "Escort (guard)";
            return this.Traced(bot, BTStatus.Running);
        }

        public static Vector3 RearSpot(BotEntityState bot, BotEntityState leader, Vector3 target) =>
            Beside(leader.Position, target, -RearDistance, bot.Ability.SquadSlot);

        // Slots 0, 1, 2, 3 stand at one, minus one, two, minus two steps to the side: the middle
        // stays free for the leader to shoot through.
        static Vector3 Beside(Vector3 leader, Vector3 target, float forward, int slot)
        {
            var toTarget = BotAbilityMoves.FlatDirection(leader, target, Vector3.forward);
            var side = new Vector3(toTarget.z, 0f, -toTarget.x);
            float steps = (slot / 2 + 1) * (slot % 2 == 0 ? 1f : -1f);
            return leader + toTarget * forward + side * (steps * GuardSpacing);
        }

        static Vector3 FlankSpot(BotEntityState bot, BotEntityState leader, Vector3 target)
        {
            var toLeader = BotAbilityMoves.FlatDirection(target, leader.Position, Vector3.forward);
            float side = bot.Ability.SquadSlot % 2 == 0 ? 1f : -1f;
            float angle = side * (FlankAngle + bot.Ability.SquadSlot / 2 * 25f);
            return target + Quaternion.Euler(0f, angle, 0f) * toLeader * FlankDistance;
        }
    }

    /// <summary>Medic: runs up behind the wounded leader and heals it. Any hit interrupts the healing.</summary>
    public sealed class HealLeaderNode : IBTNode
    {
        const float LeaderHealthyFraction = 0.98f;

        public string Name => "Heal Leader";

        public BTStatus Tick(BotEntityState bot, RaidState state, in RaidContext ctx, in BotTypeConfig config)
        {
            var leader = BotSquadSystem.FindLeader(state, bot);
            if (leader == null || state.ElapsedTime - bot.Blackboard.LastDamageTime < config.Abilities.HealLeaderPause
                || !state.HealthMap.TryGetValue(leader.Id, out var health)
                || health.CurrentHp >= health.MaxHp * LeaderHealthyFraction)
                return this.Traced(bot, BTStatus.Failure);

            var threat = bot.Blackboard.HasTarget
                ? bot.Blackboard.LastKnownTargetPos : leader.Position + leader.FacingDirection;
            var spot = EscortNode.RearSpot(bot, leader, threat);
            if (ctx.NavMesh != null && ctx.NavMesh.SamplePosition(spot, 2f, out var onMesh)) spot = onMesh;
            BotAbilityMoves.MoveTo(bot, in ctx, state.ElapsedTime, spot, config.ChaseSpeed, 0.8f);

            bot.Blackboard.DebugStatus = "Heal leader";
            if (BotAbilityMoves.FlatDistance(bot.Position, leader.Position) <= config.Abilities.HealLeaderRange)
            {
                bot.WantsToHealLeader = true;
                bot.DesiredFacing = BotAbilityMoves.FlatDirection(bot.Position, leader.Position, bot.FacingDirection);
                bot.Ability.Telegraph = BotTelegraph.HealBeam;
                bot.Ability.TelegraphEnd = leader.Position;
                bot.Ability.TelegraphProgress = 1f;
            }
            return this.Traced(bot, BTStatus.Running);
        }
    }

    /// <summary>Outside a fight the escort walks in a loose ring behind the leader.</summary>
    public sealed class FollowLeaderNode : IBTNode
    {
        const float RowDistance = 2f;
        const float ColumnSpacing = 1.4f;
        const float ArriveDistance = 1f;
        const float CatchUpDistance = 5f;

        public string Name => "Follow Leader";

        public BTStatus Tick(BotEntityState bot, RaidState state, in RaidContext ctx, in BotTypeConfig config)
        {
            var leader = BotSquadSystem.FindLeader(state, bot);
            if (leader == null) return this.Traced(bot, BTStatus.Failure);

            // Velocity, not facing: the leader looks around at every stop.
            var heading = leader.Velocity;
            heading.y = 0f;
            int slot = bot.Ability.SquadSlot;
            bot.Blackboard.DebugStatus = "Follow";
            float distance = BotAbilityMoves.FlatDistance(bot.Position, leader.Position);
            if (heading.sqrMagnitude < 0.01f && distance < CatchUpDistance)
                return this.Traced(bot, BTStatus.Running);

            var forward = heading.sqrMagnitude > 0.01f
                ? heading.normalized : BotAbilityMoves.FlatDirection(bot.Position, leader.Position, Vector3.forward);
            var side = new Vector3(forward.z, 0f, -forward.x);
            var spot = leader.Position - forward * (RowDistance * (slot / 2 + 1))
                       + side * (slot % 2 == 0 ? ColumnSpacing : -ColumnSpacing);
            if (ctx.NavMesh != null && ctx.NavMesh.SamplePosition(spot, 2f, out var onMesh)) spot = onMesh;

            BotAbilityMoves.MoveTo(bot, in ctx, state.ElapsedTime, spot,
                distance > CatchUpDistance ? config.ChaseSpeed : config.PatrolSpeed * 1.2f, ArriveDistance);
            return this.Traced(bot, BTStatus.Running);
        }
    }
}
