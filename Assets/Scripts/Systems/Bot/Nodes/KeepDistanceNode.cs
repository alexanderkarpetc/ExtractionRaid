using Constants;
using Session;
using State;
using Systems.Bot.BT;
using UnityEngine;

namespace Systems.Bot.Nodes
{
    /// <summary>
    /// While its escort is alive the boss backs away from a close target and lets the others fight.
    /// Cornered, it stands and shoots.
    /// </summary>
    public sealed class KeepDistanceNode : IBTNode
    {
        const float ProbeDistance = 1.5f;

        readonly ShootNode _shoot = new();

        public string Name => "Keep Distance";

        public BTStatus Tick(BotEntityState bot, RaidState state, in RaidContext ctx, in BotTypeConfig config)
        {
            var bb = bot.Blackboard;
            if (bot.Ability.SquadAlive == 0 || !bb.CanSeeTarget
                || BotAbilityMoves.FlatDistance(bot.Position, bb.LastKnownTargetPos) >= config.Abilities.KeepDistance)
                return this.Traced(bot, BTStatus.Failure);

            var away = BotAbilityMoves.FlatDirection(bb.LastKnownTargetPos, bot.Position, -bot.FacingDirection);
            if (BotAbilityMoves.TraceLane(in ctx, bot.Position, away, ProbeDistance, out _)
                || _shoot.Tick(bot, state, in ctx, in config) == BTStatus.Failure)
                return this.Traced(bot, BTStatus.Failure);

            bot.DesiredVelocity = away * config.MoveSpeed;
            bb.DebugStatus = "Shoot (back off)";
            return this.Traced(bot, BTStatus.Running);
        }
    }
}
