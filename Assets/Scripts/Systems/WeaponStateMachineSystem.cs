using ApplicationCore;
using Dev;
using Session;
using State;
using UnityEngine;

namespace Systems
{
    public static class WeaponStateMachineSystem
    {
        public static void Tick(RaidState state, in RaidContext context)
        {
            var player = state.PlayerEntity;
            if (player == null) return;
            if (player.AreHandsBusy) return;
            if (player.IsInMenu) return;

            var weapon = player.EquippedWeapon;
            if (weapon == null)
            {
                ProcessUnarmedPending(player, state, in context);
                return;
            }

            var elapsed = state.ElapsedTime;
            var phaseDuration = elapsed - weapon.PhaseStartTime;
            weapon.ShotTimeCarry = 0f;

            if (context.Input != null && context.Input.SwitchAmmoPressed
                && (weapon.Phase == WeaponPhase.Ready || weapon.Phase == WeaponPhase.Cooldown))
                AmmoSystem.TrySwitch(weapon, App.Instance.Player.Inventory, state.AllocateEId);

            switch (weapon.Phase)
            {
                case WeaponPhase.Ready:
                    if (!TryStartReload(weapon, state.ElapsedTime, in context))
                    {
                        ProcessSwapIntent(player, weapon, state, in context);
                    }
                    break;

                case WeaponPhase.Firing:
                    // The interval runs from the shot, not from this tick, so keep PhaseStartTime.
                    weapon.Phase = WeaponPhase.Cooldown;
                    goto case WeaponPhase.Cooldown;

                case WeaponPhase.Charging:
                    // Swap request cancels charge and starts unequip (consistent with Ready-like phases).
                    if (player.PendingHotbarSlot >= 0)
                    {
                        context.Events.WeaponChargeCancelled(weapon.PrefabId);
                        weapon.Phase = WeaponPhase.Unequipping;
                        weapon.PhaseStartTime = elapsed;
                        context.Events.WeaponUnequipStarted(weapon.PrefabId);
                        break;
                    }

                    // Tau-cannon-style: AttackJustReleased fires a charged shot at the
                    // current charge level (handled by ShootingSystem). Don't cancel here —
                    // ShootingSystem reads the release input and emits the fire pipeline.
                    // Charge completion (full charge auto-fire) лишається disabled — user
                    // must release to discharge, holding past max stays clamped at 1.0.
                    break;

                case WeaponPhase.Bursting:
                    // Swap during burst → cancel remaining shots + start unequip.
                    if (player.PendingHotbarSlot >= 0)
                    {
                        weapon.BurstShotsRemaining = 0;
                        weapon.Phase = WeaponPhase.Unequipping;
                        weapon.PhaseStartTime = elapsed;
                        context.Events.WeaponUnequipStarted(weapon.PrefabId);
                        break;
                    }
                    // Auto-fire driven by ShootingSystem.TickBurst — no input handling here.
                    // ShootingSystem transitions Bursting → Cooldown when shots exhaust.
                    break;

                case WeaponPhase.Cooldown:
                    float effectiveInterval = weapon.Stats.FireInterval / DevCheats.FireRateMultiplier;
                    if (phaseDuration >= effectiveInterval)
                    {
                        // At most one frame, so a pause (menu, healing) can't bank extra shots.
                        weapon.ShotTimeCarry = Mathf.Min(phaseDuration - effectiveInterval, context.DeltaTime);
                        weapon.Phase = WeaponPhase.Ready;
                        weapon.PhaseStartTime = elapsed;
                    }

                    if (weapon.Phase != WeaponPhase.Ready
                        || !TryStartReload(weapon, state.ElapsedTime, in context))
                    {
                        ProcessSwapIntent(player, weapon, state, in context);
                    }
                    break;

                case WeaponPhase.Equipping:
                    if (phaseDuration >= weapon.Stats.EquipTime
                        * context.PlayerProgressionConfig.EquipTimeMultiplier)
                    {
                        weapon.Phase = WeaponPhase.Ready;
                        weapon.PhaseStartTime = elapsed;
                        context.Events.WeaponEquipFinished(weapon.PrefabId);
                    }
                    else
                    {
                        ProcessSwapIntent(player, weapon, state, in context);
                    }

                    break;

                case WeaponPhase.Unequipping:
                    if (phaseDuration >= weapon.Stats.UnequipTime)
                    {
                        CompleteUnequip(player, state, in context);
                    }
                    break;

                case WeaponPhase.Reloading:
                    if (phaseDuration >= ReloadDuration(weapon, in context))
                    {
                        AmmoSystem.CompleteReload(weapon, App.Instance.Player.Inventory);
                        weapon.Phase = WeaponPhase.Ready;
                        weapon.PhaseStartTime = elapsed;
                        context.Events.WeaponReloadFinished(weapon.PrefabId);
                    }
                    else
                    {
                        ProcessSwapIntent(player, weapon, state, in context);
                    }
                    break;
            }
        }

