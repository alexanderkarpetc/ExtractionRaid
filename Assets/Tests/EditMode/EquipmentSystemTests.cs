using NUnit.Framework;
using State;
using Systems;

namespace Tests.EditMode
{
    [TestFixture]
    public class EquipmentSystemTests
    {
        [Test]
        public void SyncArmor_HelmetEquipped_PopulatesArmorMap()
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var entityId = state.AllocateEId();
            var inventory = new InventoryState();
            inventory.HelmetSlot = ItemState.Create(new EId(100), "Helmet_Basic");

            EquipmentSystem.SyncArmorFromInventory(state, entityId, inventory);

            Assert.IsTrue(state.ArmorMap.ContainsKey(entityId));
            Assert.IsNotNull(state.ArmorMap[entityId].Helmet);
            Assert.AreEqual(30f, state.ArmorMap[entityId].Helmet.ArmorPoints, 0.001f);
            Assert.IsNull(state.ArmorMap[entityId].BodyArmor);
        }

        [Test]
        public void SyncArmor_BothSlots_PopulatesBoth()
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var entityId = state.AllocateEId();
            var inventory = new InventoryState();
            inventory.HelmetSlot = ItemState.Create(new EId(100), "Helmet_Basic");
            inventory.BodyArmorSlot = ItemState.Create(new EId(101), "Armor_Basic");

            EquipmentSystem.SyncArmorFromInventory(state, entityId, inventory);

