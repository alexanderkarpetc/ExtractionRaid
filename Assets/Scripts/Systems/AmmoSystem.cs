using System;
using Constants;
using State;

namespace Systems
{
    public static class AmmoSystem
    {
        /// <summary>
        /// Counts total reserve ammo of the given type across all backpack slots.
        /// </summary>
        public static int CountReserve(InventoryState inventory, string ammoType)
        {
            if (string.IsNullOrEmpty(ammoType)) return 0;
            int total = 0;
            for (int i = 0; i < InventoryState.BackpackSize; i++)
            {
                var item = inventory.Backpack[i];
                if (item != null && item.DefinitionId == ammoType)
                    total += item.StackCount;
            }
            return total;
        }

        /// <summary>
        /// Consumes up to `amount` rounds of the given ammo type from backpack.
        /// Returns actual amount consumed.
        /// </summary>
        public static int ConsumeAmmo(InventoryState inventory, string ammoType, int amount)
        {
            if (string.IsNullOrEmpty(ammoType) || amount <= 0) return 0;

            int remaining = amount;
            for (int i = 0; i < InventoryState.BackpackSize && remaining > 0; i++)
            {
                var item = inventory.Backpack[i];
                if (item == null || item.DefinitionId != ammoType) continue;

                int take = remaining < item.StackCount ? remaining : item.StackCount;
                item.StackCount -= take;
                remaining -= take;

                if (item.StackCount <= 0)
                    inventory.Backpack[i] = null;
            }
            if (remaining < amount) inventory.Version++;
            return amount - remaining;
        }

        /// <summary>Item id of the active rounds: in the magazine, or next to load while it is empty.</summary>
        public static string LoadedId(WeaponEntityState weapon) =>
            string.IsNullOrEmpty(weapon.AmmoId) ? weapon.AmmoType : weapon.AmmoId;

        /// <summary>Definition of the round the weapon fires next. Null when it has no caliber.</summary>
        public static ItemDefinition LoadedRound(WeaponEntityState weapon)
        {
            var id = LoadedId(weapon);
            return string.IsNullOrEmpty(id) ? null : ItemDefinition.Get(id);
        }

        /// <summary>
        /// Shotguns and lever rifles have no removable magazine: rounds go in one at a time.
        /// </summary>
        public static bool LoadsByRound(WeaponEntityState weapon) =>
            weapon.DeliveryDefinition != null && weapon.Stats.MagazineSize > 0
            && (weapon.DeliveryDefinition.Pattern == FiringPattern.Scatter
                || weapon.DeliveryDefinition.Pattern == FiringPattern.LeverAction);

        /// <summary>
        /// Length of one reload step: the whole magazine, or a single round. ReloadTime is always
        /// the time from empty to full.
        /// </summary>
        public static float ReloadStepTime(WeaponEntityState weapon) =>
            LoadsByRound(weapon) ? weapon.Stats.ReloadTime / weapon.Stats.MagazineSize : weapon.Stats.ReloadTime;

        /// <summary>
        /// Called when a reload step finishes. Pulls up to maxRounds from inventory into the magazine.
        /// </summary>
        public static void CompleteReload(WeaponEntityState weapon, InventoryState inventory,
            int maxRounds = int.MaxValue)
        {
            if (string.IsNullOrEmpty(weapon.AmmoType)) return;

            int needed = Math.Min(maxRounds, weapon.Stats.MagazineSize - weapon.AmmoInMagazine);
            if (needed <= 0) return;

            var target = NextReloadId(weapon, inventory);
            if (target == null) return;

            // Only an empty magazine gets another kind, so rounds never mix.
            if (target != LoadedId(weapon)) weapon.AmmoId = target;
            weapon.AmmoInMagazine += ConsumeAmmo(inventory, target, needed);
        }

        /// <summary>
        /// Makes the next kind of round the player carries active. The magazine is emptied into
        /// the backpack, so the weapon has to be reloaded. False when there is nothing to switch to.
        /// </summary>
        public static bool TrySwitch(WeaponEntityState weapon, InventoryState inventory, Func<EId> allocateId)
        {
            var next = NextSwitchId(weapon, inventory);
            if (next == null) return false;

            int left = weapon.AmmoInMagazine;
            if (left > 0) InventorySystem.AddToBackpack(inventory, LoadedId(weapon), left, allocateId);
            weapon.AmmoInMagazine = 0;
            weapon.AmmoId = next;
            return true;
        }

        /// <summary>
        /// Rounds a reload loads: more of the active ones, or, once the magazine is empty and
        /// those have run out, the lowest tier the player still carries. Null = nothing fits.
        /// </summary>
        static string NextReloadId(WeaponEntityState weapon, InventoryState inventory)
        {
            var loaded = LoadedId(weapon);
            if (CountReserve(inventory, loaded) > 0) return loaded;
            if (weapon.AmmoInMagazine > 0) return null;

            for (int tier = 0; tier < AmmoCatalog.TierCount; tier++)
            {
                var id = AmmoCatalog.RoundId(weapon.AmmoType, tier);
                if (CountReserve(inventory, id) > 0) return id;
            }
            return null;
        }

        /// <summary>
        /// Next kind of round of the weapon's caliber the player carries, going up from the
        /// loaded one and wrapping around. Null when there is no other kind, or no room to take
        /// the loaded rounds back.
        /// </summary>
        public static string NextSwitchId(WeaponEntityState weapon, InventoryState inventory)
        {
            if (string.IsNullOrEmpty(weapon.AmmoType)) return null;
            var loaded = LoadedId(weapon);
            if (weapon.AmmoInMagazine > 0 && !HasRoomFor(inventory, loaded, weapon.AmmoInMagazine)) return null;

            int current = Math.Max(1, ItemDefinition.Get(loaded)?.AmmoTier ?? 1) - 1;
            for (int step = 1; step < AmmoCatalog.TierCount; step++)
            {
                var id = AmmoCatalog.RoundId(weapon.AmmoType, (current + step) % AmmoCatalog.TierCount);
                if (CountReserve(inventory, id) > 0) return id;
            }
            return null;
        }

        static bool HasRoomFor(InventoryState inventory, string ammoId, int count)
        {
            int stack = ItemDefinition.Get(ammoId)?.MaxStackSize ?? 0;
            int room = 0;
            for (int i = 0; i < InventoryState.BackpackSize && room < count; i++)
            {
                var item = inventory.Backpack[i];
                if (item == null) room += stack;
                else if (item.DefinitionId == ammoId) room += Math.Max(0, stack - item.StackCount);
            }
            return room >= count;
        }

        /// <summary>
        /// Returns true if the weapon can start reloading (has room in magazine AND has reserve).
        /// </summary>
        public static bool CanReload(WeaponEntityState weapon, InventoryState inventory)
        {
            if (string.IsNullOrEmpty(weapon.AmmoType)) return false;
            if (weapon.AmmoInMagazine >= weapon.Stats.MagazineSize) return false;
            return NextReloadId(weapon, inventory) != null;
        }
    }
}
