using System.Collections.Generic;
using Save;
using State;

namespace Session
{
    public sealed class VendorSale
    {
        public readonly string Vendor;
        public readonly ItemState Item;
        public readonly int Paid;

        public VendorSale(string vendor, ItemState item, int paid)
        {
            Vendor = vendor;
            Item = item;
            Paid = paid;
        }
    }

    public class Player
    {
        public PlayerProfileState ProfileState { get; private set; }
        public PlayerProgressionState Progression { get; private set; }
        public InventoryState Inventory { get; private set; }
        public List<ItemState> Stash { get; private set; }
        public readonly List<VendorSale> Buyback = new();
        public QuestProgressState QuestProgress { get; private set; }

        // Persistent per-building upgrade level. Missing key = level 0 (unbuilt).
        // BuildingSystem mutates this on a successful upgrade; reads default to 0
        // via GetBuildingLevel so we never have to seed the dictionary upfront.
        public Dictionary<BuildingKind, int> BuildingLevels { get; private set; }

        public Player()
        {
            ProfileState = new PlayerProfileState();
            Progression = new PlayerProgressionState();
            Inventory = new InventoryState();
            Stash = new List<ItemState>();
            QuestProgress = new QuestProgressState();
            BuildingLevels = new Dictionary<BuildingKind, int>();
        }

        public int Credits => ProfileState.Credits;

        // Returns false (without mutating) if the player can't afford the cost. Negative
        // or zero amounts succeed silently — keeps call sites that pass GetSellPrice
        // result safe even when prices land at 0 due to rounding.
        public bool TryDebit(int amount)
        {
            if (amount <= 0) return true;
            if (ProfileState.Credits < amount) return false;
            ProfileState.Credits -= amount;
            return true;
        }

        public void Credit(int amount)
        {
            if (amount <= 0) return;
            ProfileState.Credits += amount;
        }

        public int GetBuildingLevel(BuildingKind kind) =>
            BuildingLevels.TryGetValue(kind, out var lv) ? lv : 0;

        public void SetBuildingLevel(BuildingKind kind, int level)
        {
            BuildingLevels[kind] = level;
        }

        public SaveData ToSaveData()
        {
            var questList = new List<QuestProgressSaveData>();
            foreach (var p in QuestProgress.All.Values)
                questList.Add(QuestProgressSaveData.FromState(p));

            var stashData = new List<ItemSaveData>(Stash.Count);
            for (int i = 0; i < Stash.Count; i++)
                if (Stash[i] != null) stashData.Add(ItemSaveData.FromSlot(Stash[i], i));

            var buildingList = new List<BuildingLevelSaveData>(BuildingLevels.Count);
            foreach (var kvp in BuildingLevels)
                buildingList.Add(new BuildingLevelSaveData { Kind = kvp.Key.ToString(), Level = kvp.Value });

            return new SaveData
            {
                PlayerName = ProfileState.PlayerName,
                Credits = ProfileState.Credits,
                Inventory = InventorySaveData.FromState(Inventory),
                Stash = stashData,
                Buyback = Buyback.ConvertAll(s => new VendorSaleSaveData
                {
                    Vendor = s.Vendor, Paid = s.Paid, Item = ItemSaveData.FromState(s.Item)
                }),
                Quests = questList,
                BuildingLevels = buildingList,
                AllocatedNodes = new List<string>(Progression.AllocatedNodeIds),
            };
        }

        public void LoadFrom(SaveData data)
        {
            if (data == null) return;

            ProfileState.PlayerName = data.PlayerName;
            ProfileState.Credits = data.Credits;
            data.Inventory?.ApplyTo(Inventory);

            Buyback.Clear();
            if (data.Buyback != null)
                foreach (var sale in data.Buyback)
                {
                    if (string.IsNullOrEmpty(sale?.Vendor) || sale.Paid < 0) continue;
                    var item = sale.Item?.ToState();
                    if (item?.Definition != null && item.StackCount > 0)
                        Buyback.Add(new VendorSale(sale.Vendor, item, sale.Paid));
                }

            Stash.Clear();
            if (data.Stash != null)
                foreach (var s in data.Stash)
                {
                    var item = s?.ToState();
                    if (item == null) continue;
                    // Legacy entries all used slot zero. Keep their order without
                    // overwriting items or allocating unbounded gaps on bad input.
                    int index = s.SlotIndex;
                    int limit = System.Math.Max(data.Stash.Count,
                        Systems.StashSystem.CapacityAtLevel(Constants.BuildingConstants.MaxLevel));
                    if (index < 0 || index >= limit || (index < Stash.Count && Stash[index] != null))
                    {
                        index = Stash.IndexOf(null);
                        if (index < 0) index = Stash.Count;
                    }
                    while (Stash.Count <= index) Stash.Add(null);
                    Stash[index] = item;
                }

            var questStates = new List<QuestProgress>();
            if (data.Quests != null)
                foreach (var q in data.Quests)
                    questStates.Add(q.ToState());
            QuestProgress.RestoreFrom(questStates);

            BuildingLevels.Clear();
            if (data.BuildingLevels != null)
                foreach (var b in data.BuildingLevels)
                    if (System.Enum.TryParse<BuildingKind>(b.Kind, out var kind))
                        BuildingLevels[kind] = b.Level;

            Progression.AllocatedNodeIds = data.AllocatedNodes != null
                ? new List<string>(data.AllocatedNodes)
                : new List<string>();
            Progression.DevUnlockPoints = 0;
        }
    }
}
