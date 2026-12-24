using Adapters;
using NUnit.Framework;
using State;
using Systems;
using Systems.Bot;
using Tests.EditMode.Fakes;
using UnityEngine;

namespace Tests.EditMode
{
    /// <summary>
    /// Magazine capacity vs the stored round count. Capacity is composed (rarity, later
    /// attachments); the count travels on the item's <see cref="WeaponConfiguration"/> as authored.
    /// Nothing used to reconcile them, so a Common bot pistol spawned holding 12 rounds in a
    /// 6-round magazine and the corpse dropped it that way — the compare panel duly showed
    /// "Magazine 6" next to "12 in mag".
    /// </summary>
    [TestFixture]
    public class WeaponMagazineTests
    {
        const int Capacity = 6;

        BallisticPayloadDefinition _payload;
        DeliveryCoreDefinition     _delivery;
        CoreDefinitionDatabase     _db;
        ICoreDefinitionRegistry    _registry;
        FakeRaidEvents             _events;

        [SetUp]
        public void SetUp()
        {
            _payload  = WeaponBuilderTestFactory.MakeBallistic("BallisticRound", ammoType: "Ammo_Rifle");
            _delivery = WeaponBuilderTestFactory.MakeDelivery("SingleAction",
                pattern: FiringPattern.Single,
                commonStats: new DeliveryStats
                {
                    FireInterval       = 0.4f,
                    ProjectilesPerShot = 1,
                    MagazineSize       = Capacity,
                    ReloadTime         = 1.5f,
                    ConeHalfAngle      = 35f,
                });
            _db = WeaponBuilderTestFactory.MakeDatabase(
                payloads:   new PayloadCoreDefinition[]  { _payload },
                deliveries: new DeliveryCoreDefinition[] { _delivery });
            _registry = WeaponBuilderTestFactory.MakeRegistry(_db);
            _events   = new FakeRaidEvents();
        }

        [TearDown]
        public void TearDown() =>
            WeaponBuilderTestFactory.DestroyAll(_payload, _delivery, _db);

        [Test]
        public void BuildWeaponForItem_OverfullConfig_ClampsToCapacity()
        {
            var weapon = Build(ammoInMagazine: Capacity * 2);

            Assert.AreEqual(Capacity, weapon.AmmoInMagazine,
                "A magazine can never hold more than the composed capacity.");
        }

        [Test]
        public void BuildWeaponForItem_FittingConfig_IsLeftAlone()
        {
            // The clamp must not "top up" a half-empty gun — spent rounds stay spent.
            var weapon = Build(ammoInMagazine: 2);

            Assert.AreEqual(2, weapon.AmmoInMagazine);
        }

        [Test]
        public void SpawnBot_StartsWithAFullMagazine()
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            BotSpawnSystem.SpawnBot(state, "Scav", Vector3.zero, new[] { Vector3.zero },
                _events, _registry);

            var weapon = state.Bots[0].Weapon;
            Assert.IsNotNull(weapon);
            Assert.AreEqual(weapon.Stats.MagazineSize, weapon.AmmoInMagazine,
                "Bots start loaded to their own composed capacity, whatever rarity they rolled.");
        }

        // ── Magazine count follows the item ───────────────────────

        // Equipped weapon with the given loaded rounds, plus its inventory item.
        (RaidState state, InventoryState inventory, ItemState item) Equip(int authored, int loaded)
        {
            var state = EditModeTestsUtils.CreateStateWithPlayer(Vector3.zero);
            var inventory = new InventoryState();
            var item = ItemState.CreateWeapon(new EId(900), "Weapon", new WeaponConfiguration(
                new PayloadCoreInstance("BallisticRound", RarityTier.Common),
                new DeliveryCoreInstance("SingleAction", RarityTier.Common),
                exotic: null, ammoInMagazine: authored));
            inventory.WeaponSlots[0] = item;
            var weapon = WeaponSyncSystem.BuildWeaponForItem(item, _registry, _events);
            weapon.AmmoInMagazine = loaded;
            state.PlayerEntity.Hotbar[0] = weapon;
            WeaponSyncSystem.WriteBackMagazines(state.PlayerEntity, inventory);
            return (state, inventory, item);
        }

