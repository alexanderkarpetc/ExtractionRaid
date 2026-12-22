using Adapters;
using ApplicationCore;
using State;
using UnityEngine;

namespace Systems
{
    public static class InventorySystem
    {
        public const float PickUpRange = 3f;

        static bool CanStack(ItemState item) => item?.Definition?.IsStackable == true &&
            !item.IsResourceItem && item.Resource < 0 && !item.HasWeaponConfiguration && !item.HasCustomDurability;

        public static bool SameStackType(ItemState a, ItemState b) =>
            a != null && b != null && a.DefinitionId == b.DefinitionId && CanStack(a) && CanStack(b);

        // A full matching stack blocks the drop instead of swapping the two piles.
        internal static bool MergeStacks(ItemState source, ItemState target)
        {
            int room = target.Definition.MaxStackSize - target.StackCount;
            if (source == target || room <= 0 || source.StackCount <= 0) return false;
            int amount = System.Math.Min(room, source.StackCount);
            target.StackCount += amount;
            source.StackCount -= amount;
            return true;
        }

        /// <summary>Tops up partial stacks of the same item, lowest slot first. The rest stays in source.</summary>
        internal static bool FillStacks(ItemState source, InventoryState bag)
        {
            bool moved = false;
            for (int i = 0; i < bag.Backpack.Length && source.StackCount > 0; i++)
                if (SameStackType(source, bag.Backpack[i]) && MergeStacks(source, bag.Backpack[i]))
                    moved = true;
            if (moved) bag.Version++;
            return moved;
        }

        internal static int FreeSlot(InventoryState bag, int preferred) =>
            (uint)preferred < bag.Backpack.Length && bag.Backpack[preferred] == null
                ? preferred : bag.FindFreeBackpackSlot();

        internal static bool MergeInventorySlots(InventoryState from, InventorySlotRef src,
            InventoryState to, InventorySlotRef dst)
        {
            var source = from.GetSlot(src);
            if (!MergeStacks(source, to.GetSlot(dst))) return false;
            to.Version++;
            if (source.StackCount > 0)
            {
                if (from != to) from.Version++;
                return true;
            }
            from.SetSlot(src, null);
            if (from == to && src.Type == SlotType.Backpack && dst.Type == SlotType.Backpack &&
                System.Array.IndexOf(from.QuickSlotBindings, dst.Index) < 0)
                RemapQuickSlotBindings(from, src, dst);
            ClearStaleQuickSlotBindings(from);
            return true;
        }

        public static bool SortBackpack(InventoryState inventory)
        {
            var bindings = inventory.QuickSlotBindings;
            var bound = new ItemState[bindings.Length];
            for (int i = 0; i < bindings.Length; i++)
                if ((uint)bindings[i] < inventory.Backpack.Length)
                    bound[i] = inventory.Backpack[bindings[i]];

            var sorted = SortAndMerge(inventory.Backpack, out bool changed, bound);
            System.Array.Clear(inventory.Backpack, 0, inventory.Backpack.Length);
            sorted.CopyTo(inventory.Backpack);
            // If two bound stacks became one, keep the lower hotkey.
            for (int i = 0; i < bindings.Length; i++)
            {
                int index = sorted.IndexOf(bound[i]);
                bindings[i] = System.Array.IndexOf(bindings, index, 0, i) < 0 ? index : -1;
            }
            inventory.Version++;
            return changed;
        }

        internal static System.Collections.Generic.List<ItemState> SortAndMerge(
            System.Collections.Generic.IList<ItemState> slots, out bool changed, ItemState[] bound = null)
        {
            changed = false;
            var result = new System.Collections.Generic.List<ItemState>(slots.Count);
            for (int index = 0; index < slots.Count; index++)
            {
                var item = slots[index];
                if (item == null) continue;
                bool merged = false;
                if (CanStack(item))
                {
                    foreach (var target in result)
                    {
                        if (!SameStackType(item, target) || !MergeStacks(item, target)) continue;
                        // Partial merges can leave both items in their original slots.
                        changed = true;
                        if (item.StackCount > 0) continue;
                        merged = true;
                        if (bound != null)
                            for (int i = 0; i < bound.Length; i++)
                                if (bound[i] == item) bound[i] = target;
                        break;
                    }
                }
                // Stable category order keeps distinct weapons and equipment in their relative order.
                if (merged) continue;
                int category = (int?)item.Definition?.Category ?? int.MaxValue;
                int insert = result.Count;
                while (insert > 0 && ((int?)result[insert - 1].Definition?.Category ?? int.MaxValue) > category)
                    insert--;
                if (insert != index) changed = true;
                result.Insert(insert, item);
            }
            return result;
        }

