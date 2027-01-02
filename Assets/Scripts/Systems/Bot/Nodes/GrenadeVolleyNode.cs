using Constants;
using Session;
using State;
using Systems.Bot.BT;
using UnityEngine;

namespace Systems.Bot.Nodes
{
    /// <summary>Throws several grenades around a target that hides, to push it out of cover.</summary>
    public sealed class GrenadeVolleyNode : IBTNode
    {
        const float HiddenAtLeast = 1f;
        const float HiddenAtMost = 6f;
        const float MaxDistance = GrenadeConstants.MaxThrowRange;

        public string Name => "Grenade Volley";

        public BTStatus Tick(BotEntityState bot, RaidState state, in RaidContext ctx, in BotTypeConfig config)
        {
            var ability = bot.Ability;
            var bb = bot.Blackboard;
            var tuning = config.Abilities;
            float now = state.ElapsedTime;

            if (ability.Phase == BotAbilityPhase.None)
            {
                float hidden = now - bb.LastCanSeeTime;
                float distance = BotAbilityMoves.FlatDistance(bot.Position, bb.LastKnownTargetPos);
                if (now < ability.NextVolleyTime || !BotAbilityMoves.IsFree(bot) || !bb.HasTarget || !bb.IsAlert || bb.CanSeeTarget
                    || bb.GrenadesRemaining <= 0 || hidden < HiddenAtLeast || hidden > HiddenAtMost
                    || distance < config.GrenadeMinThrowDist || distance > MaxDistance
                    || !state.HealthMap.TryGetValue(bot.Id, out var health)
                    || health.CurrentHp > health.MaxHp * tuning.VolleyBelowHp)
                    return this.Traced(bot, BTStatus.Failure);

                ability.Enter(BotAbilityPhase.Volley, now, 0f);
                ability.VolleyLeft = tuning.VolleyCount;
                ability.NextThrowTime = now;
            }
            if (ability.Phase != BotAbilityPhase.Volley)
                return this.Traced(bot, BTStatus.Failure);

            bot.DesiredVelocity = Vector3.zero;
            bb.DebugStatus = "Grenade volley";
            if (now >= ability.NextThrowTime)
            {
                var offset = Random.insideUnitCircle * tuning.VolleySpread;
                bot.WantsToThrowGrenade = true;
                bot.GrenadeThrowTarget = bb.LastKnownTargetPos + new Vector3(offset.x, 0f, offset.y);
                ability.NextThrowTime = now + tuning.VolleyInterval;
                ability.VolleyLeft--;
                // GrenadesRemaining drops later this tick, when the throw is executed.
                if (ability.VolleyLeft <= 0 || bb.GrenadesRemaining <= 1)
                {
                    ability.Phase = BotAbilityPhase.None;
                    ability.NextVolleyTime = now + tuning.VolleyCooldown;
                }
            }
            return this.Traced(bot, BTStatus.Running);
        }
    }
}