        [TestCase(Capacity, 0)]
        [TestCase(Capacity, 2)]
        [TestCase(0, 5)]
        public void StowAndReequip_KeepsLoadedRounds(int authored, int loaded)
        {
            var (_, inventory, item) = Equip(authored, loaded);

            Assert.IsTrue(InventorySystem.TryMove(inventory,
                InventorySlotRef.Weapon(0), InventorySlotRef.BackpackSlot(0)));
            Assert.IsTrue(InventorySystem.TryMove(inventory,
                InventorySlotRef.BackpackSlot(0), InventorySlotRef.Weapon(0)));

            Assert.AreEqual(loaded, WeaponSyncSystem.BuildWeaponForItem(item, _registry, _events).AmmoInMagazine);
        }

        [Test]
        public void DropAndPickUp_KeepsLoadedRounds()
        {
            var (state, inventory, _) = Equip(Capacity, 1);

            Assert.IsTrue(InventorySystem.TryDrop(state, inventory, InventorySlotRef.Weapon(0), Vector3.zero, _events));
            var pickedUp = state.GroundItems[0].ToItem();

            Assert.AreEqual(1, WeaponSyncSystem.BuildWeaponForItem(pickedUp, _registry, _events).AmmoInMagazine);
        }

        [Test]
        public void SaveAndLoad_KeepsLoadedRounds()
        {
            var (_, _, item) = Equip(Capacity, 3);

            var loadedItem = Save.ItemSaveData.FromState(item).ToState();

            Assert.AreEqual(3, WeaponSyncSystem.BuildWeaponForItem(loadedItem, _registry, _events).AmmoInMagazine);
        }

        [Test]
        public void WriteBack_KeepsTheKindOfRound()
        {
            var (state, inventory, item) = Equip(Capacity, 2);
            state.PlayerEntity.Hotbar[0].AmmoId = "Ammo_Pistol_Ultra";

            WeaponSyncSystem.WriteBackMagazines(state.PlayerEntity, inventory);

            Assert.AreEqual("Ammo_Pistol_Ultra",
                WeaponSyncSystem.BuildWeaponForItem(item, _registry, _events).AmmoId);
        }

        [Test]
        public void WriteBack_DoesNotTriggerARebuild()
        {
            var (state, inventory, item) = Equip(Capacity, 4);

            Assert.AreEqual(state.PlayerEntity.Hotbar[0].ConfigVersion, item.WeaponConfigVersion);
            Assert.AreEqual(0, inventory.Version);
        }

        [Test]
        public void WriteBack_SkipsAWeaponThatIsNoLongerInTheSlot()
        {
            var (state, inventory, _) = Equip(Capacity, 1);
            var other = ItemState.CreateWeapon(new EId(901), "Weapon", new WeaponConfiguration(
                new PayloadCoreInstance("BallisticRound", RarityTier.Common),
                new DeliveryCoreInstance("SingleAction", RarityTier.Common),
                exotic: null, ammoInMagazine: 5));
            inventory.WeaponSlots[0] = other;

            WeaponSyncSystem.WriteBackMagazines(state.PlayerEntity, inventory);

            Assert.AreEqual(5, other.WeaponConfiguration.AmmoInMagazine);
        }

        WeaponEntityState Build(int ammoInMagazine)
        {
            var config = new WeaponConfiguration(
                new PayloadCoreInstance("BallisticRound", RarityTier.Common),
                new DeliveryCoreInstance("SingleAction", RarityTier.Common),
                exotic: null,
                ammoInMagazine: ammoInMagazine);

            var item = ItemState.CreateWeapon(new EId(1), "Weapon", config);
            var weapon = WeaponSyncSystem.BuildWeaponForItem(item, _registry, _events);
            Assert.IsNotNull(weapon, "Assembly must succeed for this fixture.");
            return weapon;
        }
    }
}