        public static int HalfStack(ItemState item) =>
            item != null && item.StackCount > 1 && CanStack(item) ? item.StackCount / 2 : 0;

        internal static bool TrySplitInto(ItemState source, int amount, ItemState target,
            System.Func<EId> allocate, out ItemState result)
        {
            result = target;
            if (HalfStack(source) == 0 || amount <= 0 || amount >= source.StackCount ||
                amount > source.Definition.MaxStackSize || allocate == null) return false;
            if (target == null)
                result = ItemState.Create(allocate(), source.DefinitionId, amount);
            else
            {
                if (target == source || !SameStackType(source, target)) return false;
                amount = System.Math.Min(amount, target.Definition.MaxStackSize - target.StackCount);
                if (amount <= 0) return false;
                target.StackCount += amount;
            }
            source.StackCount -= amount;
            return true;
        }

        public static bool TrySplitToBackpack(ItemState source, InventoryState owner, int amount,
            InventoryState destination, int index, System.Func<EId> allocate)
        {
            if (destination == null || index < -1 || source?.Definition == null ||
                (source.Definition.AllowedSlots & ItemSlotType.Backpack) == 0) return false;
            if (index == -1) index = destination.FindFreeBackpackSlot();
            if ((uint)index >= destination.Backpack.Length ||
                !TrySplitInto(source, amount, destination.Backpack[index], allocate, out var result)) return false;
            destination.SetSlot(InventorySlotRef.BackpackSlot(index), result);
            if (owner != null && owner != destination) owner.Version++;
            return true;
        }

        public static bool TryTakeGroundHalf(RaidState state, GroundItemState ground, InventoryState bag,
            int index, System.Func<EId> allocate)
        {
            if (ground == null || ground.HasWeaponConfiguration || ground.Resource >= 0 ||
                state?.PlayerEntity == null || !state.GroundItems.Contains(ground) ||
                Vector3.Distance(state.PlayerEntity.Position, ground.Position) > LootSystem.LootRange) return false;
            var source = ItemState.Create(ground.Id, ground.DefinitionId, ground.StackCount);
            if (!TrySplitToBackpack(source, null, HalfStack(source), bag, index, allocate)) return false;
            ground.StackCount = source.StackCount;
            return true;
        }

        public static bool TrySplitStack(InventoryState inventory, int index, int amount, System.Func<EId> allocate)
        {
            if (inventory == null || (uint)index >= inventory.Backpack.Length) return false;
            return TrySplitToBackpack(inventory.Backpack[index], inventory, amount, inventory, -1, allocate);
        }

        public static bool TryPickUp(RaidState state, EId groundItemId, IRaidEvents events) =>
            TryPickUp(state, App.Instance.Player.Inventory, groundItemId, events);

        /// <summary>Fills matching stacks first; the rest goes to preferredSlot if empty, else a free slot.</summary>
        public static bool TryPickUp(RaidState state, InventoryState inventory, EId groundItemId,
            IRaidEvents events, int preferredSlot = -1)
        {
            if (state == null || inventory == null) return false;

            GroundItemState groundItem = null;
            int groundIndex = -1;
            for (int i = 0; i < state.GroundItems.Count; i++)
            {
                if (state.GroundItems[i].Id == groundItemId)
                {
                    groundItem = state.GroundItems[i];
                    groundIndex = i;
                    break;
                }
            }
            if (groundItem == null) return false;

            var def = ItemDefinition.Get(groundItem.DefinitionId);
            int pickupCount = groundItem.StackCount;

            // Stackable item: merge into existing stacks, then overflow to free slots
            if (def != null && def.IsStackable && pickupCount > 0)
            {
                int added = AddToBackpack(inventory, groundItem.DefinitionId, pickupCount, state.AllocateEId, preferredSlot);
                if (added <= 0) return false; // nothing picked up
                if (added < pickupCount)
                {
                    groundItem.StackCount -= added; // backpack full: the rest stays on the ground
                    return true;
                }

                state.GroundItems.RemoveAt(groundIndex);
                events.GroundItemDespawned(groundItemId);
                return true;
            }

            // Non-stackable: original behavior
            int free = FreeSlot(inventory, preferredSlot);
            if (free < 0) return false;

            // Preserve WeaponConfiguration when picking up a weapon from ground.
            var item = groundItem.HasWeaponConfiguration
                ? ItemState.CreateWeapon(groundItem.Id, groundItem.DefinitionId, groundItem.WeaponConfiguration)
                : ItemState.Create(groundItem.Id, groundItem.DefinitionId);
            if (!groundItem.HasWeaponConfiguration) item.Resource = groundItem.Resource;
            inventory.Backpack[free] = item;
            state.GroundItems.RemoveAt(groundIndex);
            events.GroundItemDespawned(groundItemId);
            inventory.Version++;
            return true;
        }

