using System.Collections.Generic;
using NUnit.Framework;
using State;
using Systems;
using Tests.EditMode.Fakes;

namespace Tests.EditMode
{
    [TestFixture]
    public class StashSystemTests
    {
        InventoryState _playerInv;
        List<ItemState> _stash;
        System.Func<EId> _alloc;

        [SetUp]
        public void SetUp()
        {
            EditModeTestsUtils.EnsureAppForTests();
            _playerInv = new InventoryState();
            _stash = new List<ItemState>();
            _alloc = EditModeTestsUtils.NewAllocator();
        }

        [TearDown]
        public void TearDown() => EditModeTestsUtils.ResetApp();

        ItemState MakeItem(string defId, int stack = 1) =>
            ItemState.Create(_alloc(), defId, stack);

        [Test]
        public void SortStash_CompactsAndFillsStacksWithoutMixingAmmoTypes()
        {
            var player = new Session.Player();
            var stash = player.Stash;
            var energy = MakeItem("Ammo_EnergyCell", 10);
            stash.Add(MakeItem("Ammo_Rifle", 44));
            stash.Add(null);
            stash.Add(energy);
            stash.Add(MakeItem("Ammo_Rifle", 38));
            stash.Add(MakeItem("Ammo_Rifle", 12));
            StashSystem.Sort(player);
            Assert.AreEqual(3, stash.Count);
            Assert.AreEqual(60, stash[0].StackCount);
            Assert.AreSame(energy, stash[1]);
            Assert.AreEqual(10, energy.StackCount);
            Assert.AreEqual(34, stash[2].StackCount);
            var expected = stash.ToArray();
            StashSystem.Sort(player);
            CollectionAssert.AreEqual(expected, stash);
        }

        [Test]
        public void SortBackpack_FollowsMergedBindingAndPreservesIndividualCharges()
        {
            var bag = _playerInv.Backpack;
            var first = bag[4] = MakeItem("Bandage", 2);
            var med = bag[7] = MakeItem("Medkit");
            med.Resource = 13;
            bag[9] = MakeItem("Bandage");
            bag[10] = MakeItem("Medkit");
            _playerInv.QuickSlotBindings[0] = 9;
            _playerInv.QuickSlotBindings[1] = 7;
            InventorySystem.SortBackpack(_playerInv);
            Assert.AreSame(first, bag[_playerInv.QuickSlotBindings[0]]);
            Assert.AreEqual(3, first.StackCount);
            Assert.AreSame(med, bag[_playerInv.QuickSlotBindings[1]]);
            Assert.AreEqual(13, med.Resource);
            Assert.AreEqual(3, _playerInv.FindFreeBackpackSlot());
            Assert.Greater(_playerInv.Version, 0);
        }

        [TestCase(0, 24)]
        [TestCase(1, 36)]
        [TestCase(2, 48)]
        [TestCase(3, 60)]
        [TestCase(4, 72)]
        [TestCase(5, 84)]
        public void Capacity_FollowsBuildingLevel(int level, int expected)
        {
            var player = new Session.Player();
            player.SetBuildingLevel(BuildingKind.Stash, level);
            Assert.AreEqual(expected, StashSystem.Capacity(player));
        }

        [Test]
        public void FullStash_RejectsDepositUntilUpgrade()
        {
            var player = new Session.Player();
            int capacity = StashSystem.Capacity(player);
            for (int i = 0; i < capacity; i++) player.Stash.Add(MakeItem("Bandage", 3));
            var slot = InventorySlotRef.BackpackSlot(0);
            var item = MakeItem("Medkit");
            player.Inventory.SetSlot(slot, item);
            Assert.IsTrue(StashSystem.IsFull(player));
            Assert.IsFalse(StashSystem.TryDeposit(player.Inventory, player.Stash, slot));
            Assert.AreSame(item, player.Inventory.GetSlot(slot));
            Assert.AreEqual(capacity, player.Stash.Count);
            player.SetBuildingLevel(BuildingKind.Stash, 1);
            Assert.IsFalse(StashSystem.IsFull(player));
            Assert.IsTrue(StashSystem.TryDeposit(player.Inventory, player.Stash, slot,
                player.GetBuildingLevel(BuildingKind.Stash)));
            Assert.AreEqual(capacity + 1, player.Stash.Count);
        }

