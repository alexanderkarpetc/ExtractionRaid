using System.Collections.Generic;
using Adapters;
using Quests;
using State;
using UnityEngine;

namespace Systems
{
    public static class QuestSystem
    {
        public enum NpcQuestAttention
        {
            None,
            Available,
            Ready,
        }

        /// <summary>
        /// A quest task that just crossed from incomplete to fully satisfied. Raised by the
        /// On* progress hooks the moment a task hits its <see cref="QuestTask.RequiredCount"/>.
        /// View code subscribes to surface a notification banner. <see cref="QuestReady"/> is
        /// true when this completion also makes every task in the quest done (ready to claim).
        /// </summary>
        public readonly struct QuestTaskCompletion
        {
            public readonly string QuestId;
            public readonly string QuestDisplayName;
            public readonly int TaskIndex;
            public readonly string TaskDescription;
            public readonly bool QuestReady;

            public QuestTaskCompletion(string questId, string questDisplayName,
                int taskIndex, string taskDescription, bool questReady)
            {
                QuestId = questId;
                QuestDisplayName = questDisplayName;
                TaskIndex = taskIndex;
                TaskDescription = taskDescription;
                QuestReady = questReady;
            }
        }

        public static event System.Action<QuestTaskCompletion> TaskCompleted;

        static void NotifyTaskCompleted(QuestDefinition quest, int taskIndex, QuestProgress qp)
        {
            if (TaskCompleted == null || quest?.Tasks == null) return;
            if (taskIndex < 0 || taskIndex >= quest.Tasks.Count) return;

            var task = quest.Tasks[taskIndex];
            TaskCompleted.Invoke(new QuestTaskCompletion(
                quest.Id, quest.DisplayName, taskIndex,
                task?.Description, AreAllTasksDone(quest, qp)));
        }

        /// <summary>
        /// True once the player has accepted at least one quest. Gates the deploy /
        /// exit-to-raid onboarding (interaction, wayfinding beacon/arrow, minimap marker):
        /// the very first quest a player takes unlocks leaving the bunker. QuestProgress
        /// only ever holds accepted quests, so a non-empty set means "has taken a quest".
        /// </summary>
        public static bool HasAcceptedAnyQuest(QuestProgressState progress) =>
            progress != null && progress.All.Count > 0;

        /// <summary>
        /// Returns quests that the given NPC can offer (requirements met, not yet started).
        /// </summary>
        public static List<QuestDefinition> GetAvailableQuests(
            QuestProgressState progress, QuestDatabase db, int playerLevel, string npcId)
        {
            if (db == null) return new List<QuestDefinition>();

            var completed = BuildCompletedSet(progress);
            var result = new List<QuestDefinition>();

            foreach (var entry in db.Entries)
            {
                if (entry.Quest == null || string.IsNullOrEmpty(entry.Quest.Id)) continue;
                if (entry.Quest.NpcId != npcId) continue;
                if (progress.GetStatus(entry.Quest.Id) != QuestStatus.NotStarted) continue;
                if (!db.AreRequirementsMet(entry.Quest.Id, completed, playerLevel)) continue;

                result.Add(entry.Quest);
            }

            return result;
        }

        /// <summary>
        /// Returns active quests owned by this NPC.
        /// </summary>
        public static List<QuestDefinition> GetActiveQuestsForNpc(
            QuestProgressState progress, QuestDatabase db, string npcId)
        {
            if (db == null) return new List<QuestDefinition>();

            var result = new List<QuestDefinition>();

            foreach (var entry in db.Entries)
            {
                if (entry.Quest == null || string.IsNullOrEmpty(entry.Quest.Id)) continue;
                if (entry.Quest.NpcId != npcId) continue;
                if (progress.GetStatus(entry.Quest.Id) != QuestStatus.Active) continue;

                result.Add(entry.Quest);
            }

            return result;
        }

