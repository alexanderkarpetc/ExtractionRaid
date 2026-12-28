using System.Collections.Generic;
using Adapters;
using Constants;
using Quests;
using Session;
using State;
using UnityEngine;

namespace Systems
{
    /// <summary>
    /// Vendor / shop transactions. A shop is just a <see cref="LootableContainerState"/>
    /// with <c>IsShop=true</c> — the inventory window's existing sub-panel logic picks
    /// it up automatically when it lands near the player, and the cross-source drag
    /// pipeline routes through <see cref="TryBuy"/>/<see cref="TrySell"/> in place of
    /// the free-loot <see cref="LootSystem.TryTransfer"/>. Prices live in the shop's
    /// <see cref="LootableContainerState.ShopCatalog"/> dictionary so sell-back is
    /// still resolvable after stock depletes.
    /// </summary>
    public static class ShopSystem
    {
        public const string Armorer = "Bastion";

        public static bool AtArmorer(RaidState state)
        {
            var actor = state?.PlayerEntity;
            if (actor == null || !LootSystem.CanAccessLoot(state, actor.LootTargetId))
                return false;
            var target = LootSystem.GetLootable(state, actor.LootTargetId);
            return target != null && target.IsShop && target.OwnerNpcId == Armorer;
        }

        // Extend only this vendor. Never resize the player's bag or mutate authored stock.
        public static List<ItemDefinition> ArmorStock()
        {
            var models = new List<ItemDefinition>();
            foreach (var model in ItemDefinition.Registry.Values)
                if (model.Category == ItemCategory.Armor && model.ArmorPoints > 0)
                    models.Add(model);
            models.Sort((a, b) =>
            {
                int order = a.ArmorPoints.CompareTo(b.ArmorPoints);
                return order != 0 ? order : string.CompareOrdinal(a.Id, b.Id);
            });
            return models;
        }

        /// <summary>
        /// Spawns the NPC's stock as a shop-flagged lootable near them. Idempotent
        /// per-NPC: if a shop with the same OwnerNpcId is already open, the existing
        /// one is returned (we don't want trade choices to reset stock the player
        /// already touched in the same dialogue session).
        /// </summary>
        public static LootableContainerState OpenShopFor(RaidState state, NpcState npc,
            ShopDefinitionAsset def)
        {
            if (state == null || npc == null || def == null) return null;

            var existing = FindShopByOwner(state, npc.NpcId);
            if (existing != null) return existing;

            var inv = new InventoryState();
            var catalog = new Dictionary<string, int>(def.Stock?.Length ?? 0);

            int slot = 0;
            bool armorer = npc.NpcId == Armorer;
            if (armorer)
            {
                var models = ArmorStock();
                inv.Backpack = new ItemState[models.Count + InventoryState.BackpackSize];
                foreach (var model in models)
                {
                    int price = ItemBalanceAsset.PriceOf(model.Id);
                    if (price <= 0) continue;
                    catalog.Add(model.Id, price);
                    inv.Backpack[slot++] = ItemState.Create(state.AllocateEId(), model.Id);
                }
            }
            if (def.Stock != null)
            {
                foreach (var entry in def.Stock)
                {
                    if (string.IsNullOrEmpty(entry.ItemDefId) || entry.Quantity <= 0) continue;
                    if (slot >= inv.Backpack.Length) break;
                    if (armorer && catalog.ContainsKey(entry.ItemDefId) &&
                        ItemDefinition.Get(entry.ItemDefId)?.Category == ItemCategory.Armor) continue;

                    var itemDef = ItemDefinition.Get(entry.ItemDefId);
                    if (itemDef == null)
                    {
                        Debug.LogWarning($"[Shop] '{def.OwnerNpcId}' stock references unknown item '{entry.ItemDefId}'.");
                        continue;
                    }

                    bool weapon = entry.ItemDefId == "Weapon";
                    if (weapon)
                    {
                        var preset = entry.WeaponPreset;
                        if (!preset || !preset.IsValid || preset.WeaponDefinitionId != entry.ItemDefId ||
                            WeaponComponentValue(preset.BuildConfiguration()) <= 0)
                        {
                            Debug.LogWarning($"[Shop] '{def.OwnerNpcId}' needs a valid priced weapon preset.");
                            continue;
                        }
                    }
                    else catalog[entry.ItemDefId] = ItemBalanceAsset.PriceOf(entry.ItemDefId);

                    // Stacks honor MaxStackSize: a stock entry of 50 ammo with cap=30
                    // spreads into two backpack slots (30 + 20). Weapons never stack,
                    // so weapon entries occupy one slot per unit.
                    int remaining = entry.Quantity;
                    int maxStack = Mathf.Max(1, itemDef.MaxStackSize);
                    while (remaining > 0 && slot < inv.Backpack.Length)
                    {
                        int count = Mathf.Min(remaining, maxStack);
                        var itemId = state.AllocateEId();
                        inv.Backpack[slot++] = weapon
                            ? ItemState.CreateWeapon(itemId, entry.ItemDefId, entry.WeaponPreset.BuildConfiguration())
                            : ItemState.Create(itemId, entry.ItemDefId, count);
                        remaining -= count;
                    }
                }
            }

            var id = state.AllocateEId();
            var shop = LootableContainerState.CreateShop(id, npc.Position, npc.NpcId, inv, catalog,
                def.SellRatio, Mathf.Max(0, def.DefaultSellPrice));
            state.Lootables.Add(shop);
            return shop;
        }

