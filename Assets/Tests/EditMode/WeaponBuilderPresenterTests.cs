using System.Collections.Generic;
using Adapters;
using NUnit.Framework;
using State;
using Systems;
using Tests.EditMode.Fakes;
using UnityEngine;
using View.UI.WeaponBuilder;

namespace Tests.EditMode
{
    [TestFixture]
    public class WeaponBuilderPresenterTests
    {
        CoreDefinitionDatabase     _db;
        BallisticPayloadDefinition _ballistic;
        LaserPayloadDefinition     _laser;
        DeliveryCoreDefinition     _singleAction;
        DeliveryCoreDefinition     _auto;
        AttachmentDefinition       _sight, _autoMuzzle, _magazine;
        ICoreDefinitionRegistry    _registry;
        InventoryState             _inventory;
        int                        _nextEId;
        const float                LaserChargeTime = 1.25f;

        WeaponBuilderPresenter MakePresenter()
            => new WeaponBuilderPresenter(_registry, _inventory, AllocateEId);

        EId AllocateEId() => new EId(++_nextEId);

        [SetUp]
        public void SetUp()
        {
            _ballistic = WeaponBuilderTestFactory.MakeBallistic(
                "BallisticRound", displayName: "Ballistic", ammoType: "Ammo_Rifle",
                commonStats: new CommonPayloadStats { Damage = 15f, ProjectileSpeed = 25f, BasePenetration = 15f });
            _laser = WeaponBuilderTestFactory.MakeLaser(
                "LaserCharge", displayName: "Laser", ammoType: "Ammo_EnergyCell",
                commonStats: new CommonPayloadStats { Damage = 25f, ProjectileSpeed = 60f, BasePenetration = 25f },
                chargeTime: LaserChargeTime);
            _singleAction = WeaponBuilderTestFactory.MakeDelivery(
                "SingleAction", formFactor: "Pistol", pattern: FiringPattern.Single,
                commonStats: new DeliveryStats { FireInterval = 0.4f, MagazineSize = 12, ProjectilesPerShot = 1 });
            _auto = WeaponBuilderTestFactory.MakeDelivery(
                "Auto", formFactor: "Rifle", pattern: FiringPattern.Auto,
                commonStats: new DeliveryStats { FireInterval = 0.2f, MagazineSize = 30, ProjectilesPerShot = 1 });

            _sight = WeaponBuilderTestFactory.MakeAttachment(
                "Sight", "Sight", AttachmentSlot.Optic, (WeaponStatAxis.Damage, 100f));
            _autoMuzzle = WeaponBuilderTestFactory.MakeAttachment("AutoMuzzle", "Auto Muzzle", AttachmentSlot.Muzzle);
            WeaponBuilderTestFactory.SetPrivateField(_autoMuzzle, "_compatibleArchetype", "Auto");
            _magazine = WeaponBuilderTestFactory.MakeAttachment("Magazine", "Magazine", AttachmentSlot.Magazine);

            _db = WeaponBuilderTestFactory.MakeDatabase(
                payloads:   new PayloadCoreDefinition[]  { _ballistic, _laser },
                deliveries: new DeliveryCoreDefinition[] { _singleAction, _auto },
                attachments: new[] { _sight, _autoMuzzle, _magazine });
            _registry  = WeaponBuilderTestFactory.MakeRegistry(_db);
            _inventory = new InventoryState();
            _nextEId   = 0;
        }

        [TearDown]
        public void TearDown() =>
            WeaponBuilderTestFactory.DestroyAll(_ballistic, _laser, _singleAction, _auto, _sight, _autoMuzzle, _magazine, _db);

        // ── Initial / default state ───────────────────────────

        [Test]
        public void DefaultState_NothingSelected_CanBuildFalse()
        {
            var p = MakePresenter();

            Assert.IsFalse(p.State.HasPayload);
            Assert.IsFalse(p.State.HasDelivery);
            Assert.IsFalse(p.CanBuild);
            Assert.IsNull(p.PreviewStats);
            Assert.AreEqual(string.Empty, p.PreviewArchetype);
        }