        /// <summary>
        /// Resolves the quest marker state for an NPC. A handover counts as ready only
        /// when the player owns the full remaining amount, matching the dialogue action.
        /// </summary>
        public static NpcQuestAttention GetNpcQuestAttention(
            QuestProgressState progress, QuestDatabase db, int playerLevel, string npcId,
            InventoryState inventory, List<ItemState> stash = null)
        {
            if (progress == null || db == null || string.IsNullOrEmpty(npcId))
                return NpcQuestAttention.None;

            if (GetAvailableQuests(progress, db, playerLevel, npcId).Count > 0)
                return NpcQuestAttention.Available;

            var active = GetActiveQuestsForNpc(progress, db, npcId);
            for (int i = 0; i < active.Count; i++)
            {
                var questProgress = progress.GetProgress(active[i].Id);
                if (questProgress != null && AreAllTasksDone(active[i], questProgress))
                    return NpcQuestAttention.Ready;
            }

            if (inventory == null) return NpcQuestAttention.None;
            var handovers = GetHandoverOpportunities(progress, db, inventory, npcId, stash);
            for (int i = 0; i < handovers.Count; i++)
                if (handovers[i].RequiredRemaining > 0 &&
                    handovers[i].Available >= handovers[i].RequiredRemaining)
                    return NpcQuestAttention.Ready;

            return NpcQuestAttention.None;
        }

        public static List<QuestDefinition> GetAllActiveQuests(
            QuestProgressState progress, QuestDatabase db)
        {
            if (db == null) return new List<QuestDefinition>();

            var result = new List<QuestDefinition>();
            foreach (var entry in db.Entries)
            {
                if (entry.Quest == null || string.IsNullOrEmpty(entry.Quest.Id)) continue;
                if (progress.GetStatus(entry.Quest.Id) != QuestStatus.Active) continue;
                result.Add(entry.Quest);
            }
            return result;
        }

        public static List<QuestDefinition> GetAllCompletedQuests(
            QuestProgressState progress, QuestDatabase db)
        {
            if (db == null) return new List<QuestDefinition>();

            var result = new List<QuestDefinition>();
            foreach (var entry in db.Entries)
            {
                if (entry.Quest == null || string.IsNullOrEmpty(entry.Quest.Id)) continue;
                if (progress.GetStatus(entry.Quest.Id) != QuestStatus.Completed) continue;
                result.Add(entry.Quest);
            }
            return result;
        }

        public static List<QuestDefinition> GetCompletedQuestsForNpc(
            QuestProgressState progress, QuestDatabase db, string npcId)
        {
            if (db == null) return new List<QuestDefinition>();

            var result = new List<QuestDefinition>();
            foreach (var entry in db.Entries)
            {
                if (entry.Quest == null || string.IsNullOrEmpty(entry.Quest.Id)) continue;
                if (entry.Quest.NpcId != npcId) continue;
                if (progress.GetStatus(entry.Quest.Id) != QuestStatus.Completed) continue;
                result.Add(entry.Quest);
            }
            return result;
        }

        /// <summary>
        /// Credits kill progress on every active quest whose <see cref="KillEnemyTask"/>
        /// matches the given bot type. Caller is responsible for verifying the player
        /// was the killer. Returns true if any task progressed.
        /// </summary>
        public static bool OnEnemyKilled(
            QuestProgressState progress, QuestDatabase db, string killedBotTypeId,
            bool wasHeadshot = false)
        {
            if (progress == null || db == null || string.IsNullOrEmpty(killedBotTypeId))
                return false;

            bool any = false;

            foreach (var kvp in progress.All)
            {
                var qp = kvp.Value;
                if (qp.Status != QuestStatus.Active) continue;
                if (!db.TryGet(qp.QuestId, out var entry) || entry.Quest?.Tasks == null) continue;

                var tasks = entry.Quest.Tasks;
                for (int i = 0; i < tasks.Count && i < qp.Tasks.Count; i++)
                {
                    if (tasks[i] is not KillEnemyTask kill) continue;
                    if (!kill.EnemyType.Matches(killedBotTypeId)) continue;
                    if (kill.HeadshotsOnly && !wasHeadshot) continue;

                    var tp = qp.Tasks[i];
                    if (tp.CurrentCount >= kill.RequiredCount) continue;

                    tp.CurrentCount++;
                    any = true;
                    if (tp.CurrentCount >= kill.RequiredCount) NotifyTaskCompleted(entry.Quest, i, qp);
                }
            }

            return any;
        }