        [Test]
        public void OverCapacitySave_KeepsItemsAndAllowsWithdrawal()
        {
            var player = new Session.Player();
            int capacity = StashSystem.Capacity(player);
            // Once back at capacity, a partial stack would still accept a quick deposit.
            for (int i = 0; i <= capacity; i++) player.Stash.Add(MakeItem("Bandage", 3));
            var loaded = new Session.Player();
            loaded.LoadFrom(player.ToSaveData());
            Assert.AreEqual(capacity + 1, loaded.Stash.Count);
            var slot = InventorySlotRef.BackpackSlot(0);
            Assert.IsTrue(StashSystem.TryWithdraw(loaded.Stash, capacity, loaded.Inventory, slot));
            Assert.IsFalse(StashSystem.TryDeposit(loaded.Inventory, loaded.Stash, slot));
            Assert.IsTrue(StashSystem.TryWithdraw(loaded.Stash, 0, loaded.Inventory, InventorySlotRef.BackpackSlot(1)));
            Assert.IsTrue(StashSystem.TryDeposit(loaded.Inventory, loaded.Stash, slot));
        }

        [Test]
        public void MoveToLastSlot_SaveAndLoad_PreservesGapsAndCount()
        {
            var player = new Session.Player();
            player.SetBuildingLevel(BuildingKind.Stash, 5);
            player.Stash.Add(MakeItem("Medkit"));
            player.Stash.Add(MakeItem("Bandage", 3));
            int last = StashSystem.Capacity(player) - 1;
            Assert.IsFalse(StashSystem.TryMove(player, 0, last + 1));
            Assert.IsTrue(StashSystem.TryMove(player, 0, last));
            Assert.IsNull(player.Stash[0]);
            Assert.IsFalse(StashSystem.TryMove(player, 0, 1));
            var saved = player.ToSaveData();
            Assert.AreEqual(2, saved.Stash.Count);
            var loaded = new Session.Player();
            loaded.LoadFrom(saved);
            Assert.IsNull(loaded.Stash[0]);
            Assert.AreEqual(3, loaded.Stash[1].StackCount);
            Assert.AreEqual("Medkit", loaded.Stash[last].DefinitionId);
            Assert.AreEqual(2, StashSystem.Occupied(loaded.Stash));
            Assert.IsFalse(StashSystem.IsFull(loaded));
        }

        [Test]
        public void LegacyZeroIndices_KeepAllItemsInOrder()
        {
            var player = new Session.Player();
            player.Stash.Add(MakeItem("Bandage"));
            player.Stash.Add(MakeItem("Medkit"));
            player.Stash.Add(MakeItem("Grenade"));
            var saved = player.ToSaveData();
            foreach (var entry in saved.Stash) entry.SlotIndex = 0;
            player.LoadFrom(saved);
            Assert.AreEqual(3, player.Stash.Count);
            Assert.AreEqual("Bandage", player.Stash[0].DefinitionId);
            Assert.AreEqual("Medkit", player.Stash[1].DefinitionId);
            Assert.AreEqual("Grenade", player.Stash[2].DefinitionId);
        }

        [Test]
        public void QuickDeposit_FillsMatchingStacksBeforeFirstGap()
        {
            _stash.Add(null);
            _stash.Add(MakeItem("Ammo_Rifle", 58));
            _stash.Add(MakeItem("Ammo_EnergyCell", 12));
            _stash.Add(MakeItem("Ammo_Rifle", 55));
            var ammo = MakeItem("Ammo_Rifle", 10);
            _playerInv.Backpack[0] = ammo;
            Assert.IsTrue(StashSystem.TryDeposit(_playerInv, _stash, InventorySlotRef.BackpackSlot(0)));
            Assert.AreEqual(60, _stash[1].StackCount);
            Assert.AreEqual(12, _stash[2].StackCount);
            Assert.AreEqual(60, _stash[3].StackCount);
            Assert.AreSame(ammo, _stash[0]);
            Assert.AreEqual(3, ammo.StackCount);
            Assert.IsNull(_playerInv.Backpack[0]);
        }