        [Test]
        public void AllPayloads_ExposesRegistryList()
        {
            var p = MakePresenter();
            Assert.AreEqual(2, p.AllPayloads.Count);
            Assert.Contains(_ballistic, (System.Collections.ICollection)p.AllPayloads);
            Assert.Contains(_laser,     (System.Collections.ICollection)p.AllPayloads);

            Assert.AreEqual(2, p.AllDeliveries.Count);
            Assert.Contains(_singleAction, (System.Collections.ICollection)p.AllDeliveries);
            Assert.Contains(_auto,         (System.Collections.ICollection)p.AllDeliveries);
        }

        // ── Partial selection ─────────────────────────────────

        [Test]
        public void SelectPayloadOnly_PreviewStatsNull_CanBuildFalse()
        {
            var p = MakePresenter();
            p.SelectPayload("BallisticRound");

            Assert.IsTrue(p.State.HasPayload);
            Assert.IsFalse(p.State.HasDelivery);
            Assert.IsFalse(p.CanBuild);
            Assert.IsNull(p.PreviewStats);
            Assert.AreEqual("Ballistic", p.PreviewArchetype);
        }

        [Test]
        public void SelectDeliveryOnly_PreviewStatsNull_ArchetypeShowsFormFactor()
        {
            var p = MakePresenter();
            p.SelectDelivery("SingleAction");

            Assert.IsFalse(p.CanBuild);
            Assert.IsNull(p.PreviewStats);
            Assert.AreEqual("Pistol", p.PreviewArchetype);
        }

        // ── Full selection → preview + CanBuild ───────────────

        [Test]
        public void SelectBoth_PreviewStatsComposed_ArchetypeFormed_CanBuildTrue()
        {
            PlaceModulesInBackpack("BallisticRound", "SingleAction");

            var p = MakePresenter();
            p.SelectPayload("BallisticRound");
            p.SelectDelivery("SingleAction");

            Assert.IsTrue(p.CanBuild);
            Assert.AreEqual("Ballistic Pistol", p.PreviewArchetype);

            Assert.IsNotNull(p.PreviewStats);
            var stats = p.PreviewStats.Value;
            Assert.AreEqual(15f,  stats.Damage);             // from Ballistic Common
            Assert.AreEqual(0.4f, stats.FireInterval);       // from SingleAction Common
            Assert.AreEqual(12,   stats.MagazineSize);       // from SingleAction Common
        }

        [Test]
        public void SwitchingDelivery_UpdatesPreview()
        {
            var p = MakePresenter();
            p.SelectPayload("BallisticRound");
            p.SelectDelivery("SingleAction");
            Assert.AreEqual(12, p.PreviewStats.Value.MagazineSize);

            p.SelectDelivery("Auto");
            Assert.AreEqual(30, p.PreviewStats.Value.MagazineSize);
            Assert.AreEqual("Ballistic Rifle", p.PreviewArchetype);
        }

        // ── StateChanged event ────────────────────────────────

        [Test]
        public void SelectionChanges_FireStateChangedEvent()
        {
            var p = MakePresenter();
            int callCount = 0;
            p.StateChanged += () => callCount++;

            p.SelectPayload("BallisticRound");
            p.SelectDelivery("SingleAction");
            p.ClearSelection();

            // At least one event per mutating call; exact count not asserted so internal
            // refactors (e.g. a debounced preview recompute) don't break the test.
            Assert.GreaterOrEqual(callCount, 3, "StateChanged should fire for each selection mutation");
            Assert.IsFalse(p.State.HasPayload,  "ClearSelection should leave no payload");
            Assert.IsFalse(p.State.HasDelivery, "ClearSelection should leave no delivery");
            Assert.IsFalse(p.CanBuild);
        }

        // ── TryBuild commits to inventory ─────────────────────

        [Test]
        public void Build_OnlyCompletedAssemblyEmitsOnceIncludingAmmoGrant()
        {
            var events = new RaidEventBuffer();
            PlaceModulesInBackpack("BallisticRound", "SingleAction");
            var p = MakePresenter();
            p.SelectPayload("BallisticRound");
            Assert.IsFalse(p.TryBuild(out _, events));
            p.SelectDelivery("SingleAction");
            Assert.IsTrue(p.CanBuild);
            Assert.IsEmpty(events.All);
            Assert.IsTrue(p.TryBuild(out _, events));
            Assert.IsFalse(p.TryBuild(out _, events));
            Assert.AreEqual(1, events.All.Count);
            Assert.AreEqual(RaidEventType.WeaponBuilt, events.All[0].Type);
        }