        /// <summary>
        /// Credits sale value to every active <see cref="SellItemsTask"/>. Called by the
        /// vendor/sell flow once a transaction commits — pass the total currency the
        /// player just earned (sum of per-item prices for the batch). v1 has no item
        /// filter, so every sale ticks every active SellItemsTask. Returns true if any
        /// task progressed; values above the remaining-required cap are capped so a
        /// single huge sale doesn't over-fill the bar.
        /// </summary>
        public static bool OnItemSold(
            QuestProgressState progress, QuestDatabase db, int currencyEarned)
        {
            if (progress == null || db == null || currencyEarned <= 0) return false;

            bool any = false;

            foreach (var kvp in progress.All)
            {
                var qp = kvp.Value;
                if (qp.Status != QuestStatus.Active) continue;
                if (!db.TryGet(qp.QuestId, out var entry) || entry.Quest?.Tasks == null) continue;

                var tasks = entry.Quest.Tasks;
                for (int i = 0; i < tasks.Count && i < qp.Tasks.Count; i++)
                {
                    if (tasks[i] is not SellItemsTask sell) continue;

                    var tp = qp.Tasks[i];
                    int remaining = sell.RequiredCount - tp.CurrentCount;
                    if (remaining <= 0) continue;

                    int credit = currencyEarned < remaining ? currencyEarned : remaining;
                    tp.CurrentCount += credit;
                    any = true;
                    if (tp.CurrentCount >= sell.RequiredCount) NotifyTaskCompleted(entry.Quest, i, qp);
                }
            }

            return any;
        }

        /// <summary>
        /// Snaps every active <see cref="UpgradeBuildingTask"/> for the given building
        /// kind to the new level. Called from <see cref="BuildingSystem.TryUpgrade"/>
        /// right after the level increments. Cap is the task's RequiredCount so the
        /// progress bar can't overshoot a 1/3 task into 3/3 from a single +1 bump.
        /// </summary>
        public static bool OnBuildingUpgraded(
            QuestProgressState progress, QuestDatabase db,
            State.BuildingKind kind, int newLevel)
        {
            if (progress == null || db == null) return false;
            bool any = false;
            foreach (var kvp in progress.All)
            {
                var qp = kvp.Value;
                if (qp.Status != QuestStatus.Active) continue;
                if (!db.TryGet(qp.QuestId, out var entry) || entry.Quest?.Tasks == null) continue;

                var tasks = entry.Quest.Tasks;
                for (int i = 0; i < tasks.Count && i < qp.Tasks.Count; i++)
                {
                    if (tasks[i] is not UpgradeBuildingTask up) continue;
                    if (up.Kind != kind) continue;

                    var tp = qp.Tasks[i];
                    int capped = newLevel < up.RequiredCount ? newLevel : up.RequiredCount;
                    if (capped <= tp.CurrentCount) continue;
                    tp.CurrentCount = capped;
                    any = true;
                    if (tp.CurrentCount >= up.RequiredCount) NotifyTaskCompleted(entry.Quest, i, qp);
                }
            }
            return any;
        }

        /// <summary>
        /// Credits a Weapon Builder commit to every active <see cref="BuildWeaponTask"/>
        /// whose payload + delivery IDs match the build (empty string on either field on
        /// the task means "any"). Called from <see cref="View.UI.WeaponBuilder.WeaponBuilderPresenter.TryBuild"/>
        /// right after the new weapon lands in the inventory.
        /// </summary>
        public static bool OnWeaponBuilt(
            QuestProgressState progress, QuestDatabase db,
            string payloadId, string deliveryId)
        {
            if (progress == null || db == null) return false;
            bool any = false;
            foreach (var kvp in progress.All)
            {
                var qp = kvp.Value;
                if (qp.Status != QuestStatus.Active) continue;
                if (!db.TryGet(qp.QuestId, out var entry) || entry.Quest?.Tasks == null) continue;

                var tasks = entry.Quest.Tasks;
                for (int i = 0; i < tasks.Count && i < qp.Tasks.Count; i++)
                {
                    if (tasks[i] is not BuildWeaponTask build) continue;
                    if (!string.IsNullOrEmpty(build.PayloadId) && build.PayloadId != payloadId) continue;
                    if (!string.IsNullOrEmpty(build.DeliveryId) && build.DeliveryId != deliveryId) continue;

                    var tp = qp.Tasks[i];
                    if (tp.CurrentCount >= build.RequiredCount) continue;
                    tp.CurrentCount++;
                    any = true;
                    if (tp.CurrentCount >= build.RequiredCount) NotifyTaskCompleted(entry.Quest, i, qp);
                }
            }
            return any;
        }

