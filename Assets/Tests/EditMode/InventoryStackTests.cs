using NUnit.Framework;
using State;
using Systems;

namespace Tests.EditMode
{
    public class InventoryStackTests
    {
        InventoryState _inv;

        [SetUp]
        public void Setup()
        {
            _inv = new InventoryState();
            _inv.Backpack[1] = ItemState.Create(new EId(1), "Ammo_Rifle", 8);
            _inv.QuickSlotBindings[0] = 1;
        }

        [Test]
        public void SplitKeepsOriginalIdentityAndBinding()
        {
            Assert.IsTrue(InventorySystem.TrySplitStack(_inv, 1, 3, () => new EId(2)));
            Assert.AreEqual(5, _inv.Backpack[1].StackCount);
            Assert.AreEqual(new EId(1), _inv.Backpack[1].Id);
            Assert.AreEqual(1, _inv.QuickSlotBindings[0]);
            Assert.AreEqual(3, _inv.Backpack[0].StackCount);
            Assert.AreEqual(new EId(2), _inv.Backpack[0].Id);
            Assert.AreEqual(1, _inv.Version);
        }

        [TestCase(0)]
        [TestCase(8)]
        [TestCase(-1)]
        public void InvalidSplitDoesNotAllocate(int amount)
        {
            Assert.IsFalse(InventorySystem.TrySplitStack(_inv, 1, amount, () => throw new System.Exception()));
            Assert.AreEqual(8, _inv.Backpack[1].StackCount);
            Assert.AreEqual(0, _inv.Version);
        }

        [Test]
        public void FullBackpackRejectsSplit()
        {
            for (int i = 0; i < _inv.Backpack.Length; i++)
                _inv.Backpack[i] ??= ItemState.Create(new EId(10 + i), "Cloth");
            Assert.IsFalse(InventorySystem.TrySplitStack(_inv, 1, 2, () => new EId(99)));
            Assert.AreEqual(8, _inv.Backpack[1].StackCount);
        }
    }

    public class InventoryAutoStackTests
    {
        readonly InventorySlotRef _first = InventorySlotRef.BackpackSlot(0);
        InventoryState _bag;

        [SetUp]
        public void Setup()
        {
            _bag = new InventoryState();
            _bag.Backpack[3] = Make("Bandage", 2);
        }

        ItemState Make(string id, int count = 1) =>
            ItemState.Create(EditModeTestsUtils.NewAllocator()(), id, count);

        [Test]
        public void TakeFillsPartialStackThenUsesPreferredSlot()
        {
            var loot = new InventoryState();
            loot.Backpack[0] = Make("Bandage", 3);
            Assert.IsTrue(LootSystem.TryTake(loot, _first, _bag, 7));
            Assert.IsNull(loot.Backpack[0]);
            Assert.AreEqual(3, _bag.Backpack[3].StackCount);
            Assert.AreEqual(2, _bag.Backpack[7].StackCount);
        }

        [Test]
        public void FullBackpackLeavesRemainderInSource()
        {
            for (int i = 0; i < _bag.Backpack.Length; i++) _bag.Backpack[i] ??= Make("Medkit");
            var loot = new InventoryState();
            loot.Backpack[0] = Make("Bandage", 3);
            Assert.IsTrue(LootSystem.TryTake(loot, _first, _bag));
            Assert.AreEqual(3, _bag.Backpack[3].StackCount);
            Assert.AreEqual(2, loot.Backpack[0].StackCount);
            Assert.IsFalse(LootSystem.TryTake(loot, _first, _bag));
        }

        [Test]
        public void PartlyUsedMedkitsNeverStack()
        {
            _bag.Backpack[0] = Make("Medkit");
            var used = Make("Medkit");
            used.Resource = 70;
            var loot = new InventoryState();
            loot.Backpack[0] = used;
            Assert.IsTrue(LootSystem.TryTake(loot, _first, _bag));
            Assert.AreSame(used, _bag.Backpack[1]);
            Assert.AreEqual(70, used.Resource);
            Assert.AreEqual(1, _bag.Backpack[0].StackCount);
        }

