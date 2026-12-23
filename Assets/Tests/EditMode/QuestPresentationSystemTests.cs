using System.Collections.Generic;
using Adapters;
using NUnit.Framework;
using Quests;
using Session;
using State;
using Systems;
using UnityEngine;

namespace Tests.EditMode
{
    public class QuestRewardCapacityTests
    {
        [Test]
        public void RepeatedRewards_SharePartialStackAndOverflow()
        {
            var inventory = new InventoryState();
            for (int i = 0; i < inventory.Backpack.Length; i++)
                inventory.Backpack[i] = ItemState.Create(new EId(i + 1), "Bandage", 3);
            inventory.Backpack[0].StackCount = 2;
            var rewards = new List<QuestReward>
            {
                new QuestReward { ItemId = "Bandage", Count = 1 },
                new QuestReward { ItemId = "Bandage", Count = 1 }
            };
            Assert.IsFalse(QuestSystem.CanFitRewards(rewards, inventory, out int needed, out int free));
            Assert.AreEqual(1, needed);
            Assert.AreEqual(0, free);
            Assert.AreEqual(2, inventory.Backpack[0].StackCount);
            inventory.Backpack[1] = null;
            Assert.IsTrue(QuestSystem.CanFitRewards(rewards, inventory));
            inventory.Backpack[0].StackCount = 3;
            Assert.IsTrue(QuestSystem.CanFitRewards(rewards, inventory));
        }

        [Test]
        public void UnknownReward_BlocksEntireGrant()
        {
            var rewards = new List<QuestReward>
            {
                new QuestReward { ItemId = "Cloth", Count = 2 },
                new QuestReward { ItemId = "missing-definition", Count = 1 }
            };
            Assert.IsFalse(QuestSystem.CanFitRewards(rewards, new InventoryState()));
        }
    }

    [TestFixture]
    public class QuestPresentationSystemTests
    {
        readonly List<QuestDefinition> _quests = new();
        QuestDatabase _database;
        Player _player;

        [SetUp]
        public void SetUp()
        {
            _database = ScriptableObject.CreateInstance<QuestDatabase>();
            _player = new Player();
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _quests.Count; i++)
                Object.DestroyImmediate(_quests[i]);
            Object.DestroyImmediate(_database);
        }

        [Test]
        public void QuestEvents_OnlyAcceptAndFullGrantEmit()
        {
            var events = new RaidEventBuffer();
            var state = RaidState.Create(EditModeTestsUtils.NewAllocator());
            var quest = AddQuest("feedback", false);
            quest.Tasks.Add(new FindItemTask { ItemId = "Cloth", RequiredCount = 1 });
            quest.Rewards.Add(new QuestReward { ItemId = "Bandage", Count = 2 });
            quest.Rewards.Add(new QuestReward { ItemId = "Adhesive", Count = 1 });
            var progress = _player.QuestProgress;
            var inv = _player.Inventory;
            bool Claim() => QuestSystem.TryCompleteAndGrantRewards(progress, quest, state, inv, events);

            Assert.IsTrue(QuestSystem.TryAccept(progress, quest, _player, events));
            Assert.IsFalse(QuestSystem.TryAccept(progress, quest, _player, events));
            Assert.IsFalse(Claim());
            progress.IncrementTask(quest.Id, 0);
            for (int i = 1; i < inv.Backpack.Length; i++)
                inv.Backpack[i] = ItemState.Create(state.AllocateEId(), "Cloth");
            Assert.IsFalse(Claim());
            Assert.IsNull(inv.Backpack[0]);
            Assert.AreEqual(QuestStatus.Active, progress.GetStatus(quest.Id));
            Assert.AreEqual(1, events.All.Count);
            Assert.AreEqual(RaidEventType.QuestAccepted, events.All[0].Type);
            inv.Backpack[1] = null;
            Assert.IsTrue(Claim());
            Assert.IsFalse(Claim());
            Assert.AreEqual(QuestStatus.Completed, progress.GetStatus(quest.Id));
            Assert.AreEqual(2, CraftingSystem.CountIngredient(inv, "Bandage"));
            Assert.AreEqual(1, CraftingSystem.CountIngredient(inv, "Adhesive"));
            Assert.AreEqual(2, events.All.Count);
            Assert.AreEqual(RaidEventType.QuestClaimed, events.All[1].Type);
        }

        [Test]
        public void NpcAttention_RequiresFullHandoverAmount()
        {
            AddHandoverQuest("key", required: 2);
            _player.Inventory.Backpack[0] = ItemState.Create(new EId(1), "TestKey", 1);

            Assert.AreEqual(QuestSystem.NpcQuestAttention.None, ResolveAttention());

            _player.Stash.Add(ItemState.Create(new EId(2), "TestKey", 1));

            Assert.AreEqual(QuestSystem.NpcQuestAttention.Ready, ResolveAttention());
        }

        [Test]
        public void NpcAttention_IsReadyWhenAllTasksAreComplete()
        {
            var quest = AddHandoverQuest("complete", required: 1);
            _player.QuestProgress.GetProgress(quest.Id).Tasks[0].CurrentCount = 1;

            Assert.AreEqual(QuestSystem.NpcQuestAttention.Ready, ResolveAttention());
        }

        [Test]
        public void NpcAttention_AvailableQuestKeepsOfferPriority()
        {
            AddHandoverQuest("active", required: 1);
            AddQuest("offer", start: false);

            Assert.AreEqual(QuestSystem.NpcQuestAttention.Available, ResolveAttention());
        }

        [Test]
        public void UpgradeRequirements_CombineBackpackAndStashCounts()
        {
            _player.Inventory.Backpack[0] =
                ItemState.Create(new EId(1), "Mechanical_Parts", 2);
            _player.Stash.Add(ItemState.Create(new EId(2), "Mechanical_Parts", 3));
            _player.Stash.Add(ItemState.Create(new EId(3), "Gunpowder", 8));

            var requirements = BuildingSystem.GetNextUpgradeRequirements(
                _player, BuildingKind.WeaponBuilder);

            Assert.AreEqual(3, requirements.Count);
            Assert.AreEqual("Mechanical_Parts", requirements[0].ItemId);
            Assert.AreEqual(5, requirements[0].Available);
            Assert.AreEqual(10, requirements[0].Required);
            Assert.IsFalse(requirements[0].IsMet);
            Assert.IsTrue(requirements[1].IsMet);
        }

        QuestDefinition AddHandoverQuest(string id, int required)
        {
            var quest = AddQuest(id, start: false);
            quest.Tasks.Add(new FindItemTask
            {
                ItemId = "TestKey",
                RequiredCount = required,
            });
            _player.QuestProgress.StartQuest(quest.Id, quest.Tasks.Count);
            RebuildDatabase();
            return quest;
        }

        QuestDefinition AddQuest(string id, bool start)
        {
            var quest = ScriptableObject.CreateInstance<QuestDefinition>();
            quest.Id = id;
            quest.NpcId = "AL";
            _quests.Add(quest);
            if (start)
                _player.QuestProgress.StartQuest(quest.Id, quest.Tasks.Count);
            RebuildDatabase();
            return quest;
        }

        void RebuildDatabase()
        {
            var entries = new List<QuestDatabaseEntry>(_quests.Count);
            for (int i = 0; i < _quests.Count; i++)
                entries.Add(new QuestDatabaseEntry { Quest = _quests[i] });
            _database.SetEntries(entries);
        }

        QuestSystem.NpcQuestAttention ResolveAttention() =>
            QuestSystem.GetNpcQuestAttention(
                _player.QuestProgress, _database, 1, "AL",
                _player.Inventory, _player.Stash);
    }
}
