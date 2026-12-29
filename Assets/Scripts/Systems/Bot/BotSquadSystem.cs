using Constants;
using Session;
using State;
using UnityEngine;

namespace Systems.Bot
{
    /// <summary>
    /// Keeps a boss and its escort together: shares the target between them, gives orders,
    /// frees the escort when the leader dies and enrages the leader when the escort does.
    /// Runs between perception and the behavior trees.
    /// </summary>
    public static class BotSquadSystem
    {
        const float OrderCueTime = 1.8f;
        const float EnrageCueTime = 2.5f;
        // A new position further than this restarts a search that was already running.
        const float TargetMovedDistance = 1f;

        public static void Tick(RaidState state, in RaidContext ctx)
        {
            for (int i = 0; i < state.Bots.Count; i++)
            {
                var bot = state.Bots[i];
                if (bot.Ability == null || bot.IsRemote) continue;

                // Without the leader the escort goes on as ordinary bots.
                if (bot.Ability.LeaderId.IsValid && !IsAlive(state, bot.Ability.LeaderId))
                    bot.Ability.LeaderId = EId.None;

                if (IsAlive(state, bot.Id) && BotConstants.TryGetConfig(bot.TypeId, out var config)
                    && config.HasEscort)
                    TickLeader(state, bot, in ctx, in config);
            }
        }

        static void TickLeader(RaidState state, BotEntityState leader, in RaidContext ctx, in BotTypeConfig config)
        {
            var ability = leader.Ability;
            ability.SquadAlive = 0;
            var spotter = CanReport(leader) ? leader : null;
            for (int i = 0; i < state.Bots.Count; i++)
            {
                var bot = state.Bots[i];
                if (!Follows(bot, leader.Id) || !IsAlive(state, bot.Id)) continue;
                ability.SquadAlive++;
                if (spotter == null && CanReport(bot)) spotter = bot;
            }

            if (spotter != null)
            {
                ShareTarget(spotter, leader);
                for (int i = 0; i < state.Bots.Count; i++)
                    if (Follows(state.Bots[i], leader.Id)) ShareTarget(spotter, state.Bots[i]);
            }

            if (ability.SquadAlive > 0)
            {
                ability.HadSquad = true;
                ability.Enraged = false; // reinforcements came
                if (config.Has(BotBehaviorFlags.SquadOrders)) TickOrders(leader, state.ElapsedTime, in config);
                return;
            }

            if (!ability.HadSquad || ability.Enraged) return;
            ability.Enraged = true;
            leader.Blackboard.Aggression = Mathf.Max(leader.Blackboard.Aggression, config.Abilities.EnragedAggression);
            ability.ShowCue(BotCue.Enraged, state.ElapsedTime, EnrageCueTime);
        }

        static void TickOrders(BotEntityState leader, float now, in BotTypeConfig config)
        {
            var ability = leader.Ability;
            if (!leader.Blackboard.HasTarget || !leader.Blackboard.IsAlert)
            {
                // Every fight opens with the escort in front of the boss.
                ability.Order = SquadOrder.Guard;
                ability.NextOrderTime = 0f;
                return;
            }

            if (ability.NextOrderTime > 0f)
            {
                if (now < ability.NextOrderTime) return;
                // One of the other two orders.
                ability.Order = (SquadOrder)(((int)ability.Order + Random.Range(1, 3)) % 3);
            }
            else ability.Order = SquadOrder.Guard;

            var interval = config.Abilities.OrderInterval;
            ability.NextOrderTime = now + Random.Range(interval.x, interval.y);
            ability.ShowCue(ability.Order switch
            {
                SquadOrder.Guard => BotCue.OrderGuard,
                SquadOrder.Flank => BotCue.OrderFlank,
                _                => BotCue.OrderAssault,
            }, now, OrderCueTime);
        }

        static bool CanReport(BotEntityState bot) =>
            bot.Blackboard.HasTarget && bot.Blackboard.CanSeeTarget && bot.Blackboard.IsAlert;

        // A called-out position is not sight: the bot still has to find the target to shoot.
        static void ShareTarget(BotEntityState from, BotEntityState to)
        {
            var source = from.Blackboard;
            var bb = to.Blackboard;
            if (ReferenceEquals(from, to) || bb.CanSeeTarget) return;

            var position = source.LastKnownTargetPos;
            if (!bb.HasTarget || (position - bb.LastKnownTargetPos).sqrMagnitude > TargetMovedDistance * TargetMovedDistance)
                bb.SearchEndTime = -1f;

            var offset = position - to.Position;
            offset.y = 0f;
            bb.HasTarget = true;
            bb.TargetEId = source.TargetEId;
            bb.LastKnownTargetPos = position;
            bb.DistanceToTarget = offset.magnitude;
            bb.TimeSinceTargetSeen = 0f;
        }

        /// <summary>True for two different bots of one boss squad.</summary>
        public static bool AreSquadmates(RaidState state, EId a, EId b)
        {
            if (a == b) return false;
            var first = Find(state, a);
            var second = first?.Ability == null ? null : Find(state, b);
            return second?.Ability != null && LeaderOf(first) == LeaderOf(second);
        }

        public static BotEntityState FindLeader(RaidState state, BotEntityState bot)
        {
            if (bot.Ability == null || !bot.Ability.LeaderId.IsValid || !IsAlive(state, bot.Ability.LeaderId))
                return null;
            return Find(state, bot.Ability.LeaderId);
        }

        static EId LeaderOf(BotEntityState bot) =>
            bot.Ability.LeaderId.IsValid ? bot.Ability.LeaderId : bot.Id;

        static bool Follows(BotEntityState bot, EId leader) =>
            bot.Ability != null && bot.Ability.LeaderId == leader;

        static bool IsAlive(RaidState state, EId id) =>
            state.HealthMap.TryGetValue(id, out var health) && health.IsAlive;

        static BotEntityState Find(RaidState state, EId id)
        {
            for (int i = 0; i < state.Bots.Count; i++)
                if (state.Bots[i].Id == id) return state.Bots[i];
            return null;
        }
    }
}