        [Test]
        public void StashWithdrawalStacks()
        {
            var stash = new System.Collections.Generic.List<ItemState> { Make("Bandage") };
            Assert.IsTrue(StashSystem.TryTake(stash, 0, _bag));
            Assert.AreEqual(0, stash.Count);
            Assert.AreEqual(3, _bag.Backpack[3].StackCount);
        }

        [Test]
        public void FloorPickupStacksAndLeavesOverflowOnGround()
        {
            for (int i = 0; i < _bag.Backpack.Length; i++) _bag.Backpack[i] ??= Make("Medkit");
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var ground = GroundItemState.Create(state.AllocateEId(), "Bandage", UnityEngine.Vector3.zero, 3);
            state.GroundItems.Add(ground);
            Assert.IsTrue(InventorySystem.TryPickUp(state, _bag, ground.Id, new Fakes.FakeRaidEvents()));
            Assert.AreEqual(3, _bag.Backpack[3].StackCount);
            Assert.AreEqual(2, ground.StackCount);
            CollectionAssert.Contains(state.GroundItems, ground);
        }
    }

    public class LootFeedbackTests
    {
        [Test]
        public void PartialGroundTakeThenFullBag_ConfirmsOnceWithoutDespawn()
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var events = new Adapters.RaidEventBuffer();
            var bag = new InventoryState();
            for (int i = 0; i < bag.Backpack.Length; i++)
                bag.Backpack[i] = ItemState.Create(state.AllocateEId(), i == 0 ? "Bandage" : "Medkit", 2);
            var item = GroundItemState.Create(state.AllocateEId(), "Bandage", UnityEngine.Vector3.zero, 3);
            state.GroundItems.Add(item);

            Assert.True(events.ConfirmLootTake(InventorySystem.TryPickUp(state, bag, item.Id, events)));
            Assert.False(events.ConfirmLootTake(InventorySystem.TryPickUp(state, bag, item.Id, events)));
            Assert.AreEqual(2, state.GroundItems[0].StackCount);
            Assert.AreEqual(1, events.All.Count);
            Assert.AreEqual(Adapters.RaidEventType.LootTaken, events.All[0].Type);
        }

        [Test]
        public void TakeAll_ConfirmsMixedResultOnceAndIgnoresEmptyAttempt()
        {
            var events = new Adapters.RaidEventBuffer();
            var bag = new InventoryState();
            var loot = new InventoryState();
            for (int i = 2; i < bag.Backpack.Length; i++)
                bag.Backpack[i] = ItemState.Create(new EId(i + 10), "Medkit");
            for (int i = 0; i < 3; i++)
                loot.Backpack[i] = ItemState.Create(new EId(i + 1), "Medkit");
            for (int attempt = 0; attempt < 2; attempt++)
            {
                bool moved = false;
                for (int i = 0; i < 3; i++)
                    moved |= LootSystem.TryTake(loot, InventorySlotRef.BackpackSlot(i), bag);
                events.ConfirmLootTake(moved, batch: true);
            }
            Assert.NotNull(loot.Backpack[2]);
            Assert.AreEqual(1, events.All.Count);
            Assert.AreEqual(Adapters.RaidEventType.LootTakenAll, events.All[0].Type);
        }

        [Test]
        public void IndependentTakesInOneFrameDoNotMerge()
        {
            var events = new Adapters.RaidEventBuffer();
            events.ConfirmLootTake(true);
            events.ConfirmLootTake(true);
            Assert.AreEqual(2, events.All.Count);
        }
    }

    public class InventoryCraftRefreshTests
    {
        [Test]
        public void CraftInvalidatesConsumedSlotBeforeItIsReused()
        {
            var inv = new InventoryState();
            inv.Backpack[0] = ItemState.Create(new EId(1), "Cloth", 2);
            inv.Backpack[1] = ItemState.Create(new EId(2), "Adhesive");
            inv.QuickSlotBindings[0] = 0;
            var state = RaidState.Create(() => new EId(3));
            Assert.IsTrue(CraftingSystem.TryCraft(state, inv, "Bandage"));
            Assert.AreEqual(1, inv.Version);
            Assert.AreEqual(-1, inv.QuickSlotBindings[0]);
            Assert.AreEqual("Bandage", inv.Backpack[0].DefinitionId);
        }
    }
}
