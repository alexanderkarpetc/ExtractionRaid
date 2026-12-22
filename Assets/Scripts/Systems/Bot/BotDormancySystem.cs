using Session;
using State;
using UnityEngine;

namespace Systems.Bot
{
    /// <summary>
    /// Puts idle bots far from the player to sleep. Other bot systems skip sleeping bots and
    /// BotPresenter deactivates their view, so they cost next to nothing. A bot that has a
    /// target, was just damaged or is mid-action stays awake at any distance.
    /// </summary>
    public static class BotDormancySystem
    {
        public static void Tick(RaidState state, in RaidContext ctx)
        {
            var config = ctx.BotDormancyConfig;
            var player = state.PlayerEntity;
            if (config.Enabled && player == null) return;

            float wakeDistance = Mathf.Min(config.WakeDistance, config.SleepDistance);

            for (int i = 0; i < state.Bots.Count; i++)
            {
                var bot = state.Bots[i];
                if (!config.Enabled || bot.IsRemote || IsBusy(bot))
                {
                    bot.IsDormant = false;
                    continue;
                }

                float limit = bot.IsDormant ? wakeDistance : config.SleepDistance;
                bool far = IsFartherThan(bot.Position, player.Position, limit)
                           && (player.ScopeReveal <= 0f
                               || IsFartherThan(bot.Position, player.ScopeCenter, limit));

                if (far && !bot.IsDormant)
                {
                    bot.ClearIntents();
                    bot.Velocity = Vector3.zero;
                    bot.Blackboard.DebugStatus = "Dormant";
                }
                bot.IsDormant = far;
            }
        }

        static bool IsBusy(BotEntityState bot)
        {
            var bb = bot.Blackboard;
            return bb.HasTarget || bb.WasDamaged || bb.SearchEndTime >= 0f
                   || bb.HealCastEndTime >= 0f || bot.IsRolling;
        }

        static bool IsFartherThan(Vector3 a, Vector3 b, float distance)
        {
            var offset = a - b;
            offset.y = 0f;
            return offset.sqrMagnitude > distance * distance;
        }
    }
}
