using Constants;
using NUnit.Framework;
using Session;
using State;
using Systems;
using UnityEngine;

namespace Tests.EditMode
{
    public class HideoutVendorTests
    {
        [Test]
        public void RaidEntryExpiresEveryVendorButHideoutAndTrainingKeepSales()
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var player = new Player();
            foreach (string vendor in new[] { "Bastion", "Rivet" })
                player.Buyback.Add(new VendorSale(vendor, ItemState.Create(state.AllocateEId(), "Bandage"), 1));
            Assert.IsFalse(ShopSystem.ExpireBuybackOnEntry(player, "hideout"));
            Assert.IsFalse(ShopSystem.ExpireBuybackOnEntry(player, "shooting_range"));
            Assert.AreEqual(2, player.Buyback.Count);
            Assert.IsTrue(ShopSystem.ExpireBuybackOnEntry(player, "level_01"));
            Assert.IsEmpty(player.Buyback);
            Assert.IsFalse(ShopSystem.ExpireBuybackOnEntry(player, "level_01"));
        }

        [Test]
        public void BuybackIsVendorSpecificAndRestoresTheSameDamagedItemOnce()
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var shop = ShopSystem.OpenShopFor(state, new NpcState { NpcId = "Bastion" },
                Resources.Load<ShopDefinitionAsset>("Configs/Shops/ShopBastion"));
            var other = ShopSystem.OpenShopFor(state, new NpcState { NpcId = "Rivet" },
                Resources.Load<ShopDefinitionAsset>("Configs/Shops/ShopRivet"));
            var player = new Player();
            player.TryDebit(player.Credits);
            var helmet = ItemState.Create(state.AllocateEId(), "Helmet_Steel");
            helmet.MaxDurability = 100;
            helmet.CurrentDurability = 73;
            player.Inventory.Backpack[0] = helmet;
            Assert.IsTrue(ShopSystem.TrySell(player, shop, InventorySlotRef.BackpackSlot(0)));
            var sale = player.Buyback[0];
            int price = ShopSystem.BuybackPrice(sale);
            Assert.AreEqual(System.Math.Ceiling(sale.Paid * 1.3m), price);
            Assert.IsFalse(ShopSystem.TryBuyback(player, shop, sale));
            Assert.AreEqual(sale.Paid, player.Credits);
            player.Credit(price);
            Assert.IsFalse(ShopSystem.TryBuyback(player, other, sale));
            ShopSystem.CloseShopFor(state, "Bastion");
            shop = ShopSystem.OpenShopFor(state, new NpcState { NpcId = "Bastion" },
                Resources.Load<ShopDefinitionAsset>("Configs/Shops/ShopBastion"));
            Assert.IsTrue(ShopSystem.TryBuyback(player, shop, sale));
            Assert.AreSame(helmet, player.Inventory.Backpack[0]);
            Assert.AreEqual(73, helmet.CurrentDurability);
            Assert.IsEmpty(player.Buyback);
            Assert.IsFalse(ShopSystem.TryBuyback(player, shop, sale));
            Assert.AreEqual(sale.Paid, player.Credits);
        }

        [Test]
        public void FullBagCannotPartiallyBuyBackAndSavedSalesKeepTheOriginalPrice()
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var shop = ShopSystem.OpenShopFor(state, new NpcState { NpcId = "Bastion" },
                Resources.Load<ShopDefinitionAsset>("Configs/Shops/ShopBastion"));
            var player = new Player();
            player.Credit(50);
            var sale = new VendorSale("Bastion", ItemState.Create(state.AllocateEId(), "Bandage", 3), 11);
            player.Buyback.Add(sale);
            Assert.AreEqual(15, ShopSystem.BuybackPrice(sale));
            var saved = JsonUtility.FromJson<Save.SaveData>(JsonUtility.ToJson(player.ToSaveData()));
            Assert.AreEqual(11, saved.Buyback[0].Paid);
            Assert.AreEqual("Bastion", saved.Buyback[0].Vendor);
            Assert.AreEqual(3, saved.Buyback[0].Item.StackCount);
            var bag = player.Inventory.Backpack;
            for (int i = 0; i < bag.Length; i++)
                bag[i] = ItemState.Create(state.AllocateEId(), "Helmet_Steel");
            bag[0] = ItemState.Create(state.AllocateEId(), "Bandage", sale.Item.Definition.MaxStackSize - 1);
            int credits = player.Credits;
            Assert.IsFalse(ShopSystem.TryBuyback(player, shop, sale));
            Assert.AreEqual(credits, player.Credits);
            Assert.AreEqual(3, sale.Item.StackCount);
            Assert.AreSame(sale, player.Buyback[0]);
            bag[1] = null;
            Assert.IsTrue(ShopSystem.TryBuyback(player, shop, sale));
            Assert.AreEqual(credits - 15, player.Credits);
            Assert.AreEqual(2, bag[1].StackCount);
        }

        [Test]
        public void SellingBackpackStackCreditsOnceAndLeavesOtherStacksAlone()
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var shop = ShopSystem.OpenShopFor(state, new NpcState { NpcId = "Bastion" },
                Resources.Load<ShopDefinitionAsset>("Configs/Shops/ShopBastion"));
            var seller = new Player();
            var slot = InventorySlotRef.BackpackSlot(0);
            var stack = ItemState.Create(state.AllocateEId(), "Bandage", 3);
            var other = ItemState.Create(state.AllocateEId(), "Bandage", 2);
            seller.Inventory.SetSlot(slot, stack);
            seller.Inventory.SetSlot(InventorySlotRef.BackpackSlot(1), other);
            int price = ShopSystem.GetSellPrice(shop, stack);
            int before = seller.Credits;
            Assert.Greater(price, 0);
            Assert.IsTrue(ShopSystem.TrySell(seller, shop, slot));
            Assert.IsFalse(ShopSystem.TrySell(seller, shop, slot));
            Assert.AreEqual(before + price, seller.Credits);
            Assert.IsNull(seller.Inventory.GetSlot(slot));
            Assert.AreSame(other, seller.Inventory.GetSlot(InventorySlotRef.BackpackSlot(1)));
        }

        [TestCase("Rivet", "Weapon", "Weapon")]
        [TestCase("Bastion", "Armor_Scrap", "Helmet_HardHat")]
        public void PurchaseTransfersConfiguredStockAndChargesOnce(string owner, string first, string second)
        {
            var definition = Resources.Load<ShopDefinitionAsset>("Configs/Shops/Shop" + owner);
            Assert.AreEqual(owner, definition.OwnerNpcId);
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var shop = ShopSystem.OpenShopFor(state, new NpcState { NpcId = owner }, definition);
            var buyer = new Player();
            buyer.TryDebit(buyer.Credits);
            for (int i = 0; i < 2; i++)
            {
                var slot = InventorySlotRef.BackpackSlot(i);
                var item = shop.Inventory.GetSlot(slot);
                Assert.AreEqual(i == 0 ? first : second, item.DefinitionId);
                Assert.AreEqual(first == "Weapon", item.HasWeaponConfiguration);
                int price = ShopSystem.GetBuyPrice(shop, item);
                Assert.Greater(price, 0);
                Assert.IsFalse(ShopSystem.TryBuy(buyer, shop, slot, slot));
                buyer.Credit(price);
                Assert.IsTrue(ShopSystem.TryBuy(buyer, shop, slot, slot));
                Assert.AreEqual(0, buyer.Credits);
                Assert.IsNull(shop.Inventory.GetSlot(slot));
                Assert.AreSame(item, buyer.Inventory.GetSlot(slot));
            }
        }
    }
}
