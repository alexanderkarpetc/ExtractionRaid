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
