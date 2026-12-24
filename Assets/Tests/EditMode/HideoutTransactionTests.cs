using Adapters;
using Constants;
using NUnit.Framework;
using Session;
using State;
using Systems;

namespace Tests.EditMode
{
    public class ShopTransactionTests
    {
        RaidEventBuffer _events;
        Player _player;
        LootableContainerState _shop;
        readonly InventorySlotRef _slot = InventorySlotRef.BackpackSlot(0);

        [SetUp]
        public void SetUp()
        {
            _events = new RaidEventBuffer();
            _player = new Player();
            _player.Credit(100);
            _shop = new LootableContainerState
            {
                IsShop = true, OwnerNpcId = "Test", Inventory = new InventoryState(), DefaultSellPrice = 2
            };
            _shop.Inventory.Backpack[0] = ItemState.Create(new EId(1), "Bandage", 2);
        }

        [Test]
        public void SelectedSlot_RefundIsSilent_ThenTwoRealPurchases()
        {
            int balance = _player.Credits;
            Assert.IsFalse(ShopSystem.TryBuy(_player, _shop, _slot, InventorySlotRef.Helmet(), _events));
            Assert.AreEqual(balance, _player.Credits);
            Assert.IsEmpty(_events.All);
            Assert.IsTrue(ShopSystem.TryBuy(_player, _shop, _slot, _slot, _events));
            Assert.IsFalse(ShopSystem.TryBuy(_player, _shop, _slot, _slot, _events));
            _shop.Inventory.Backpack[0] = ItemState.Create(new EId(2), "Bandage");
            Assert.IsTrue(ShopSystem.TryBuyToBackpack(_player, _shop, _slot, events: _events));
            Assert.AreEqual(2, _events.All.Count);
            Assert.AreEqual(RaidEventType.ItemPurchased, _events.All[0].Type);
            Assert.AreEqual(RaidEventType.ItemPurchased, _events.All[1].Type);
        }

        [Test]
        public void WholeLot_MustFit_AndFillingTwoStacksSoundsOnce()
        {
            var bag = _player.Inventory.Backpack;
            for (int i = 0; i < bag.Length; i++)
                bag[i] = ItemState.Create(new EId(10 + i), "Bandage", 3);
            bag[0].StackCount = 2;
            int balance = _player.Credits;
            Assert.IsFalse(ShopSystem.TryBuyToBackpack(_player, _shop, _slot, events: _events));
            Assert.AreEqual(balance, _player.Credits);
            Assert.IsEmpty(_events.All);
            bag[1].StackCount = 2;
            Assert.IsTrue(ShopSystem.TryBuyToBackpack(_player, _shop, _slot, events: _events));
            Assert.AreEqual(3, bag[0].StackCount);
            Assert.AreEqual(3, bag[1].StackCount);
            Assert.AreEqual(1, _events.All.Count);
            Assert.AreEqual(RaidEventType.ItemPurchased, _events.All[0].Type);
        }

        [Test]
        public void InsufficientCredits_NoPurchase()
        {
            _player.TryDebit(_player.Credits);
            Assert.IsFalse(ShopSystem.TryBuyToBackpack(_player, _shop, _slot, events: _events));
            Assert.IsFalse(ShopSystem.TryBuy(_player, _shop, _slot, _slot, _events));
            Assert.IsEmpty(_events.All);
        }

        [Test]
        public void SaleAndBuyback_OnlyCompletedTransfersEmit()
        {
            _player.Inventory.Backpack[0] = ItemState.Create(new EId(2), "Bandage");
            Assert.IsTrue(ShopSystem.TrySell(_player, _shop, _slot, events: _events));
            Assert.IsFalse(ShopSystem.TrySell(_player, _shop, _slot, events: _events));
            var sale = _player.Buyback[0];
            _player.TryDebit(_player.Credits);
            Assert.IsFalse(ShopSystem.TryBuyback(_player, _shop, sale, _events));
            _player.Credit(ShopSystem.BuybackPrice(sale));
            Assert.IsTrue(ShopSystem.TryBuyback(_player, _shop, sale, _events));
            Assert.IsFalse(ShopSystem.TryBuyback(_player, _shop, sale, _events));
            Assert.AreEqual(2, _events.All.Count);
            Assert.AreEqual(RaidEventType.ItemSold, _events.All[0].Type);
            Assert.AreEqual(RaidEventType.ItemPurchased, _events.All[1].Type);
        }
    }

