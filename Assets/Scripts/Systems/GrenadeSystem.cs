using Constants;
using Session;
using State;
using UnityEngine;

namespace Systems
{
    public static class GrenadeSystem
    {
        public static void Tick(RaidState state, InventoryState inventory, in RaidContext context)
        {
            var player = state.PlayerEntity;
            if (player == null) return;

            var input = context.Input;
            if (input == null) return;

            if (StatusEffectSystem.IsStunned(state, player.Id))
            {
                ExitGrenadeMode(player);
                return;
            }

            var requested = RequestedByQuickSlot(inventory, input.QuickSlotPressed);
            if (requested != null)
            {
                Select(player, inventory, requested);
                return;
            }
            if (input.GrenadePressed)
            {
                Select(player, inventory, NextCarried(player, inventory));
                return;
            }

            if (!player.IsInGrenadeMode) return;

            UpdateTargetDistance(player, input);

            if (input.AttackPressed && !player.GrenadeThrowCharging)
            {
                player.GrenadeThrowCharging = true;
            }

            if (input.AttackJustReleased && player.GrenadeThrowCharging)
            {
                ThrowGrenade(state, player, inventory, context);
                ExitGrenadeMode(player);
            }
        }

        static GrenadeSpec RequestedByQuickSlot(InventoryState inventory, int pressed)
        {
            if (pressed < 0 || pressed >= InventoryState.QuickSlotCount) return null;
            int slot = inventory.QuickSlotBindings[pressed];
            return slot < 0 ? null : GrenadeCatalog.ByItem(inventory.Backpack[slot]?.DefinitionId);
        }

        // The grenade key walks through the carried types and puts the grenade away after the last one.
        static GrenadeSpec NextCarried(PlayerEntityState player, InventoryState inventory)
        {
            int first = player.IsInGrenadeMode ? (int)player.SelectedGrenade + 1 : 0;
            for (int i = first; i < GrenadeCatalog.Count; i++)
            {
                var spec = GrenadeCatalog.Get((GrenadeType)i);
                if (InventorySystem.CountItems(inventory, spec.ItemId) > 0) return spec;
            }
            return null;
        }

        // Null, or the type already in hand, puts the grenade away.
        static void Select(PlayerEntityState player, InventoryState inventory, GrenadeSpec spec)
        {
            bool wasInMode = player.IsInGrenadeMode;
            if (spec == null || (wasInMode && player.SelectedGrenade == spec.Type))
            {
                ExitGrenadeMode(player);
                return;
            }
            if (!wasInMode && (player.IsRolling || player.AreHandsBusy)) return;
            if (InventorySystem.CountItems(inventory, spec.ItemId) == 0) return;

            player.IsInGrenadeMode = true;
            player.GrenadeThrowCharging = false;
            player.SelectedGrenade = spec.Type;
        }

        static void UpdateTargetDistance(PlayerEntityState player, Adapters.IInputAdapter input)
        {
            var aimPoint = input.AimWorldPoint;
            var playerFlat = new Vector3(player.Position.x, 0f, player.Position.z);
            var aimFlat = new Vector3(aimPoint.x, 0f, aimPoint.z);
            float dist = Vector3.Distance(playerFlat, aimFlat);
            player.GrenadeTargetDistance = Mathf.Clamp(dist,
                GrenadeConstants.MinThrowRange, GrenadeConstants.MaxThrowRange);
        }

        /// <summary>Launch velocity that lands the grenade at the given distance from the thrower.</summary>
        public static Vector3 ComputeThrowVelocity(Vector3 horizontalDir, float distance)
        {
            float speed = GrenadeConstants.ComputeThrowSpeed(
                distance - GrenadeConstants.LaunchForward, GrenadeConstants.Gravity.magnitude);

            float rad = GrenadeConstants.UpwardAngle * Mathf.Deg2Rad;
            var throwDir = (horizontalDir * Mathf.Cos(rad) +
                            Vector3.up * Mathf.Sin(rad)).normalized;
            return throwDir * speed;
        }

        static void ThrowGrenade(RaidState state, PlayerEntityState player, InventoryState inventory,
            in RaidContext context)
        {
            var spec = GrenadeCatalog.Get(player.SelectedGrenade);
            if (!InventorySystem.ConsumeOne(inventory, spec.ItemId)) return;

            var aimDir = player.AimDirection;
            if (aimDir.sqrMagnitude < 0.001f)
                aimDir = player.FacingDirection;

            var horizontalDir = new Vector3(aimDir.x, 0f, aimDir.z).normalized;
            Launch(state, player.Id, player.Position, horizontalDir, player.GrenadeTargetDistance, spec, context);
        }

