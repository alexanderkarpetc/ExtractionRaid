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
        [TestCase("Rivet", "Weapon", "Weapon")]
        [TestCase("Bastion", "Armor_Basic", "Helmet_Basic")]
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