        /// <summary>
        /// Adds <paramref name="count"/> of an item definition into the backpack,
        /// respecting <see cref="ItemDefinition.MaxStackSize"/>. Fills existing
        /// partial stacks of the same item first, then overflows into free slots
        /// creating as many full stacks as needed (plus a remainder stack).
        /// Returns the number actually added (may be less than requested if the
        /// backpack fills up). Bumps <see cref="InventoryState.Version"/> when
        /// anything changed.
        /// </summary>
        public static int AddToBackpack(InventoryState inventory, string defId, int count, System.Func<EId> allocateId,
            int preferredSlot = -1)
        {
            if (inventory == null || count <= 0) return 0;
            var def = ItemDefinition.Get(defId);
            if (def == null) return 0;

            int maxStack = def.MaxStackSize < 1 ? 1 : def.MaxStackSize;
            int remaining = count;

            // Phase 1: top up existing partial stacks (stackable items only).
            if (def.IsStackable)
            {
                for (int i = 0; i < InventoryState.BackpackSize && remaining > 0; i++)
                {
                    var slot = inventory.Backpack[i];
                    if (slot == null || slot.DefinitionId != defId) continue;
                    int space = maxStack - slot.StackCount;
                    if (space <= 0) continue;
                    int add = remaining < space ? remaining : space;
                    slot.StackCount += add;
                    remaining -= add;
                }
            }

            // Phase 2: overflow into free slots, one full stack at a time.
            while (remaining > 0)
            {
                int freeSlot = FreeSlot(inventory, preferredSlot);
                if (freeSlot < 0) break;
                int add = remaining < maxStack ? remaining : maxStack;
                inventory.Backpack[freeSlot] = ItemState.Create(allocateId(), defId, add);
                remaining -= add;
            }

            int added = count - remaining;
            if (added > 0) inventory.Version++;
            return added;
        }

        /// <summary>
        /// Pick up a ground item directly into a specific player slot
        /// (vs <see cref="TryPickUp"/> which auto-picks first free backpack slot
        /// + stacks). Used by UI drag-drop of floor items onto a chosen slot.
        ///
        /// Validates the ground item's definition AllowedSlots against the
        /// target slot type. Requires the target slot to be empty (no swap).
        /// On success: removes the ground item, creates the ItemState у target
        /// slot, fires <c>GroundItemDespawned</c>.
        /// </summary>
        public static bool TryPickUpToSlot(RaidState state, InventoryState inventory,
            EId groundItemId, InventorySlotRef targetSlot, IRaidEvents events)
        {
            if (state == null || inventory == null) return false;

            GroundItemState groundItem = null;
            int groundIndex = -1;
            for (int i = 0; i < state.GroundItems.Count; i++)
            {
                if (state.GroundItems[i].Id == groundItemId)
                {
                    groundItem = state.GroundItems[i];
                    groundIndex = i;
                    break;
                }
            }
            if (groundItem == null) return false;

            var def = ItemDefinition.Get(groundItem.DefinitionId);
            if (def == null) return false;

            var slotType = targetSlot.ToItemSlotType();
            if ((def.AllowedSlots & slotType) == 0) return false;
            if (inventory.GetSlot(targetSlot) != null) return false;

            var item = groundItem.HasWeaponConfiguration
                ? ItemState.CreateWeapon(groundItem.Id, groundItem.DefinitionId, groundItem.WeaponConfiguration)
                : ItemState.Create(groundItem.Id, groundItem.DefinitionId, groundItem.StackCount);
            if (!groundItem.HasWeaponConfiguration) item.Resource = groundItem.Resource;

            inventory.SetSlot(targetSlot, item);
            state.GroundItems.RemoveAt(groundIndex);
            events.GroundItemDespawned(groundItemId);
            return true;
        }

        public static bool TryDrop(RaidState state, InventoryState inventory, InventorySlotRef slot, Vector3 dropPosition, IRaidEvents events)
        {
            var item = inventory.GetSlot(slot);
            if (item == null) return false;

            inventory.SetSlot(slot, null);

            // Preserve WeaponConfiguration when dropping a weapon to the ground.
            var groundItem = item.HasWeaponConfiguration
                ? GroundItemState.CreateWeapon(item.Id, item.DefinitionId, dropPosition, item.WeaponConfiguration)
                : GroundItemState.Create(item.Id, item.DefinitionId, dropPosition, item.StackCount, item.Resource);
            state.GroundItems.Add(groundItem);
            events.GroundItemSpawned(groundItem.Id, groundItem.Position, groundItem.DefinitionId);
            return true;
        }

