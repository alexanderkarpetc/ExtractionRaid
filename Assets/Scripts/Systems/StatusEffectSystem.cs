using System.Collections.Generic;
using Constants;
using Dev;
using Session;
using State;
using UnityEngine;

namespace Systems
{
    public static class StatusEffectSystem
    {
        public static void Tick(RaidState state, in RaidContext context)
        {
            HandleCheatBleed(state);

            foreach (var kvp in state.StatusEffects)
            {
                var entityId = kvp.Key;
                var effects = kvp.Value;

                if (!state.HealthMap.TryGetValue(entityId, out var health))
                    continue;
                if (!health.IsAlive) continue;

                for (int i = effects.Count - 1; i >= 0; i--)
                {
                    var effect = effects[i];
                    switch (effect.Type)
                    {
                        case StatusEffectType.Bleeding:
                            TickBleed(effect, health, entityId, state, context);
                            break;
                        case StatusEffectType.Burning:
                            TickBurn(effect, health, entityId, state, context);
                            break;
                    }

                    if (effect.EndTime > 0f && state.ElapsedTime >= effect.EndTime)
                    {
                        effects.RemoveAt(i);
                        context.Events.StatusEffectRemoved(entityId, effect.Type.ToString());
                    }
                    if (!health.IsAlive) break;
                }
            }
        }

        static void TickBleed(StatusEffectInstance effect, HealthState health,
            EId entityId, RaidState state, in RaidContext context)
        {
            if (state.ElapsedTime - effect.LastTickTime < StatusEffectConstants.BleedTickInterval)
                return;

            effect.LastTickTime = state.ElapsedTime;
            float dmg = effect.Level >= 2
                ? StatusEffectConstants.BleedL2DamagePerTick
                : StatusEffectConstants.BleedL1DamagePerTick;

            // Bleed-damage gates for player: GodMode zeroes HP loss but lets the effect
            // keep ticking (icons + popups still meaningful for playtest); IgnoreBleedOnPlayer
            // suppresses the damage event entirely. Bots take bleed normally.
            bool isPlayerVictim = state.PlayerEntity != null && state.PlayerEntity.Id == entityId;
            bool suppressBleedDamage = isPlayerVictim
                && (context.CheatsConfig.GodMode || context.CheatsConfig.IgnoreBleedOnPlayer);

            ApplyTickDamage(effect, health, entityId, state, dmg, suppressBleedDamage, context);
        }

        static void TickBurn(StatusEffectInstance effect, HealthState health,
            EId entityId, RaidState state, in RaidContext context)
        {
            if (state.ElapsedTime - effect.LastTickTime < StatusEffectConstants.BurnTickInterval)
                return;

            effect.LastTickTime = state.ElapsedTime;
            bool godMode = context.CheatsConfig.GodMode && state.PlayerEntity?.Id == entityId;
            ApplyTickDamage(effect, health, entityId, state, StatusEffectConstants.BurnDamagePerTick, godMode, context);
        }

        // isBleed on the events below means "damage over time": a quiet popup and no hit reaction.
        static void ApplyTickDamage(StatusEffectInstance effect, HealthState health, EId entityId,
            RaidState state, float dmg, bool suppressBleedDamage, in RaidContext context)
        {
            if (!suppressBleedDamage)
                DamageSystem.ApplyCombatDamage(state, health, entityId, effect.SourceId, dmg);

            // v2 damage-number: emit bleed-tick popup at entity world position.
            // Skip on suppressed player ticks — popup spamming "3" on full-HP player is noise.
            if (!suppressBleedDamage)
            {
                var bleedPos = ResolveEntityPosition(state, entityId) + Vector3.up * 1f;
                context.Events.DamageNumberSpawned(bleedPos, dmg,
                    isHeadshot: false, isKill: !health.IsAlive,
                    bulletDir: Vector3.up, absorptionRatio: 0f, isBleed: true);
            }

            if (health.IsAlive)
                context.Events.EntityDamaged(entityId, health.CurrentHp, health.MaxHp, isBleed: true);
            else
                context.Events.EntityDied(entityId, effect.SourceId);
        }

