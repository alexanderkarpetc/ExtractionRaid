using System.Linq;
using Adapters;
using Constants;
using NUnit.Framework;
using State;
using Systems;
using Systems.Bot;
using Tests.EditMode.Fakes;
using UnityEngine;

namespace Tests.EditMode
{
    [TestFixture]
    public class StatusEffectSystemTests
    {

        // ── TickBleed L1/L2 ───────────────────────────────────

        [Test]
        public void TickBleed_L1_Applies3DmgPerTick()
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var entityId = state.AllocateEId();
            state.HealthMap[entityId] = HealthState.Create(100f);

            StatusEffectSystem.ApplyEffect(state, entityId, StatusEffectType.Bleeding);
            // Level defaults to 1

            state.ElapsedTime = 1.5f; // past 1s tick interval
            var context = TestContextFactory.Create();
            StatusEffectSystem.Tick(state, in context);

            Assert.AreEqual(100f - StatusEffectConstants.BleedL1DamagePerTick,
                state.HealthMap[entityId].CurrentHp, 0.001f);
        }

        [Test]
        public void TickBleed_L2_Applies6DmgPerTick()
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var entityId = state.AllocateEId();
            state.HealthMap[entityId] = HealthState.Create(100f);

            // Apply twice to upgrade to L2
            StatusEffectSystem.ApplyEffect(state, entityId, StatusEffectType.Bleeding);
            StatusEffectSystem.ApplyEffect(state, entityId, StatusEffectType.Bleeding);

            state.ElapsedTime = 1.5f;
            var context = TestContextFactory.Create();
            StatusEffectSystem.Tick(state, in context);