        /// <summary>
        /// Ticks every active <see cref="ExtractTask"/> whose level matches the one the
        /// player just extracted from. An empty <c>LevelId</c> on the task means "any
        /// level". Called from <c>App.EndRaid</c> only on the Extracted outcome.
        /// </summary>
        public static bool OnPlayerExtracted(
            QuestProgressState progress, QuestDatabase db, string levelId)
        {
            if (progress == null || db == null) return false;
            bool any = false;
            foreach (var kvp in progress.All)
            {
                var qp = kvp.Value;
                if (qp.Status != QuestStatus.Active) continue;
                if (!db.TryGet(qp.QuestId, out var entry) || entry.Quest?.Tasks == null) continue;

                var tasks = entry.Quest.Tasks;
                for (int i = 0; i < tasks.Count && i < qp.Tasks.Count; i++)
                {
                    if (tasks[i] is not ExtractTask ex) continue;
                    if (!string.IsNullOrEmpty(ex.LevelId) && ex.LevelId != levelId) continue;

                    var tp = qp.Tasks[i];
                    if (tp.CurrentCount >= ex.RequiredCount) continue;
                    tp.CurrentCount++;
                    any = true;
                    if (tp.CurrentCount >= ex.RequiredCount) NotifyTaskCompleted(entry.Quest, i, qp);
                }
            }
            return any;
        }

        /// <summary>
        /// Called from <see cref="ApplicationCore.App.EndRaid"/> at the end of every
        /// raid (extract or KIA). Resets <see cref="KillEnemyTask"/> progress on every
        /// active quest where the task has <c>InOneRaid = true</c> and the player
        /// hadn't yet reached the kill count — they must do it in a single raid.
        /// Tasks already at <see cref="QuestTask.RequiredCount"/> are preserved so the
        /// player can still claim the reward at the NPC after returning to hideout.
        /// Returns true if any task was reset.
        /// </summary>
        public static bool OnRaidEnded(QuestProgressState progress, QuestDatabase db)
        {
            if (progress == null || db == null) return false;

            bool any = false;

            foreach (var kvp in progress.All)
            {
                var qp = kvp.Value;
                if (qp.Status != QuestStatus.Active) continue;
                if (!db.TryGet(qp.QuestId, out var entry) || entry.Quest?.Tasks == null) continue;

                var tasks = entry.Quest.Tasks;
                for (int i = 0; i < tasks.Count && i < qp.Tasks.Count; i++)
                {
                    if (tasks[i] is not KillEnemyTask kill) continue;
                    if (!kill.InOneRaid) continue;

                    var tp = qp.Tasks[i];
                    if (tp.CurrentCount <= 0) continue;
                    if (tp.CurrentCount >= kill.RequiredCount) continue; // already satisfied — keep it

                    tp.CurrentCount = 0;
                    any = true;
                }
            }

            return any;
        }

        public static bool AreAllTasksDone(QuestDefinition quest, QuestProgress p)
        {
            if (quest.Tasks == null || quest.Tasks.Count == 0) return true;
            for (int i = 0; i < quest.Tasks.Count; i++)
            {
                var tp = i < p.Tasks.Count ? p.Tasks[i] : null;
                int current = tp?.CurrentCount ?? 0;
                if (current < quest.Tasks[i].RequiredCount) return false;
            }
            return true;
        }

        public static bool TryAccept(QuestProgressState progress, QuestDefinition quest,
            Session.Player player = null, IRaidEvents events = null)
        {
            if (progress == null || quest == null || string.IsNullOrEmpty(quest.Id)) return false;
            if (progress.GetStatus(quest.Id) != QuestStatus.NotStarted) return false;

            progress.StartQuest(quest.Id, quest.Tasks?.Count ?? 0);

            // Seed already-satisfied prerequisites. Currently relevant for
            // UpgradeBuildingTask — if the building is already at or past the
            // target level when the player accepts, the task should land as
            // done instead of waiting for a future upgrade that may never come.
            if (player != null && quest.Tasks != null)
            {
                var qp = progress.GetProgress(quest.Id);
                if (qp != null)
                {
                    for (int i = 0; i < quest.Tasks.Count && i < qp.Tasks.Count; i++)
                    {
                        if (quest.Tasks[i] is not UpgradeBuildingTask up) continue;
                        int current = player.GetBuildingLevel(up.Kind);
                        int capped = current < up.RequiredCount ? current : up.RequiredCount;
                        if (capped > qp.Tasks[i].CurrentCount)
                            qp.Tasks[i].CurrentCount = capped;
                    }
                }
            }
            events?.QuestAccepted();
            return true;
        }