        [TestCase(1, 0)]
        [TestCase(3, 2)]
        public void QuickDeposit_FullStashUsesRemainingStackRoom(int count, int remainder)
        {
            for (int i = 0; i < StashSystem.CapacityAtLevel(0); i++)
                _stash.Add(MakeItem("Bandage", i == 0 ? 2 : 3));
            _playerInv.Backpack[0] = MakeItem("Bandage", count);
            _playerInv.QuickSlotBindings[0] = 0;
            int version = _playerInv.Version;
            var slot = InventorySlotRef.BackpackSlot(0);
            Assert.IsTrue(StashSystem.TryDeposit(_playerInv, _stash, slot));
            Assert.AreEqual(3, _stash[0].StackCount);
            Assert.AreEqual(remainder, _playerInv.Backpack[0]?.StackCount ?? 0);
            Assert.AreEqual(remainder == 0 ? -1 : 0, _playerInv.QuickSlotBindings[0]);
            Assert.Greater(_playerInv.Version, version);
            Assert.IsFalse(StashSystem.TryDeposit(_playerInv, _stash, slot));
        }

        [Test]
        public void ExplicitDeposit_PreservesSeparateStacks()
        {
            _stash.Add(MakeItem("Ammo_Rifle", 20));
            _playerInv.Backpack[0] = MakeItem("Ammo_Rifle", 10);
            Assert.IsTrue(StashSystem.TryDeposit(_playerInv, _stash, InventorySlotRef.BackpackSlot(0), destination: 2));
            Assert.AreEqual(20, _stash[0].StackCount);
            Assert.AreEqual(10, _stash[2].StackCount);
        }

        [Test]
        public void ExactDropAndQuickDeposit_PreserveUnrelatedSlots()
        {
            var src = InventorySlotRef.BackpackSlot(0);
            var first = MakeItem("Medkit");
            var second = MakeItem("Grenade");
            _playerInv.Backpack[0] = first;
            Assert.IsFalse(StashSystem.TryDeposit(_playerInv, _stash, src, destination: 24));
            Assert.IsTrue(StashSystem.TryDeposit(_playerInv, _stash, src, destination: 23));
            _playerInv.Backpack[0] = second;
            Assert.IsTrue(StashSystem.TryDeposit(_playerInv, _stash, src, destination: 23));
            Assert.AreSame(second, _stash[23]);
            Assert.AreSame(first, _playerInv.Backpack[0]);
            Assert.IsTrue(StashSystem.TryDeposit(_playerInv, _stash, src));
            Assert.AreSame(first, _stash[0]);
            Assert.IsTrue(StashSystem.TryWithdraw(_stash, 0, _playerInv, src));
            Assert.IsNull(_stash[0]);
            Assert.AreSame(second, _stash[23]);
        }

        [TestCase(13, 6)]
        [TestCase(30, 15)]
        [TestCase(2, 1)]
        public void HalfStack_SplitsToExactStashSlotAndBack(int count, int half)
        {
            var player = new Session.Player();
            var item = MakeItem("Ammo_Rifle", count);
            var bag = player.Inventory;
            bag.Backpack[0] = item;
            Assert.IsTrue(StashSystem.TrySplitToStash(player, item, bag, 23, _alloc));
            var split = player.Stash[23];
            Assert.AreNotEqual(item.Id, split.Id);
            Assert.AreEqual(half, split.StackCount);
            Assert.AreEqual(count - half, item.StackCount);
            Assert.IsTrue(StashSystem.TryWithdraw(player.Stash, 23, bag, InventorySlotRef.BackpackSlot(0)));
            Assert.AreEqual(count, item.StackCount);
        }

