using System;
using System.Collections.Generic;
using Adapters;
using Constants;
using State;

namespace Systems
{
    /// <summary>
    /// Stateless rules for installing / removing weapon attachments on a built weapon's
    /// <see cref="WeaponConfiguration.Attachments"/>, with a loot-gated, recoverable supply:
    /// installing consumes one unit of the mod from the backpack, or from the stash when the caller
    /// passes it; removing or swapping returns the displaced mod to the backpack (blocked when full). Shared by the attachment editor
    /// (<c>AttachmentEditorPresenter</c>) and inventory drag-drop install so the behaviour is
    /// single-sourced.
    ///
    /// The slot is derived from the mod definition; <see cref="CanInstall"/> gates on the
    /// rarity-unlocked slot (<see cref="AttachmentSlots"/>) AND the mod's CompatibleArchetype
    /// (P3). Mutations bump <see cref="ItemState.WeaponConfigVersion"/> (D6 live equipped-weapon
    /// resync) and <see cref="InventoryState.Version"/>.
    /// </summary>
    public static class AttachmentInstallSystem
    {
        /// <summary>Resolves an item/mod id to its attachment definition (item id == SO id), or null.</summary>
        public static AttachmentDefinition Resolve(ICoreDefinitionRegistry registry, string modId)
        {
            if (registry == null || string.IsNullOrEmpty(modId)) return null;
            return registry.TryGetAttachment(modId, out var def) ? def : null;
        }

        /// <summary>
        /// Whether <paramref name="weapon"/> can currently accept <paramref name="modDef"/> —
        /// the drop-target / cross-highlight predicate: the mod's slot must be unlocked at the
        /// weapon's core rarity AND the mod's CompatibleArchetype (if any) must match. Allows a
        /// swap (occupied slot) — see <see cref="CanInstallIntoFreeSlot"/> for the add-only check.
        /// </summary>
        public static bool CanInstall(ItemState weapon, AttachmentDefinition modDef, ICoreDefinitionRegistry registry)
        {
            if (weapon == null || !weapon.HasWeaponConfiguration || modDef == null) return false;
            // Rarity-scaled: the mod's slot must be unlocked on this weapon …
            if (!AttachmentSlots.IsUnlocked(weapon, modDef.Slot)) return false;
            // … and the mod's archetype restriction (if any) must match.
            return ArchetypeMatches(weapon, modDef, registry);
        }

        /// <summary>
        /// Like <see cref="CanInstall"/> but additionally requires the mod's slot to be
        /// <b>empty</b> — i.e. the mod can be added without displacing an existing one.
        /// Used by the inventory cross-highlight ("can fill" vs "would swap").
        /// </summary>
        public static bool CanInstallIntoFreeSlot(ItemState weapon, AttachmentDefinition modDef, ICoreDefinitionRegistry registry)
        {
            return CanInstall(weapon, modDef, registry) && !InstalledIn(weapon, modDef.Slot).HasValue;
        }

        /// <summary>
        /// Whether <paramref name="modDef"/>'s <see cref="AttachmentDefinition.CompatibleArchetype"/>
        /// restriction is satisfied by this weapon. Empty token = universal. Otherwise the token
        /// must (case-insensitively) match the weapon's payload archetype, the delivery form-factor,
        /// or the delivery firing pattern (e.g. "Laser", "Shotgun", "Scatter", "Auto").
        /// </summary>
        public static bool ArchetypeMatches(ItemState weapon, AttachmentDefinition modDef, ICoreDefinitionRegistry registry)
        {
            if (modDef == null) return false;
            var token = modDef.CompatibleArchetype;
            if (string.IsNullOrEmpty(token)) return true; // universal
            if (weapon == null || !weapon.HasWeaponConfiguration || registry == null) return false;

            var cfg = weapon.WeaponConfiguration;
            if (registry.TryGetPayload(cfg.Payload.DefinitionId, out var p) && p != null
                && string.Equals(token, p.Archetype, StringComparison.OrdinalIgnoreCase))
                return true;

            if (registry.TryGetDelivery(cfg.Delivery.DefinitionId, out var d) && d != null)
            {
                if (string.Equals(token, d.FormFactor, StringComparison.OrdinalIgnoreCase)) return true;
                if (string.Equals(token, d.Pattern.ToString(), StringComparison.OrdinalIgnoreCase)) return true;
            }

            return false;
        }