        public static bool TryComplete(QuestProgressState progress, string questId)
        {
            var p = progress.GetProgress(questId);
            if (p == null || p.Status != QuestStatus.Active) return false;
            progress.CompleteQuest(questId);
            return true;
        }

        /// <summary>
        /// Maxes out all task progress so the quest becomes ready to claim at the NPC.
        /// Quest stays Active — the player must still visit the NPC to claim the reward.
        /// </summary>
        public static bool TryFulfillTasks(QuestProgressState progress, QuestDatabase db, string questId)
        {
            var p = progress.GetProgress(questId);
            if (p == null || p.Status != QuestStatus.Active) return false;

            if (!db.TryGet(questId, out var entry) || entry.Quest == null) return false;
            var tasks = entry.Quest.Tasks;
            if (tasks == null) return true;

            for (int i = 0; i < tasks.Count && i < p.Tasks.Count; i++)
                p.Tasks[i].CurrentCount = tasks[i].RequiredCount;

            return true;
        }

        /// <summary>
        /// Completes a quest and grants reward items to the inventory.
        /// Returns false if the quest can't be completed or there's no room for rewards.
        /// </summary>
        public static bool TryCompleteAndGrantRewards(
            QuestProgressState progress, QuestDefinition quest,
            RaidState raidState, InventoryState inventory, IRaidEvents events = null)
        {
            if (progress == null || quest == null || string.IsNullOrEmpty(quest.Id)) return false;
            var p = progress.GetProgress(quest.Id);
            if (p == null || p.Status != QuestStatus.Active || !AreAllTasksDone(quest, p)) return false;

            if (!CanFitRewards(quest.Rewards, inventory)) return false;

            GrantRewards(quest.Rewards, raidState, inventory);
            progress.CompleteQuest(quest.Id);
            events?.QuestClaimed();
            return true;
        }

        public static bool CanFitRewards(List<QuestReward> rewards, InventoryState inventory)
            => CanFitRewards(rewards, inventory, out _, out _);

        /// <summary>
        /// Same check, but reports how many backpack slots the reward needs against how
        /// many are free — so callers can tell the player exactly how much to drop.
        /// </summary>
        public static bool CanFitRewards(List<QuestReward> rewards, InventoryState inventory,
            out int slotsNeeded, out int freeSlots)
        {
            slotsNeeded = 0;
            freeSlots = 0;
            for (int i = 0; i < InventoryState.BackpackSize; i++)
                if (inventory.Backpack[i] == null) freeSlots++;

            if (rewards == null || rewards.Count == 0) return true;

            // Repeated reward lines share partial stacks and any newly opened slots.
            var totals = new Dictionary<string, int>();
            foreach (var reward in rewards)
            {
                if (reward.Count <= 0) continue;
                if (string.IsNullOrEmpty(reward.ItemId)) return false;
                totals.TryGetValue(reward.ItemId, out int count);
                totals[reward.ItemId] = count + reward.Count;
            }
            foreach (var pair in totals)
            {
                var def = ItemDefinition.Get(pair.Key);
                if (def == null) return false;
                int remaining = pair.Value;
                if (def.IsStackable)
                {
                    for (int i = 0; i < InventoryState.BackpackSize && remaining > 0; i++)
                    {
                        var slot = inventory.Backpack[i];
                        if (slot != null && slot.DefinitionId == pair.Key && InventorySystem.CanStack(slot))
                            remaining -= System.Math.Max(0, def.MaxStackSize - slot.StackCount);
                    }
                }

                if (remaining > 0)
                    slotsNeeded += def.IsStackable ? 1 + (remaining - 1) / def.MaxStackSize : remaining;
            }

            return freeSlots >= slotsNeeded;
        }

