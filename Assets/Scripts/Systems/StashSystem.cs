using System.Collections.Generic;
using Constants;
using Session;
using State;

namespace Systems
{
    /// <summary>
    /// List indices are physical slots. Empty slots within the list are null,
    /// and unused trailing slots need no storage.
    /// </summary>
    public static class StashSystem
    {
        public static int CapacityAtLevel(int level) =>
            BuildingConstants.BaseStashSlots + BuildingConstants.StashSlotsPerLevel
                * System.Math.Clamp(level, 0, BuildingConstants.MaxLevel);

        public static int Capacity(Player player) =>
            CapacityAtLevel(BuildingSystem.GetLevel(player, BuildingKind.Stash));

        public static int Occupied(List<ItemState> stash)
        {
            int count = 0;
            if (stash != null)
                for (int i = 0; i < stash.Count; i++)
                    if (stash[i] != null) count++;
            return count;
        }

        public static bool IsFull(Player player) =>
            player != null && Occupied(player.Stash) >= Capacity(player);

        static void SetSlot(List<ItemState> stash, int index, ItemState item)
        {
            while (stash.Count <= index) stash.Add(null);
            stash[index] = item;
        }

        static void TrimEnd(List<ItemState> stash)
        {
            while (stash.Count > 0 && stash[stash.Count - 1] == null)
                stash.RemoveAt(stash.Count - 1);
        }

        public static bool Sort(Player player)
        {
            var sorted = InventorySystem.SortAndMerge(player.Stash, out bool changed);
            player.Stash.Clear();
            player.Stash.AddRange(sorted);
            return changed;
        }

        public static bool TrySplitToStash(Player player, ItemState source, InventoryState owner,
            int index, System.Func<EId> allocate)
        {
            var stash = player?.Stash;
            if (stash == null || index < -1 || index >= Capacity(player)) return false;
            if (index == -1)
            {
                index = stash.IndexOf(null);
                if (index < 0) index = stash.Count;
            }
            var target = index < stash.Count ? stash[index] : null;
            if (target == null && IsFull(player)) return false;
            if (!InventorySystem.TrySplitInto(source, InventorySystem.HalfStack(source),
                target, allocate, out var result)) return false;
            SetSlot(stash, index, result);
            if (owner != null) owner.Version++;
            return true;
        }

        public static bool TryMove(Player player, int from, int to)
        {
            var stash = player?.Stash;
            if (stash == null || from < 0 || from >= stash.Count || stash[from] == null
                || to < 0 || to >= Capacity(player) || from == to) return false;

            var item = stash[from];
            var target = to < stash.Count ? stash[to] : null;
            if (InventorySystem.SameStackType(item, target))
            {
                if (!InventorySystem.MergeStacks(item, target)) return false;
                if (item.StackCount == 0) stash[from] = null;
                TrimEnd(stash);
                return true;
            }
            stash[from] = target;
            SetSlot(stash, to, item);
            TrimEnd(stash);
            return true;
        }