        static float ReloadDuration(WeaponEntityState weapon, in RaidContext context) =>
            weapon.Stats.ReloadTime * context.PlayerProgressionConfig.ReloadTimeMultiplier;

        static bool TryStartReload(WeaponEntityState weapon, float elapsed, in RaidContext context)
        {
            if (context.Input == null || !context.Input.ReloadPressed
                || !AmmoSystem.CanReload(weapon, App.Instance.Player.Inventory)) return false;
            StartReload(weapon, elapsed, in context);
            return true;
        }

        internal static void StartReload(WeaponEntityState weapon, float elapsed, in RaidContext context)
        {
            weapon.Phase = WeaponPhase.Reloading;
            weapon.PhaseStartTime = elapsed;
            context.Events.WeaponReloadStarted(weapon.PrefabId, ReloadDuration(weapon, in context));
        }

        static void ProcessSwapIntent(PlayerEntityState player, WeaponEntityState weapon,
            RaidState state, in RaidContext context)
        {
            if (player.PendingHotbarSlot < 0) return;

            weapon.Phase = WeaponPhase.Unequipping;
            weapon.PhaseStartTime = state.ElapsedTime;
            context.Events.WeaponUnequipStarted(weapon.PrefabId);
        }

        static void CompleteUnequip(PlayerEntityState player, RaidState state, in RaidContext context)
        {
            var pendingSlot = player.PendingHotbarSlot;

            if (pendingSlot >= 0 && pendingSlot == player.SelectedHotbarSlot)
            {
                // Toggle off: go unarmed
                player.SelectedHotbarSlot = -1;
                player.EquippedWeapon = null;
                player.PendingHotbarSlot = -1;
            }
            else if (pendingSlot >= 0)
            {
                var targetWeapon = player.Hotbar[pendingSlot];
                player.SelectedHotbarSlot = pendingSlot;
                player.PendingHotbarSlot = -1;

                if (targetWeapon != null)
                {
                    player.EquippedWeapon = targetWeapon;
                    targetWeapon.Phase = WeaponPhase.Equipping;
                    targetWeapon.PhaseStartTime = state.ElapsedTime;
                    context.Events.WeaponEquipStarted(targetWeapon.PrefabId);
                }
                else
                {
                    player.EquippedWeapon = null;
                }
            }
            else
            {
                // No pending slot (edge case): go unarmed
                player.EquippedWeapon = null;
                player.SelectedHotbarSlot = -1;
            }
        }

        static void ProcessUnarmedPending(PlayerEntityState player, RaidState state, in RaidContext context)
        {
            if (player.PendingHotbarSlot < 0) return;

            var pendingSlot = player.PendingHotbarSlot;
            var targetWeapon = player.Hotbar[pendingSlot];
            player.SelectedHotbarSlot = pendingSlot;
            player.PendingHotbarSlot = -1;

            if (targetWeapon != null)
            {
                player.EquippedWeapon = targetWeapon;
                targetWeapon.Phase = WeaponPhase.Equipping;
                targetWeapon.PhaseStartTime = state.ElapsedTime;
                context.Events.WeaponEquipStarted(targetWeapon.PrefabId);
            }
            else
            {
                player.EquippedWeapon = null;
            }
        }
    }
}
