using System.Collections.Generic;
using Adapters;
using Quests;
using State;
using Systems;

namespace View.UI.Tooltip.Builders
{
    /// <summary>
    /// Builds a <see cref="TooltipModel"/> for any inventory item. Delegates to
    /// <see cref="WeaponTooltipBuilder"/> for built weapon items, and to
    /// <see cref="ModuleTooltipBuilder"/> for Weapon Builder module items
    /// (Payload / Delivery cores stored у backpack as standalone items — Tier 6 G1).
    /// Falls through to the generic item view (stack count, armor, ammo) otherwise.
    ///
    /// Pure C# — no Unity refs — fully unit-testable.
    /// </summary>
    public static class ItemTooltipBuilder
    {
        public static TooltipModel For(ItemState item,
            ICoreDefinitionRegistry registry = null,
            QuestDatabase questDatabase = null,
            LootableContainerState shopContext = null,
            bool itemIsInShop = false,
            bool canModify = false)
        {
            if (item == null) return new TooltipModel(string.Empty);
            if (item.HasWeaponConfiguration)
            {
                var weaponModel = WeaponTooltipBuilder.For(item, registry, canModify);
                weaponModel = AppendQuestUsage(weaponModel, item.DefinitionId, questDatabase);
                return AppendPrice(weaponModel, item, shopContext, itemIsInShop);
            }

            // Tier 6 G1: module items у backpack share identity з palette cards у
            // Builder — tooltip має бути однаковий, не generic "module name only".
            if (registry != null)
            {
                // Modules go through the same price/quest append as everything else — a core sitting
                // in the backpack is a tradeable item, and it used to be the one item type that
                // showed neither its worth nor the quest asking for it.
                if (registry.TryGetPayload(item.DefinitionId, out var payloadDef))
                {
                    var payloadModel = ModuleTooltipBuilder.ForPayload(payloadDef);
                    payloadModel = AppendQuestUsage(payloadModel, item.DefinitionId, questDatabase);
                    return AppendPrice(payloadModel, item, shopContext, itemIsInShop);
                }
                if (registry.TryGetDelivery(item.DefinitionId, out var deliveryDef))
                {
                    var deliveryModel = ModuleTooltipBuilder.ForDelivery(deliveryDef);
                    deliveryModel = AppendQuestUsage(deliveryModel, item.DefinitionId, questDatabase);
                    return AppendPrice(deliveryModel, item, shopContext, itemIsInShop);
                }

                // Attachment mods: show slot + stat deltas instead of a title-only generic view.
                if (registry.TryGetAttachment(item.DefinitionId, out var attachmentDef) && attachmentDef != null)
                {
                    var attModel = AttachmentTooltipBuilder.For(attachmentDef, item);
                    attModel = AppendQuestUsage(attModel, item.DefinitionId, questDatabase);
                    return AppendPrice(attModel, item, shopContext, itemIsInShop);
                }
            }

            var def   = item.Definition;
            var title = def?.DisplayName ?? item.DefinitionId;

            var sections = new List<TooltipSection>();

            if (item.IsResourceItem)
            {
                sections.Add(new TooltipSection(null, new[]
                {
                    new TooltipRow("Resource", $"{item.CurrentResource}/{item.MaxResource}"),
                }));
            }
            else if (item.StackCount > 1)
            {
                sections.Add(new TooltipSection(null, new[]
                {
                    new TooltipRow("Quantity", $"x{item.StackCount}"),
                }));
            }

            if (def != null && def.ArmorPoints > 0f)
            {
                float max = item.HasCustomDurability ? item.MaxDurability     : def.MaxDurability;
                float cur = item.HasCustomDurability ? item.CurrentDurability : max;
                sections.Add(new TooltipSection("Armor", new[]
                {
                    new TooltipRow("Armor Class",  def.ArmorClass.ToString()),
                    new TooltipRow("Armor Points", def.ArmorPoints.ToString("0")),
                    new TooltipRow("Durability",   $"{cur:0.##}/{max:0.##}"),
                    new TooltipRow("Factory max", $"{def.MaxDurability:0.##}"),
                    new TooltipRow("Move Speed",   $"-{ArmorSystem.PieceSpeedPenalty(def.ArmorPoints, def.MaxDurability) * 100f:0}%"),
                }));
            }

            if (def != null && !string.IsNullOrEmpty(def.AmmoType))
            {
                var rows = new List<TooltipRow>();
                if (def.DamageMultiplier != 1f) rows.Add(new TooltipRow("Damage", $"{def.DamageMultiplier * 100f:0}%"));
                if (def.HeadshotBonus > 0f) rows.Add(new TooltipRow("Headshot", $"+{def.HeadshotBonus:0.##}×"));
                if (def.Penetration > 0f) rows.Add(new TooltipRow("Penetration",   def.Penetration.ToString("0.##")));
                if (def.ArmorDamage > 0f) rows.Add(new TooltipRow("Armor Damage",  def.ArmorDamage.ToString("0.##")));
                if (def.BleedChance > 0f) rows.Add(new TooltipRow("Bleed Chance",  $"{def.BleedChance * 100f:0}%"));
                if (rows.Count > 0)
                    sections.Add(new TooltipSection("Ammo", rows));
            }

            string subtitle = null;
            string description = null;
            if (def != null && def.Category == ItemCategory.Quest)
            {
                subtitle = "Quest Item";
                AppendQuestInfo(item.DefinitionId, questDatabase, sections, out description);
            }

            string footer = QuickSlotRules.IsMedkit(item.DefinitionId) || QuickSlotRules.IsBandage(item.DefinitionId)
                ? "Hold a bound quick-slot key to use"
                : null;

            var model = new TooltipModel(title, subtitle, sections, description, footer);
            return AppendPrice(model, item, shopContext, itemIsInShop);
        }