    public class CraftTransactionTests
    {
        [Test]
        public void Craft_EachRecipeGrantsItsAdvertisedOutput()
        {
            foreach (var recipe in CraftConstants.GetAll())
            {
                var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
                var inv = new InventoryState();
                foreach (var part in recipe.Ingredients)
                    Assert.AreEqual(part.Count, InventorySystem.AddToBackpack(inv, part.DefinitionId,
                        part.Count, state.AllocateEId), recipe.RecipeId);
                Assert.IsTrue(CraftingSystem.CanCraft(inv, recipe), recipe.RecipeId);
                Assert.IsTrue(CraftingSystem.TryCraft(state, inv, recipe.RecipeId), recipe.RecipeId);
                Assert.AreEqual(recipe.ResultCount, CraftingSystem.CountIngredient(inv, recipe.ResultItemId),
                    recipe.RecipeId);
            }
        }

        [Test]
        public void Craft_ReusesConsumedSlotEvenWithFullBackpack()
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var events = new RaidEventBuffer();
            var inv = new InventoryState();
            inv.Backpack[0] = ItemState.Create(state.AllocateEId(), "Cloth", 2);
            Assert.AreEqual(CraftBlocker.MissingMaterials, CraftingSystem.Check(inv, CraftConstants.Bandage));
            Assert.IsFalse(CraftingSystem.TryCraft(state, inv, "Bandage", events));
            inv.Backpack[1] = ItemState.Create(state.AllocateEId(), "Adhesive");
            for (int i = 2; i < inv.Backpack.Length; i++)
                inv.Backpack[i] = ItemState.Create(state.AllocateEId(), "Metal_Parts");
            Assert.IsEmpty(events.All);
            Assert.IsTrue(CraftingSystem.CanCraft(inv, CraftConstants.Bandage));
            Assert.IsTrue(CraftingSystem.TryCraft(state, inv, "Bandage", events));
            Assert.IsFalse(CraftingSystem.TryCraft(state, inv, "Bandage", events));
            Assert.AreEqual("Bandage", inv.Backpack[0].DefinitionId);
            Assert.AreEqual(1, events.All.Count);
            Assert.AreEqual(RaidEventType.ItemCrafted, events.All[0].Type);
        }