        public static void CloseShopFor(RaidState state, string ownerNpcId)
        {
            if (state == null || string.IsNullOrEmpty(ownerNpcId)) return;
            for (int i = state.Lootables.Count - 1; i >= 0; i--)
            {
                var l = state.Lootables[i];
                if (l.IsShop && l.OwnerNpcId == ownerNpcId)
                    state.Lootables.RemoveAt(i);
            }
        }

        public static LootableContainerState FindShopByOwner(RaidState state, string ownerNpcId)
        {
            if (state == null || string.IsNullOrEmpty(ownerNpcId)) return null;
            for (int i = 0; i < state.Lootables.Count; i++)
            {
                var l = state.Lootables[i];
                if (l.IsShop && l.OwnerNpcId == ownerNpcId) return l;
            }
            return null;
        }

        public static int GetBuyPrice(LootableContainerState shop, ItemState item)
        {
            if (shop == null || item == null) return 0;
            if (item.HasWeaponConfiguration) return WeaponComponentValue(item.WeaponConfiguration);
            int unit = (shop.ShopCatalog != null
                        && shop.ShopCatalog.TryGetValue(item.DefinitionId, out var p))
                       ? p
                       : shop.DefaultSellPrice;
            return unit * Mathf.Max(1, item.StackCount);
        }

        public static int GetSellPrice(LootableContainerState shop, ItemState item)
        {
            if (shop == null || item == null) return 0;
            if (item.Definition?.Category == ItemCategory.Armor)
                return ArmorSale(item, ItemBalanceAsset.PriceOf(item.DefinitionId), shop.SellRatio);
            int total;
            if (item.HasWeaponConfiguration)
                // Guns aren't stocked, so there's no catalog price — value them by their parts.
                total = Mathf.RoundToInt(WeaponComponentValue(item.WeaponConfiguration) * shop.SellRatio);
            else
            {
                int unit;
                if (shop.ShopCatalog != null && shop.ShopCatalog.TryGetValue(item.DefinitionId, out var p))
                    unit = Mathf.Max(1, Mathf.RoundToInt(p * shop.SellRatio));
                else
                    unit = Mathf.Max(0, shop.DefaultSellPrice);
                total = unit * Mathf.Max(1, item.StackCount);
            }
            return ApplyDurability(total, item);
        }

        // Fallback sell ratio for the catalog-less global price (Duckov's 50% base).
        const float DefaultGlobalSellRatio = 0.5f;

        // Rarity value multiplier — a Legendary core is worth far more than a Common one
        // even before per-tier stats are authored. Common 1× → Legendary 4×.
        static float RarityMult(RarityTier r) => 1f + (int)r * 0.75f;

        /// <summary>
        /// Sum-of-parts base value of an assembled weapon: payload + delivery (each scaled by
        /// its rarity) + exotic + every attachment, priced from the item balance table. A gun
        /// is worth what went into it, not a flat vendor minimum.
        /// </summary>
        public static int WeaponComponentValue(in WeaponConfiguration c)
        {
            float sum = 0f;
            sum += ItemBalanceAsset.PriceOf(c.Payload.DefinitionId)  * RarityMult(c.Payload.Rarity);
            sum += ItemBalanceAsset.PriceOf(c.Delivery.DefinitionId) * RarityMult(c.Delivery.Rarity);
            if (c.Exotic.HasValue) sum += ItemBalanceAsset.PriceOf(c.Exotic.Value.DefinitionId);
            if (c.Attachments != null)
                foreach (var a in c.Attachments)
                    if (!string.IsNullOrEmpty(a.DefinitionId)) sum += ItemBalanceAsset.PriceOf(a.DefinitionId);
            return Mathf.RoundToInt(sum);
        }