            Assert.AreEqual(100f - StatusEffectConstants.BleedL2DamagePerTick,
                state.HealthMap[entityId].CurrentHp, 0.001f);
        }

        // ── ApplyEffect upgrade ───────────────────────────────

        [Test]
        public void ApplyEffect_AlreadyL1_UpgradesToL2()
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var entityId = state.AllocateEId();

            StatusEffectSystem.ApplyEffect(state, entityId, StatusEffectType.Bleeding);
            Assert.AreEqual(1, StatusEffectSystem.GetBleedLevel(state, entityId));

            StatusEffectSystem.ApplyEffect(state, entityId, StatusEffectType.Bleeding);
            Assert.AreEqual(2, StatusEffectSystem.GetBleedLevel(state, entityId));
        }

        [Test]
        public void ApplyEffect_AlreadyL2_StaysL2()
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var entityId = state.AllocateEId();

            StatusEffectSystem.ApplyEffect(state, entityId, StatusEffectType.Bleeding);
            StatusEffectSystem.ApplyEffect(state, entityId, StatusEffectType.Bleeding);
            Assert.AreEqual(2, StatusEffectSystem.GetBleedLevel(state, entityId));

            // Third apply — should stay at L2
            StatusEffectSystem.ApplyEffect(state, entityId, StatusEffectType.Bleeding);
            Assert.AreEqual(2, StatusEffectSystem.GetBleedLevel(state, entityId));
        }

        // ── GetBleedLevel ─────────────────────────────────────

        [Test]
        public void GetBleedLevel_NoBleeding_ReturnsZero()
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var entityId = state.AllocateEId();

            Assert.AreEqual(0, StatusEffectSystem.GetBleedLevel(state, entityId));
        }

        [Test]
        public void GetBleedLevel_L1_ReturnsOne()
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var entityId = state.AllocateEId();

            StatusEffectSystem.ApplyEffect(state, entityId, StatusEffectType.Bleeding);
            Assert.AreEqual(1, StatusEffectSystem.GetBleedLevel(state, entityId));
        }

        // ── DowngradeBleed ────────────────────────────────────

        [Test]
        public void DowngradeBleed_L2_BecomesL1()
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var entityId = state.AllocateEId();

            StatusEffectSystem.ApplyEffect(state, entityId, StatusEffectType.Bleeding);
            StatusEffectSystem.ApplyEffect(state, entityId, StatusEffectType.Bleeding);
            Assert.AreEqual(2, StatusEffectSystem.GetBleedLevel(state, entityId));

            StatusEffectSystem.DowngradeBleed(state, entityId);
            Assert.AreEqual(1, StatusEffectSystem.GetBleedLevel(state, entityId));
        }

        [Test]
        public void DowngradeBleed_L1_RemovesFully()
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var entityId = state.AllocateEId();

            StatusEffectSystem.ApplyEffect(state, entityId, StatusEffectType.Bleeding);
            StatusEffectSystem.DowngradeBleed(state, entityId);

            Assert.AreEqual(0, StatusEffectSystem.GetBleedLevel(state, entityId));
            Assert.IsFalse(StatusEffectSystem.HasEffect(state, entityId, StatusEffectType.Bleeding));
        }

        [Test]
        public void DowngradeBleed_L2ThenL1_TwoDowngrades_FullCure()
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var entityId = state.AllocateEId();

            StatusEffectSystem.ApplyEffect(state, entityId, StatusEffectType.Bleeding);
            StatusEffectSystem.ApplyEffect(state, entityId, StatusEffectType.Bleeding);
            Assert.AreEqual(2, StatusEffectSystem.GetBleedLevel(state, entityId));

            StatusEffectSystem.DowngradeBleed(state, entityId);
            Assert.AreEqual(1, StatusEffectSystem.GetBleedLevel(state, entityId));

            StatusEffectSystem.DowngradeBleed(state, entityId);
            Assert.AreEqual(0, StatusEffectSystem.GetBleedLevel(state, entityId));
        }

        // ── Bleed source and bot alerts ───────────────────────

        static (RaidState state, BotEntityState bot) StateWithBot(float hp)
        {
            var state = EditModeTestsUtils.CreateStateWithPlayer(Vector3.zero);
            var bot = BotEntityState.Create(state.AllocateEId(), "Scav", new Vector3(0f, 0f, 10f),
                new[] { Vector3.zero });
            state.Bots.Add(bot);
            state.HealthMap[bot.Id] = HealthState.Create(hp);
            return (state, bot);
        }

        [Test]
        public void BleedOut_CreditsTheOneWhoCausedTheBleed()
        {
            var (state, bot) = StateWithBot(hp: 1f);
            var player = state.PlayerEntity.Id;
            StatusEffectSystem.ApplyEffect(state, bot.Id, StatusEffectType.Bleeding, player);
            state.ElapsedTime = 1.5f;
            var events = new RaidEventBuffer();
            var context = TestContextFactory.Create(events: events);

            StatusEffectSystem.Tick(state, in context);

            var death = events.All.Single(e => e.Type == RaidEventType.EntityDied);
            Assert.AreEqual(bot.Id, death.Id);
            Assert.AreEqual(player, death.KillerId);
            Assert.AreEqual(1, state.PlayerKills);
        }

        [Test]
        public void BleedOut_WithoutSource_HasNoKiller()
        {
            var (state, bot) = StateWithBot(hp: 1f);
            StatusEffectSystem.ApplyEffect(state, bot.Id, StatusEffectType.Bleeding);
            state.ElapsedTime = 1.5f;
            var events = new RaidEventBuffer();
            var context = TestContextFactory.Create(events: events);

            StatusEffectSystem.Tick(state, in context);

            Assert.IsFalse(events.All.Single(e => e.Type == RaidEventType.EntityDied).KillerId.IsValid);
        }

        [Test]
        public void BleedTick_HurtsButDoesNotAlertTheBot()
        {
            var (state, bot) = StateWithBot(hp: 100f);
            StatusEffectSystem.ApplyEffect(state, bot.Id, StatusEffectType.Bleeding, state.PlayerEntity.Id);
            bot.Blackboard.LastDamageTime = 0f; // the hit that caused the bleed
            state.ElapsedTime = 1.5f;
            var events = new RaidEventBuffer();
            var context = TestContextFactory.Create(events: events);

            StatusEffectSystem.Tick(state, in context);
            BotPerceptionSystem.ProcessDamageAlerts(state, events.All);

            Assert.IsTrue(events.All.Any(e => e.Type == RaidEventType.EntityDamaged), "HP feedback stays");
            Assert.Less(state.HealthMap[bot.Id].CurrentHp, 100f);
            Assert.IsFalse(bot.Blackboard.WasDamaged);
            Assert.AreEqual(0f, bot.Blackboard.LastDamageTime);
        }

        [Test]
        public void DirectHit_StillAlertsABleedingBot()
        {
            var (state, bot) = StateWithBot(hp: 100f);
            StatusEffectSystem.ApplyEffect(state, bot.Id, StatusEffectType.Bleeding, state.PlayerEntity.Id);
            state.ElapsedTime = 1.5f;
            var events = new RaidEventBuffer();
            var context = TestContextFactory.Create(events: events);

            StatusEffectSystem.Tick(state, in context);
            events.EntityDamaged(bot.Id, 80f, 100f);
            BotPerceptionSystem.ProcessDamageAlerts(state, events.All);

            Assert.IsTrue(bot.Blackboard.WasDamaged);
            Assert.AreEqual(1.5f, bot.Blackboard.LastDamageTime);
        }
    }
}