        static void GrantRewards(List<QuestReward> rewards, RaidState raidState, InventoryState inventory)
        {
            if (rewards == null) return;

            foreach (var reward in rewards)
            {
                if (reward.Count <= 0) continue;
                var def = ItemDefinition.Get(reward.ItemId);
                if (def == null) continue;

                int remaining = reward.Count;

                if (def.IsStackable)
                {
                    for (int i = 0; i < InventoryState.BackpackSize && remaining > 0; i++)
                    {
                        var slot = inventory.Backpack[i];
                        if (slot == null || slot.DefinitionId != reward.ItemId || !InventorySystem.CanStack(slot)) continue;
                        int canAdd = def.MaxStackSize - slot.StackCount;
                        if (canAdd <= 0) continue;
                        int add = remaining < canAdd ? remaining : canAdd;
                        slot.StackCount += add;
                        remaining -= add;
                    }
                }

                while (remaining > 0)
                {
                    int free = inventory.FindFreeBackpackSlot();
                    if (free < 0) break;
                    int count = def.IsStackable
                        ? (remaining < def.MaxStackSize ? remaining : def.MaxStackSize)
                        : 1;
                    inventory.Backpack[free] = ItemState.Create(raidState.AllocateEId(), reward.ItemId, count);
                    remaining -= count;
                }
            }
            inventory.Version++;
        }

        /// <summary>
        /// One pending hand-in for a FindAndTransfer / FindItem task on an active
        /// quest owned by the given NPC, where the player has at least one of the
        /// required item in their backpack. <see cref="DeliverableNow"/> is what would
        /// actually transfer this click — capped by both the remaining task count and
        /// what's in the inventory, so partial hand-ins work when the player is short.
        /// </summary>
        public struct HandoverOpportunity
        {
            public string QuestId;
            public int TaskIndex;
            public string ItemId;
            public int RequiredRemaining; // task RequiredCount - CurrentCount
            public int Available;          // total of ItemId in backpack
            public int DeliverableNow;     // min(RequiredRemaining, Available)
        }

        /// <summary>
        /// Scans every active quest belonging to <paramref name="npcId"/> for transfer-style
        /// tasks (FindAndTransfer / FindItem) that aren't fully complete and where the
        /// player has at least one matching item in their backpack. Used by the NPC dialogue
        /// to surface a "Hand over X" choice per task without the player having to open the
        /// quest journal.
        /// </summary>
        public static List<HandoverOpportunity> GetHandoverOpportunities(
            QuestProgressState progress, QuestDatabase db, InventoryState inventory, string npcId,
            List<ItemState> stash = null)
        {
            var result = new List<HandoverOpportunity>();
            if (progress == null || db == null || inventory == null || string.IsNullOrEmpty(npcId))
                return result;

            foreach (var entry in db.Entries)
            {
                var quest = entry.Quest;
                if (quest == null || string.IsNullOrEmpty(quest.Id)) continue;
                if (quest.NpcId != npcId) continue;

                var p = progress.GetProgress(quest.Id);
                if (p == null || p.Status != QuestStatus.Active) continue;
                if (quest.Tasks == null) continue;

                int i = 0;
                for (; i < quest.Tasks.Count && i < p.Tasks.Count; i++)
                {
                    string itemId = ExtractHandoverItemId(quest.Tasks[i]);
                    if (string.IsNullOrEmpty(itemId)) continue;

                    int remainingTask = quest.Tasks[i].RequiredCount - p.Tasks[i].CurrentCount;
                    if (remainingTask <= 0) continue;

                    int available = CountItemInBackpack(inventory, itemId)
                                  + CountItemInStash(stash, itemId);

                    // Surface every incomplete task, even when the player has nothing —
                    // dialogue renders it as a disabled "Y/X" hint so the player knows
                    // what's missing.
                    int deliverable = remainingTask < available ? remainingTask : available;
                    result.Add(new HandoverOpportunity
                    {
                        QuestId = quest.Id,
                        TaskIndex = i,
                        ItemId = itemId,
                        RequiredRemaining = remainingTask,
                        Available = available,
                        DeliverableNow = deliverable,
                    });
                }
            }

            return result;
        }