        [Test]
        public void TryBuild_Success_ItemLandsInBackpack_WithWeaponConfiguration()
        {
            PlaceModulesInBackpack("BallisticRound", "SingleAction");

            var p = MakePresenter();
            p.SelectPayload("BallisticRound");
            p.SelectDelivery("SingleAction");

            bool built = p.TryBuild(out var reason);

            Assert.IsTrue(built);
            Assert.IsNull(reason);

            // After consume + weapon placement, first free slot (slot 0, just freed
            // by payload module consumption) holds the new weapon item.
            var item = _inventory.Backpack[0];
            Assert.IsNotNull(item);
            Assert.IsTrue(item.HasWeaponConfiguration);
            Assert.AreEqual("BallisticRound", item.WeaponConfiguration.Payload.DefinitionId);
            Assert.AreEqual("SingleAction",   item.WeaponConfiguration.Delivery.DefinitionId);
            Assert.AreEqual(12, item.WeaponConfiguration.AmmoInMagazine,
                "Magazine should start full (= MagazineSize)");
            Assert.IsFalse(item.WeaponConfiguration.Exotic.HasValue);
        }

        // ── Auto-grant ammo on Build (Pass 2 / T3) ────────────

        [Test]
        public void TryBuild_BallisticPistol_GrantsRifleAmmoReserve()
        {
            PlaceModulesInBackpack("BallisticRound", "SingleAction");

            var p = MakePresenter();
            p.SelectPayload("BallisticRound");   // ammoType = "Ammo_Rifle"
            p.SelectDelivery("SingleAction");    // MagazineSize = 12

            Assert.IsTrue(p.TryBuild(out _));

            int totalAmmo = SumAmmoInBackpack("Ammo_Pistol");
            Assert.AreEqual(24, totalAmmo, "Should grant 2× MagazineSize of matching ammo");
        }

        [Test]
        public void TryBuild_LaserPistol_GrantsEnergyCellAmmoReserve()
        {
            PlaceModulesInBackpack("LaserCharge", "SingleAction");

            var p = MakePresenter();
            p.SelectPayload("LaserCharge");      // ammoType = "Ammo_EnergyCell"
            p.SelectDelivery("SingleAction");    // MagazineSize = 12

            Assert.IsTrue(p.TryBuild(out _));

            int totalAmmo = SumAmmoInBackpack("Ammo_EnergyPistol");
            Assert.AreEqual(24, totalAmmo);
            Assert.AreEqual(0, SumAmmoInBackpack("Ammo_Pistol"),
                "Laser build must not grant rifle ammo");
        }

        [Test]
        public void TryBuild_StacksAmmoIntoExistingPartialStack()
        {
            PlaceModulesInBackpack("BallisticRound", "SingleAction");
            // Pre-place a partial Ammo_Rifle stack so the grant should top it up.
            _inventory.Backpack[5] = ItemState.Create(new EId(99), "Ammo_Pistol", 10);

            var p = MakePresenter();
            p.SelectPayload("BallisticRound");
            p.SelectDelivery("SingleAction");

            Assert.IsTrue(p.TryBuild(out _));

            // 10 pre-existing + 24 granted = 34. Ammo_Rifle MaxStackSize is 60, so
            // it all fits in the original stack — no overflow.
            Assert.AreEqual(34, _inventory.Backpack[5].StackCount);
            Assert.AreEqual(34, SumAmmoInBackpack("Ammo_Pistol"));
        }

        [Test]
        public void TryBuild_AmmoOverflowSpillsIntoFreeSlots()
        {
            PlaceModulesInBackpack("BallisticRound", "SingleAction");
            // Pre-place a near-full stack so overflow forces a second slot.
            _inventory.Backpack[5] = ItemState.Create(new EId(99), "Ammo_Pistol", 55);

            var p = MakePresenter();
            p.SelectPayload("BallisticRound");
            p.SelectDelivery("SingleAction");

            Assert.IsTrue(p.TryBuild(out _));

            // 55 + space = 5 → top-up to 60. Remaining 19 spill into a new slot.
            Assert.AreEqual(60, _inventory.Backpack[5].StackCount);
            Assert.AreEqual(55 + 24, SumAmmoInBackpack("Ammo_Pistol"));
        }