        [Test]
        public void HalfStack_FullBagOrWrongTargetDoesNotConsumeSource()
        {
            var source = MakeItem("Ammo_Rifle", 13);
            for (int i = 0; i < _playerInv.Backpack.Length; i++)
                _playerInv.Backpack[i] = MakeItem("Bandage");
            Assert.IsFalse(InventorySystem.TrySplitToBackpack(source, null, 6, _playerInv, -1, _alloc));
            Assert.IsFalse(InventorySystem.TrySplitToBackpack(source, null, 6, _playerInv, 0, _alloc));
            Assert.AreEqual(13, source.StackCount);
            Assert.AreEqual(0, InventorySystem.HalfStack(MakeItem("Bandage")));
            Assert.AreEqual(0, InventorySystem.HalfStack(MakeItem("Medkit")));
        }

        [Test]
        public void HalfStack_LootToBagRespectsRemainingRoom()
        {
            var loot = new InventoryState();
            var item = loot.Backpack[0] = MakeItem("Ammo_Rifle", 13);
            _playerInv.Backpack[3] = MakeItem("Ammo_Rifle", 58);
            Assert.IsTrue(InventorySystem.TrySplitToBackpack(item, loot, InventorySystem.HalfStack(item),
                _playerInv, 3, _alloc));
            Assert.AreEqual(60, _playerInv.Backpack[3].StackCount);
            Assert.AreEqual(11, item.StackCount);
            Assert.Greater(loot.Version, 0);
        }

        [Test]
        public void SplitAndRecombine_RestoresOriginalStack()
        {
            var a = InventorySlotRef.BackpackSlot(0);
            var b = InventorySlotRef.BackpackSlot(1);
            var original = MakeItem("Ammo_Rifle", 60);
            _playerInv.SetSlot(a, original);
            Assert.IsTrue(InventorySystem.TrySplitStack(_playerInv, 0, 17, _alloc));
            Assert.IsTrue(InventorySystem.TryMove(_playerInv, b, a));
            Assert.AreSame(original, _playerInv.GetSlot(a));
            Assert.AreEqual(60, original.StackCount);
            Assert.IsNull(_playerInv.GetSlot(b));
        }

        [TestCase("Ammo_Rifle", 60)]
        [TestCase("Ammo_EnergyCell", 30)]
        public void DepositAndWithdraw_RespectLimitAndDirection(string id, int max)
        {
            var slot = InventorySlotRef.BackpackSlot(0);
            var source = MakeItem(id, 8);
            var target = MakeItem(id, max - 3);
            _playerInv.SetSlot(slot, source);
            _stash.Add(target);
            Assert.IsTrue(StashSystem.TryDeposit(_playerInv, _stash, slot, destination: 0));
            Assert.AreEqual(max, target.StackCount);
            Assert.AreEqual(5, source.StackCount);
            Assert.IsFalse(StashSystem.TryDeposit(_playerInv, _stash, slot, destination: 0));
            Assert.AreSame(target, _stash[0]);
            Assert.IsTrue(StashSystem.TryWithdraw(_stash, 0, _playerInv, slot));
            Assert.AreEqual(max, source.StackCount);
            Assert.AreEqual(5, target.StackCount);
        }

        [Test]
        public void MergeInStash_PreservesGapAndTarget()
        {
            var player = new Session.Player();
            var target = MakeItem("Bandage", 2);
            player.Stash.Add(MakeItem("Bandage"));
            player.Stash.Add(target);
            Assert.IsTrue(StashSystem.TryMove(player, 0, 1));
            Assert.IsNull(player.Stash[0]);
            Assert.AreSame(target, player.Stash[1]);
            Assert.AreEqual(3, target.StackCount);
        }

        [Test]
        public void LootTransfer_MergesIntoBackpack()
        {
            var loot = new InventoryState();
            var slot = InventorySlotRef.BackpackSlot(0);
            loot.SetSlot(slot, MakeItem("Ammo_Rifle", 14));
            _playerInv.SetSlot(slot, MakeItem("Ammo_Rifle", 46));
            Assert.IsTrue(LootSystem.TryTransfer(loot, slot, _playerInv, slot));
            Assert.IsNull(loot.GetSlot(slot));
            Assert.AreEqual(60, _playerInv.GetSlot(slot).StackCount);
        }

