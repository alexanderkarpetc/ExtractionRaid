using Adapters;
using Constants;
using NUnit.Framework;
using State;
using Systems;
using Tests.EditMode.Fakes;
using UnityEngine;
using View.Audio;

namespace Tests.EditMode
{
    [TestFixture]
    public class MedicineInventoryUseTests
    {
        RaidState _state;
        InventoryState _inventory;
        FakeRaidEvents _events;
        EId _playerId;

        [SetUp]
        public void SetUp()
        {
            _state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            _playerId = _state.AllocateEId();
            _state.PlayerEntity = PlayerEntityState.Create(_playerId, Vector3.zero);
            _state.HealthMap[_playerId] = HealthState.Create(100f);
            _state.HealthMap[_playerId].CurrentHp = 50f;
            _inventory = new InventoryState();
            _events = new FakeRaidEvents();
        }

        [Test]
        public void AdvancedMedkit_IsQuickSlotAssignableResourceMedkit()
        {
            var item = ItemState.Create(_state.AllocateEId(), "Advanced_Medkit");

            Assert.IsTrue(QuickSlotRules.IsAssignable(item.DefinitionId));
            Assert.IsTrue(QuickSlotRules.IsMedkit(item.DefinitionId));
            Assert.Greater(item.CurrentResource, 0);
        }

        [TestCase("Medkit")]
        [TestCase("Advanced_Medkit")]
        public void Medkit_TryStartFromInventory_UsesBackpackSlot(string definitionId)
        {
            _inventory.Backpack[4] = ItemState.Create(_state.AllocateEId(), definitionId);

            bool started = MedkitSystem.TryStartFromInventory(_state, _inventory, 4, _events);

            Assert.IsTrue(started);
            Assert.IsTrue(_state.PlayerEntity.IsUsingMedkit);
            Assert.AreEqual(4, _state.PlayerEntity.ActiveMedkitSlot);
            Assert.AreEqual(PlayerEntityState.InventoryUseQuickSlot,
                _state.PlayerEntity.ActiveQuickSlot);
            Assert.IsTrue(_events.MedkitUseStartedCalled);
        }

        [Test]
        public void Medkit_TryStartFromInventory_RejectsFullHealth()
        {
            _inventory.Backpack[0] = ItemState.Create(_state.AllocateEId(), "Medkit");
            _state.HealthMap[_playerId].CurrentHp = 100f;

            bool started = MedkitSystem.TryStartFromInventory(_state, _inventory, 0, _events);

            Assert.IsFalse(started);
            Assert.IsFalse(_state.PlayerEntity.IsUsingMedkit);
        }

        [Test]
        public void Medkit_HealingTick_BumpsInventoryVersion()
        {
            var medkit = ItemState.Create(_state.AllocateEId(), "Medkit");
            _inventory.Backpack[0] = medkit;
            MedkitSystem.TryStartFromInventory(_state, _inventory, 0, _events);
            int charge = medkit.CurrentResource;
            int before = _inventory.Version;
            var context = TestContextFactory.Create(events: _events, deltaTime: 0.2f);
            MedkitSystem.Tick(_state, _inventory, context);
            Assert.IsFalse(_state.PlayerEntity.MedkitHealingActive);
            _state.ElapsedTime = MedConstants.UseDelay;
            MedkitSystem.Tick(_state, _inventory, context);
            Assert.IsTrue(_state.PlayerEntity.MedkitHealingActive);
            MedkitSystem.Tick(_state, _inventory, context);
            Assert.Less(medkit.CurrentResource, charge);
            Assert.Greater(_inventory.Version, before);
            Assert.AreEqual(0, _events.MedkitCompletions);
        }

        [TestCase(99, 5)]
        [TestCase(50, 1)]
        [TestCase(99, 1)]
        public void Medkit_FullHealthOrLastCharge_CompletesOnce(int hp, int charge)
        {
            _state.HealthMap[_playerId].CurrentHp = hp;
            var item = _inventory.Backpack[0] = ItemState.Create(_state.AllocateEId(), "Medkit");
            item.Resource = charge;
            Assert.IsTrue(MedkitSystem.TryStartFromInventory(_state, _inventory, 0, _events));
            var context = TestContextFactory.Create(events: _events, deltaTime: .2f);
            _state.ElapsedTime = MedConstants.UseDelay;
            for (int i = 0; i < 3; i++) MedkitSystem.Tick(_state, _inventory, context);
            Assert.AreEqual(hp + 1, _state.HealthMap[_playerId].CurrentHp);
            Assert.AreEqual(1, _events.MedkitCompletions);
            Assert.IsTrue(_events.MedkitUseStoppedCalled);
            Assert.AreEqual(charge == 1, _inventory.Backpack[0] == null);
        }

