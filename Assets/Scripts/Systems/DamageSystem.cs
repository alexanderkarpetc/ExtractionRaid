using System.Collections.Generic;
using Adapters;
using Session;
using State;
using UnityEngine;

namespace Systems
{
    public static class DamageSystem
    {
        public static void Tick(RaidState state, List<HitSignal> hits, in RaidContext context)
        {
            Tick(state, hits, in context, null);
        }

        public static void Tick(RaidState state, List<HitSignal> hits, in RaidContext context,
            System.Func<float> randomProvider)
        {
            foreach (var hit in hits)
            {
                ProjectileEntityState projectile = null;
                foreach (var p in state.Projectiles)
                {
                    if (p.Id == hit.ProjectileId) { projectile = p; break; }
                }

                if (projectile != null && projectile.OwnerId == hit.TargetId)
                    continue;
                // A piercing shot is still inside the body it just passed through.
                if (projectile != null && projectile.LastPiercedId.Value != 0
                    && projectile.LastPiercedId == hit.TargetId)
                    continue;

                if (!state.HealthMap.TryGetValue(hit.TargetId, out var health))
                    continue;

                if (!health.IsAlive) continue;

                if (IsRolling(state, hit.TargetId))
                    continue;

                // A boss and its escort fight shoulder to shoulder: their shots do not hurt each other.
                if (projectile != null && Bot.BotSquadSystem.AreSquadmates(state, projectile.OwnerId, hit.TargetId))
                {
                    context.Events.ProjectileDespawned(projectile.Id);
                    state.Projectiles.Remove(projectile);
                    continue;
                }

                // GodMode flows through context — see RaidContext.CheatsConfig.
                // Player victim — pipeline runs normally (all VFX/events fire: hit pulse, blood,
                // decals, damage numbers, ragdoll-not-triggered-because-alive). Side-effect mutations
                // (HP, armor durability, bleeding) are gated below; HP damage is zeroed at ApplyDamage.
                // Lets us playtest visual feedback (HUD damage indicators, hit pulse, etc.) without
                // dying every 2 seconds.
                bool godModePlayerVictim = context.CheatsConfig.GodMode
                    && state.PlayerEntity != null
                    && hit.TargetId == state.PlayerEntity.Id;

                bool isHeadshot = hit.TargetedEntityId == hit.TargetId
                                 && hit.TargetedEntityId.Value != 0;

                float damage = hit.Damage;
                if (isHeadshot && projectile != null)
                    damage *= projectile.HeadshotDamageMultiplier;

                // Helmet ricochet check (before armor damage reduction)
                if (projectile?.Archetype != PayloadArchetypeKey.Plasma && isHeadshot && state.ArmorMap.TryGetValue(hit.TargetId, out var ricoSlots))
                {
                    var helmet = ricoSlots.Helmet;
                    float ricochetRoll = randomProvider != null ? randomProvider() : Random.value;
                    if (ArmorSystem.ShouldRicochet(helmet, hit.Penetration, ricochetRoll, context.ArmorConfig.RicochetChance))
                    {
                        // Ricochet: 0 HP damage, full durability damage (absorptionRatio = 1).
                        // GodMode: skip the mutation but still fire visuals below.
                        if (!godModePlayerVictim)
                        {
                            float armorDurDmg = ArmorSystem.CalcArmorDurabilityDamage(hit.ArmorDamage, 1f);
                            ArmorSystem.ApplyDurabilityDamage(helmet, armorDurDmg);

                            if (helmet.IsBroken)
                                context.Events.ArmorBroken(hit.TargetId, isHelmet: true);
                        }

                        var ricochetDir = projectile != null ? projectile.Direction : Vector3.forward;
                        context.Events.ProjectileRicochet(hit.ProjectileId, hit.HitPoint, ricochetDir);

                        // Per-target view feedback (flash, future blood/decal). Fires regardless of owner.
                        context.Events.EntityHit(
                            targetEid:           hit.TargetId,
                            hitPoint:            hit.HitPoint,
                            projectileDirection: ricochetDir,
                            isHeadshot:          true,
                            isRicochet:          true,
                            isKill:              false,
                            absorptionRatio:     1f,
                            archetype:           projectile?.Archetype ?? PayloadArchetypeKey.Ballistic);

                        // Ricochet crosshair feedback (player shots only)
                        if (projectile != null && state.PlayerEntity != null
                            && projectile.OwnerId == state.PlayerEntity.Id)
                        {
                            context.Events.HitConfirmed(isKill: false, isHeadshot: true,
                                absorptionRatio: 1f, isRicochet: true);
                            // v2 damage-number: ricochet word popup (no damage value).
                            context.Events.DamageNumberSpawned(hit.HitPoint, damage: 0f,
                                isHeadshot: false, isKill: false, bulletDir: ricochetDir,
                                absorptionRatio: 1f, isRicochet: true);
                        }

                        // Remove projectile
                        for (int i = state.Projectiles.Count - 1; i >= 0; i--)
                        {
                            if (state.Projectiles[i].Id == hit.ProjectileId)
                            {
                                context.Events.ProjectileDespawned(hit.ProjectileId);
                                state.Projectiles.RemoveAt(i);
                                break;
                            }
                        }
                        continue; // Skip HP damage entirely
                    }
                }

                // Armor damage reduction
                float finalDamage = damage;
                float absorptionRatio = 0f;
                if (state.ArmorMap.TryGetValue(hit.TargetId, out var armorSlots))
                {
                    var result = ArmorSystem.Calculate(damage, hit.Penetration, hit.ArmorDamage,
                        armorSlots, isHeadshot, in context.ArmorConfig);
                    finalDamage = result.HpDamage;
                    absorptionRatio = result.AbsorptionRatio;

                    var armor = ArmorSystem.GetArmorForHit(armorSlots, isHeadshot);
                    // GodMode: skip armor durability damage to keep player armor full mid-playtest;
                    // absorptionRatio still calculated from current armor state so visuals stay representative.
                    if (armor != null && !armor.IsBroken && !godModePlayerVictim)
                    {
                        ArmorSystem.ApplyDurabilityDamage(armor, result.ArmorDurDamage);

                        if (armor.IsBroken)
                            context.Events.ArmorBroken(hit.TargetId, isHelmet: isHeadshot);
                    }
                }

                // GodMode: zero HP damage but keep `finalDamage` value for events/damage-numbers (visual realism).
                var attackerId = projectile?.OwnerId ?? EId.None;
                ApplyCombatDamage(state, health, hit.TargetId, attackerId, godModePlayerVictim ? 0f : finalDamage);

                // Stagger application (B.4 hit reaction). Only on bots that survived;
                // dead targets handled by ragdoll layer. Tier picked from damage fraction:
                //   light (default) | heavy (>= threshold × MaxHp) | headshot (always heaviest).
                if (health.IsAlive && context.StaggerConfig.Enabled)
                    ApplyStagger(state, hit.TargetId, finalDamage, isHeadshot, in context);

                // Bleed roll (ignores armor, per hit signal = per pellet for shotgun).
                // GodMode no longer gates apply — bleed accumulates so HUD/worldspace icons
                // show on player too; tick damage in StatusEffectSystem is gated by GodMode.
                // IgnoreBleedOnPlayer is the explicit kill switch (test isolation).
                bool isPlayerVictim = state.PlayerEntity != null && hit.TargetId == state.PlayerEntity.Id;
                bool ignoreBleedApply = isPlayerVictim && context.CheatsConfig.IgnoreBleedOnPlayer;
                if (health.IsAlive && hit.BleedChance > 0f && !ignoreBleedApply)
                {
                    float bleedRoll = randomProvider != null ? randomProvider() : Random.value;
                    if (bleedRoll < hit.BleedChance)
                    {
                        StatusEffectSystem.ApplyEffect(state, hit.TargetId, StatusEffectType.Bleeding, attackerId);
                        context.Events.StatusEffectApplied(hit.TargetId, "Bleeding");
                    }
                }

                if (health.IsAlive)
                    context.Events.EntityDamaged(hit.TargetId, health.CurrentHp, health.MaxHp);
                else
                {
                    // Capture victim's movement velocity so ragdoll inherits momentum.
                    // Bot is removed from state.Bots later у frame (ProcessDeathEvents),
                    // so RagdollPresenter LateTick can't read it directly. Pack у event.
                    Vector3 victimVelocity = Vector3.zero;
                    for (int i = 0; i < state.Bots.Count; i++)
                    {
                        if (state.Bots[i].Id == hit.TargetId)
                        {
                            victimVelocity = state.Bots[i].Velocity;
                            break;
                        }
                    }

                    context.Events.EntityDied(
                        hit.TargetId,
                        projectile != null ? projectile.OwnerId  : default,
                        hit.HitPoint,
                        projectile != null ? projectile.Direction : Vector3.forward,
                        finalDamage,
                        isHeadshot,
                        victimVelocity);
                }

                // Per-target view feedback (flash, future blood/decal). Fires regardless of owner.
                var hitDir = projectile != null ? projectile.Direction : Vector3.forward;
                var hitArchetype = projectile?.Archetype ?? PayloadArchetypeKey.Ballistic;
                context.Events.EntityHit(
                    targetEid:           hit.TargetId,
                    hitPoint:            hit.HitPoint,
                    projectileDirection: hitDir,
                    isHeadshot:          isHeadshot,
                    isRicochet:          false,
                    isKill:              !health.IsAlive,
                    absorptionRatio:     absorptionRatio,
                    archetype:           hitArchetype);

                if (projectile != null && state.PlayerEntity != null
                    && projectile.OwnerId == state.PlayerEntity.Id)
                {
                    context.Events.HitConfirmed(isKill: !health.IsAlive, isHeadshot: isHeadshot,
                        absorptionRatio: absorptionRatio);
                    context.Events.DamageNumberSpawned(hit.HitPoint, finalDamage, isHeadshot, !health.IsAlive,
                        hitDir,
                        absorptionRatio: absorptionRatio);
                }

                for (int i = state.Projectiles.Count - 1; i >= 0; i--)
                {
                    var proj = state.Projectiles[i];
                    if (proj.Id == hit.ProjectileId)
                    {
                        string hitBase = hit.TargetedEntityId == hit.TargetId
                            && hit.TargetedEntityId.Value != 0
                                ? "head" : "body";
                        string hitType = $"{hitBase}:{absorptionRatio:F2}";
                        // Pass projectile direction (not surface normal) so blood VFX can
                        // orient splash back toward the shooter. BulletHoleDecalPresenter
                        // still filters out body/head hits via StringPayload, тому передача
                        // non-zero direction here безпечна для wall decal logic.
                        context.Events.ProjectileHit(hit.ProjectileId, hit.HitPoint, proj.Direction, hitType, proj.Archetype);
                        if (proj.Archetype == PayloadArchetypeKey.Plasma)
                            PlasmaSystem.Impact(state, proj, hit.HitPoint, hit.TargetId, in context);
                        if (proj.PierceRemaining > 0)
                        {
                            proj.PierceRemaining--;
                            proj.LastPiercedId = hit.TargetId;
                            break;
                        }
                        context.Events.ProjectileDespawned(hit.ProjectileId);
                        state.Projectiles.RemoveAt(i);
                        break;
                    }
                }
            }
        }