        /// <summary>The attachment installed in <paramref name="slot"/> on this weapon, or null.</summary>
        public static AttachmentInstance? InstalledIn(ItemState weapon, AttachmentSlot slot)
        {
            if (weapon == null || !weapon.HasWeaponConfiguration) return null;
            var arr = weapon.WeaponConfiguration.Attachments;
            if (arr == null) return null;
            for (int i = 0; i < arr.Length; i++)
                if (arr[i].Slot == slot && !string.IsNullOrEmpty(arr[i].DefinitionId))
                    return arr[i];
            return null;
        }

        /// <summary>
        /// Installs <paramref name="modId"/> (slot derived from its definition), consuming one
        /// unit (backpack first, then <paramref name="stash"/>, which is null when out of reach) and
        /// swapping + returning any displaced mod to the backpack. Returns false
        /// (with a reason in <paramref name="error"/>) when the weapon/mod is invalid, the
        /// player doesn't own the mod, the mod is already installed, or a swap can't be returned.
        /// </summary>
        public static bool Install(ItemState weapon, ICoreDefinitionRegistry registry,
                                   InventoryState inventory, Func<EId> allocateEId,
                                   string modId, out string error, IRaidEvents events = null,
                                   List<ItemState> stash = null)
        {
            error = null;
            if (weapon == null || !weapon.HasWeaponConfiguration) return false;
            var def = Resolve(registry, modId);
            if (def == null) return false;

            var slot = def.Slot;
            if (!CanInstall(weapon, def, registry))
            {
                error = AttachmentSlots.IsUnlocked(weapon, slot)
                    ? "Not compatible with this weapon."
                    : "Slot is locked at this rarity.";
                return false;
            }

            var prev = InstalledIn(weapon, slot);
            if (prev.HasValue && prev.Value.DefinitionId == modId) return false; // already installed

            // Loot-gated: must own the mod to install it.
            // A stashed mod is taken only at the end, so a failed install has nothing to undo there.
            bool fromStash = !ConsumeFromBackpack(inventory, modId);
            if (fromStash && (inventory == null || BuildingSystem.GetAvailable(inventory, stash, modId) <= 0))
            {
                error = "You don't own this mod.";
                return false;
            }

            // Swap: the displaced mod goes back to the backpack. If there's no room, roll the
            // consume back and abort so nothing is lost.
            if (prev.HasValue && !string.IsNullOrEmpty(prev.Value.DefinitionId))
            {
                if (!ReturnToBackpack(inventory, prev.Value.DefinitionId, allocateEId))
                {
                    if (!fromStash) ReturnToBackpack(inventory, modId, allocateEId); // undo the consume
                    error = "Backpack full — free a slot to swap this mod.";
                    return false;
                }
            }

            var next = WithSlot(weapon.WeaponConfiguration.Attachments, slot, new AttachmentInstance(slot, modId));
            if (!UnloadExcessRounds(weapon, next, registry, inventory, allocateEId))
            {
                // Undo the swap, so neither mods nor rounds are lost.
                if (prev.HasValue) ConsumeFromBackpack(inventory, prev.Value.DefinitionId);
                if (!fromStash) ReturnToBackpack(inventory, modId, allocateEId);
                error = NoRoomForRounds;
                return false;
            }

            if (fromStash) BuildingSystem.ConsumeOneBackpackFirst(inventory, stash, modId);
            weapon.WeaponConfiguration.Attachments = next;
            weapon.WeaponConfigVersion++;
            events?.AttachmentInstalled();
            return true;
        }

        /// <summary>
        /// Removes the mod in <paramref name="slot"/> and returns it to the backpack
        /// (recoverable). Returns false when the slot is empty or the backpack is full.
        /// </summary>
        public static bool Remove(ItemState weapon, ICoreDefinitionRegistry registry,
                                  InventoryState inventory, Func<EId> allocateEId, AttachmentSlot slot, out string error,
                                  IRaidEvents events = null)
        {
            error = null;
            if (weapon == null || !weapon.HasWeaponConfiguration) return false;

            var prev = InstalledIn(weapon, slot);
            if (!prev.HasValue || string.IsNullOrEmpty(prev.Value.DefinitionId)) return false;

            // Recoverable: the mod returns to the backpack. Blocked when there's no room.
            if (!ReturnToBackpack(inventory, prev.Value.DefinitionId, allocateEId))
            {
                error = "Backpack full — free a slot to detach this mod.";
                return false;
            }

            var next = WithSlot(weapon.WeaponConfiguration.Attachments, slot, null);
            if (!UnloadExcessRounds(weapon, next, registry, inventory, allocateEId))
            {
                ConsumeFromBackpack(inventory, prev.Value.DefinitionId);
                error = NoRoomForRounds;
                return false;
            }

            weapon.WeaponConfiguration.Attachments = next;
            weapon.WeaponConfigVersion++;
            events?.AttachmentRemoved();
            return true;
        }

