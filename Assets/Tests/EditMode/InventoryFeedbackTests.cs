using Adapters;
using NUnit.Framework;
using State;
using Systems;
using View.Audio;
using View.UI.Inventory;
using Source = View.UI.Inventory.InventorySlotElement.SlotSource;

namespace Tests.EditMode
{
    public class BackpackLatchTests
    {
        [Test]
        public void EachOpenAndCloseSoundsOnce()
        {
            var latch = new BackpackLatch();
            var player = new PlayerEntityState();
            Assert.AreEqual((false, false), latch.Update(player));
            for (int i = 0; i < 2; i++)
            {
                player.IsInventoryOpen = true;
                Assert.AreEqual((true, false), latch.Update(player));
                Assert.AreEqual((false, false), latch.Update(player));
                player.IsInventoryOpen = false;
                Assert.AreEqual((false, true), latch.Update(player));
                Assert.AreEqual((false, false), latch.Update(player));
            }
        }

        [Test]
        public void EndingSessionWithOpenBagResetsSilently()
        {
            var latch = new BackpackLatch();
            latch.Update(new PlayerEntityState { IsInventoryOpen = true });
            Assert.AreEqual((false, false), latch.Update(null));
            Assert.AreEqual((false, false), latch.Update(new PlayerEntityState()));
        }
    }

    public class InventoryFeedbackTests
    {
        readonly InventoryState _bag = new();
        readonly InventorySlotRef _slot = InventorySlotRef.BackpackSlot(0);

        [Test]
        public void MoveAndMergeAreDistinctWithinEitherPane()
        {
            var other = InventorySlotRef.BackpackSlot(1);
            Assert.AreEqual(RaidEventType.ItemMoved, InventoryFeedback.Move(_bag, _slot, other));
            Assert.AreEqual(RaidEventType.StacksMerged, InventoryFeedback.Move(_bag, _slot, other, true));
            Assert.AreEqual(RaidEventType.ItemMoved, InventoryFeedback.Move(_bag, null, null));
            Assert.AreEqual(RaidEventType.StacksMerged, InventoryFeedback.Move(_bag, null, null, true));
        }

        [Test]
        public void TransferTakesPriorityOverStackFeedback()
        {
            Assert.AreEqual(RaidEventType.LootTaken, InventoryFeedback.Move(_bag, null, _slot, true));
            Assert.AreEqual(RaidEventType.LootDeposited, InventoryFeedback.Move(_bag, _slot, null, true));
            Assert.AreEqual(RaidEventType.LootTaken, InventoryFeedback.Split(Source.Stash, Source.Player, true));
            Assert.AreEqual(RaidEventType.LootTaken, InventoryFeedback.Split(Source.Floor, Source.Player, false));
            Assert.AreEqual(RaidEventType.LootDeposited, InventoryFeedback.Split(Source.Player, Source.Loot, false));
            Assert.AreEqual(RaidEventType.LootDeposited, InventoryFeedback.Split(Source.Player, Source.Stash, true));
        }

        [Test]
        public void LocalHalfStackDependsOnWhetherItJoinedAnotherStack()
        {
            Assert.AreEqual(RaidEventType.StackSplit, InventoryFeedback.Split(Source.Player, Source.Player, false));
            Assert.AreEqual(RaidEventType.StacksMerged, InventoryFeedback.Split(Source.Stash, Source.Stash, true));
        }

        [Test]
        public void ArmorSwapConfirmsOnlyTheNewBuckle()
        {
            foreach (var armor in new[] { InventorySlotRef.Helmet(), InventorySlotRef.BodyArmor() })
            {
                var bag = new InventoryState();
                string id = armor.Type == SlotType.Helmet ? "Helmet_Basic" : "Armor_Basic";
                bag.Backpack[0] = ItemState.Create(new EId(1), id);
                Assert.True(InventorySystem.TryMove(bag, _slot, armor));
                Assert.AreEqual(RaidEventType.ArmorEquipped, InventoryFeedback.Move(bag, _slot, armor));
                Assert.True(InventorySystem.TryMove(bag, armor, _slot));
                Assert.AreEqual(RaidEventType.ArmorUnequipped, InventoryFeedback.Move(bag, armor, _slot));

                var stash = new System.Collections.Generic.List<ItemState> { ItemState.Create(new EId(2), id) };
                Assert.True(StashSystem.TryWithdraw(stash, 0, bag, armor));
                Assert.AreEqual(RaidEventType.ArmorEquipped, InventoryFeedback.Move(bag, null, armor));
                Assert.True(InventorySystem.TryMove(bag, armor, _slot));
                Assert.AreEqual(RaidEventType.ArmorEquipped, InventoryFeedback.Move(bag, armor, _slot));
                Assert.True(StashSystem.TryDeposit(bag, stash, armor));
                Assert.AreEqual(RaidEventType.ArmorUnequipped, InventoryFeedback.Move(bag, armor, null));
            }
        }