        // Quick transfers top up compatible stacks before using the first gap.
        // An explicit drop uses that exact
        // slot, swapping with its occupant only if the source can accept it.
        public static bool TryDeposit(InventoryState playerInv, List<ItemState> stash,
            InventorySlotRef sourceSlot, int stashLevel = 0, int destination = -1)
        {
            int capacity = CapacityAtLevel(stashLevel);
            if (playerInv == null || stash == null || destination < -1 || destination >= capacity)
                return false;
            var item = playerInv.GetSlot(sourceSlot);
            if (item == null) return false;

            if (destination >= 0 && destination < stash.Count && stash[destination] != null)
            {
                var target = stash[destination];
                if (!InventorySystem.SameStackType(item, target))
                    return TryWithdraw(stash, destination, playerInv, sourceSlot);
                if (!InventorySystem.MergeStacks(item, target)) return false;
                playerInv.SetSlot(sourceSlot, item.StackCount == 0 ? null : item);
                InventorySystem.ClearStaleQuickSlotBindings(playerInv);
                return true;
            }
            int occupied = Occupied(stash);
            if (occupied > capacity) return false;
            if (destination == -1)
            {
                int before = item.StackCount;
                for (int i = 0; i < stash.Count && i < capacity && item.StackCount > 0; i++)
                    if (InventorySystem.SameStackType(item, stash[i]))
                        InventorySystem.MergeStacks(item, stash[i]);

                if (item.StackCount == 0 || occupied == capacity)
                {
                    if (item.StackCount == before) return false;
                    playerInv.SetSlot(sourceSlot, item.StackCount == 0 ? null : item);
                    InventorySystem.ClearStaleQuickSlotBindings(playerInv);
                    return true;
                }
                destination = stash.IndexOf(null);
                if (destination < 0) destination = stash.Count;
            }
            else if (occupied == capacity) return false;

            SetSlot(stash, destination, item);
            playerInv.SetSlot(sourceSlot, null);
            InventorySystem.ClearStaleQuickSlotBindings(playerInv);
            return true;
        }

        /// <summary>Withdraws into matching backpack stacks first, then into preferredSlot or a free slot.</summary>
        public static bool TryTake(List<ItemState> stash, int stashIndex,
            InventoryState bag, int preferredSlot = -1)
        {
            if (stash == null || bag == null || (uint)stashIndex >= stash.Count) return false;
            var item = stash[stashIndex];
            if (item == null) return false;

            bool moved = InventorySystem.FillStacks(item, bag);
            if (item.StackCount <= 0)
            {
                stash[stashIndex] = null;
                TrimEnd(stash);
                return true;
            }
            int free = InventorySystem.FreeSlot(bag, preferredSlot);
            if (free < 0) return moved;
            return TryWithdraw(stash, stashIndex, bag, InventorySlotRef.BackpackSlot(free)) || moved;
        }

        /// <summary>
        /// Move stash[<paramref name="stashIndex"/>] into the player at
        /// <paramref name="targetSlot"/>. Validates the stash item's
        /// <c>AllowedSlots</c> against the target slot type.
        ///
        /// If the target slot is empty: simple withdraw (stash shrinks by 1).
        /// If the target slot is occupied: swap — stash item lands у targetSlot,
        /// the existing player item takes the stash slot at the same index
        /// (stash size unchanged). Mirrors <see cref="LootSystem.TryTransfer"/>
        /// swap semantics для UX consistency.
        ///
        /// Returns false if args invalid, definition missing, AllowedSlots
        /// mismatch, or stashIndex out of range.
        /// </summary>
        public static bool TryWithdraw(List<ItemState> stash, int stashIndex,
            InventoryState playerInv, InventorySlotRef targetSlot)
        {
            if (stash == null || playerInv == null) return false;
            if (stashIndex < 0 || stashIndex >= stash.Count) return false;

            var stashItem = stash[stashIndex];
            if (stashItem?.Definition == null) return false;

            var targetSlotType = targetSlot.ToItemSlotType();
            if ((stashItem.Definition.AllowedSlots & targetSlotType) == 0) return false;

            var existing = playerInv.GetSlot(targetSlot);
            if (InventorySystem.SameStackType(stashItem, existing))
            {
                if (!InventorySystem.MergeStacks(stashItem, existing)) return false;
                playerInv.Version++;
                if (stashItem.StackCount == 0) stash[stashIndex] = null;
                TrimEnd(stash);
                return true;
            }
            if (existing != null)
            {
                // Swap: stash item replaces existing у target slot, existing
                // item takes stashItem's place у stash. Stash size unchanged.
                // Existing item's AllowedSlots не валідуємо для stash side —
                // stash приймає будь-який ItemState (no slot type filter).
                playerInv.SetSlot(targetSlot, stashItem);
                stash[stashIndex] = existing;
                return true;
            }

            playerInv.SetSlot(targetSlot, stashItem);
            stash[stashIndex] = null;
            TrimEnd(stash);
            return true;
        }
    }
}