        /// <summary>
        /// "Used For" for the branches that return a purpose-built model (weapon, attachment) —
        /// the generic path builds it inline. A quest that asks for a specific gun or mod used to
        /// leave no trace on the item itself, so the player had no way to tell it was wanted.
        /// </summary>
        static TooltipModel AppendQuestUsage(TooltipModel model, string itemId, QuestDatabase database)
        {
            if (database == null) return model;

            var sections = new List<TooltipSection>();
            AppendQuestInfo(itemId, database, sections, out var description);
            if (sections.Count == 0) return model;

            var combined = new List<TooltipSection>(
                (model.Sections?.Count ?? 0) + sections.Count);
            if (model.Sections != null) combined.AddRange(model.Sections);
            combined.AddRange(sections);

            return new TooltipModel(model.Title, model.Subtitle, combined,
                string.IsNullOrEmpty(model.Description) ? description : model.Description,
                model.Footer, model.FooterAccent);
        }

        static TooltipModel AppendPrice(TooltipModel model, ItemState item,
            LootableContainerState shop, bool itemIsInShop)
        {
            int price;
            string label;
            if (shop != null && shop.IsShop && itemIsInShop)
            {
                price = Systems.ShopSystem.GetBuyPrice(shop, item);
                label = "Buy";
            }
            else if (shop != null && shop.IsShop)
            {
                price = Systems.ShopSystem.GetSellPrice(shop, item);
                label = "Sell";
            }
            else
            {
                price = Systems.ShopSystem.GetGlobalSellPrice(item);
                label = "Value";
            }
            if (price <= 0) return model;
            var existing = model.Sections;
            var combined = new List<TooltipSection>(existing != null ? existing.Count + 1 : 1);
            if (existing != null) combined.AddRange(existing);
            combined.Add(new TooltipSection(null, new[]
            {
                new TooltipRow(label, price + "¢"),
            }));
            // Preserve the footer/accent (e.g. a weapon's "Right-click to modify") — the price
            // section is additive, it must not wipe the rest of the model.
            return new TooltipModel(model.Title, model.Subtitle, combined, model.Description,
                model.Footer, model.FooterAccent);
        }

        static void AppendQuestInfo(string itemId, QuestDatabase database,
            List<TooltipSection> sections, out string description)
        {
            description = null;
            if (database == null) return;

            var rows = new List<TooltipRow>();
            string firstDescription = null;

            foreach (var entry in database.Entries)
            {
                var quest = entry.Quest;
                if (quest == null || !QuestReferencesItem(quest, itemId)) continue;

                rows.Add(new TooltipRow(
                    string.IsNullOrEmpty(quest.DisplayName) ? quest.Id : quest.DisplayName,
                    string.IsNullOrEmpty(quest.NpcId) ? "" : quest.NpcId));

                if (firstDescription == null && !string.IsNullOrEmpty(quest.Description))
                    firstDescription = quest.Description;
            }

            if (rows.Count > 0)
                sections.Add(new TooltipSection("Used For", rows));

            description = firstDescription;
        }

        static bool QuestReferencesItem(QuestDefinition quest, string itemId)
        {
            if (quest.Tasks != null)
            {
                foreach (var task in quest.Tasks)
                {
                    switch (task)
                    {
                        case FindAndTransferTask t when t.QuestItemId == itemId: return true;
                        case CraftTask t           when t.ItemId == itemId:      return true;
                        case FindItemTask t        when t.ItemId == itemId:      return true;
                    }
                }
            }

            if (quest.Rewards != null)
            {
                foreach (var reward in quest.Rewards)
                    if (reward.ItemId == itemId) return true;
            }

            return false;
        }
    }
}