        public static bool TryMove(InventoryState inventory, InventorySlotRef from, InventorySlotRef to)
        {
            if (from.Equals(to)) return false;

            var sourceItem = inventory.GetSlot(from);
            if (sourceItem == null) return false;

            var def = sourceItem.Definition;
            if (def == null) return false;

            var targetSlotType = to.ToItemSlotType();
            if ((def.AllowedSlots & targetSlotType) == 0) return false;

            var targetItem = inventory.GetSlot(to);

            if (targetItem != null)
            {
                var targetDef = targetItem.Definition;
                var sourceSlotType = from.ToItemSlotType();
                if (targetDef == null || (targetDef.AllowedSlots & sourceSlotType) == 0)
                    return false;
            }

            if (SameStackType(sourceItem, targetItem))
                return MergeInventorySlots(inventory, from, inventory, to);

            inventory.SetSlot(from, targetItem);
            inventory.SetSlot(to, sourceItem);
            RemapQuickSlotBindings(inventory, from, to);
            return true;
        }

        // Removes bindings whose backpack slot is now empty (mirrors QuickSlotSystem.ClearStaleBindings
        // but callable any time, not just during a raid tick).
        public static void ClearStaleQuickSlotBindings(InventoryState inventory)
        {
            for (int qi = 0; qi < inventory.QuickSlotBindings.Length; qi++)
            {
                int slot = inventory.QuickSlotBindings[qi];
                if (slot >= 0 && inventory.Backpack[slot] == null)
                    inventory.QuickSlotBindings[qi] = -1;
            }
        }

        // Updates QuickSlotBindings after a swap so bindings follow their items.
        // Handles backpack↔backpack (swap both), backpack→non-backpack (clear), non-backpack→backpack (clear).
        public static void RemapQuickSlotBindings(InventoryState inventory, InventorySlotRef from, InventorySlotRef to)
        {
            bool fromIsBackpack = from.Type == SlotType.Backpack;
            bool toIsBackpack   = to.Type   == SlotType.Backpack;
            if (!fromIsBackpack && !toIsBackpack) return;

            for (int qi = 0; qi < inventory.QuickSlotBindings.Length; qi++)
            {
                int bound = inventory.QuickSlotBindings[qi];
                if (fromIsBackpack && bound == from.Index)
                    inventory.QuickSlotBindings[qi] = toIsBackpack ? to.Index : -1;
                else if (toIsBackpack && bound == to.Index)
                    inventory.QuickSlotBindings[qi] = fromIsBackpack ? from.Index : -1;
            }
        }

        public static int FindFirstMedkitSlot(InventoryState inventory)
        {
            for (int i = 0; i < InventoryState.BackpackSize; i++)
                if (inventory.Backpack[i]?.DefinitionId == "Medkit" && inventory.Backpack[i].StackCount > 0)
                    return i;
            return -1;
        }

        public static int CountGrenades(InventoryState inventory)
        {
            int count = 0;
            for (int i = 0; i < InventoryState.BackpackSize; i++)
                if (inventory.Backpack[i]?.DefinitionId == "Grenade") count++;
            return count;
        }

        public static bool ConsumeOneGrenade(InventoryState inventory)
        {
            for (int i = 0; i < InventoryState.BackpackSize; i++)
            {
                if (inventory.Backpack[i]?.DefinitionId == "Grenade")
                {
                    inventory.Backpack[i] = null;
                    inventory.Version++;
                    return true;
                }
            }
            return false;
        }

        public static int FindFirstBandageSlot(InventoryState inventory)
        {
            for (int i = 0; i < InventoryState.BackpackSize; i++)
                if (inventory.Backpack[i]?.DefinitionId == "Bandage")
                    return i;
            return -1;
        }

        public static EId FindNearestGroundItem(RaidState state, Vector3 playerPosition)
        {
            float bestDist = float.MaxValue;
            EId bestId = EId.None;

            for (int i = 0; i < state.GroundItems.Count; i++)
            {
                float dist = Vector3.Distance(playerPosition, state.GroundItems[i].Position);
                if (dist <= PickUpRange && dist < bestDist)
                {
                    bestDist = dist;
                    bestId = state.GroundItems[i].Id;
                }
            }

            return bestId;
        }
    }
}