        [Test]
        public void Craft_FillsExistingStackBeforeReusingAnEarlierSlot()
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var inv = new InventoryState();
            inv.Backpack[0] = ItemState.Create(state.AllocateEId(), "Cloth", 2);
            inv.Backpack[1] = ItemState.Create(state.AllocateEId(), "Adhesive");
            var existing = inv.Backpack[5] = ItemState.Create(state.AllocateEId(), "Bandage", 2);
            inv.QuickSlotBindings[0] = 5;
            Assert.IsTrue(CraftingSystem.TryCraft(state, inv, "Bandage"));
            Assert.AreSame(existing, inv.Backpack[5]);
            Assert.AreEqual(3, existing.StackCount);
            Assert.AreEqual(5, inv.QuickSlotBindings[0]);
            Assert.IsNull(inv.Backpack[0]);
            Assert.IsNull(inv.Backpack[1]);
            Assert.AreEqual(1, inv.Version);
        }

        [Test]
        public void Craft_FullBackpackMustFitEntireBatchBeforeSpending()
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var inv = new InventoryState();
            var events = new RaidEventBuffer();
            var bag = inv.Backpack;
            int cap = ItemDefinition.Get("Ammo_Rifle").MaxStackSize;
            bag[0] = ItemState.Create(state.AllocateEId(), "Gunpowder", 3);
            bag[1] = ItemState.Create(state.AllocateEId(), "Metal_Parts", 3);
            bag[2] = ItemState.Create(state.AllocateEId(), "Ammo_Rifle", cap - 2);
            bag[3] = ItemState.Create(state.AllocateEId(), "Ammo_Rifle", cap - 2);
            for (int i = 4; i < bag.Length; i++) bag[i] = ItemState.Create(state.AllocateEId(), "Cloth");
            Assert.IsTrue(CraftConstants.TryGet("RifleAmmo", out var recipe));
            Assert.AreEqual(CraftBlocker.BackpackFull, CraftingSystem.Check(inv, recipe));
            Assert.IsFalse(CraftingSystem.TryCraft(state, inv, "RifleAmmo", events));
            Assert.AreEqual(3, bag[0].StackCount);
            Assert.AreEqual(3, bag[1].StackCount);
            Assert.AreEqual(cap - 2, bag[2].StackCount);
            Assert.AreEqual(0, inv.Version);
            Assert.IsEmpty(events.All);

            bag[3].StackCount--;
            Assert.IsTrue(CraftingSystem.CanCraft(inv, recipe));
            Assert.IsTrue(CraftingSystem.TryCraft(state, inv, "RifleAmmo", events));
            Assert.AreEqual(cap, bag[2].StackCount);
            Assert.AreEqual(cap, bag[3].StackCount);
            Assert.AreEqual(1, bag[0].StackCount);
            Assert.AreEqual(1, bag[1].StackCount);
            Assert.AreEqual(1, events.All.Count);
        }

        [Test]
        public void Craft_OnlyOverflowGetsANewStack()
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var inv = new InventoryState();
            int cap = ItemDefinition.Get("Ammo_Rifle").MaxStackSize;
            inv.Backpack[0] = ItemState.Create(state.AllocateEId(), "Gunpowder", 2);
            inv.Backpack[1] = ItemState.Create(state.AllocateEId(), "Metal_Parts", 2);
            inv.Backpack[2] = ItemState.Create(state.AllocateEId(), "Ammo_Rifle", cap - 2);
            Assert.IsTrue(CraftingSystem.TryCraft(state, inv, "RifleAmmo"));
            Assert.AreEqual(cap, inv.Backpack[2].StackCount);
            Assert.AreEqual("Ammo_Rifle", inv.Backpack[0].DefinitionId);
            Assert.AreEqual(3, inv.Backpack[0].StackCount);
            Assert.IsNull(inv.Backpack[1]);
        }
    }

    public class BuildingTransactionTests
    {
        [Test]
        public void MaxLevel_OpeningOrRetryingCannotEmitUpgrade()
        {
            var player = new Player();
            var events = new RaidEventBuffer();
            const BuildingKind kind = BuildingKind.Crafting;
            player.SetBuildingLevel(kind, BuildingConstants.MaxLevel);
            Assert.IsFalse(BuildingSystem.CanAffordUpgrade(player, kind));
            Assert.IsFalse(BuildingSystem.TryUpgrade(player, kind, BuildingConstants.MaxLevel, null, events));
            Assert.IsEmpty(events.All);
        }

        [Test]
        public void Upgrade_SplitsCostAcrossStores_StaleChoiceCannotPayForAnotherLevel()
        {
            var player = new Player();
            var events = new RaidEventBuffer();
            const BuildingKind kind = BuildingKind.Crafting;
            Assert.IsFalse(BuildingSystem.TryUpgrade(player, kind, 0, null, events));
            Assert.IsEmpty(events.All);
            int id = 0;
            foreach (var part in BuildingConstants.GetUpgradeRecipe(kind, 0))
                player.Stash.Add(ItemState.Create(new EId(++id), part.ItemId, part.Count));
            player.Stash[0].StackCount--;
            player.Inventory.Backpack[0] = ItemState.Create(new EId(++id), player.Stash[0].DefinitionId);
            foreach (var part in BuildingConstants.GetUpgradeRecipe(kind, 1))
                player.Stash.Add(ItemState.Create(new EId(++id), part.ItemId, part.Count));
            Assert.IsTrue(BuildingSystem.TryUpgrade(player, kind, 0, null, events));
            Assert.IsNull(player.Inventory.Backpack[0]);
            Assert.IsTrue(BuildingSystem.CanAffordUpgrade(player, kind));
            Assert.IsFalse(BuildingSystem.TryUpgrade(player, kind, 0, null, events));
            Assert.AreEqual(1, player.GetBuildingLevel(kind));
            Assert.AreEqual(1, events.All.Count);
            Assert.AreEqual(RaidEventType.BuildingUpgraded, events.All[0].Type);
        }
    }
}