        /// <summary>
        /// Consumes up to <see cref="HandoverOpportunity.DeliverableNow"/> items from
        /// the backpack and increments the corresponding task's progress by the same
        /// amount. Re-resolves remaining counts against current inventory to stay safe
        /// if state shifted between detection and click. Returns the number actually
        /// transferred (0 on failure).
        /// </summary>
        public static int HandOver(
            QuestProgressState progress, QuestDatabase db, InventoryState inventory,
            HandoverOpportunity opportunity, List<ItemState> stash = null)
        {
            if (progress == null || db == null || inventory == null) return 0;
            if (string.IsNullOrEmpty(opportunity.QuestId) || string.IsNullOrEmpty(opportunity.ItemId)) return 0;

            var p = progress.GetProgress(opportunity.QuestId);
            if (p == null || p.Status != QuestStatus.Active) return 0;
            if (opportunity.TaskIndex < 0 || opportunity.TaskIndex >= p.Tasks.Count) return 0;

            if (!db.TryGet(opportunity.QuestId, out var entry) || entry.Quest?.Tasks == null) return 0;
            var task = entry.Quest.Tasks[opportunity.TaskIndex];
            if (task == null) return 0;

            int remainingTask = task.RequiredCount - p.Tasks[opportunity.TaskIndex].CurrentCount;
            if (remainingTask <= 0) return 0;

            int available = CountItemInBackpack(inventory, opportunity.ItemId)
                          + CountItemInStash(stash, opportunity.ItemId);
            int amount = Mathf.Min(remainingTask, available);
            if (amount <= 0) return 0;

            // Drain backpack first so the player's raid loadout is preserved when
            // stash supply alone covers the delivery.
            int leftover = ConsumeFromBackpackReturning(inventory, opportunity.ItemId, amount);
            if (leftover > 0) ConsumeFromStash(stash, opportunity.ItemId, leftover);

            p.Tasks[opportunity.TaskIndex].CurrentCount += amount;
            if (p.Tasks[opportunity.TaskIndex].CurrentCount >= task.RequiredCount)
                NotifyTaskCompleted(entry.Quest, opportunity.TaskIndex, p);
            return amount;
        }

        static string ExtractHandoverItemId(QuestTask task)
        {
            switch (task)
            {
                case FindAndTransferTask t: return t.QuestItemId;
                case FindItemTask        t: return t.ItemId;
                default: return null;
            }
        }

        static int CountItemInBackpack(InventoryState inventory, string itemId)
        {
            int count = 0;
            for (int i = 0; i < InventoryState.BackpackSize; i++)
            {
                var slot = inventory.Backpack[i];
                if (slot != null && slot.DefinitionId == itemId)
                    count += slot.StackCount;
            }
            return count;
        }

        // Returns leftover (unspent) amount so the caller can fall back to another container.
        static int ConsumeFromBackpackReturning(InventoryState inventory, string itemId, int amount)
        {
            int remaining = amount;
            for (int i = 0; i < InventoryState.BackpackSize && remaining > 0; i++)
            {
                var slot = inventory.Backpack[i];
                if (slot == null || slot.DefinitionId != itemId) continue;

                if (slot.StackCount <= remaining)
                {
                    remaining -= slot.StackCount;
                    inventory.Backpack[i] = null;
                }
                else
                {
                    slot.StackCount -= remaining;
                    remaining = 0;
                }
            }
            inventory.Version++;
            return remaining;
        }

        static int CountItemInStash(List<ItemState> stash, string itemId)
        {
            if (stash == null) return 0;
            int count = 0;
            for (int i = 0; i < stash.Count; i++)
            {
                var item = stash[i];
                if (item != null && item.DefinitionId == itemId)
                    count += item.StackCount;
            }
            return count;
        }

        static void ConsumeFromStash(List<ItemState> stash, string itemId, int amount)
        {
            if (stash == null) return;
            int remaining = amount;
            for (int i = stash.Count - 1; i >= 0 && remaining > 0; i--)
            {
                var item = stash[i];
                if (item == null || item.DefinitionId != itemId) continue;
                if (item.StackCount <= remaining)
                {
                    remaining -= item.StackCount;
                    stash[i] = null;
                }
                else
                {
                    item.StackCount -= remaining;
                    remaining = 0;
                }
            }
        }

        static HashSet<string> BuildCompletedSet(QuestProgressState progress)
        {
            var completed = new HashSet<string>();
            foreach (var kvp in progress.All)
                if (kvp.Value.Status == QuestStatus.Completed)
                    completed.Add(kvp.Key);
            return completed;
        }
    }
}