        [Test]
        public void MergeBandages_KeepsBindingOnSurvivingStack()
        {
            var a = InventorySlotRef.BackpackSlot(0);
            var b = InventorySlotRef.BackpackSlot(1);
            _playerInv.SetSlot(a, MakeItem("Bandage"));
            _playerInv.SetSlot(b, MakeItem("Bandage"));
            _playerInv.QuickSlotBindings[0] = 0;
            Assert.IsTrue(InventorySystem.TryMove(_playerInv, a, b));
            Assert.AreEqual(1, _playerInv.QuickSlotBindings[0]);
            Assert.IsNull(_playerInv.GetSlot(a));
        }

        [Test]
        public void FullStash_SwapsOccupiedSlots()
        {
            var player = new Session.Player();
            for (int i = 0; i < StashSystem.Capacity(player); i++)
                player.Stash.Add(MakeItem(i == 0 ? "Medkit" : "Bandage"));
            var first = player.Stash[0];
            var last = player.Stash[23];
            Assert.IsTrue(StashSystem.TryMove(player, 0, 23));
            Assert.AreSame(first, player.Stash[23]);
            Assert.AreSame(last, player.Stash[0]);
            Assert.IsTrue(StashSystem.IsFull(player));
        }

        [Test]
        public void SpendingMaterials_LeavesLaterPositionsIntact()
        {
            var player = new Session.Player();
            player.Stash.Add(MakeItem("Metal_Parts", 3));
            var kit = MakeItem("Medkit");
            player.Stash.Add(kit);
            BuildingSystem.ConsumeMaterial(player, "Metal_Parts", 3);
            Assert.IsNull(player.Stash[0]);
            Assert.AreSame(kit, player.Stash[1]);
            Assert.AreEqual(1, StashSystem.Occupied(player.Stash));
        }

        // ── TryDeposit ───────────────────────────────────────

        [Test]
        public void TryDeposit_MovesItemFromBackpackToStash()
        {
            var medkit = MakeItem("Medkit");
            _playerInv.Backpack[3] = medkit;

            bool ok = StashSystem.TryDeposit(_playerInv, _stash,
                InventorySlotRef.BackpackSlot(3));

            Assert.IsTrue(ok);
            Assert.IsNull(_playerInv.Backpack[3]);
            Assert.AreEqual(1, _stash.Count);
            Assert.AreSame(medkit, _stash[0]);
        }

        [Test]
        public void TryDeposit_EmptySource_ReturnsFalse_NoMutation()
        {
            bool ok = StashSystem.TryDeposit(_playerInv, _stash,
                InventorySlotRef.BackpackSlot(0));

            Assert.IsFalse(ok);
            Assert.AreEqual(0, _stash.Count);
        }

        [Test]
        public void TryDeposit_NullInventory_ReturnsFalse()
        {
            bool ok = StashSystem.TryDeposit(null, _stash, InventorySlotRef.BackpackSlot(0));
            Assert.IsFalse(ok);
        }

        [Test]
        public void TryDeposit_NullStash_ReturnsFalse()
        {
            _playerInv.Backpack[0] = MakeItem("Medkit");
            bool ok = StashSystem.TryDeposit(_playerInv, null, InventorySlotRef.BackpackSlot(0));
            Assert.IsFalse(ok);
            Assert.IsNotNull(_playerInv.Backpack[0], "Source must NOT be cleared on failure");
        }

        [Test]
        public void TryDeposit_AppendsToEndOfStash()
        {
            _stash.Add(MakeItem("Bandage"));
            var grenade = MakeItem("Grenade");
            _playerInv.Backpack[2] = grenade;

            bool ok = StashSystem.TryDeposit(_playerInv, _stash,
                InventorySlotRef.BackpackSlot(2));

            Assert.IsTrue(ok);
            Assert.AreEqual(2, _stash.Count);
            Assert.AreEqual("Bandage", _stash[0].DefinitionId);
            Assert.AreSame(grenade, _stash[1]);
        }