        internal static bool IsRolling(RaidState state, EId targetId)
        {
            if (state.PlayerEntity != null && targetId == state.PlayerEntity.Id)
                return state.PlayerEntity.IsRolling;

            for (int i = 0; i < state.Bots.Count; i++)
            {
                if (state.Bots[i].Id == targetId)
                    return state.Bots[i].IsRolling;
            }

            return false;
        }

        static void ApplyStagger(RaidState state, EId targetId, float damage, bool isHeadshot,
                                 in RaidContext context)
        {
            BotEntityState bot = null;
            for (int i = 0; i < state.Bots.Count; i++)
            {
                if (state.Bots[i].Id == targetId) { bot = state.Bots[i]; break; }
            }
            if (bot == null) return;
            if (!state.HealthMap.TryGetValue(targetId, out var hp) || hp.MaxHp <= 0f) return;

            float duration;
            if (isHeadshot)
                duration = context.StaggerConfig.DurationHeadshot;
            else if (damage / hp.MaxHp >= context.StaggerConfig.HeavyDamageThreshold)
                duration = context.StaggerConfig.DurationHeavy;
            else
                duration = context.StaggerConfig.DurationLight;

            float candidate = context.Time.Time + duration;
            if (candidate > bot.StaggerEndTime)
                bot.StaggerEndTime = candidate;
        }