        [Test]
        public void BothWeaponSlotsConfirmEquipAndReturnToBackpack()
        {
            var bag = new InventoryState();
            bag.Backpack[0] = ItemState.Create(new EId(1), "Weapon");
            for (int i = 0; i < InventoryState.WeaponSlotCount; i++)
            {
                var weapon = InventorySlotRef.Weapon(i);
                Assert.True(InventorySystem.TryMove(bag, _slot, weapon));
                Assert.AreEqual(RaidEventType.InventoryWeaponEquipped, InventoryFeedback.Move(bag, _slot, weapon));
                Assert.True(InventorySystem.TryMove(bag, weapon, _slot));
                Assert.AreEqual(RaidEventType.InventoryWeaponUnequipped, InventoryFeedback.Move(bag, weapon, _slot));
            }
        }

        [Test]
        public void WeaponReplacementAndDirectEquipHaveOneInventoryConfirmation()
        {
            var bag = new InventoryState();
            var weapon = InventorySlotRef.Weapon(0);
            bag.SetSlot(weapon, ItemState.Create(new EId(1), "Weapon"));
            bag.SetSlot(_slot, ItemState.Create(new EId(2), "Weapon"));
            Assert.True(InventorySystem.TryMove(bag, weapon, _slot));
            Assert.AreEqual(RaidEventType.InventoryWeaponEquipped, InventoryFeedback.Move(bag, weapon, _slot));
            Assert.AreEqual(RaidEventType.InventoryWeaponEquipped, InventoryFeedback.Move(bag, null, weapon));
            Assert.AreEqual(RaidEventType.InventoryWeaponEquipped, InventoryFeedback.Move(bag, weapon, InventorySlotRef.Weapon(1)));
            bag.SetSlot(weapon, null);
            Assert.AreEqual(RaidEventType.LootDeposited, InventoryFeedback.Move(bag, weapon, null));
        }
    }

    public class InventorySortResultTests
    {
        [Test]
        public void PartialMergeChangesCountsEvenWhenBothItemsKeepTheirSlots()
        {
            var bag = new InventoryState();
            bag.Backpack[0] = ItemState.Create(new EId(1), "Bandage", 2);
            bag.Backpack[1] = ItemState.Create(new EId(2), "Bandage", 2);
            Assert.True(InventorySystem.SortBackpack(bag));
            Assert.AreEqual(3, bag.Backpack[0].StackCount);
            Assert.AreEqual(1, bag.Backpack[1].StackCount);
            Assert.False(InventorySystem.SortBackpack(bag));
        }

        [Test]
        public void EmptyAndAlreadySortedBackpackStaySilent()
        {
            var bag = new InventoryState();
            Assert.False(InventorySystem.SortBackpack(bag));
            bag.Backpack[4] = ItemState.Create(new EId(4), "Medkit");
            Assert.True(InventorySystem.SortBackpack(bag));
            Assert.NotNull(bag.Backpack[0]);
            Assert.False(InventorySystem.SortBackpack(bag));
        }

        [Test]
        public void CategoryReorderWithoutGapsCountsAsAChange()
        {
            var bag = new InventoryState();
            bag.Backpack[0] = ItemState.Create(new EId(1), "Ammo_Rifle");
            bag.Backpack[1] = ItemState.Create(new EId(2), "Medkit");
            Assert.True(InventorySystem.SortBackpack(bag));
            Assert.AreEqual("Medkit", bag.Backpack[0].DefinitionId);
            Assert.False(InventorySystem.SortBackpack(bag));
        }

        [Test]
        public void StashCompactionAndMergeReportOneChange()
        {
            var player = new Session.Player();
            Assert.False(StashSystem.Sort(player));
            player.Stash.Add(null);
            player.Stash.Add(ItemState.Create(new EId(1), "Bandage"));
            player.Stash.Add(ItemState.Create(new EId(2), "Bandage"));
            Assert.True(StashSystem.Sort(player));
            Assert.AreEqual(1, player.Stash.Count);
            Assert.AreEqual(2, player.Stash[0].StackCount);
            Assert.False(StashSystem.Sort(player));
        }
    }
}
