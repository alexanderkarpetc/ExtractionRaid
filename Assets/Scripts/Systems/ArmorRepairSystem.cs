using System;
using System.Collections.Generic;
using Constants;
using Session;
using State;

namespace Systems
{
    // Item addresses are meaningful only in the current player's inventories.
    public static class ArmorRepairSystem
    {
        public enum Mode { Restore, Full }
        public enum Result { Success, Stale, InsufficientFunds }

        public readonly struct Offer
        {
            public readonly InventorySlotRef Slot;
            public readonly bool Stash;
            public readonly bool FinalService;
            public readonly EId Id;
            public readonly string DefinitionId;
            public readonly Mode Service;
            public readonly float Before, After, Max, NewMax;
            public readonly int Cost, Price, LossRate, TargetRate;
            internal Offer(InventorySlotRef slot, bool stash, ItemState item, Mode mode,
                float after, float newMax, bool finalService, int lossRate, int targetRate, int cost, int price)
            {
                Slot = slot;
                Stash = stash;
                Id = item.Id;
                DefinitionId = item.DefinitionId;
                Service = mode;
                Before = item.CurrentDurability;
                After = after;
                NewMax = newMax;
                FinalService = finalService;
                LossRate = lossRate;
                TargetRate = targetRate;
                Max = item.MaxDurability;
                Cost = cost;
                Price = price;
            }
        }

        static ItemState Resolve(Player player, InventorySlotRef slot, bool stash)
        {
            if (player == null) return null;
            int i = slot.Index;
            if (stash)
                return slot.Type == SlotType.Backpack && (uint)i < (uint)player.Stash.Count
                    ? player.Stash[i] : null;

            var inv = player.Inventory;
            return slot.Type switch
            {
                SlotType.Helmet when i == 0 => inv.HelmetSlot,
                SlotType.BodyArmor when i == 0 => inv.BodyArmorSlot,
                SlotType.Backpack when (uint)i < (uint)inv.Backpack.Length => inv.Backpack[i],
                _ => null
            };
        }

        // Derived only from persistent condition and model. Reopening the menu,
        // moving slots and reloading (which reallocates EIds) cannot reroll a quote.
        static int Variation(ItemState item, int salt, int count)
        {
            unchecked
            {
                uint key = (uint)salt;
                foreach (char ch in item.DefinitionId) key = key * 31u + ch;
                key = key * 397u ^ (uint)BitConverter.SingleToInt32Bits(item.CurrentDurability);
                key = key * 397u ^ (uint)BitConverter.SingleToInt32Bits(item.MaxDurability);
                key ^= key >> 16;
                key *= 0x7feb352du;
                key ^= key >> 15;
                return (int)(key % (uint)count);
            }
        }

        public static bool TryQuote(Player player, InventorySlotRef slot, bool stash, EId expected,
            Mode mode, int price, RepairConfig config, out Offer offer)
        {
            offer = default;
            if (!config.Available || !expected.IsValid || price <= 0 ||
                config.RatePercent < 1 || config.RatePercent > 100 ||
                (mode != Mode.Restore && mode != Mode.Full)) return false;

            var item = Resolve(player, slot, stash);
            if (item == null || item.Id != expected || item.StackCount != 1 ||
                item.HasWeaponConfiguration || string.IsNullOrEmpty(item.DefinitionId)) return false;
            var def = item.Definition;
            if (def == null || def.Category != ItemCategory.Armor || def.ArmorPoints <= 0 ||
                def.MaxDurability <= 0 || (def.AllowedSlots & slot.ToItemSlotType()) == 0) return false;

            float max = item.MaxDurability, current = item.CurrentDurability;
            // Includes the untouched -1 sentinel. Never fix a malformed save at the till.
            if (!(max > 0 && max < float.PositiveInfinity && current >= 0 && current < max)) return false;
            float factory = def.MaxDurability;
            float limit = (float)Math.Ceiling((double)factory * config.FloorPercent / 100d);
            if (max <= limit || max > factory || config.LossPercent <= 0 || config.LossPercent >= 100 ||
                config.FloorPercent <= 0 || config.FloorPercent >= 100) return false;
            if (config.LossSpread < 0 || config.LossSpread >= config.LossPercent ||
                config.LossSpread >= 100 - config.LossPercent ||
                config.TargetSpread < 0 || config.TargetSpread > 10) return false;
            int threshold = (int)Math.Round(ArmorConstants.DurabilityThreshold * 100);
            if (mode == Mode.Restore && current / max >= ArmorConstants.DurabilityThreshold) return false;
            int offset = Variation(item, mode == Mode.Restore ? 11 : 29, config.TargetSpread + 1);
            int targetPercent = mode == Mode.Restore ? threshold + offset : 100 - offset;
            int lossPercent = config.LossPercent - config.LossSpread +
                Variation(item, 43, config.LossSpread * 2 + 1);
            float requested = max * targetPercent / 100f;
            // A small scratch should still have an option if meaningful work is possible.
            if (mode == Mode.Full && requested <= current)
            {
                requested = max;
                targetPercent = 100;
            }
            if (requested <= current) return false;
            double loss = ((double)requested - current) * lossPercent / 100d;
            float newMax = Math.Max(limit, (float)Math.Floor(max - Math.Max(1d,
                Math.Round(loss, MidpointRounding.AwayFromZero))));
            if (newMax >= max) return false;
            float target = mode == Mode.Restore
                ? (float)Math.Ceiling(newMax * targetPercent / 100d)
                : (float)Math.Round(newMax * targetPercent / 100d, MidpointRounding.AwayFromZero);
            if (mode == Mode.Full && target <= current && newMax > current)
            {
                target = newMax;
                targetPercent = 100;
            }
            if (!(target > current && target <= newMax)) return false;
            // Never bill less than the actual gain when the threshold rounds upward.
            double work = (double)Math.Max(requested, target) - current;
            double raw = (double)price * config.RatePercent * work / (100d * factory);
            int cost = Math.Max(1, (int)Math.Ceiling(raw));
            offer = new Offer(slot, stash, item, mode, target, newMax, newMax <= limit, lossPercent, targetPercent, cost, price);
            return true;
        }

        public static Result TryRepair(Player player, IReadOnlyList<Offer> order,
            Func<string, int> priceOf, RepairConfig config)
        {
            if (player == null || order == null || order.Count == 0 || priceOf == null)
                return Result.Stale;

            // Validate every line before spending anything. Two services on one item
            // cannot both be valid after the first changes its maximum.
            var seen = new HashSet<EId>();
            var pending = new List<(ItemState item, Offer quote)>(order.Count);
            int total = 0;
            foreach (var offer in order)
            {
                if (!seen.Add(offer.Id) || string.IsNullOrEmpty(offer.DefinitionId) ||
                    !TryQuote(player, offer.Slot, offer.Stash, offer.Id, offer.Service,
                        priceOf(offer.DefinitionId), config, out var live) ||
                    !live.Equals(offer) || live.Cost > int.MaxValue - total)
                    return Result.Stale;

                pending.Add((Resolve(player, live.Slot, live.Stash), live));
                total += live.Cost;
            }

            if (!player.TryDebit(total)) return Result.InsufficientFunds;
            foreach (var (item, quote) in pending)
            {
                item.CurrentDurability = quote.After;
                item.MaxDurability = quote.NewMax;
            }
            player.Inventory.Version++;
            return Result.Success;
        }
    }
}