        const string NoRoomForRounds = "Backpack full — free a slot for the rounds in the magazine.";

        // When the new attachments shrink the magazine, moves the loaded rounds that no longer fit
        // to the backpack. Returns false, changing nothing, when they don't all fit there.
        static bool UnloadExcessRounds(ItemState weapon, AttachmentInstance[] next,
            ICoreDefinitionRegistry registry, InventoryState inventory, Func<EId> allocateEId)
        {
            var config = weapon.WeaponConfiguration;
            if (!WeaponAssemblySystem.TryAssemble(config, registry, out var before, out _)) return true;
            config.Attachments = next;
            if (!WeaponAssemblySystem.TryAssemble(config, registry, out var after, out _)) return true;

            string ammoId = AmmoCatalog.RoundOrStandard(
                AmmoCatalog.CaliberOf(after.PayloadDefinition.AmmoType, config.Delivery.DefinitionId), config.AmmoId);
            var ammo = string.IsNullOrEmpty(ammoId) ? null : ItemDefinition.Get(ammoId);
            // Authored counts can exceed the capacity; those extra rounds were never loaded.
            int loaded = Math.Min(config.AmmoInMagazine, before.Stats.MagazineSize);
            int excess = loaded - after.Stats.MagazineSize;
            if (ammo == null || excess <= 0) return true;

            int room = 0;
            for (int i = 0; i < InventoryState.BackpackSize; i++)
            {
                var item = inventory.Backpack[i];
                if (item == null) room += ammo.MaxStackSize;
                else if (item.DefinitionId == ammoId) room += Math.Max(0, ammo.MaxStackSize - item.StackCount);
            }
            if (room < excess) return false;

            InventorySystem.AddToBackpack(inventory, ammoId, excess, allocateEId);
            weapon.WeaponConfiguration.AmmoInMagazine = after.Stats.MagazineSize;
            return true;
        }

        /// <summary>
        /// New attachment array with <paramref name="slot"/> set to <paramref name="set"/>
        /// (replacing any existing entry in that slot), or removed when null. Other slots
        /// preserved. Pure — used for both mutation and non-mutating stat preview.
        /// </summary>
        public static AttachmentInstance[] WithSlot(AttachmentInstance[] current, AttachmentSlot slot, AttachmentInstance? set)
        {
            var list = new List<AttachmentInstance>();
            if (current != null)
                for (int i = 0; i < current.Length; i++)
                    if (current[i].Slot != slot && !string.IsNullOrEmpty(current[i].DefinitionId))
                        list.Add(current[i]);
            if (set.HasValue) list.Add(set.Value);
            return list.ToArray();
        }

        // Removes one unit of modId from the backpack (decrement a stack, or null the slot
        // when it hits zero). Returns false when the player owns none. Bumps inventory Version.
        static bool ConsumeFromBackpack(InventoryState inventory, string modId)
        {
            if (inventory == null || string.IsNullOrEmpty(modId)) return false;
            for (int i = 0; i < InventoryState.BackpackSize; i++)
            {
                var item = inventory.Backpack[i];
                if (item == null || item.DefinitionId != modId) continue;
                if (item.StackCount > 1) item.StackCount--;
                else inventory.Backpack[i] = null;
                inventory.Version++;
                return true;
            }
            return false;
        }

        // Adds one unit of modId back to the backpack (stack-then-overflow). Returns false
        // when the backpack is full. Bumps inventory Version (via InventorySystem).
        static bool ReturnToBackpack(InventoryState inventory, string modId, Func<EId> allocateEId)
        {
            if (inventory == null || allocateEId == null || string.IsNullOrEmpty(modId)) return false;
            return InventorySystem.AddToBackpack(inventory, modId, 1, allocateEId) > 0;
        }
    }
}
