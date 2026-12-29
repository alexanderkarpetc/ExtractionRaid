using Constants;
using Session;
using State;
using Systems.Bot.BT;
using UnityEngine;

namespace Systems.Bot.Nodes
{
    /// <summary>Stands and calls reinforcements each time health falls below the next threshold.</summary>
    public sealed class RallyNode : IBTNode
    {
        const int SpotAttempts = 12;
        const float SpotMinRadius = 9f;
        const float SpotMaxRadius = 15f;
        const float MinPlayerDistance = 9f;

        static readonly Vector3[] PathScratch = new Vector3[32];

        public string Name => "Rally";

        public BTStatus Tick(BotEntityState bot, RaidState state, in RaidContext ctx, in BotTypeConfig config)
        {
            var ability = bot.Ability;
            var thresholds = config.Abilities.RallyBelowHp;
            float now = state.ElapsedTime;

            if (ability.Phase == BotAbilityPhase.None)
            {
                if (!config.HasEscort || !bot.Blackboard.HasTarget || thresholds == null
                    || ability.RalliesDone >= thresholds.Length || !BotAbilityMoves.IsFree(bot)
                    || !state.HealthMap.TryGetValue(bot.Id, out var health)
                    || health.CurrentHp > health.MaxHp * thresholds[ability.RalliesDone])
                    return this.Traced(bot, BTStatus.Failure);

                ability.RalliesDone++;
                ability.Enter(BotAbilityPhase.Rally, now, config.Abilities.RallyTime);
                ability.ShowCue(BotCue.Rally, now, config.Abilities.RallyTime + 0.5f);
            }
            if (ability.Phase != BotAbilityPhase.Rally)
                return this.Traced(bot, BTStatus.Failure);

            bot.DesiredVelocity = Vector3.zero;
            bot.Blackboard.DebugStatus = "Rally";
            if (now >= ability.PhaseEndTime)
            {
                ability.Phase = BotAbilityPhase.None;
                // Slots go on after the ones still alive, so newcomers do not share their place.
                for (int i = 0; i < config.Abilities.RallyCount; i++)
                    BotSpawnSystem.SpawnFollower(state, bot, config.Escort[0].TypeId,
                        PickSpot(bot, state, in ctx), ability.SquadAlive + i, ctx.Events, ctx.CoreDefinitions);
            }
            return this.Traced(bot, BTStatus.Running);
        }

        // Behind a wall from the player when there is such a place, so nobody appears in plain sight.
        static Vector3 PickSpot(BotEntityState bot, RaidState state, in RaidContext ctx)
        {
            var fallback = bot.Position;
            if (ctx.NavMesh == null) return fallback;

            var player = state.PlayerEntity != null
                ? state.PlayerEntity.Position : bot.Blackboard.LastKnownTargetPos;
            for (int i = 0; i < SpotAttempts; i++)
            {
                var direction = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                var wanted = bot.Position + direction * Random.Range(SpotMinRadius, SpotMaxRadius);
                if (!ctx.NavMesh.SamplePosition(wanted, 1.5f, out var spot)
                    || BotAbilityMoves.FlatDistance(spot, player) < MinPlayerDistance
                    || ctx.NavMesh.CalculatePath(bot.Position, spot, PathScratch, requireComplete: true) == 0)
                    continue;
                if (ctx.Physics != null && ctx.Physics.IsLineOfSightBlocked(player + Vector3.up * 1.5f,
                        spot + Vector3.up, BotConstants.VisionBlockingMask))
                    return spot;
                fallback = spot;
            }
            return fallback;
        }
    }
}