        [TestCase("Medkit", "release")]
        [TestCase("Medkit", "death")]
        [TestCase("Medkit", "lost")]
        [TestCase("Bandage", "release")]
        [TestCase("Bandage", "death")]
        [TestCase("Bandage", "lost")]
        [TestCase("Bandage", "roll")]
        public void QuickSlot_Interrupted_NoCompletion(string item, string reason)
        {
            var player = _state.PlayerEntity;
            _inventory.Backpack[1] = ItemState.Create(_state.AllocateEId(), item);
            _inventory.QuickSlotBindings[0] = 1;
            player.ActiveQuickSlot = 0;
            player.QuickSlotHeld = true;
            var context = TestContextFactory.Create(events: _events, deltaTime: .2f);
            void Tick()
            {
                if (item == "Medkit") MedkitSystem.Tick(_state, _inventory, context);
                else BandageSystem.Tick(_state, _inventory, context);
            }
            Tick();
            Assert.IsTrue(player.AreHandsBusy);
            _state.ElapsedTime = MedConstants.UseDelay;
            Tick();
            if (reason == "release") player.QuickSlotHeld = false;
            if (reason == "death") _state.HealthMap[_playerId].IsAlive = false;
            if (reason == "lost") _inventory.Backpack[1] = null;
            if (reason == "roll") player.IsRolling = true;
            _state.ElapsedTime = StatusEffectConstants.BandageUseTime;
            Tick();
            Assert.IsFalse(player.AreHandsBusy);
            Assert.AreEqual(0, _events.BandagesApplied + _events.MedkitCompletions);
            Assert.AreEqual(50f, _state.HealthMap[_playerId].CurrentHp);
        }

        [Test]
        public void QuickSlot_PartialMedkit_PauseThenRelease_NoClosingCue()
        {
            var player = _state.PlayerEntity;
            _inventory.Backpack[1] = ItemState.Create(_state.AllocateEId(), "Advanced_Medkit");
            _inventory.QuickSlotBindings[0] = 1;
            player.ActiveQuickSlot = 0;
            player.QuickSlotHeld = true;
            var context = TestContextFactory.Create(events: _events, deltaTime: .2f);
            MedkitSystem.Tick(_state, _inventory, context);
            _state.ElapsedTime = MedConstants.UseDelay;
            MedkitSystem.Tick(_state, _inventory, context);
            MedkitSystem.Tick(_state, _inventory, context);
            float hp = _state.HealthMap[_playerId].CurrentHp;
            Assert.Greater(hp, 50f);
            var audio = new MedicinePlayback();
            audio.Update(player, false, MedicineCue.None);
            player.IsPaused = true;
            audio.Update(player, true, MedicineCue.None);
            Assert.IsTrue(audio.Paused);
            player.IsPaused = false;
            audio.Update(player, false, MedicineCue.None);
            Assert.AreEqual(MedicineCue.Work, audio.Cue);
            player.QuickSlotHeld = false;
            MedkitSystem.Tick(_state, _inventory, context);
            audio.Update(player, true, MedicineCue.None);
            Assert.AreEqual(MedicineCue.None, audio.Cue);
            Assert.AreEqual(hp, _state.HealthMap[_playerId].CurrentHp);
            Assert.AreEqual(0, _events.MedkitCompletions);
        }

