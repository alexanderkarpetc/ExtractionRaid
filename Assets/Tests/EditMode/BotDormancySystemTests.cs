using NUnit.Framework;
using Session;
using State;
using Systems.Bot;
using Tests.EditMode.Fakes;
using UnityEngine;

namespace Tests.EditMode
{
    [TestFixture]
    public class BotDormancySystemTests
    {
        [TearDown]
        public void TearDown() => EditModeTestsUtils.ResetApp();

        static RaidState CreateState(float distance)
        {
            var state = EditModeTestsUtils.CreateStateWithPlayer(Vector3.zero);
            var position = new Vector3(0f, 0f, distance);
            BotSpawnSystem.SpawnBot(state, "Scav", position, new[] { position }, new FakeRaidEvents());
            return state;
        }

        static void Tick(RaidState state, bool enabled = true)
        {
            var ctx = TestContextFactory.Create(botDormancyConfig: new BotDormancyConfig
            {
                Enabled = enabled, SleepDistance = 70f, WakeDistance = 60f,
            });
            BotDormancySystem.Tick(state, in ctx);
        }

        [TestCase(50f, false)]
        [TestCase(65f, false)]
        [TestCase(80f, true)]
        public void Tick_AwakeBot_SleepsOnlyBeyondSleepDistance(float distance, bool dormant)
        {
            var state = CreateState(distance);
            Tick(state);
            Assert.AreEqual(dormant, state.Bots[0].IsDormant);
        }

        [TestCase(65f, true)]
        [TestCase(55f, false)]
        public void Tick_SleepingBot_WakesOnlyWithinWakeDistance(float distance, bool dormant)
        {
            var state = CreateState(distance);
            state.Bots[0].IsDormant = true;
            Tick(state);
            Assert.AreEqual(dormant, state.Bots[0].IsDormant);
        }

        [Test]
        public void Tick_FarBotWithTarget_StaysAwake()
        {
            var state = CreateState(80f);
            state.Bots[0].Blackboard.HasTarget = true;
            Tick(state);
            Assert.IsFalse(state.Bots[0].IsDormant);
        }

        [Test]
        public void Tick_DamagedSleepingBot_Wakes()
        {
            var state = CreateState(80f);
            state.Bots[0].IsDormant = true;
            state.Bots[0].Blackboard.WasDamaged = true;
            Tick(state);
            Assert.IsFalse(state.Bots[0].IsDormant);
        }

        [Test]
        public void Tick_FarBotNearScope_StaysAwake()
        {
            var state = CreateState(80f);
            state.PlayerEntity.ScopeReveal = 1f;
            state.PlayerEntity.ScopeCenter = new Vector3(0f, 0f, 40f);
            Tick(state);
            Assert.IsFalse(state.Bots[0].IsDormant);
        }

        [Test]
        public void Tick_FallingAsleep_StopsBot()
        {
            var state = CreateState(80f);
            state.Bots[0].Velocity = Vector3.forward;
            state.Bots[0].DesiredVelocity = Vector3.forward;
            Tick(state);
            Assert.AreEqual(Vector3.zero, state.Bots[0].Velocity);
            Assert.AreEqual(Vector3.zero, state.Bots[0].DesiredVelocity);
        }

        [Test]
        public void Tick_Disabled_WakesSleepingBot()
        {
            var state = CreateState(80f);
            state.Bots[0].IsDormant = true;
            Tick(state, enabled: false);
            Assert.IsFalse(state.Bots[0].IsDormant);
        }

        [Test]
        public void MovementTick_DormantBot_DoesNotMove()
        {
            var state = CreateState(80f);
            var bot = state.Bots[0];
            bot.IsDormant = true;
            bot.DesiredVelocity = Vector3.forward;
            var before = bot.Position;
            var ctx = TestContextFactory.Create();
            BotMovementSystem.Tick(state, in ctx);
            Assert.AreEqual(before, bot.Position);
        }
    }
}