        internal static void Launch(RaidState state, EId ownerId, Vector3 from, Vector3 horizontalDir,
            float distance, GrenadeSpec spec, in RaidContext context)
        {
            var id = state.AllocateEId();
            state.Grenades.Add(GrenadeEntityState.Create(id, ownerId, state.ElapsedTime, spec));
            context.Events.GrenadeSpawned(id, GrenadeConstants.LaunchPoint(from, horizontalDir),
                ComputeThrowVelocity(horizontalDir, distance), spec.Type);
        }

        static void ExitGrenadeMode(PlayerEntityState player)
        {
            player.IsInGrenadeMode = false;
            player.GrenadeThrowCharging = false;
        }

        public static void TickExplosions(RaidState state, in RaidContext context)
        {
            for (int i = state.Grenades.Count - 1; i >= 0; i--)
            {
                var grenade = state.Grenades[i];
                var spec = GrenadeCatalog.Get(grenade.Type);

                if (grenade.ImpactTime < 0f && context.GrenadePositions != null
                    && context.GrenadePositions.HasImpacted(grenade.Id))
                    grenade.ImpactTime = state.ElapsedTime;

                bool impactFuseBurnt = grenade.ImpactTime >= 0f
                    && state.ElapsedTime - grenade.ImpactTime >= spec.ImpactFuse;
                if (!impactFuseBurnt && state.ElapsedTime - grenade.SpawnTime < grenade.FuseTime)
                    continue;

                var pos = context.GrenadePositions?.GetPosition(grenade.Id);
                if (!pos.HasValue)
                {
                    state.Grenades.RemoveAt(i);
                    context.Events.GrenadeDespawned(grenade.Id);
                    continue;
                }

                var explosionPos = pos.Value;
                ApplyExplosion(state, grenade, spec, explosionPos, context);
                if (spec.FireTime > 0f)
                    FireSystem.Ignite(state, grenade.OwnerId, explosionPos, spec, in context);

                context.Events.GrenadeExploded(grenade.Id, explosionPos, grenade.Type);
                context.Events.GrenadeDespawned(grenade.Id);
                state.Grenades.RemoveAt(i);
            }
        }

        static void ApplyExplosion(RaidState state, GrenadeEntityState grenade, GrenadeSpec spec,
            Vector3 center, in RaidContext context)
        {
            if (state.PlayerEntity != null)
                TryHitEntity(state, grenade, spec, state.PlayerEntity.Id,
                    state.PlayerEntity.Position, spec.StunTime, center, context);

            for (int i = 0; i < state.Bots.Count; i++)
            {
                var bot = state.Bots[i];
                if (Bot.BotSquadSystem.AreSquadmates(state, grenade.OwnerId, bot.Id)) continue;

                bool isBoss = bot.Ability != null && !bot.Ability.LeaderId.IsValid;
                bool stunned = TryHitEntity(state, grenade, spec, bot.Id, bot.Position,
                    isBoss ? spec.BossStunTime : spec.StunTime, center, context);
                if (stunned) bot.Ability?.Interrupt();
            }
        }

        /// <summary>Returns true when the target survived and is now stunned.</summary>
        static bool TryHitEntity(RaidState state, GrenadeEntityState grenade, GrenadeSpec spec, EId targetId,
            Vector3 targetPos, float stunTime, Vector3 center, in RaidContext context)
        {
            var dist = Vector3.Distance(center, targetPos);
            if (dist > grenade.ExplosionRadius) return false;

            if (!state.HealthMap.TryGetValue(targetId, out var health)) return false;
            if (!health.IsAlive) return false;

            if (context.Physics != null)
            {
                var eyePos = targetPos + Vector3.up * 1f;
                var explosionEye = center + Vector3.up * 0.2f;
                if (context.Physics.Linecast(
                        explosionEye, eyePos, BotConstants.VisionBlockingMask))
                    return false;
            }

            float falloff = 1f - (dist / grenade.ExplosionRadius);
            float damage = grenade.Damage * falloff;

            bool godModePlayerVictim = context.CheatsConfig.GodMode
                && state.PlayerEntity != null
                && targetId == state.PlayerEntity.Id;

            DamageSystem.ApplyCombatDamage(state, health, targetId, grenade.OwnerId, godModePlayerVictim ? 0f : damage);

            if (!health.IsAlive)
            {
                context.Events.EntityDied(targetId, grenade.OwnerId);
                return false;
            }

            context.Events.EntityDamaged(targetId, health.CurrentHp, health.MaxHp);
            if (stunTime <= 0f) return false;

            StatusEffectSystem.ApplyTimed(state, targetId, StatusEffectType.Stunned, grenade.OwnerId,
                stunTime, context.Events);
            return true;
        }
    }
}
