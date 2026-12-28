using System.Collections.Generic;
using Constants;
using NUnit.Framework;
using Session;
using State;
using Systems;
using UnityEngine;

namespace Tests.EditMode
{
    public class ArmorerTests
    {
        [Test]
        public void StockCoversBothSlotsWithoutDuplicates()
        {
            var names = new HashSet<string>();
            int helmets = 0, vests = 0;
            foreach (var model in ShopSystem.ArmorStock())
            {
                Assert.IsTrue(names.Add(model.Id));
                if ((model.AllowedSlots & ItemSlotType.Helmet) != 0) helmets++;
                if ((model.AllowedSlots & ItemSlotType.BodyArmor) != 0) vests++;
            }
            Assert.AreEqual(12, helmets);
            Assert.AreEqual(12, vests);
        }

        [Test]
        public void ActiveShopMustMatchAndBeInRange()
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var actor = state.PlayerEntity = PlayerEntityState.Create(state.AllocateEId(), Vector3.zero);
            var shop = LootableContainerState.CreateShop(state.AllocateEId(), Vector3.zero, "Bastion",
                new InventoryState(), new Dictionary<string, int>(), .5f, 1);
            state.Lootables.Add(shop);
            Assert.IsFalse(ShopSystem.AtArmorer(state));
            actor.LootTargetId = shop.Id;
            Assert.IsTrue(ShopSystem.AtArmorer(state));
            actor.Position = Vector3.right * (LootSystem.LootRange + 1);
            Assert.IsFalse(ShopSystem.AtArmorer(state));
            actor.Position = Vector3.zero;
            shop.OwnerNpcId = "AL";
            Assert.IsFalse(ShopSystem.AtArmorer(state));
        }

        // Integration check against the authored Resources vendored with this Unity project.
        [Test]
        public void LiveBastionCatalogAllowsBuyingBeyondPlayerCapacity()
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var npc = NpcState.Create(state.AllocateEId(), Vector3.zero, "Bastion");
            var def = Resources.Load<ShopDefinitionAsset>("Configs/Shops/ShopBastion");
            Assert.IsNotNull(def);
            var shop = ShopSystem.OpenShopFor(state, npc, def);
            var names = new HashSet<string>();
            int last = -1;
            for (int i = 0; i < shop.Inventory.Backpack.Length; i++)
            {
                var it = shop.Inventory.Backpack[i];
                if (it?.Definition?.Category != ItemCategory.Armor) continue;
                Assert.IsTrue(names.Add(it.DefinitionId));
                Assert.Greater(ShopSystem.GetBuyPrice(shop, it), 0);
                last = i;
            }
            Assert.AreEqual(24, names.Count);
            Assert.IsTrue(shop.ShopCatalog.ContainsKey("Ammo_Pistol"));
            Assert.GreaterOrEqual(last, InventoryState.BackpackSize);
            var player = new Player();
            var slot = InventorySlotRef.BackpackSlot(last);
            var item = shop.Inventory.GetSlot(slot);
            int cost = ShopSystem.GetBuyPrice(shop, item);
            player.ProfileState.Credits = cost - 1;
            Assert.IsFalse(ShopSystem.TryBuyToBackpack(player, shop, slot));
            Assert.AreSame(item, shop.Inventory.GetSlot(slot));
            player.Credit(1);
            Assert.IsTrue(ShopSystem.TryBuyToBackpack(player, shop, slot));
            Assert.AreEqual(0, player.Credits);
            Assert.AreSame(item, player.Inventory.Backpack[0]);
            Assert.IsNull(shop.Inventory.GetSlot(slot));
            Assert.AreEqual(InventoryState.BackpackSize, player.Inventory.Backpack.Length);
        }
    }
}