        internal static void ApplyCombatDamage(RaidState state, HealthState health, EId target,
            EId source, float damage)
        {
            float before = health.CurrentHp;
            ApplyDamage(health, damage);
            if (!source.IsValid || state.PlayerEntity?.Id != source || source == target ||
                before <= health.CurrentHp) return;

            // Only real enemy HP lost counts. Exclude armor, excess damage and breakable props.
            foreach (var bot in state.Bots)
            {
                if (bot.Id != target) continue;
                state.PlayerDamageDealt += before - health.CurrentHp;
                if (!health.IsAlive) state.PlayerKills++;
                break;
            }
        }

        public static void ApplyDamage(HealthState health, float damage)
        {
            if (!health.IsAlive) return;

            health.CurrentHp = Mathf.Max(0f, health.CurrentHp - damage);

            if (health.CurrentHp <= 0f)
                health.IsAlive = false;
        }

        /// <summary>
        /// Editor playtest action: damages the current player but never below 1 HP.
        /// Deliberately bypasses GodMode so healing can be tested without changing cheat settings.
        /// </summary>
        public static bool ApplyPlayerTestDamage(RaidState state, float damage, IRaidEvents events)
        {
            if (state?.PlayerEntity == null || events == null || damage <= 0f) return false;

            EId playerId = state.PlayerEntity.Id;
            if (!state.HealthMap.TryGetValue(playerId, out var health) || !health.IsAlive) return false;

            float appliedDamage = Mathf.Min(damage, Mathf.Max(0f, health.CurrentHp - 1f));
            if (appliedDamage <= 0f) return false;

            ApplyDamage(health, appliedDamage);
            events.EntityDamaged(playerId, health.CurrentHp, health.MaxHp);
            return true;
        }