        // ── TryWithdraw — empty target ───────────────────────

        [Test]
        public void TryWithdraw_EmptyTarget_MovesItemFromStashToBackpack()
        {
            var medkit = MakeItem("Medkit");
            _stash.Add(medkit);

            bool ok = StashSystem.TryWithdraw(_stash, 0, _playerInv,
                InventorySlotRef.BackpackSlot(5));

            Assert.IsTrue(ok);
            Assert.AreSame(medkit, _playerInv.Backpack[5]);
            Assert.AreEqual(0, _stash.Count, "Stash should shrink by 1 on empty-target withdraw");
        }

        [Test]
        public void TryWithdraw_AllowedSlotsMismatch_ReturnsFalse_NoMutation()
        {
            // Medkit can't be placed in helmet slot (AllowedSlots = Backpack only).
            var medkit = MakeItem("Medkit");
            _stash.Add(medkit);

            bool ok = StashSystem.TryWithdraw(_stash, 0, _playerInv,
                InventorySlotRef.Helmet());

            Assert.IsFalse(ok);
            Assert.AreEqual(1, _stash.Count, "Stash must not change on rejection");
            Assert.IsNull(_playerInv.HelmetSlot);
        }

        [Test]
        public void TryWithdraw_IndexOutOfRange_ReturnsFalse()
        {
            _stash.Add(MakeItem("Medkit"));
            Assert.IsFalse(StashSystem.TryWithdraw(_stash, -1, _playerInv,
                InventorySlotRef.BackpackSlot(0)));
            Assert.IsFalse(StashSystem.TryWithdraw(_stash, 5, _playerInv,
                InventorySlotRef.BackpackSlot(0)));
        }

        // ── TryWithdraw — swap behavior ──────────────────────

        [Test]
        public void TryWithdraw_OccupiedTarget_SwapsWithExisting()
        {
            var stashItem = MakeItem("Medkit");
            var playerItem = MakeItem("Bandage");
            _stash.Add(stashItem);
            _playerInv.Backpack[7] = playerItem;

            bool ok = StashSystem.TryWithdraw(_stash, 0, _playerInv,
                InventorySlotRef.BackpackSlot(7));

            Assert.IsTrue(ok);
            Assert.AreSame(stashItem, _playerInv.Backpack[7]);
            Assert.AreEqual(1, _stash.Count, "Stash size unchanged on swap");
            Assert.AreSame(playerItem, _stash[0], "Player item should land у the same stash index");
        }

        [Test]
        public void TryWithdraw_SwapPreservesStashIndex()
        {
            _stash.Add(MakeItem("Bandage"));    // index 0
            var target = MakeItem("Medkit");
            _stash.Add(target);                 // index 1 — we'll withdraw this
            _stash.Add(MakeItem("Grenade"));    // index 2

            var existing = MakeItem("Ammo_Rifle", 5);
            _playerInv.Backpack[10] = existing;

            bool ok = StashSystem.TryWithdraw(_stash, 1, _playerInv,
                InventorySlotRef.BackpackSlot(10));

            Assert.IsTrue(ok);
            Assert.AreEqual(3, _stash.Count);
            Assert.AreEqual("Bandage", _stash[0].DefinitionId);
            Assert.AreSame(existing, _stash[1], "Swapped item lands у the original target's stash index");
            Assert.AreEqual("Grenade", _stash[2].DefinitionId);
            Assert.AreSame(target, _playerInv.Backpack[10]);
        }

        [Test]
        public void TryWithdraw_NullArgs_ReturnsFalse()
        {
            Assert.IsFalse(StashSystem.TryWithdraw(null, 0, _playerInv, InventorySlotRef.BackpackSlot(0)));
            Assert.IsFalse(StashSystem.TryWithdraw(_stash, 0, null, InventorySlotRef.BackpackSlot(0)));
        }
    }
}