            Assert.IsNotNull(state.ArmorMap[entityId].Helmet);
            Assert.IsNotNull(state.ArmorMap[entityId].BodyArmor);
            Assert.AreEqual(30f, state.ArmorMap[entityId].Helmet.ArmorPoints, 0.001f);
            Assert.AreEqual(40f, state.ArmorMap[entityId].BodyArmor.ArmorPoints, 0.001f);
        }

        [Test]
        public void SyncArmor_NoEquipment_NoArmorMapEntry()
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var entityId = state.AllocateEId();
            var inventory = new InventoryState();

            EquipmentSystem.SyncArmorFromInventory(state, entityId, inventory);

            Assert.IsFalse(state.ArmorMap.ContainsKey(entityId));
        }

        [Test]
        public void SyncArmor_RemovesPreviousEntry_WhenUnequipped()
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var entityId = state.AllocateEId();
            var inventory = new InventoryState();
            inventory.HelmetSlot = ItemState.Create(new EId(100), "Helmet_Basic");

            EquipmentSystem.SyncArmorFromInventory(state, entityId, inventory);
            Assert.IsTrue(state.ArmorMap.ContainsKey(entityId));

            // Unequip
            inventory.HelmetSlot = null;
            EquipmentSystem.SyncArmorFromInventory(state, entityId, inventory);
            Assert.IsFalse(state.ArmorMap.ContainsKey(entityId));
        }

        [Test]
        public void SyncArmor_ItemWithCustomDurability_PreservesDurability()
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var entityId = state.AllocateEId();
            var inventory = new InventoryState();

            var item = ItemState.Create(new EId(100), "Helmet_Basic");
            item.CurrentDurability = 55f;
            item.MaxDurability = 80f; // repaired, max reduced from 100
            inventory.HelmetSlot = item;

            EquipmentSystem.SyncArmorFromInventory(state, entityId, inventory);

            var helmet = state.ArmorMap[entityId].Helmet;
            Assert.AreEqual(55f, helmet.CurrentDurability, 0.001f);
            Assert.AreEqual(80f, helmet.MaxDurability, 0.001f);
        }

        [Test]
        public void SyncArmor_ItemWithDefaultDurability_UsesDefinition()
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var entityId = state.AllocateEId();
            var inventory = new InventoryState();
            inventory.HelmetSlot = ItemState.Create(new EId(100), "Helmet_Basic");
            // No custom durability set (defaults: -1)

            EquipmentSystem.SyncArmorFromInventory(state, entityId, inventory);

            var helmet = state.ArmorMap[entityId].Helmet;
            Assert.AreEqual(100f, helmet.MaxDurability, 0.001f); // from ItemDefinition
            Assert.AreEqual(100f, helmet.CurrentDurability, 0.001f);
        }

        [Test]
        public void SyncArmor_NonArmorItem_Ignored()
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var entityId = state.AllocateEId();
            var inventory = new InventoryState();
            // Put a non-armor item in helmet slot (shouldn't happen, but edge case)
            inventory.HelmetSlot = ItemState.Create(new EId(100), "Ammo_Rifle");

            EquipmentSystem.SyncArmorFromInventory(state, entityId, inventory);

            Assert.IsFalse(state.ArmorMap.ContainsKey(entityId));
        }

        static (RaidState state, EId id, InventoryState inventory) EquippedBodyArmor()
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var id = state.AllocateEId();
            var inventory = new InventoryState
            {
                BodyArmorSlot = ItemState.Create(new EId(101), "Armor_Basic"),
            };
            EquipmentSystem.SyncArmorFromInventory(state, id, inventory);
            return (state, id, inventory);
        }

        [Test]
        public void WriteBack_Damage_UpdatesItemAndVersion()
        {
            var (state, id, inventory) = EquippedBodyArmor();
            float max = inventory.BodyArmorSlot.Definition.MaxDurability;
            int version = inventory.Version;

            ArmorSystem.ApplyDurabilityDamage(state.ArmorMap[id].BodyArmor, 25f);
            EquipmentSystem.WriteBackDurability(state, id, inventory);

            Assert.AreEqual(max - 25f, inventory.BodyArmorSlot.CurrentDurability, 0.001f);
            Assert.AreEqual(max, inventory.BodyArmorSlot.MaxDurability, 0.001f);
            Assert.AreNotEqual(version, inventory.Version, "Open inventory must rebind");
        }

        [Test]
        public void WriteBack_NoDamage_LeavesItemAndVersion()
        {
            var (state, id, inventory) = EquippedBodyArmor();
            int version = inventory.Version;

            EquipmentSystem.WriteBackDurability(state, id, inventory);

            Assert.IsFalse(inventory.BodyArmorSlot.HasCustomDurability);
            Assert.AreEqual(version, inventory.Version);
        }

        [Test]
        public void WriteBack_BrokenArmor_StaysBrokenAfterResync()
        {
            var (state, id, inventory) = EquippedBodyArmor();

            ArmorSystem.ApplyDurabilityDamage(state.ArmorMap[id].BodyArmor, 9999f);
            EquipmentSystem.WriteBackDurability(state, id, inventory);
            state.ArmorMap.Clear(); // next raid
            EquipmentSystem.SyncArmorFromInventory(state, id, inventory);

            Assert.AreEqual(0f, inventory.BodyArmorSlot.CurrentDurability, 0.001f);
            Assert.IsTrue(state.ArmorMap[id].BodyArmor.IsBroken);
        }

        [Test]
        public void SwapDuringRaid_EachItemKeepsItsOwnWear()
        {
            var (state, id, inventory) = EquippedBodyArmor();
            var worn = inventory.BodyArmorSlot;
            float max = worn.Definition.MaxDurability;
            ArmorSystem.ApplyDurabilityDamage(state.ArmorMap[id].BodyArmor, 25f);
            EquipmentSystem.WriteBackDurability(state, id, inventory);

            var fresh = ItemState.Create(new EId(102), "Armor_Basic");
            inventory.SetSlot(InventorySlotRef.BodyArmor(), fresh);
            EquipmentSystem.SyncArmorFromInventory(state, id, inventory);
            ArmorSystem.ApplyDurabilityDamage(state.ArmorMap[id].BodyArmor, 10f);
            EquipmentSystem.WriteBackDurability(state, id, inventory);

            Assert.AreEqual(max - 25f, worn.CurrentDurability, 0.001f);
            Assert.AreEqual(max - 10f, fresh.CurrentDurability, 0.001f);
        }

        [Test]
        public void StowBroken_MovesBothPiecesToBackpack()
        {
            var inventory = new InventoryState
            {
                HelmetSlot = ItemState.Create(new EId(100), "Helmet_Basic"),
                BodyArmorSlot = ItemState.Create(new EId(101), "Armor_Basic"),
            };
            var helmet = inventory.HelmetSlot;
            var armor = inventory.BodyArmorSlot;
            helmet.CurrentDurability = armor.CurrentDurability = 0f;

            EquipmentSystem.StowBrokenArmor(inventory);

            Assert.IsNull(inventory.HelmetSlot);
            Assert.IsNull(inventory.BodyArmorSlot);
            Assert.AreSame(helmet, inventory.Backpack[0]);
            Assert.AreSame(armor, inventory.Backpack[1]);
        }

        [Test]
        public void StowBroken_UsableArmor_StaysEquipped()
        {
            var (_, _, inventory) = EquippedBodyArmor();
            EquipmentSystem.StowBrokenArmor(inventory); // never worn: durability not set
            Assert.IsNotNull(inventory.BodyArmorSlot);

            inventory.BodyArmorSlot.CurrentDurability = 0.5f;
            EquipmentSystem.StowBrokenArmor(inventory);
            Assert.IsNotNull(inventory.BodyArmorSlot);
        }

        [Test]
        public void StowBroken_FullBackpack_WaitsForSpace()
        {
            var (_, _, inventory) = EquippedBodyArmor();
            var armor = inventory.BodyArmorSlot;
            armor.CurrentDurability = 0f;
            for (int i = 0; i < inventory.Backpack.Length; i++)
                inventory.Backpack[i] = ItemState.Create(new EId(200 + i), "Medkit");

            EquipmentSystem.StowBrokenArmor(inventory);
            Assert.AreSame(armor, inventory.BodyArmorSlot);

            inventory.Backpack[7] = null;
            EquipmentSystem.StowBrokenArmor(inventory);
            Assert.IsNull(inventory.BodyArmorSlot);
            Assert.AreSame(armor, inventory.Backpack[7]);
        }
    }
}