        static Vector3 ResolveEntityPosition(RaidState state, EId entityId)
        {
            if (state.PlayerEntity != null && state.PlayerEntity.Id == entityId)
                return state.PlayerEntity.Position;
            for (int i = 0; i < state.Bots.Count; i++)
                if (state.Bots[i].Id == entityId) return state.Bots[i].Position;
            return Vector3.zero;
        }

        static void HandleCheatBleed(RaidState state)
        {
            if (!DevCheats.ForceBleedPlayer) return;
            DevCheats.ForceBleedPlayer = false;

            if (state.PlayerEntity == null) return;
            ApplyEffect(state, state.PlayerEntity.Id, StatusEffectType.Bleeding);
        }

        public static void ApplyEffect(RaidState state, EId entityId, StatusEffectType type, EId sourceId = default)
        {
            if (!state.StatusEffects.TryGetValue(entityId, out var effects))
            {
                effects = new List<StatusEffectInstance>();
                state.StatusEffects[entityId] = effects;
            }

            for (int i = 0; i < effects.Count; i++)
            {
                if (effects[i].Type == type)
                {
                    // Upgrade: L1 → L2 (max level = 2)
                    if (effects[i].Level < 2)
                    {
                        effects[i].Level = 2;
                        effects[i].SourceId = sourceId;
                    }
                    return;
                }
            }

            effects.Add(new StatusEffectInstance
            {
                Type = type,
                SourceId = sourceId,
                Level = 1,
                AppliedTime = state.ElapsedTime,
                LastTickTime = state.ElapsedTime,
            });
        }

        /// <summary>An effect that wears off by itself. Applying it again only extends it.</summary>
        public static void ApplyTimed(RaidState state, EId entityId, StatusEffectType type, EId sourceId,
            float duration, Adapters.IRaidEvents events)
        {
            float endTime = state.ElapsedTime + duration;
            if (state.StatusEffects.TryGetValue(entityId, out var effects))
            {
                foreach (var effect in effects)
                {
                    if (effect.Type != type) continue;
                    if (endTime > effect.EndTime) effect.EndTime = endTime;
                    effect.SourceId = sourceId;
                    return;
                }
            }

            ApplyEffect(state, entityId, type, sourceId);
            effects = state.StatusEffects[entityId];
            effects[effects.Count - 1].EndTime = endTime;
            events.StatusEffectApplied(entityId, type.ToString());
        }

        public static bool IsStunned(RaidState state, EId entityId) =>
            HasEffect(state, entityId, StatusEffectType.Stunned);

        public static void RemoveEffect(RaidState state, EId entityId, StatusEffectType type)
        {
            if (!state.StatusEffects.TryGetValue(entityId, out var effects))
                return;

            for (int i = effects.Count - 1; i >= 0; i--)
            {
                if (effects[i].Type == type)
                {
                    effects.RemoveAt(i);
                    break;
                }
            }
        }

        public static int GetBleedLevel(RaidState state, EId entityId)
        {
            if (!state.StatusEffects.TryGetValue(entityId, out var effects))
                return 0;

            for (int i = 0; i < effects.Count; i++)
            {
                if (effects[i].Type == StatusEffectType.Bleeding)
                    return effects[i].Level;
            }

            return 0;
        }

        public static void DowngradeBleed(RaidState state, EId entityId)
        {
            if (!state.StatusEffects.TryGetValue(entityId, out var effects))
                return;

            for (int i = 0; i < effects.Count; i++)
            {
                if (effects[i].Type == StatusEffectType.Bleeding)
                {
                    if (effects[i].Level >= 2)
                        effects[i].Level = 1;
                    else
                        effects.RemoveAt(i);
                    return;
                }
            }
        }

        public static bool HasEffect(RaidState state, EId entityId, StatusEffectType type)
        {
            if (!state.StatusEffects.TryGetValue(entityId, out var effects))
                return false;

            for (int i = 0; i < effects.Count; i++)
            {
                if (effects[i].Type == type)
                    return true;
            }

            return false;
        }
    }
}