        [Test]
        public void TryBuild_NoPayload_FailsWithReason()
        {
            var p = MakePresenter();
            p.SelectDelivery("SingleAction");

            bool built = p.TryBuild(out var reason);

            Assert.IsFalse(built);
            StringAssert.Contains("payload", reason.ToLowerInvariant());
            Assert.IsNull(_inventory.Backpack[0]);
        }

        [Test]
        public void TryBuild_NoDelivery_FailsWithReason()
        {
            var p = MakePresenter();
            p.SelectPayload("BallisticRound");

            bool built = p.TryBuild(out var reason);

            Assert.IsFalse(built);
            StringAssert.Contains("delivery", reason.ToLowerInvariant());
        }

        // ── Module consumption (Tier 6 G6) ────────────────────

        [Test]
        public void TryBuild_ConsumesPayloadAndDeliveryModules()
        {
            PlaceModulesInBackpack("BallisticRound", "SingleAction");
            Assert.AreEqual(1, CountInBackpack("BallisticRound"));
            Assert.AreEqual(1, CountInBackpack("SingleAction"));

            var p = MakePresenter();
            p.SelectPayload("BallisticRound");
            p.SelectDelivery("SingleAction");

            Assert.IsTrue(p.TryBuild(out _));

            Assert.AreEqual(0, CountInBackpack("BallisticRound"),
                "Payload module should be consumed on Build");
            Assert.AreEqual(0, CountInBackpack("SingleAction"),
                "Delivery module should be consumed on Build");
        }

        [Test]
        public void TryBuild_NoPayloadModuleInBackpack_Fails()
        {
            // Only delivery present.
            _inventory.Backpack[0] = ItemState.Create(new EId(500), "SingleAction");

            var p = MakePresenter();
            p.SelectPayload("BallisticRound");
            p.SelectDelivery("SingleAction");

            Assert.IsFalse(p.CanBuild);
            Assert.IsTrue(p.TryBuild(out var reason) == false && reason != null);
            StringAssert.Contains("payload", reason.ToLowerInvariant());
        }

        [Test]
        public void TryBuild_NoDeliveryModuleInBackpack_Fails()
        {
            // Only payload present.
            _inventory.Backpack[0] = ItemState.Create(new EId(500), "BallisticRound");

            var p = MakePresenter();
            p.SelectPayload("BallisticRound");
            p.SelectDelivery("SingleAction");

            Assert.IsFalse(p.CanBuild);
            Assert.IsTrue(p.TryBuild(out var reason) == false && reason != null);
            StringAssert.Contains("delivery", reason.ToLowerInvariant());
        }

        [Test]
        public void TryBuild_BackpackFullWithModules_StillSucceeds()
        {
            // Modules + 18 medkits = 20 items, backpack at capacity. Module
            // consumption frees 2 slots, weapon + ammo land у freed slots — Build
            // succeeds even though pre-Build the inventory was "full".
            FillBackpack(_inventory);
            // Replace 2 medkits with modules
            _inventory.Backpack[0] = ItemState.Create(new EId(500), "BallisticRound");
            _inventory.Backpack[1] = ItemState.Create(new EId(501), "SingleAction");

            var p = MakePresenter();
            p.SelectPayload("BallisticRound");
            p.SelectDelivery("SingleAction");

            Assert.IsTrue(p.CanBuild);
            Assert.IsTrue(p.TryBuild(out _));

            // Modules consumed; weapon now occupies one of the freed slots.
            Assert.AreEqual(0, CountInBackpack("BallisticRound"));
            Assert.AreEqual(0, CountInBackpack("SingleAction"));
            int weaponCount = 0;
            for (int i = 0; i < InventoryState.BackpackSize; i++)
                if (_inventory.Backpack[i] != null && _inventory.Backpack[i].HasWeaponConfiguration) weaponCount++;
            Assert.AreEqual(1, weaponCount, "Built weapon should be у backpack");
        }

        // ── Charge-up preview (Pass 1 / T1) ───────────────────

