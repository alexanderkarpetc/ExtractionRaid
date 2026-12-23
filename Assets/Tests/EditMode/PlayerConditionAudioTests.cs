using NUnit.Framework;
using State;
using View.Audio;

namespace Tests.EditMode
{
    public class PlayerConditionAudioTests
    {
        PlayerEntityState _player;
        HealthState _health;
        PlayerConditionMix _mix;

        [SetUp]
        public void SetUp()
        {
            _player = new PlayerEntityState();
            _health = HealthState.Create(100f);
            _mix = default;
        }

        void Tick(float dt = .016f, bool treating = false, float threshold = .2f) =>
            _mix.Update(_player, _health, threshold, treating, dt);

        [Test]
        public void Roll_TriggersOncePerEntry_EvenAcrossPause()
        {
            _player.IsRolling = true;
            Tick();
            Assert.IsTrue(_mix.RollStarted);
            Tick();
            Assert.IsFalse(_mix.RollStarted);
            _player.IsPaused = true;
            Tick();
            _player.IsPaused = false;
            Tick();
            Assert.IsFalse(_mix.RollStarted);
            _player.IsRolling = false;
            Tick();
            _player.IsRolling = true;
            Tick();
            Assert.IsTrue(_mix.RollStarted);
        }

        [Test]
        public void Exhaustion_UsesExistingFlag_AndFadesOnRecovery()
        {
            _player.IsSprinting = true;
            _player.Stamina = 1f;
            Tick();
            Assert.IsFalse(_mix.ExhaleStarted);
            Assert.AreEqual(0f, _mix.BreathGain);
            _player.IsExhausted = true;
            Tick();
            Assert.IsTrue(_mix.ExhaleStarted);
            _player.Stamina = 10f;
            Tick();
            Assert.IsFalse(_mix.ExhaleStarted);
            float full = _mix.BreathGain;
            _player.IsExhausted = false;
            Tick();
            Assert.That(_mix.BreathGain, Is.GreaterThan(0f).And.LessThan(full));
            Tick(1f);
            Assert.AreEqual(0f, _mix.BreathGain);
            _player.IsExhausted = true;
            Tick();
            Assert.IsTrue(_mix.ExhaleStarted);
        }

        [TestCase(40f, 200f, .2f, true)]
        [TestCase(40.1f, 200f, .2f, false)]
        [TestCase(40.1f, 200f, .3f, true)]
        [TestCase(0f, 0f, .2f, false)]
        public void Pulse_UsesHudRatio(float hp, float max, float threshold, bool audible)
        {
            _health.CurrentHp = hp;
            _health.MaxHp = max;
            Tick(threshold: threshold);
            Assert.AreEqual(audible, _mix.PulseGain > 0f);
        }

        [Test]
        public void Pulse_FirstBeatHasLevel_ResumePreservesEnvelope()
        {
            _health.CurrentHp = 20f;
            Tick(1f / 120f);
            float first = _mix.PulseGain;
            Tick(1f);
            Assert.Greater(first, _mix.PulseGain * .5f);
            _health.CurrentHp = 25f;
            Tick(.35f);
            float tail = _mix.PulseGain;
            Assert.That(tail, Is.GreaterThan(0f).And.LessThan(first));
            _player.IsPaused = true;
            Tick(2f);
            Assert.AreEqual(tail, _mix.PulseGain);
            _player.IsPaused = false;
            _health.CurrentHp = 20f;
            Tick(1f / 120f);
            Assert.That(_mix.PulseGain, Is.GreaterThan(tail).And.LessThan(first));
        }

        [Test]
        public void ThresholdFluctuations_KeepBeatRunning_UntilSustainedRecovery()
        {
            for (int i = 0; i < 30; i++)
            {
                _health.CurrentHp = i % 2 == 0 ? 19f : 21f;
                Tick(.05f);
                Assert.Greater(_mix.PulseGain, 0f);
            }
            Tick(2f);
            Assert.AreEqual(0f, _mix.PulseGain);
        }

        [Test]
        public void Treatment_LeavesRoomForMedicine_WithoutRestartingBreath()
        {
            _player.IsExhausted = true;
            _health.CurrentHp = 10f;
            Tick(1f);
            var before = _mix;
            Tick(1f, treating: true);
            Assert.That(_mix.BreathGain, Is.GreaterThan(0f).And.LessThan(before.BreathGain));
            Assert.That(_mix.PulseGain, Is.GreaterThan(0f).And.LessThan(before.PulseGain));
            Tick(1f);
            Assert.IsFalse(_mix.ExhaleStarted);
            Assert.AreEqual(before.BreathGain, _mix.BreathGain);
        }

        [Test]
        public void Pause_FreezesBothFades_DeathClearsThemImmediately()
        {
            _health.CurrentHp = 5f;
            _player.IsExhausted = true;
            Tick(.1f);
            var before = _mix;
            _player.IsPaused = true;
            Tick(3f);
            Assert.IsTrue(_mix.Paused);
            Assert.IsFalse(_mix.ExhaleStarted);
            Assert.AreEqual(before.BreathGain, _mix.BreathGain);
            Assert.AreEqual(before.PulseGain, _mix.PulseGain);
            _health.IsAlive = false;
            Tick();
            Assert.AreEqual(0f, _mix.PulseGain);
            Assert.AreEqual(0f, _mix.BreathGain);
            Assert.IsFalse(_mix.Paused);
        }
    }
}