        /// <summary>Base (pre-sell-ratio, pre-durability) worth of any item — weapons sum their
        /// parts, everything else uses the balance-table price × stack. Shared by the Meta
        /// loot-value sort so guns rank by real worth.</summary>
        public static int BaseValueOf(ItemState item)
        {
            if (item == null) return 0;
            if (item.HasWeaponConfiguration) return WeaponComponentValue(item.WeaponConfiguration);
            return ItemBalanceAsset.PriceOf(item.DefinitionId) * Mathf.Max(1, item.StackCount);
        }

        // Damaged gear is worth less. Duckov (reference game) scales price roughly linearly
        // with current durability over factory durability; we keep a floor so a near-broken piece still
        // sells as scrap. Single source of truth — every sell path and the Meta loot-value
        // sort route through this. (For Tarkov's gentler curve, use Mathf.Sqrt(ratio).)
        public const float MinDurabilityValueMult = 0.1f;

        public static float DurabilityValueMultiplier(ItemState item)
        {
            var def = item?.Definition;
            if (def == null || def.MaxDurability <= 0f) return 1f; // non-durability item
            float max = item.MaxDurability > 0f ? item.MaxDurability : def.MaxDurability;
            float cur = item.CurrentDurability >= 0f ? item.CurrentDurability : max; // -1 = full
            if (max <= 0f) return 1f;
            return Mathf.Clamp(cur / def.MaxDurability, MinDurabilityValueMult, 1f);
        }

        public static int ArmorSale(ItemState item, int price, float ratio)
        {
            if (price <= 0 || ratio <= 0f || item?.Definition?.Category != ItemCategory.Armor) return 0;
            return ApplyDurability(Mathf.RoundToInt(price * ratio), item);
        }

        static int ApplyDurability(int total, ItemState item)
        {
            if (total <= 0) return 0;
            float mult = DurabilityValueMultiplier(item);
            return mult >= 1f ? total : Mathf.Max(1, Mathf.RoundToInt(total * mult));
        }

        // Catalog-wide fallback: aggregates every ShopDefinitionAsset under
        // Resources/Configs/Shops so tooltips can show a sell value even when no
        // shop instance is live. Buy price comes from the global ItemBalanceAsset;
        // the first shop that stocks an item supplies the SellRatio for it.
        static bool s_globalLoaded;
        static readonly Dictionary<string, int> s_globalSellPrices = new();

        public static int GetGlobalSellPrice(ItemState item)
        {
            if (item == null) return 0;
            if (item.Definition?.Category == ItemCategory.Armor)
                return ArmorSale(item, ItemBalanceAsset.PriceOf(item.DefinitionId), DefaultGlobalSellRatio);
            EnsureGlobalCatalog();
            if (item.HasWeaponConfiguration)
                return ApplyDurability(
                    Mathf.RoundToInt(WeaponComponentValue(item.WeaponConfiguration) * DefaultGlobalSellRatio), item);
            if (!s_globalSellPrices.TryGetValue(item.DefinitionId, out var unit))
            {
                // The catalog only knows what some vendor stocks — 8 ids today against 93 priced
                // items — so mods, modules, materials and quest items had no Value line at all
                // even though ItemBalance prices them. Fall back to the authored price at the
                // same ratio a vendor would pay. Display-only: real transactions go through
                // GetSellPrice/GetBuyPrice with the shop's own catalog and ratio.
                int authored = ItemBalanceAsset.PriceOf(item.DefinitionId);
                if (authored <= 0) return 0;
                unit = Mathf.Max(1, Mathf.RoundToInt(authored * DefaultGlobalSellRatio));
            }
            return ApplyDurability(unit * Mathf.Max(1, item.StackCount), item);
        }

        static void EnsureGlobalCatalog()
        {
            if (s_globalLoaded) return;
            s_globalLoaded = true;
            var assets = Resources.LoadAll<ShopDefinitionAsset>("Configs/Shops");
            foreach (var def in assets)
            {
                if (def?.Stock == null) continue;
                float ratio = Mathf.Max(0f, def.SellRatio);
                foreach (var entry in def.Stock)
                {
                    if (string.IsNullOrEmpty(entry.ItemDefId)) continue;
                    if (s_globalSellPrices.ContainsKey(entry.ItemDefId)) continue;
                    int price = ItemBalanceAsset.PriceOf(entry.ItemDefId);
                    s_globalSellPrices[entry.ItemDefId] = Mathf.Max(1, Mathf.RoundToInt(price * ratio));
                }
            }
        }