        [Test]
        public void PreviewRequiresCharge_NoPayload_False()
        {
            var p = MakePresenter();
            Assert.IsFalse(p.PreviewRequiresCharge);
            Assert.AreEqual(0f, p.PreviewChargeTime);
        }

        [Test]
        public void PreviewRequiresCharge_BallisticPayload_False()
        {
            var p = MakePresenter();
            p.SelectPayload("BallisticRound");
            Assert.IsFalse(p.PreviewRequiresCharge);
            Assert.AreEqual(0f, p.PreviewChargeTime);
        }

        [Test]
        public void PreviewRequiresCharge_LaserPayload_TrueWithChargeTime()
        {
            var p = MakePresenter();
            p.SelectPayload("LaserCharge");
            Assert.IsTrue(p.PreviewRequiresCharge);
            Assert.AreEqual(LaserChargeTime, p.PreviewChargeTime, 1e-4f);
        }

        [Test]
        public void PreviewRequiresCharge_SwitchingPayload_UpdatesAccordingly()
        {
            var p = MakePresenter();
            p.SelectPayload("LaserCharge");
            Assert.IsTrue(p.PreviewRequiresCharge);

            p.SelectPayload("BallisticRound");
            Assert.IsFalse(p.PreviewRequiresCharge);
            Assert.AreEqual(0f, p.PreviewChargeTime);
        }

        // ── Archetype flavor (UX-A.04) ────────────────────────

        [Test]
        public void PreviewArchetypeFlavor_NoSelection_Empty()
        {
            var p = MakePresenter();
            Assert.AreEqual(string.Empty, p.PreviewArchetypeFlavor);
        }

        [Test]
        public void PreviewArchetypeFlavor_OnlyPayload_Empty()
        {
            var p = MakePresenter();
            p.SelectPayload("BallisticRound");
            Assert.AreEqual(string.Empty, p.PreviewArchetypeFlavor);
        }

        [Test]
        public void PreviewArchetypeFlavor_BallisticPistol_Reliable()
        {
            var p = MakePresenter();
            p.SelectPayload("BallisticRound");
            p.SelectDelivery("SingleAction");
            Assert.AreEqual("Reliable single-shot sidearm", p.PreviewArchetypeFlavor);
        }

        [Test]
        public void PreviewArchetypeFlavor_LaserRifle_MentionsCharge()
        {
            var p = MakePresenter();
            p.SelectPayload("LaserCharge");
            p.SelectDelivery("Auto");
            StringAssert.Contains("charged", p.PreviewArchetypeFlavor.ToLowerInvariant());
        }

        // ── Disabled reason (Pass 1 / T4) ─────────────────────

        [Test]
        public void DisabledReason_NothingSelected_SaysSelectPayload()
        {
            var p = MakePresenter();
            StringAssert.Contains("payload", p.DisabledReason.ToLowerInvariant());
        }

        [Test]
        public void DisabledReason_OnlyDeliverySelected_SaysSelectPayload()
        {
            var p = MakePresenter();
            p.SelectDelivery("SingleAction");
            StringAssert.Contains("payload", p.DisabledReason.ToLowerInvariant());
        }

        [Test]
        public void DisabledReason_OnlyPayloadSelected_SaysSelectDelivery()
        {
            var p = MakePresenter();
            p.SelectPayload("BallisticRound");
            StringAssert.Contains("delivery", p.DisabledReason.ToLowerInvariant());
        }

        [Test]
        public void DisabledReason_NoPayloadModule_SaysNoPayload()
        {
            // Delivery present, payload missing.
            _inventory.Backpack[0] = ItemState.Create(new EId(500), "SingleAction");
            var p = MakePresenter();
            p.SelectPayload("BallisticRound");
            p.SelectDelivery("SingleAction");
            StringAssert.Contains("payload", p.DisabledReason.ToLowerInvariant());
        }

        [Test]
        public void DisabledReason_NoDeliveryModule_SaysNoDelivery()
        {
            // Payload present, delivery missing.
            _inventory.Backpack[0] = ItemState.Create(new EId(500), "BallisticRound");
            var p = MakePresenter();
            p.SelectPayload("BallisticRound");
            p.SelectDelivery("SingleAction");
            StringAssert.Contains("delivery", p.DisabledReason.ToLowerInvariant());
        }