        /// <summary>
        /// Kills an entity outright with no attacker — environment deaths (raid clock running out,
        /// later: gas, out-of-bounds). Emits the same <c>EntityDied</c> the combat path does, so the
        /// whole downstream pipeline works unchanged: ragdoll, loot drop, and for the player
        /// <c>RaidSession.ProcessDeathEvents</c> → <c>RaidOutcome.KIA</c> → gear wipe on
        /// <c>App.EndRaid</c>. No <c>EntityHit</c> is fired — there is no impact to render, and blood
        /// from a nonexistent bullet would read as a bug.
        ///
        /// Deliberately ignores GodMode: that cheat exists to survive combat, not to stop the clock.
        /// To play without a deadline, set the duration to 0 (Dev Cheats → ⏱ Raid).
        /// Returns false when the entity has no health entry or is already dead.
        /// </summary>
        public static bool KillEntity(RaidState state, EId targetId, in RaidContext context)
        {
            if (!state.HealthMap.TryGetValue(targetId, out var health)) return false;
            if (!health.IsAlive) return false;

            float lethal = health.CurrentHp;
            ApplyDamage(health, lethal);

            context.Events.EntityDied(
                targetId, EId.None, Vector3.zero, Vector3.down, lethal,
                isHeadshot: false, victimVelocity: Vector3.zero);
            return true;
        }

        /// <summary>
        /// Direct contact damage entrypoint for melee attacks (Horde-mode zombies).
        /// Skips the projectile / armor / bleed pipeline — raw HP delta + matching
        /// view-feedback events. Bypasses GodMode на attackers тому що GodMode у
        /// projectile path checks player as victim only; we mirror that здесь.
        /// </summary>
        public static void ApplyMeleeDamage(RaidState state, EId targetId, float damage,
            EId attackerId, Vector3 hitPoint, Vector3 hitDirection, in RaidContext context)
        {
            if (damage <= 0f) return;
            if (!state.HealthMap.TryGetValue(targetId, out var health)) return;
            if (!health.IsAlive) return;

            // GodMode visual passthrough (mirrors the projectile branch in Tick): do NOT early-return
            // on the godmode player — zero the HP damage but still fire every feedback event
            // (EntityHit / EntityDamaged → flash, blood, HUD damage vignette, flinch). Otherwise melee
            // bots (horde zombies) show no feedback under the user's permanent GodMode while ranged do.
            // ApplyStagger is a no-op vs the player (it only staggers state.Bots entries) → no lock risk.
            bool godModePlayerVictim = context.CheatsConfig.GodMode
                && state.PlayerEntity != null && targetId == state.PlayerEntity.Id;

            ApplyCombatDamage(state, health, targetId, attackerId, godModePlayerVictim ? 0f : damage);

            // Stagger surviving targets symmetrically с проектильною гілкою.
            if (health.IsAlive && context.StaggerConfig.Enabled)
                ApplyStagger(state, targetId, godModePlayerVictim ? 0f : damage, isHeadshot: false, in context);

            if (health.IsAlive)
                context.Events.EntityDamaged(targetId, health.CurrentHp, health.MaxHp);
            else
            {
                Vector3 victimVelocity = Vector3.zero;
                for (int i = 0; i < state.Bots.Count; i++)
                {
                    if (state.Bots[i].Id == targetId)
                    {
                        victimVelocity = state.Bots[i].Velocity;
                        break;
                    }
                }
                context.Events.EntityDied(
                    targetId, attackerId, hitPoint, hitDirection, damage,
                    isHeadshot: false, victimVelocity);
            }

            // Per-target view feedback — flash, blood decal route through this event.
            context.Events.EntityHit(
                targetEid:           targetId,
                hitPoint:            hitPoint,
                projectileDirection: hitDirection,
                isHeadshot:          false,
                isRicochet:          false,
                isKill:              !health.IsAlive,
                absorptionRatio:     0f);
        }
    }
}
