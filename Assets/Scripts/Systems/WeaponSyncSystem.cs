using Adapters;
using ApplicationCore;
using Constants;
using Session;
using State;
using UnityEngine;

namespace Systems
{
    /// <summary>
    /// Keeps player's hotbar slots in sync with the inventory's weapon slots.
    ///
    /// Each weapon inventory item carries its own <see cref="WeaponConfiguration"/>
    /// (attached at spawn time via <see cref="ItemState.CreateWeapon"/> — by loot / bot /
    /// quest spawns or the Builder UI). <see cref="WeaponAssemblySystem.TryAssemble"/>
    /// resolves it into a runtime <see cref="WeaponEntityState"/>.
    ///
    /// Per D7 (ghost-weapon): assembly failure leaves the inventory item untouched,
    /// empties the hotbar slot, and emits <see cref="IRaidEvents.WeaponAssemblyFailed"/>.
    ///
    /// See docs/ai/weapons.md.
    /// </summary>
    public static class WeaponSyncSystem
    {
        public static void Tick(RaidState state, in RaidContext context)
        {
            var player = state.PlayerEntity;
            if (player == null) return;

            var inventory = App.Instance.Player.Inventory;
            int slotCount = PlayerEntityState.HotbarSize;

            for (int i = 0; i < slotCount; i++)
            {
                var invItem = inventory.WeaponSlots[i];
                var hotbarWeapon = player.Hotbar[i];

                if (invItem == null && hotbarWeapon != null)
                {
                    player.Hotbar[i] = null;

                    if (player.SelectedHotbarSlot == i)
                    {
                        player.SelectedHotbarSlot = -1;
                        player.EquippedWeapon = null;
                    }

                    if (player.PendingHotbarSlot == i)
                        player.PendingHotbarSlot = -1;

                    continue;
                }

                if (invItem != null && hotbarWeapon == null)
                {
                    player.Hotbar[i] = BuildWeaponForItem(invItem, context.CoreDefinitions, context.Events);
                    continue;
                }

                if (invItem != null && hotbarWeapon != null
                    && (hotbarWeapon.Id != invItem.Id
                        || hotbarWeapon.ConfigVersion != invItem.WeaponConfigVersion))
                {
                    player.Hotbar[i] = BuildWeaponForItem(invItem, context.CoreDefinitions, context.Events);

                    if (player.SelectedHotbarSlot == i)
                        player.EquippedWeapon = player.Hotbar[i];
                }
            }
        }

        /// <summary>
        /// Copies the live magazines, count and kind of round, back to the equipped items, so a weapon keeps its rounds when
        /// it is stowed, dropped, modified, saved or taken into the next raid. Runs every tick after
        /// shooting. Does not bump WeaponConfigVersion: that would rebuild the weapon on every shot.
        /// </summary>
        public static void WriteBackMagazines(PlayerEntityState player, InventoryState inventory)
        {
            if (player == null || inventory == null) return;

            for (int i = 0; i < PlayerEntityState.HotbarSize; i++)
            {
                var item = inventory.WeaponSlots[i];
                var weapon = player.Hotbar[i];
                if (item == null || weapon == null || !item.HasWeaponConfiguration) continue;
                // A stale pair (item swapped or modified this tick) is rebuilt by the next Tick.
                if (weapon.Id != item.Id || weapon.ConfigVersion != item.WeaponConfigVersion) continue;

                item.WeaponConfiguration.AmmoInMagazine = weapon.AmmoInMagazine;
                item.WeaponConfiguration.AmmoId = weapon.AmmoId;
            }
        }

        /// <summary>
        /// Builds a <see cref="WeaponEntityState"/> for an inventory weapon item via the
        /// assembly pipeline. Returns null on failure (ghost-weapon path per D7): caller
        /// should leave the inventory item in place and treat the hotbar slot as empty.
        ///
        /// Shared by <see cref="Tick"/> and <see cref="PlayerSpawnSystem"/> so initial
        /// hotbar population and ongoing inventory sync use the same code path.
        /// </summary>
        public static WeaponEntityState BuildWeaponForItem(
            ItemState invItem,
            ICoreDefinitionRegistry registry,
            IRaidEvents events)
        {
            if (!invItem.HasWeaponConfiguration)
            {
                events?.WeaponAssemblyFailed(
                    invItem.DefinitionId,
                    $"Inventory item '{invItem.DefinitionId}' has no WeaponConfiguration attached.");
                return null;
            }

            if (registry == null)
            {
                events?.WeaponAssemblyFailed(
                    invItem.DefinitionId,
                    "Core definition registry is not available.");
                return null;
            }

            var config = invItem.WeaponConfiguration;

            if (!WeaponAssemblySystem.TryAssemble(config, registry, out var result, out var reason))
            {
                events?.WeaponAssemblyFailed(invItem.DefinitionId, reason);
                return null;
            }

            // Tier 8.x* — Payload = weapon BASE (root, hand-held), Delivery = BARREL (insert).
            // Composition flow: instantiate basePrefab → insert barrelPrefab into its DeliverySocket.
            // PrefabId mirrors basePrefab.name (event payload string + identity tracking).
            // A payload may author its own pair of models for a delivery (the ballistic pistol).
            result.PayloadDefinition.ResolveModels(result.DeliveryDefinition, out var basePrefab, out var barrelPrefab);
            string prefabId  = basePrefab != null ? basePrefab.name : null;
            if (prefabId != null && result.PayloadDefinition is PlasmaPayloadDefinition)
                prefabId += "_Plasma";

            string caliber = AmmoCatalog.CaliberOf(result.PayloadDefinition?.AmmoType, config.Delivery.DefinitionId);

            return new WeaponEntityState
            {
                Id             = invItem.Id,
                PrefabId       = prefabId,
                BasePrefab     = basePrefab,
                BarrelPrefab   = barrelPrefab,

                PayloadCore        = config.Payload,
                DeliveryCore       = config.Delivery,
                HasExotic          = config.Exotic.HasValue,
                ExoticMod          = config.Exotic ?? default,
                Attachments        = config.Attachments,
                PayloadDefinition  = result.PayloadDefinition,
                DeliveryDefinition = result.DeliveryDefinition,
                ExoticDefinition   = result.ExoticDefinition,

                Stats = result.Stats,

                AmmoType       = caliber,
                AmmoId         = AmmoCatalog.RoundOrStandard(caliber, config.AmmoId),
                ConfigVersion  = invItem.WeaponConfigVersion,
                // Capacity is composed (rarity + attachments), the stored count is authored, so the
                // two can disagree — a Common bot pistol used to spawn holding 12 rounds in a
                // 6-round magazine, and the corpse dropped it that way. Clamp down only: a
                // MagazineSize of 0 means "this weapon doesn't track ammo", not "empty it".
                AmmoInMagazine = result.Stats.MagazineSize > 0
                    ? Mathf.Min(config.AmmoInMagazine, result.Stats.MagazineSize)
                    : config.AmmoInMagazine,

                LastFireTime   = -999f,
                Phase          = WeaponPhase.Ready,
                PhaseStartTime = 0f,
            };
        }
    }
}