        [Test]
        public void DisabledReason_AllOk_Empty()
        {
            PlaceModulesInBackpack("BallisticRound", "SingleAction");
            var p = MakePresenter();
            p.SelectPayload("BallisticRound");
            p.SelectDelivery("SingleAction");
            Assert.IsTrue(p.CanBuild);
            Assert.AreEqual(string.Empty, p.DisabledReason);
        }

        // ── Mods ──────────────────────────────────────────────

        [Test]
        public void FittingMods_FollowCoresAndUnlockedSlots()
        {
            var p = MakePresenter();
            p.SelectPayload("BallisticRound");
            Assert.AreEqual(0, p.FittingMods.Count, "needs both cores");

            p.SelectDelivery("SingleAction");
            CollectionAssert.AreEqual(new[] { _sight }, p.FittingMods); // Magazine is locked at Common

            p.SelectDelivery("Auto");
            CollectionAssert.AreEqual(new[] { _sight, _autoMuzzle }, p.FittingMods);
        }

        [Test]
        public void ToggleMod_ChangesPreviewStats_AndTogglesOff()
        {
            var p = MakePresenter();
            p.SelectPayload("BallisticRound");
            p.SelectDelivery("SingleAction");

            p.ToggleMod("Sight");
            Assert.IsTrue(p.IsModSelected("Sight"));
            Assert.AreEqual(30f, p.PreviewStats.Value.Damage, 0.01f);

            p.ToggleMod("Sight");
            Assert.IsFalse(p.IsModSelected("Sight"));
            Assert.AreEqual(15f, p.PreviewStats.Value.Damage, 0.01f);
        }

        [Test]
        public void ChangingDelivery_DropsOnlyModsThatNoLongerFit()
        {
            var p = MakePresenter();
            p.SelectPayload("BallisticRound");
            p.SelectDelivery("Auto");
            p.ToggleMod("Sight");
            p.ToggleMod("AutoMuzzle");

            p.SelectDelivery("SingleAction");

            Assert.IsTrue(p.IsModSelected("Sight"));
            Assert.IsFalse(p.IsModSelected("AutoMuzzle"));
        }

        [Test]
        public void TryBuild_InstallsModAndConsumesIt()
        {
            PlaceModulesInBackpack("BallisticRound", "SingleAction");
            _inventory.Backpack[5] = ItemState.Create(new EId(900), "Sight");
            var p = MakePresenter();
            p.SelectPayload("BallisticRound");
            p.SelectDelivery("SingleAction");
            p.ToggleMod("Sight");

            Assert.IsTrue(p.TryBuild(out _));

            var config = _inventory.Backpack[0].WeaponConfiguration;
            Assert.AreEqual(1, config.Attachments.Length);
            Assert.AreEqual("Sight", config.Attachments[0].DefinitionId);
            Assert.AreEqual(12, config.AmmoInMagazine);
            Assert.AreEqual(0, CountInBackpack("Sight"));
        }

        [Test]
        public void TryBuild_ModNotOwned_FailsAndConsumesNothing()
        {
            PlaceModulesInBackpack("BallisticRound", "SingleAction");
            var p = MakePresenter();
            p.SelectPayload("BallisticRound");
            p.SelectDelivery("SingleAction");
            p.ToggleMod("Sight");

            Assert.IsFalse(p.CanBuild);
            StringAssert.Contains("Sight", p.DisabledReason);
            Assert.IsFalse(p.TryBuild(out var reason));
            StringAssert.Contains("Sight", reason);
            Assert.AreEqual(1, CountInBackpack("BallisticRound"));
            Assert.AreEqual(1, CountInBackpack("SingleAction"));
        }

        // ── Stash ─────────────────────────────────────────────

        WeaponBuilderPresenter SelectSightRifle(List<ItemState> stash)
        {
            var p = new WeaponBuilderPresenter(_registry, _inventory, AllocateEId, () => stash);
            p.SelectPayload("BallisticRound");
            p.SelectDelivery("SingleAction");
            p.ToggleMod("Sight");
            return p;
        }

        static List<ItemState> StashWithParts() => new List<ItemState>
        {
            ItemState.Create(new EId(700), "BallisticRound"),
            ItemState.Create(new EId(701), "SingleAction"),
            ItemState.Create(new EId(702), "Sight"),
        };

