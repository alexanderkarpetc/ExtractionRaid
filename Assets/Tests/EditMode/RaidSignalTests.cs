using Constants;
using NUnit.Framework;
using State;
using Systems;
using Tests.EditMode.Fakes;
using UnityEngine;
using View.Audio;

namespace Tests.EditMode
{
    public class RaidSignalTests
    {
        RaidState _state;
        RaidSignalTracker _signals;

        [SetUp]
        public void SetUp()
        {
            _signals = default;
            _state = NewRaid();
        }

        static RaidState NewRaid()
        {
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            state.RaidDurationSeconds = 180f;
            var id = state.AllocateEId();
            state.PlayerEntity = PlayerEntityState.Create(id, Vector3.zero);
            state.HealthMap[id] = HealthState.Create(100f);
            return state;
        }

        RaidCue Tick() => _signals.Update(_state, 120f, 30f);

        [Test]
        public void Zone_OverlappingPoints_InterruptAndReenter()
        {
            _state.ExtractionPoints.Add(ExtractionPointState.Create(_state.AllocateEId(), Vector3.zero, 2f, "A"));
            _state.ExtractionPoints.Add(ExtractionPointState.Create(_state.AllocateEId(), Vector3.right * 3f, 2f, "B"));
            var context = TestContextFactory.Create(deltaTime: .1f);
            RaidCue Move(float x)
            {
                _state.PlayerEntity.Position = Vector3.right * x;
                ExtractionSystem.Tick(_state, context);
                return Tick();
            }
            Assert.AreEqual(RaidCue.Enter, Move(0f));
            Assert.AreEqual(RaidCue.None, Move(1.5f));
            Assert.AreEqual(RaidCue.None, Move(3f));
            Assert.AreEqual(RaidCue.Interrupted, Move(6f));
            Assert.AreEqual(RaidCue.None, Move(7f));
            Assert.AreEqual(RaidCue.Enter, Move(3f));
        }

        [TestCase(0f)]
        [TestCase(120f)]
        [TestCase(15f)]
        public void InitialClockBand_IsSilent(float duration)
        {
            _state.RaidDurationSeconds = duration;
            Assert.AreEqual(RaidCue.None, Tick());
            _state.ElapsedTime = 1f;
            Assert.AreEqual(RaidCue.None, Tick());
        }

        [Test]
        public void Clock_UsesHudBoundariesOnce_EvenAfterPauseOrRewind()
        {
            Tick();
            _state.ElapsedTime = 60f;
            Assert.AreEqual(RaidCue.Warning, Tick());
            _state.PlayerEntity.IsPaused = true;
            Assert.AreEqual(RaidCue.None, Tick());
            Assert.IsTrue(_signals.Paused);
            _state.PlayerEntity.IsPaused = false;
            Assert.AreEqual(RaidCue.None, Tick());
            _state.ElapsedTime = 150f;
            Assert.AreEqual(RaidCue.Critical, Tick());
            _state.ElapsedTime = 0f;
            Tick();
            _state.ElapsedTime = 151f;
            Assert.AreEqual(RaidCue.None, Tick());
        }

        [Test]
        public void SkipBothBands_OnlyCritical_NewRaidCanWarnAgain()
        {
            Tick();
            _state.ElapsedTime = 151f;
            Assert.AreEqual(RaidCue.Critical, Tick());
            Assert.AreEqual(RaidCue.None, Tick());
            _state = NewRaid();
            Tick();
            _state.ElapsedTime = 60f;
            Assert.AreEqual(RaidCue.Warning, Tick());
        }

        [Test]
        public void ZoneChanges_TakePriorityOverClockWithoutDelayedReplay()
        {
            Tick();
            _state.ElapsedTime = 60f;
            _state.PlayerEntity.ActiveExtractionPointId = _state.AllocateEId();
            _state.PlayerEntity.ExtractionProgress01 = .1f;
            Assert.AreEqual(RaidCue.Enter, Tick());
            Assert.AreEqual(RaidCue.None, Tick());
            _state.ElapsedTime = 150f;
            _state.PlayerEntity.ActiveExtractionPointId = EId.None;
            _state.PlayerEntity.ExtractionProgress01 = 0f;
            Assert.AreEqual(RaidCue.Interrupted, Tick());
            Assert.AreEqual(RaidCue.None, Tick());
        }

        [Test]
        public void ExtractionAtDeadline_WaitsForConfirmation_SurvivesSessionTeardownOnce()
        {
            var context = TestContextFactory.Create(deltaTime: ExtractionConstants.ExtractDurationSeconds);
            _state.ExtractionPoints.Add(ExtractionPointState.Create(_state.AllocateEId(), Vector3.zero, 2f, "A"));
            Tick();
            _state.ElapsedTime = _state.RaidDurationSeconds;
            ExtractionSystem.Tick(_state, context);
            Assert.AreEqual(1f, _state.PlayerEntity.ExtractionProgress01);
            Assert.IsFalse(RaidTimerSystem.Tick(_state, context));
            Assert.AreEqual(RaidCue.None, Tick());
            _signals.QueueResult(RaidOutcome.Extracted, false);
            _state = null;
            Assert.AreEqual(RaidCue.Extracted, Tick());
            Assert.AreEqual(RaidCue.None, Tick());
        }

        [TestCase(true, RaidCue.Timeout)]
        [TestCase(false, RaidCue.Killed)]
        public void DeathAtDeadline_OnlyConfirmedCauseSounds(bool timeout, RaidCue expected)
        {
            var context = TestContextFactory.Create();
            _state.PlayerEntity.ActiveExtractionPointId = _state.AllocateEId();
            _state.PlayerEntity.ExtractionProgress01 = .7f;
            Assert.AreEqual(RaidCue.Enter, Tick());
            _state.ElapsedTime = timeout ? 180f : 179.99f;
            bool expired = RaidTimerSystem.Tick(_state, context);
            if (!timeout) DamageSystem.KillEntity(_state, _state.PlayerEntity.Id, context);
            _state.ElapsedTime += .02f;
            _state.IsRunning = false;
            _signals.QueueResult(RaidOutcome.KIA, expired);
            Assert.AreEqual(expected, Tick());
            Assert.AreEqual(RaidCue.None, Tick());
        }

        [Test]
        public void LeavingWithoutConfirmation_DoesNotInventAnOutcome()
        {
            _state.PlayerEntity.ActiveExtractionPointId = _state.AllocateEId();
            _state.PlayerEntity.ExtractionProgress01 = .8f;
            Tick();
            _state = null;
            Assert.AreEqual(RaidCue.None, Tick());
        }
    }
}