        [TestCase("Medkit", RaidEventType.MedkitCompleted)]
        [TestCase("Bandage", RaidEventType.BandageApplied)]
        public void QuickSlot_Success_QueuesOneResult(string item, RaidEventType expected)
        {
            var buffer = new RaidEventBuffer();
            var context = TestContextFactory.Create(events: buffer, deltaTime: .2f);
            _inventory.Backpack[1] = ItemState.Create(_state.AllocateEId(), item);
            _inventory.QuickSlotBindings[0] = 1;
            _state.PlayerEntity.ActiveQuickSlot = 0;
            _state.PlayerEntity.QuickSlotHeld = true;
            _state.HealthMap[_playerId].CurrentHp = 99f;
            for (int tick = 0; tick < 4; tick++)
            {
                MedkitSystem.Tick(_state, _inventory, context);
                BandageSystem.Tick(_state, _inventory, context);
                _state.ElapsedTime += StatusEffectConstants.BandageUseTime;
            }
            int results = 0;
            foreach (var e in buffer.All)
                if (e.Type == expected) results++;
            Assert.AreEqual(1, results);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void Bandage_HealOrDowngrade_CompletesOnce(int bleed)
        {
            for (int i = 0; i < bleed; i++)
                StatusEffectSystem.ApplyEffect(_state, _playerId, StatusEffectType.Bleeding);
            if (bleed > 0) _state.HealthMap[_playerId].CurrentHp = 100f;
            _inventory.Backpack[1] = ItemState.Create(_state.AllocateEId(), "Bandage", 2);
            Assert.IsTrue(BandageSystem.TryStartFromInventory(_state, _inventory, 1, _events));
            var context = TestContextFactory.Create(events: _events);
            _state.ElapsedTime = StatusEffectConstants.BandageUseTime;
            BandageSystem.Tick(_state, _inventory, context);
            BandageSystem.Tick(_state, _inventory, context);
            Assert.AreEqual(1, _events.BandagesApplied);
            Assert.AreEqual(1, _inventory.Backpack[1].StackCount);
            Assert.AreEqual(bleed == 2 ? 1 : 0, StatusEffectSystem.GetBleedLevel(_state, _playerId));
            Assert.Greater(_state.HealthMap[_playerId].CurrentHp, 50f);
        }

        [Test]
        public void Bandage_TryStartFromInventory_UsesBackpackSlot()
        {
            _inventory.Backpack[2] = ItemState.Create(_state.AllocateEId(), "Bandage", 2);

            bool started = BandageSystem.TryStartFromInventory(_state, _inventory, 2, _events);

            Assert.IsTrue(started);
            Assert.IsTrue(_state.PlayerEntity.IsUsingBandage);
            Assert.AreEqual(2, _state.PlayerEntity.ActiveBandageSlot);
            Assert.AreEqual(PlayerEntityState.InventoryUseQuickSlot,
                _state.PlayerEntity.ActiveQuickSlot);
        }
    }

    [TestFixture]
    public class MedicinePlaybackTests
    {
        [Test]
        public void Medkit_OneOpeningUntilActive_CancelIsSilent()
        {
            var player = new PlayerEntityState { IsUsingMedkit = true };
            var audio = new MedicinePlayback();
            audio.Update(player, false, MedicineCue.None);
            Assert.AreEqual(MedicineCue.Open, audio.Cue);
            audio.Update(player, false, MedicineCue.None);
            Assert.AreEqual(MedicineCue.Open, audio.Cue);
            player.MedkitHealingActive = true;
            audio.Update(player, false, MedicineCue.None);
            Assert.AreEqual(MedicineCue.Work, audio.Cue);
            player.IsUsingMedkit = false;
            audio.Update(player, true, MedicineCue.None);
            Assert.AreEqual(MedicineCue.None, audio.Cue);
        }

        [Test]
        public void Bandage_PauseDefersWrap_CompletionPlaysOnce()
        {
            var player = new PlayerEntityState { IsUsingBandage = true };
            var audio = new MedicinePlayback();
            audio.Update(player, false, MedicineCue.None);
            player.IsPaused = true;
            audio.Update(player, false, MedicineCue.None);
            Assert.IsTrue(audio.Paused);
            player.IsPaused = false;
            audio.Update(player, false, MedicineCue.None);
            Assert.AreEqual(MedicineCue.Tear, audio.Cue);
            audio.Update(player, false, MedicineCue.None);
            Assert.AreEqual(MedicineCue.Wrap, audio.Cue);
            player.IsUsingBandage = false;
            audio.Update(player, true, MedicineCue.Tie);
            audio.Update(player, true, MedicineCue.None);
            Assert.AreEqual(MedicineCue.Tie, audio.Cue);
            audio.Update(player, false, MedicineCue.None);
            Assert.AreEqual(MedicineCue.None, audio.Cue);
        }

        [Test]
        public void SessionEnd_DiscardsPendingCompletion()
        {
            var audio = new MedicinePlayback();
            audio.Update(new PlayerEntityState(), false, MedicineCue.Close);
            Assert.AreEqual(MedicineCue.Close, audio.Cue);
            audio.Update(null, true, MedicineCue.Close);
            Assert.AreEqual(MedicineCue.None, audio.Cue);
        }
    }
}