        [Test]
        public void TryBuild_TakesPartsFromBackpackBeforeStash()
        {
            var stash = StashWithParts();
            PlaceModulesInBackpack("BallisticRound", "SingleAction");
            var p = SelectSightRifle(stash);

            Assert.IsTrue(p.TryBuild(out _));

            Assert.AreEqual(0, CountInBackpack("BallisticRound"));
            Assert.AreEqual(0, CountInBackpack("SingleAction"));
            Assert.IsNotNull(stash[0], "the backpack payload is used, not the stashed one");
            Assert.IsNotNull(stash[1]);
            Assert.IsNull(stash[2], "the sight was only in the stash");
            Assert.AreEqual(1, CountInBackpack("Weapon"));
            Assert.IsFalse(p.BuiltIntoStash);
        }

        [Test]
        public void TryBuild_BackpackFull_WeaponGoesToStash()
        {
            var stash = StashWithParts();
            FillBackpack(_inventory);
            var p = SelectSightRifle(stash);

            Assert.IsTrue(p.TryBuild(out _));

            Assert.IsTrue(p.BuiltIntoStash);
            var weapon = stash.Find(item => item != null);
            Assert.AreEqual("Weapon", weapon.DefinitionId);
            Assert.AreEqual("Sight", weapon.WeaponConfiguration.Attachments[0].DefinitionId);
            Assert.AreEqual(12, weapon.WeaponConfiguration.AmmoInMagazine);
        }

        [Test]
        public void StashOutOfReach_IsNotCounted()
        {
            var p = SelectSightRifle(null);
            Assert.IsFalse(p.IsModuleAvailable("Sight"));
            Assert.IsFalse(p.CanBuild);
        }

        // ── Rarity ────────────────────────────────────────────

        WeaponBuilderPresenter SelectPistol(RarityTier rarity, int builderLevel, List<ItemState> stash = null)
        {
            PlaceModulesInBackpack("BallisticRound", "SingleAction");
            var p = new WeaponBuilderPresenter(_registry, _inventory, AllocateEId, () => stash, () => builderLevel);
            p.SelectRarity(rarity);
            p.SelectPayload("BallisticRound");
            p.SelectDelivery("SingleAction");
            return p;
        }

        [TestCase(0, RarityTier.Common)]
        [TestCase(1, RarityTier.Common)]
        [TestCase(3, RarityTier.Rare)]
        [TestCase(5, RarityTier.Legendary)]
        public void MaxRarity_FollowsBuilderLevel(int level, RarityTier expected) =>
            Assert.AreEqual(expected, WeaponRaritySystem.MaxRarity(level));

        [Test]
        public void RarityCosts_AreKnownItems_AndDifferForEveryGun()
        {
            for (var rarity = RarityTier.Common; rarity <= RarityTier.Legendary; rarity++)
            {
                var seen = new HashSet<string>();
                foreach (var payload in new[] { "BallisticRound", "LaserCharge" })
                foreach (var delivery in new[] { "SingleAction", "Scatter", "Auto", "LeverAction" })
                {
                    string gun = $"{rarity} {payload} {delivery}";
                    var cost = WeaponRaritySystem.Cost(rarity, payload, delivery);
                    if (rarity == RarityTier.Common)
                    {
                        Assert.IsEmpty(cost, gun);
                        continue;
                    }

                    var ids = new HashSet<string>();
                    foreach (var material in cost)
                    {
                        Assert.IsNotNull(ItemDefinition.Get(material.ItemId), material.ItemId);
                        Assert.IsTrue(ids.Add(material.ItemId), $"{gun} lists {material.ItemId} twice");
                    }
                    Assert.AreEqual(3, cost.Length, gun);
                    Assert.IsTrue(seen.Add(string.Join(",", ids)), $"{gun} costs the same materials as another gun");
                }
            }
        }

        [Test]
        public void RarityCost_IsUnknownUntilBothCoresAreChosen()
        {
            var p = MakePresenter();
            p.SelectRarity(RarityTier.Rare);
            p.SelectDelivery("Auto");
            Assert.IsEmpty(p.RarityCost);

            p.SelectPayload("BallisticRound");
            Assert.AreEqual(3, p.RarityCost.Count);
        }

