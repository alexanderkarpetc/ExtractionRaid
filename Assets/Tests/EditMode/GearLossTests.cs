using System.Runtime.Serialization;
using ApplicationCore;
using NUnit.Framework;
using Session;
using State;
using Systems;

namespace Tests.EditMode
{
    /// <summary>
    /// M1.1 gear-loss (KIA risk loop) + baseline-floor gate. Covers the pure pieces:
    ///  - <see cref="InventoryState.ClearAll"/> — the wipe primitive App.EndRaid runs on KIA.
    ///  - <see cref="App.AbandonRaid"/> — leaving mid-raid is marked as a KIA.
    ///  - <see cref="PlayerSpawnSystem.IsInventoryEmpty"/> — gates the baseline-floor grant
    ///    (fresh save or post-death-wipe → floor; re-geared from stash → keep gear).
    /// The full death→save→redeploy loop + loadout content are integration-tested manually.
    /// </summary>
    [TestFixture]
    public class GearLossTests
    {
        System.Func<EId> _alloc;

        [SetUp]
        public void SetUp()
        {
            EditModeTestsUtils.EnsureAppForTests();
            _alloc = EditModeTestsUtils.NewAllocator();
        }

        [TearDown]
        public void TearDown() => EditModeTestsUtils.ResetApp();

        ItemState MakeItem(string defId, int stack = 1) => ItemState.Create(_alloc(), defId, stack);

        // ── InventoryState.ClearAll (KIA wipe primitive) ─────────────────

        [Test]
        public void ClearAll_NullsEverySlotAndUnbindsQuickSlots()
        {
            var inv = new InventoryState();
            inv.WeaponSlots[0] = MakeItem("Weapon");
            inv.WeaponSlots[1] = MakeItem("Weapon");
            inv.HelmetSlot = MakeItem("Helmet_Steel");
            inv.BodyArmorSlot = MakeItem("Armor_Flak");
            inv.Backpack[0] = MakeItem("Medkit");
            inv.Backpack[19] = MakeItem("Bandage");
            inv.QuickSlotBindings[0] = 0;
            inv.QuickSlotBindings[6] = 19;

            inv.ClearAll();

            for (int i = 0; i < InventoryState.WeaponSlotCount; i++)
                Assert.IsNull(inv.WeaponSlots[i]);
            Assert.IsNull(inv.HelmetSlot);
            Assert.IsNull(inv.BodyArmorSlot);
            for (int i = 0; i < InventoryState.BackpackSize; i++)
                Assert.IsNull(inv.Backpack[i]);
            for (int i = 0; i < InventoryState.QuickSlotCount; i++)
                Assert.AreEqual(-1, inv.QuickSlotBindings[i]);
        }

        [Test]
        public void ClearAll_BumpsVersion()
        {
            var inv = new InventoryState();
            int before = inv.Version;
            inv.ClearAll();
            Assert.Greater(inv.Version, before);
        }

        // ── Leaving mid-raid (marks the outcome; EndRaid does the wipe) ──

        static App AppWith(bool inRaid, bool inHideout = false, bool inArena = false,
            RaidOutcome outcome = RaidOutcome.None)
        {
            Set(nameof(App.RaidSession), inRaid ? Blank<RaidSession>() : null);
            Set(nameof(App.IsInHideout), inHideout);
            Set(nameof(App.Arena), inArena ? Blank<ArenaSession>() : null);
            Set(nameof(App.LastRaidOutcome), outcome);
            return App.Instance;
        }

        static T Blank<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));

        static void Set(string property, object value) =>
            typeof(App).GetProperty(property).SetValue(App.Instance, value);

        [Test]
        public void AbandonRaid_LiveRaid_CountsAsDeath()
        {
            var app = AppWith(inRaid: true);
            Assert.IsTrue(app.LeavingForfeitsGear);

            app.AbandonRaid();

            Assert.AreEqual(RaidOutcome.KIA, app.LastRaidOutcome);
            Assert.IsFalse(app.LeavingForfeitsGear);
        }

        [Test]
        public void AbandonRaid_HideoutArenaOrNoRaid_KeepsGear()
        {
            AppWith(inRaid: true, inHideout: true).AbandonRaid();
            Assert.AreEqual(RaidOutcome.None, App.Instance.LastRaidOutcome);

            AppWith(inRaid: true, inArena: true).AbandonRaid();
            Assert.AreEqual(RaidOutcome.None, App.Instance.LastRaidOutcome);

            AppWith(inRaid: false).AbandonRaid();
            Assert.AreEqual(RaidOutcome.None, App.Instance.LastRaidOutcome);
        }

        [Test]
        public void AbandonRaid_AfterExtraction_KeepsResult()
        {
            AppWith(inRaid: false, outcome: RaidOutcome.Extracted).AbandonRaid();
            Assert.AreEqual(RaidOutcome.Extracted, App.Instance.LastRaidOutcome);
        }

        // ── Baseline-floor gate (grant when empty; keep gear otherwise) ──

        [Test]
        public void IsInventoryEmpty_FreshInventory_True()
        {
            Assert.IsTrue(PlayerSpawnSystem.IsInventoryEmpty(new InventoryState()));
        }

        [Test]
        public void IsInventoryEmpty_AfterWipe_True()
        {
            var inv = new InventoryState();
            inv.WeaponSlots[0] = MakeItem("Weapon");
            inv.Backpack[3] = MakeItem("Medkit");
            inv.ClearAll();
            Assert.IsTrue(PlayerSpawnSystem.IsInventoryEmpty(inv));
        }

        [Test]
        public void IsInventoryEmpty_WithAnyItem_False()
        {
            var backpackOnly = new InventoryState();
            backpackOnly.Backpack[5] = MakeItem("Bandage");
            Assert.IsFalse(PlayerSpawnSystem.IsInventoryEmpty(backpackOnly));

            var weaponOnly = new InventoryState();
            weaponOnly.WeaponSlots[0] = MakeItem("Weapon");
            Assert.IsFalse(PlayerSpawnSystem.IsInventoryEmpty(weaponOnly));

            var armorOnly = new InventoryState();
            armorOnly.HelmetSlot = MakeItem("Helmet_Steel");
            Assert.IsFalse(PlayerSpawnSystem.IsInventoryEmpty(armorOnly));
        }

        [Test]
        public void IsTestRange_ClassifiesRangesVsRealLevels()
        {
            Assert.IsTrue(PlayerSpawnSystem.IsTestRange("shooting_range"));
            Assert.IsTrue(PlayerSpawnSystem.IsTestRange("horde_range"));
            Assert.IsTrue(PlayerSpawnSystem.IsTestRange("boss_test"));
            Assert.IsFalse(PlayerSpawnSystem.IsTestRange("main_map"));
            Assert.IsFalse(PlayerSpawnSystem.IsTestRange("hideout"));
        }
    }
}
