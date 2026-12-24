using Constants;
using NUnit.Framework;
using State;
using Systems.Bot;
using Tests.EditMode.Fakes;
using UnityEngine;

namespace Tests.EditMode
{
    [TestFixture]
    public class BotSpawnSystemTests
    {
        [Test]
        public void SpawnBot_CreatesBotInState()
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var events = new FakeRaidEvents();
            var waypoints = new[] { Vector3.zero, Vector3.one };

            BotSpawnSystem.SpawnBot(state, "Scav", Vector3.zero, waypoints, events);

            Assert.AreEqual(1, state.Bots.Count);
            Assert.IsTrue(state.Bots[0].Id.IsValid);
            Assert.AreEqual("Scav", state.Bots[0].TypeId);
        }

        [Test]
        public void SpawnBot_RegistersHealthInHealthMap()
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var events = new FakeRaidEvents();

            BotSpawnSystem.SpawnBot(state, "Scav", Vector3.zero, new[] { Vector3.zero }, events);

            var botId = state.Bots[0].Id;
            Assert.IsTrue(state.HealthMap.ContainsKey(botId));
            Assert.AreEqual(40f, state.HealthMap[botId].MaxHp, 0.01f);
        }

        [Test]
        public void SpawnBot_EmitsBotSpawnedEvent()
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var events = new FakeRaidEvents();

            BotSpawnSystem.SpawnBot(state, "PMC", new Vector3(5f, 0f, 5f), new[] { Vector3.zero }, events);

            Assert.IsTrue(events.BotSpawnedCalled);
            Assert.AreEqual(state.Bots[0].Id, events.BotSpawnedId);
            Assert.AreEqual("PMC", events.BotSpawnedTypeId);
        }

        [Test]
        public void SpawnBot_CreatesWeaponFromConfig()
        {
            EditModeTestsUtils.EnsureAppForTests(); // injects test registry з Scatter delivery
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var events = new FakeRaidEvents();

            BotSpawnSystem.SpawnBot(state, "FeedbackTarget_BShotgun", Vector3.zero, new[] { Vector3.zero }, events);

            var bot = state.Bots[0];
            // Tier 4a: this type uses Scatter delivery (7 pellets, 30° spread). Weapon composed
            // через Builder pipeline; test registry includes Scatter (see EditModeTestsUtils).
            Assert.IsNotNull(bot.Weapon);
            Assert.AreEqual("Scatter", bot.Weapon.DeliveryDefinition?.Id);
            Assert.AreEqual(7, bot.Weapon.Stats.ProjectilesPerShot);
        }

        [Test]
        public void SpawnBot_RandomMods_FillsUnlockedSlotsAndDropsThem()
        {
            EditModeTestsUtils.EnsureAppForTests();
            var payload = WeaponBuilderTestFactory.MakeBallistic("BallisticRound", ammoType: "Ammo_Rifle");
            var delivery = WeaponBuilderTestFactory.MakeDelivery("Scatter");
            var mods = new[]
            {
                WeaponBuilderTestFactory.MakeAttachment("Muzzle", "Muzzle", AttachmentSlot.Muzzle),
                WeaponBuilderTestFactory.MakeAttachment("Grip", "Grip", AttachmentSlot.Grip),
                WeaponBuilderTestFactory.MakeAttachment("Optic", "Optic", AttachmentSlot.Optic),
                WeaponBuilderTestFactory.MakeAttachment("Magazine", "Magazine", AttachmentSlot.Magazine),
                WeaponBuilderTestFactory.MakeAttachment("Stock", "Stock", AttachmentSlot.Buttstock),
                WeaponBuilderTestFactory.MakeAttachment("LaserOnly", "LaserOnly", AttachmentSlot.Optic),
            };
            WeaponBuilderTestFactory.SetPrivateField(mods[5], "_compatibleArchetype", "Laser");
            var db = WeaponBuilderTestFactory.MakeDatabase(new[] { (PayloadCoreDefinition)payload }, new[] { delivery },
                attachments: mods);
            var config = new BotTypeConfig("TestRandomMods", "BotShell", new WeaponConfiguration(
                    new PayloadCoreInstance("BallisticRound", RarityTier.Rare),
                    new DeliveryCoreInstance("Scatter", RarityTier.Rare), null, 5),
                randomMods: true);
            BotConstants.RegisterOrOverride(config);
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var events = new FakeRaidEvents();

            BotSpawnSystem.SpawnBot(state, "TestRandomMods", Vector3.zero, new[] { Vector3.zero }, events,
                WeaponBuilderTestFactory.MakeRegistry(db));
            var weapon = state.Bots[0].Weapon;
            Systems.LootSystem.CreateLootable(state, state.Bots[0], in config, events);

            // Rare opens two slots per core. The stock needs a higher rarity, the laser optic does not fit.
            Assert.AreEqual(RarityTier.Rare, weapon.PayloadCore.Rarity);
            CollectionAssert.AreEquivalent(new[] { "Muzzle", "Grip", "Optic", "Magazine" },
                System.Array.ConvertAll(weapon.Attachments, mod => mod.DefinitionId));
            CollectionAssert.AreEqual(weapon.Attachments,
                state.Lootables[0].Inventory.Backpack[0].WeaponConfiguration.Attachments);

            WeaponBuilderTestFactory.DestroyAll(payload, delivery, db);
            WeaponBuilderTestFactory.DestroyAll(mods);
        }

        [Test]
        public void SpawnBot_MagazineSize_ReplacesTheWeaponsOwnAndStartsFull()
        {
            EditModeTestsUtils.EnsureAppForTests();
            BotConstants.TryGetConfig("FeedbackTarget_BShotgun", out var shotgun);
            BotConstants.RegisterOrOverride(new BotTypeConfig("TestMagazine", "BotShell", shotgun.WeaponConfig,
                magazineSize: 8));
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());

            BotSpawnSystem.SpawnBot(state, "TestMagazine", Vector3.zero, new[] { Vector3.zero }, new FakeRaidEvents());

            Assert.AreEqual(8, state.Bots[0].Weapon.Stats.MagazineSize);
            Assert.AreEqual(8, state.Bots[0].Weapon.AmmoInMagazine);
        }

        [Test]
        public void SpawnBot_ArmorOverrideReplacesConfigArmor()
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var events = new FakeRaidEvents();

            BotSpawnSystem.SpawnBot(state, "TargetArmorLineup", Vector3.zero, new[] { Vector3.zero }, events,
                helmetOverride: "Helmet_Tiger", bodyArmorOverride: "Armor_Jaguar");

            var armor = state.ArmorMap[state.Bots[0].Id];
            Assert.AreEqual("Helmet_Tiger", armor.HelmetDefinitionId);
            Assert.AreEqual(ItemDefinition.Get("Helmet_Tiger").MaxDurability, armor.Helmet.MaxDurability);
            Assert.AreEqual("Armor_Jaguar", armor.BodyArmorDefinitionId);
            Assert.AreEqual(ItemDefinition.Get("Armor_Jaguar").ArmorPoints, armor.BodyArmor.ArmorPoints);
        }

        [Test]
        public void SpawnBot_SetsPatrolWaypoints()
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var events = new FakeRaidEvents();
            var waypoints = new[] { new Vector3(1, 0, 0), new Vector3(2, 0, 0), new Vector3(3, 0, 0) };

            BotSpawnSystem.SpawnBot(state, "Scav", Vector3.zero, waypoints, events);

            Assert.AreEqual(3, state.Bots[0].Blackboard.PatrolWaypoints.Length);
        }

        // ── Armor ─────────────────────────────────────────────

        [Test]
        public void SpawnScav_HasHelmetInArmorMap()
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var events = new FakeRaidEvents();

            BotSpawnSystem.SpawnBot(state, "Scav", Vector3.zero, new[] { Vector3.zero }, events);

            var botId = state.Bots[0].Id;
            Assert.IsTrue(state.ArmorMap.ContainsKey(botId));
            Assert.IsNotNull(state.ArmorMap[botId].Helmet);
            Assert.IsNull(state.ArmorMap[botId].BodyArmor);
        }

        [Test]
        public void SpawnPMC_HasBothArmorPieces()
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var events = new FakeRaidEvents();

            BotSpawnSystem.SpawnBot(state, "PMC", Vector3.zero, new[] { Vector3.zero }, events);

            var botId = state.Bots[0].Id;
            Assert.IsTrue(state.ArmorMap.ContainsKey(botId));
            Assert.IsNotNull(state.ArmorMap[botId].Helmet);
            Assert.IsNotNull(state.ArmorMap[botId].BodyArmor);
        }

        [Test]
        public void SpawnTarget_NoArmorMap()
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var events = new FakeRaidEvents();

            BotSpawnSystem.SpawnBot(state, "Target", Vector3.zero, new[] { Vector3.zero }, events);

            var botId = state.Bots[0].Id;
            Assert.IsFalse(state.ArmorMap.ContainsKey(botId));
        }

        [TestCase("Scav")]
        [TestCase("PMC")]
        public void SpawnBot_RollsHeadshotChanceFromConfigRange(string typeId)
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var config = Constants.BotConstants.GetConfig(typeId);

            for (int i = 0; i < 20; i++)
                BotSpawnSystem.SpawnBot(state, typeId, Vector3.zero, new[] { Vector3.zero }, new FakeRaidEvents());

            Assert.Greater(config.HeadshotChanceMax, 0f);
            foreach (var bot in state.Bots)
                Assert.That(bot.Blackboard.HeadshotChance,
                    Is.InRange(config.HeadshotChanceMin, config.HeadshotChanceMax));
        }
    }
}
