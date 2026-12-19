using System;
using System.Collections.Generic;
using System.IO;
using Adapters;
using State;
using Systems;

namespace Session
{
    /// <summary>
    /// Keeps crates, corpses and dropped items the same on every peer by sending what changed
    /// since the last exchange. Anyone may take loot at once; the last write wins, so two
    /// players grabbing one item in the same instant can both get it.
    /// </summary>
    public sealed class ArenaLootSync
    {
        readonly Dictionary<EId, int> _lootables = new();
        readonly HashSet<EId> _groundItems = new();

        readonly List<EId> _goneLootables = new();
        readonly List<LootableContainerState> _changedLootables = new();
        readonly List<EId> _goneGround = new();
        readonly List<GroundItemState> _newGround = new();
        readonly HashSet<EId> _present = new();

        /// <summary>Collects local changes. Returns false when there is nothing to send.</summary>
        public bool CollectChanges(RaidState state)
        {
            _goneLootables.Clear();
            _changedLootables.Clear();
            _goneGround.Clear();
            _newGround.Clear();

            _present.Clear();
            foreach (var lootable in state.Lootables)
            {
                _present.Add(lootable.Id);
                int hash = HashOf(lootable.Inventory);
                if (!_lootables.TryGetValue(lootable.Id, out int known) || known != hash)
                    _changedLootables.Add(lootable);
            }
            foreach (var id in _lootables.Keys)
                if (!_present.Contains(id)) _goneLootables.Add(id);

            _present.Clear();
            foreach (var item in state.GroundItems)
            {
                _present.Add(item.Id);
                if (!_groundItems.Contains(item.Id)) _newGround.Add(item);
            }
            foreach (var id in _groundItems)
                if (!_present.Contains(id)) _goneGround.Add(id);

            return _goneLootables.Count + _changedLootables.Count
                + _goneGround.Count + _newGround.Count > 0;
        }

        public void WriteChanges(BinaryWriter w)
        {
            w.Write(_goneLootables.Count);
            foreach (var id in _goneLootables) w.WriteId(id);
            w.Write(_changedLootables.Count);
            foreach (var lootable in _changedLootables)
                WriteLootable(w, lootable, isNew: !_lootables.ContainsKey(lootable.Id));
            w.Write(_goneGround.Count);
            foreach (var id in _goneGround) w.WriteId(id);
            w.Write(_newGround.Count);
            foreach (var item in _newGround) w.WriteGroundItem(item);
        }

        public void CommitChanges()
        {
            foreach (var id in _goneLootables) _lootables.Remove(id);
            foreach (var lootable in _changedLootables) _lootables[lootable.Id] = HashOf(lootable.Inventory);
            foreach (var id in _goneGround) _groundItems.Remove(id);
            foreach (var item in _newGround) _groundItems.Add(item.Id);
        }

        /// <summary>Everything on the map, for a peer that has just joined.</summary>
        public static void WriteAll(BinaryWriter w, RaidState state)
        {
            w.Write(0);
            w.Write(state.Lootables.Count);
            foreach (var lootable in state.Lootables) WriteLootable(w, lootable, isNew: true);
            w.Write(0);
            w.Write(state.GroundItems.Count);
            foreach (var item in state.GroundItems) w.WriteGroundItem(item);
        }

        public void Apply(BinaryReader r, RaidState state, IRaidEvents events)
        {
            for (int n = r.ReadInt32(); n > 0; n--)
            {
                var id = r.ReadId();
                _lootables.Remove(id);
                int index = state.Lootables.FindIndex(l => l.Id == id);
                if (index >= 0) ArenaSpawnSystem.RemoveLootable(state, index, events);
            }

            for (int n = r.ReadInt32(); n > 0; n--)
                ApplyLootable(r, state, events);

            for (int n = r.ReadInt32(); n > 0; n--)
            {
                var id = r.ReadId();
                _groundItems.Remove(id);
                int index = state.GroundItems.FindIndex(g => g.Id == id);
                if (index < 0) continue;
                state.GroundItems.RemoveAt(index);
                events.GroundItemDespawned(id);
            }

            for (int n = r.ReadInt32(); n > 0; n--)
            {
                var item = r.ReadGroundItem();
                if (!_groundItems.Add(item.Id)) continue;
                if (state.GroundItems.Exists(g => g.Id == item.Id)) continue;
                state.GroundItems.Add(item);
                events.GroundItemSpawned(item.Id, item.Position, item.DefinitionId);
            }
        }

        void ApplyLootable(BinaryReader r, RaidState state, IRaidEvents events)
        {
            var id = r.ReadId();
            bool isNew = r.ReadBoolean();
            var position = r.ReadVector();
            var typeId = r.ReadText();
            bool isContainer = r.ReadBoolean();

            var lootable = LootSystem.GetLootable(state, id);
            var inventory = lootable?.Inventory ?? new InventoryState();
            r.ReadInventoryInto(inventory);

            if (lootable == null)
            {
                // A late update of something already looted empty here must not revive it.
                if (!isNew) return;
                state.Lootables.Add(LootableContainerState.Create(id, position, typeId, inventory, isContainer));
                events.LootableSpawned(id, position, typeId);
            }
            _lootables[id] = HashOf(inventory);
        }

        static void WriteLootable(BinaryWriter w, LootableContainerState lootable, bool isNew)
        {
            w.WriteId(lootable.Id);
            w.Write(isNew);
            w.WriteVector(lootable.Position);
            w.WriteText(lootable.TypeId);
            w.Write(lootable.IsContainer);
            w.WriteInventory(lootable.Inventory);
        }

        static int HashOf(InventoryState inventory)
        {
            var hash = new HashCode();
            foreach (var item in inventory.WeaponSlots) AddItem(ref hash, item);
            AddItem(ref hash, inventory.HelmetSlot);
            AddItem(ref hash, inventory.BodyArmorSlot);
            foreach (var item in inventory.Backpack) AddItem(ref hash, item);
            return hash.ToHashCode();
        }

        static void AddItem(ref HashCode hash, ItemState item)
        {
            hash.Add(item?.Id.Value ?? 0);
            if (item == null) return;
            hash.Add(item.StackCount);
            hash.Add(item.Resource);
            hash.Add(item.CurrentDurability);
            hash.Add(item.WeaponConfigVersion);
            if (item.HasWeaponConfiguration) hash.Add(item.WeaponConfiguration.AmmoInMagazine);
        }
    }
}
