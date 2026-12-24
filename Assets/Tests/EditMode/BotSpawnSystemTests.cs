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

            BotSpawnSystem.SpawnBot(state, "Boss", Vector3.zero, new[] { Vector3.zero }, events);

            var bot = state.Bots[0];
            // Tier 4a: Boss uses Scatter delivery (7 pellets, 30° spread). Weapon composed
            // через Builder pipeline; test registry includes Scatter (see EditModeTestsUtils).
            Assert.IsNotNull(bot.Weapon);
            Assert.AreEqual("Scatter", bot.Weapon.DeliveryDefinition?.Id);
            Assert.AreEqual(7, bot.Weapon.Stats.ProjectilesPerShot);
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
        public void SpawnBoss_HasOnlyVest()
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var events = new FakeRaidEvents();

            BotSpawnSystem.SpawnBot(state, "Boss", Vector3.zero, new[] { Vector3.zero }, events);

            var botId = state.Bots[0].Id;
            Assert.IsTrue(state.ArmorMap.ContainsKey(botId));
            Assert.IsNull(state.ArmorMap[botId].Helmet);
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
