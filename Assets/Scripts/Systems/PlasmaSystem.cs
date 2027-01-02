using Constants;
using Session;
using State;
using UnityEngine;

namespace Systems
{
    public static class PlasmaSystem
    {
        public static void Impact(RaidState state, ProjectileEntityState shot, Vector3 point,
            EId target, in RaidContext ctx)
        {
            var cfg = ctx.PlasmaConfig;
            float radius = cfg.SingleRadius, splash = cfg.SingleSplash;
            bool pool = false;
            switch (shot.Pattern)
            {
                case FiringPattern.Auto:
                    radius = cfg.AutoRadius;
                    splash = cfg.AutoSplash;
                    if (target.IsValid && AddCharge(state, shot.OwnerId, target, cfg))
                        Detonate(state, shot, point, cfg.BurstRadius, cfg.BurstDamage, false, ctx);
                    break;
                case FiringPattern.Scatter:
                    radius = cfg.ScatterRadius;
                    splash = cfg.ScatterSplash;
                    pool = !target.IsValid;
                    break;
                case FiringPattern.LeverAction:
                    float t = Mathf.InverseLerp(0, cfg.LeverDistance, Vector3.Distance(point, shot.Origin));
                    radius = Mathf.Lerp(cfg.LeverRadius, cfg.LeverMaxRadius, t);
                    splash = Mathf.Lerp(cfg.LeverSplash, cfg.LeverMaxSplash, t);
                    break;
            }
            Detonate(state, shot, point, radius, splash, pool, ctx);
        }

        static bool AddCharge(RaidState state, EId owner, EId target, PlasmaConfig cfg)
        {
            PlasmaCharge charge = null;
            foreach (var entry in state.PlasmaCharges)
                if (entry.Owner == owner && entry.Target == target) { charge = entry; break; }

            if (charge == null)
            {
                charge = new PlasmaCharge { Owner = owner, Target = target };
                state.PlasmaCharges.Add(charge);
            }
            charge.NextDecay = state.ElapsedTime + cfg.DecayInterval;
            if (++charge.Hits < cfg.BurstHits) return false;
            state.PlasmaCharges.Remove(charge);
            return true;
        }

        static void Detonate(RaidState state, ProjectileEntityState shot, Vector3 point,
            float radius, float factor, bool pool, in RaidContext ctx)
        {
            var cfg = ctx.PlasmaConfig;
            var area = new PlasmaArea
            {
                Center = point, Owner = shot.OwnerId, Radius = radius,
                Start = state.ElapsedTime, End = state.ElapsedTime + (pool ? cfg.PoolDuration : .18f),
                NextTick = state.ElapsedTime + cfg.PoolInterval,
                TickDamage = pool ? shot.Damage * cfg.PoolDamage : 0f
            };
            state.PlasmaAreas.Add(area);
            Pulse(state, area, shot.Damage * factor, ctx);
        }

        public static void Tick(RaidState state, in RaidContext ctx)
        {
            for (int i = state.PlasmaCharges.Count - 1; i >= 0; --i)
            {
                var c = state.PlasmaCharges[i];
                while (c.Hits > 0 && c.NextDecay <= state.ElapsedTime)
                {
                    c.Hits--;
                    c.NextDecay += ctx.PlasmaConfig.DecayInterval;
                }
                if (c.Hits == 0 || !state.HealthMap.TryGetValue(c.Target, out var hp) || !hp.IsAlive)
                    state.PlasmaCharges.RemoveAt(i);
            }
            for (int i = state.PlasmaAreas.Count - 1; i >= 0; --i)
            {
                var area = state.PlasmaAreas[i];
                float interval = ctx.PlasmaConfig.PoolInterval;
                while (area.TickDamage > 0 && interval > 0 && area.NextTick <= state.ElapsedTime
                    && area.NextTick <= area.End + .0001f)
                {
                    Pulse(state, area, area.TickDamage, ctx);
                    area.NextTick += interval;
                }
                if (state.ElapsedTime >= area.End) state.PlasmaAreas.RemoveAt(i);
            }
        }

        static void Pulse(RaidState state, PlasmaArea area, float damage, in RaidContext ctx)
        {
            var player = state.PlayerEntity;
            if (player != null)
                Damage(state, area, damage, player.Id, player.Position, ctx);
            foreach (var bot in state.Bots)
                Damage(state, area, damage, bot.Id, bot.Position, ctx);
        }

        static void Damage(RaidState state, PlasmaArea area, float damage, EId id,
            Vector3 position, in RaidContext ctx)
        {
            // Character positions are at the feet, but shots can hit at head height.
            var offset = position - area.Center;
            offset.y = 0;
            float distance = offset.magnitude;
            if (distance >= area.Radius || damage <= 0 ||
                !state.HealthMap.TryGetValue(id, out var hp) || !hp.IsAlive ||
                (ctx.CheatsConfig.GodMode && state.PlayerEntity?.Id == id) ||
                DamageSystem.IsRolling(state, id) || Bot.BotSquadSystem.AreSquadmates(state, area.Owner, id))
                return;
            if (ctx.Physics != null && ctx.Physics.Linecast(area.Center + Vector3.up * .05f,
                    position + Vector3.up, BotConstants.VisionBlockingMask)) return;

            float dealt = damage * (1f - distance / area.Radius);
            DamageSystem.ApplyCombatDamage(state, hp, id, area.Owner, dealt);
            if (hp.IsAlive) ctx.Events.EntityDamaged(id, hp.CurrentHp, hp.MaxHp);
            else ctx.Events.EntityDied(id, area.Owner);
            if (state.PlayerEntity?.Id == area.Owner && id != area.Owner)
            {
                ctx.Events.HitConfirmed(!hp.IsAlive);
                ctx.Events.DamageNumberSpawned(position + Vector3.up, dealt, false, !hp.IsAlive, offset.normalized);
            }
        }
    }
}
