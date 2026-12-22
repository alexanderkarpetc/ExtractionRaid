using Adapters;
using State;
using SlotSource = View.UI.Inventory.InventorySlotElement.SlotSource;

namespace View.UI.Inventory
{
    // Pick one confirmation for a completed user action. Null denotes the
    // external end of a transfer. Only player slots can equip gear.
    public static class InventoryFeedback
    {
        public static RaidEventType Move(InventoryState player, InventorySlotRef? from,
            InventorySlotRef? to, bool merged = false)
        {
            if (to?.Type is SlotType.Helmet or SlotType.BodyArmor)
                return RaidEventType.ArmorEquipped;
            if (from?.Type is SlotType.Helmet or SlotType.BodyArmor)
                return player.GetSlot(from.Value) == null
                    ? RaidEventType.ArmorUnequipped : RaidEventType.ArmorEquipped;
            // Moving a weapon in the inventory bypasses the in-hand switch animation.
            if (to?.Type == SlotType.Weapon)
                return RaidEventType.InventoryWeaponEquipped;
            if (from?.Type == SlotType.Weapon)
            {
                if (player.GetSlot(from.Value) != null) return RaidEventType.InventoryWeaponEquipped;
                if (to.HasValue) return RaidEventType.InventoryWeaponUnequipped;
            }
            if (from == null && to != null) return RaidEventType.LootTaken;
            if (from != null && to == null) return RaidEventType.LootDeposited;
            return merged ? RaidEventType.StacksMerged : RaidEventType.ItemMoved;
        }

        public static RaidEventType Split(SlotSource from, SlotSource to, bool joinedStack)
        {
            if (from != to)
                return to == SlotSource.Player ? RaidEventType.LootTaken : RaidEventType.LootDeposited;
            return joinedStack ? RaidEventType.StacksMerged : RaidEventType.StackSplit;
        }
    }
}