        /// <summary>
        /// Player picks up an item from the shop. Target slot must be empty — swaps
        /// would double as a sell in the same operation, which complicates UX and
        /// rollback. Caller (UI) refuses the drag visually for non-empty targets.
        /// </summary>
        public static bool TryBuy(Player player, LootableContainerState shop,
            InventorySlotRef shopSlot, InventorySlotRef playerSlot, IRaidEvents events = null)
        {
            if (player == null || shop == null || !shop.IsShop) return false;
            var inv = player.Inventory;
            if (inv == null) return false;

            var item = shop.Inventory.GetSlot(shopSlot);
            if (item == null) return false;
            if (inv.GetSlot(playerSlot) != null) return false;

            int price = GetBuyPrice(shop, item);
            if (!player.TryDebit(price)) return false;

            if (!LootSystem.TryTransfer(shop.Inventory, shopSlot, inv, playerSlot))
            {
                player.Credit(price); // rollback — slot-type mismatch etc.
                return false;
            }
            events?.ItemPurchased();
            return true;
        }

        /// <summary>
        /// Buys into matching backpack stacks first, then into preferredSlot or a free slot.
        /// The whole lot must fit, since it is paid for as one.
        /// </summary>
        public static bool TryBuyToBackpack(Player player, LootableContainerState shop,
            InventorySlotRef shopSlot, int preferredSlot = -1, IRaidEvents events = null)
        {
            if (player == null || shop == null || !shop.IsShop) return false;
            if (!Purchase(player, shop.Inventory, shopSlot,
                    GetBuyPrice(shop, shop.Inventory.GetSlot(shopSlot)), preferredSlot)) return false;
            events?.ItemPurchased();
            return true;
        }

        static bool Purchase(Player player, InventoryState source, InventorySlotRef slot, int price, int preferredSlot)
        {
            var inv = player.Inventory;
            var item = source.GetSlot(slot);
            if (inv == null || item?.Definition == null) return false;
            if ((item.Definition.AllowedSlots & ItemSlotType.Backpack) == 0) return false;

            if (inv.FindFreeBackpackSlot() < 0)
            {
                int room = 0;
                foreach (var target in inv.Backpack)
                    if (InventorySystem.SameStackType(item, target))
                        room += Mathf.Max(0, target.Definition.MaxStackSize - target.StackCount);
                if (room < item.StackCount) return false;
            }

            if (!player.TryDebit(price)) return false;
            if (LootSystem.TryTake(source, slot, inv, preferredSlot)) return true;
            player.Credit(price);
            return false;
        }

        public static bool ExpireBuybackOnEntry(Player player, string levelId)
        {
            if (player == null || player.Buyback.Count == 0 || string.IsNullOrEmpty(levelId) ||
                levelId == "hideout" || levelId == "test_level" || PlayerSpawnSystem.IsTestRange(levelId))
                return false;
            player.Buyback.Clear();
            return true;
        }

        // Round the entire lot up once, including low-value sales.
        public static int BuybackPrice(VendorSale sale) =>
            (int)System.Math.Min(int.MaxValue, (sale.Paid * 13L + 9L) / 10L);

        public static bool TryBuyback(Player player, LootableContainerState shop, VendorSale sale,
            IRaidEvents events = null)
        {
            if (player == null || shop == null || !shop.IsShop || sale == null ||
                sale.Vendor != shop.OwnerNpcId || !player.Buyback.Contains(sale)) return false;

            // Keep regular stock independent of the number of items sold to this vendor.
            var source = new InventoryState();
            source.Backpack[0] = sale.Item;
            if (!Purchase(player, source, InventorySlotRef.BackpackSlot(0), BuybackPrice(sale), -1))
                return false;
            player.Buyback.Remove(sale);
            events?.ItemPurchased();
            return true;
        }

        public static bool TrySell(Player player, LootableContainerState shop,
            InventorySlotRef playerSlot, QuestDatabase quests = null, IRaidEvents events = null)
        {
            if (player == null || shop == null || !shop.IsShop) return false;
            var inv = player.Inventory;
            if (inv == null) return false;

            var item = inv.GetSlot(playerSlot);
            if (item == null) return false;

            int price = GetSellPrice(shop, item);

            inv.SetSlot(playerSlot, null);
            player.Buyback.Insert(0, new VendorSale(shop.OwnerNpcId, item, price));
            player.Credit(price);
            if (quests != null)
                QuestSystem.OnItemSold(player.QuestProgress, quests, price);
            events?.ItemSold();
            return true;
        }
    }
}
