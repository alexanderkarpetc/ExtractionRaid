using State;

namespace Systems
{
    public static class EquipmentSystem
    {
        /// <summary>
        /// Copies raid armor wear to the equipped items. Call right after damage resolves, so the
        /// item is already up to date when the player moves it or the raid ends.
        /// </summary>
        public static void WriteBackDurability(RaidState state, EId entityId, InventoryState inventory)
        {
            if (!state.ArmorMap.TryGetValue(entityId, out var slots)) return;

            bool changed = WriteBack(slots.Helmet, inventory.HelmetSlot);
            changed |= WriteBack(slots.BodyArmor, inventory.BodyArmorSlot);
            if (changed) inventory.Version++;
        }

        /// <summary>
        /// Makes raid armor match the equipped items. Reuses the existing state objects, so it is
        /// cheap enough to run every tick and picks up armor changed during the raid.
        /// </summary>
        public static void SyncArmorFromInventory(RaidState state, EId entityId, InventoryState inventory)
        {
            state.ArmorMap.TryGetValue(entityId, out var slots);
            var helmet = SyncFromItem(slots?.Helmet, inventory.HelmetSlot);
            var bodyArmor = SyncFromItem(slots?.BodyArmor, inventory.BodyArmorSlot);

            if (helmet == null && bodyArmor == null)
            {
                state.ArmorMap.Remove(entityId);
                return;
            }

            if (slots == null) state.ArmorMap[entityId] = slots = new ArmorSlotState();
            slots.Helmet = helmet;
            slots.BodyArmor = bodyArmor;
        }

        /// <summary>
        /// Moves broken equipped armor to the backpack. With no free slot it stays equipped, so the
        /// item is never lost, and moves once space appears.
        /// </summary>
        public static void StowBrokenArmor(InventoryState inventory)
        {
            StowIfBroken(inventory, InventorySlotRef.Helmet());
            StowIfBroken(inventory, InventorySlotRef.BodyArmor());
        }

        static void StowIfBroken(InventoryState inventory, InventorySlotRef slot)
        {
            var item = inventory.GetSlot(slot);
            // Durability below zero means "not set yet", i.e. full.
            if (item == null || !item.HasCustomDurability || item.CurrentDurability > 0f) return;

            int free = inventory.FindFreeBackpackSlot();
            if (free < 0) return;

            inventory.SetSlot(InventorySlotRef.BackpackSlot(free), item);
            inventory.SetSlot(slot, null);
        }

        static bool WriteBack(ArmorState armor, ItemState item)
        {
            if (armor == null || item?.Definition == null) return false;

            // An unworn item keeps its "use definition defaults" sentinel.
            float current = item.HasCustomDurability ? item.CurrentDurability : item.Definition.MaxDurability;
            if (armor.CurrentDurability == current) return false;

            item.CurrentDurability = armor.CurrentDurability;
            item.MaxDurability = armor.MaxDurability;
            return true;
        }

        static ArmorState SyncFromItem(ArmorState armor, ItemState item)
        {
            var def = item?.Definition;
            if (def == null || def.ArmorPoints <= 0f) return null;

            armor ??= new ArmorState();
            armor.ArmorPoints = def.ArmorPoints;
            armor.FactoryDurability = def.MaxDurability;
            armor.MaxDurability = item.HasCustomDurability ? item.MaxDurability : def.MaxDurability;
            armor.CurrentDurability = item.HasCustomDurability ? item.CurrentDurability : def.MaxDurability;
            return armor;
        }
    }
}