        [Test]
        public void TryBuild_Rare_SpendsMaterialsFromBackpackThenStash()
        {
            var cost = WeaponRaritySystem.Cost(RarityTier.Rare, "BallisticRound", "SingleAction");
            var stash = new List<ItemState>();
            foreach (var material in cost)
                stash.Add(ItemState.Create(AllocateEId(), material.ItemId, material.Count));
            var p = SelectPistol(RarityTier.Rare, builderLevel: 3, stash);
            _inventory.Backpack[_inventory.FindFreeBackpackSlot()] = ItemState.Create(AllocateEId(), cost[0].ItemId, 1);

            Assert.IsTrue(p.TryBuild(out var reason), reason);

            Assert.AreEqual(0, CountInBackpack(cost[0].ItemId));
            Assert.AreEqual(1, stash[0].StackCount, "one unit came from the backpack");
            Assert.IsNull(stash[1]);
            var weapon = System.Array.Find(_inventory.Backpack, item => item?.DefinitionId == "Weapon");
            Assert.AreEqual(RarityTier.Rare, weapon.WeaponConfiguration.Payload.Rarity);
            Assert.AreEqual(RarityTier.Rare, weapon.WeaponConfiguration.Delivery.Rarity);
        }

        [Test]
        public void TryBuild_WithoutRarityMaterials_FailsAndKeepsModules()
        {
            var p = SelectPistol(RarityTier.Uncommon, builderLevel: 5);

            Assert.IsFalse(p.TryBuild(out var reason));

            StringAssert.Contains("Not enough", reason);
            Assert.AreEqual(1, CountInBackpack("BallisticRound"));
        }

        [Test]
        public void LockedRarity_CanBePreviewedButNotBuilt()
        {
            var p = SelectPistol(RarityTier.Epic, builderLevel: 3);

            Assert.IsNotNull(p.PreviewStats);
            Assert.IsFalse(p.CanBuild);
            StringAssert.Contains("Lv. 4", p.DisabledReason);
        }

        [Test]
        public void SelectRarity_OpensModSlots_AndLoweringItDropsTheirMods()
        {
            var p = SelectPistol(RarityTier.Rare, builderLevel: 3);
            p.ToggleMod("Magazine");
            Assert.IsTrue(p.IsModSelected("Magazine"));

            p.SelectRarity(RarityTier.Common);

            Assert.IsFalse(p.IsModSelected("Magazine"));
        }

        // ── Helpers ───────────────────────────────────────────

        static void FillBackpack(InventoryState inv)
        {
            for (int i = 0; i < InventoryState.BackpackSize; i++)
                inv.Backpack[i] = ItemState.Create(new EId(1000 + i), "Medkit");
        }

        /// <summary>Places payload + delivery module items into the first two free
        /// backpack slots so TryBuild's module-consumption check passes (Tier 6 G6).
        /// Tests that assert <c>CanBuild==true</c> or expect <c>TryBuild</c> to
        /// succeed must call this first.</summary>
        void PlaceModulesInBackpack(string payloadId, string deliveryId)
        {
            int slot = 0;
            while (slot < InventoryState.BackpackSize && _inventory.Backpack[slot] != null) slot++;
            if (slot < InventoryState.BackpackSize)
                _inventory.Backpack[slot++] = ItemState.Create(new EId(500 + slot), payloadId);
            while (slot < InventoryState.BackpackSize && _inventory.Backpack[slot] != null) slot++;
            if (slot < InventoryState.BackpackSize)
                _inventory.Backpack[slot] = ItemState.Create(new EId(500 + slot), deliveryId);
        }

        int CountInBackpack(string definitionId)
        {
            int n = 0;
            for (int i = 0; i < InventoryState.BackpackSize; i++)
                if (_inventory.Backpack[i]?.DefinitionId == definitionId) n++;
            return n;
        }

        int SumAmmoInBackpack(string ammoDefinitionId)
        {
            int total = 0;
            for (int i = 0; i < InventoryState.BackpackSize; i++)
            {
                var slot = _inventory.Backpack[i];
                if (slot != null && slot.DefinitionId == ammoDefinitionId)
                    total += slot.StackCount;
            }
            return total;
        }
    }
}
