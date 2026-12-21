using System.Collections.Generic;
using Adapters;
using Constants;
using State;
using Systems.Bot;
using UnityEngine;

namespace Systems
{
    /// <summary>Host side: keeps the arena stocked with bots and gun crates.</summary>
    public static class ArenaSpawnSystem
    {
        const int PatrolLength = 4;

        public static void Tick(RaidState state, IReadOnlyList<Vector3> botPoints,
            IReadOnlyList<Vector3> cratePoints, ICoreDefinitionRegistry registry, IRaidEvents events)
        {
            var arena = state.Arena;
            if (arena == null || !arena.IsHost || arena.Phase != ArenaPhase.Playing
                || !ArenaMatchSystem.HasFighters(arena))
                return;

            TickBots(state, arena, botPoints, registry, events);
            TickCrates(state, arena, cratePoints, registry, events);
            TrimLitter(state, events);
        }

        static void TickBots(RaidState state, ArenaState arena, IReadOnlyList<Vector3> points,
            ICoreDefinitionRegistry registry, IRaidEvents events)
        {
            if (points.Count == 0 || state.ElapsedTime < arena.NextBotSpawnAt) return;
            arena.NextBotSpawnAt = state.ElapsedTime + ArenaConstants.BotSpawnInterval;

            int bots = 0;
            foreach (var bot in state.Bots)
                if (!bot.IsRemote) bots++;
            if (bots >= ArenaConstants.MaxBots) return;

            var patrol = new Vector3[Mathf.Min(PatrolLength, points.Count)];
            for (int i = 0; i < patrol.Length; i++)
                patrol[i] = points[Random.Range(0, points.Count)];

            string typeId = Random.value < ArenaConstants.PmcChance
                ? ArenaConstants.PmcTypeId
                : ArenaConstants.ScavTypeId;
            WeaponConfiguration? weapon = Random.value < ArenaConstants.BotCoolWeaponChance
                ? ArenaLoadoutSystem.RollCoolWeapon(registry)
                : (WeaponConfiguration?)null;

            BotSpawnSystem.SpawnBot(state, typeId, PickFarFromPlayers(state, points), patrol,
                events, registry, weapon);
            // Grenades are not replicated.
            state.Bots[state.Bots.Count - 1].Blackboard.GrenadesRemaining = 0;
        }

        static void TickCrates(RaidState state, ArenaState arena, IReadOnlyList<Vector3> points,
            ICoreDefinitionRegistry registry, IRaidEvents events)
        {
            int crates = 0;
            for (int i = state.Lootables.Count - 1; i >= 0; i--)
            {
                var lootable = state.Lootables[i];
                if (lootable.TypeId != ArenaConstants.CrateTypeId) continue;

                bool expired = arena.CrateSpawnTimes.TryGetValue(lootable.Id, out float spawnedAt)
                    && state.ElapsedTime - spawnedAt > ArenaConstants.CrateLifetime;
                if (expired || !LootSystem.HasAnyItem(lootable.Inventory))
                {
                    arena.CrateSpawnTimes.Remove(lootable.Id);
                    RemoveLootable(state, i, events);
                }
                else
                {
                    crates++;
                }
            }

            if (points.Count == 0 || state.ElapsedTime < arena.NextCrateSpawnAt) return;
            arena.NextCrateSpawnAt = state.ElapsedTime + ArenaConstants.CrateSpawnInterval;
            if (crates >= ArenaConstants.MaxCrates) return;

            if (TryPickFreePoint(state, points, out var position))
                SpawnCrate(state, position, registry, events);
        }

        public static void SpawnCrate(RaidState state, Vector3 position,
            ICoreDefinitionRegistry registry, IRaidEvents events)
        {
            var weapon = ArenaLoadoutSystem.RollCoolWeapon(registry);
            var inventory = new InventoryState();
            inventory.Backpack[0] = ItemState.CreateWeapon(state.AllocateEId(), "Weapon", weapon);
            inventory.Backpack[1] = ItemState.Create(state.AllocateEId(), "Medkit");
            ArenaLoadoutSystem.AddAmmo(inventory, registry, in weapon, 3, state.AllocateEId);

            var id = state.AllocateEId();
            state.Lootables.Add(LootableContainerState.Create(
                id, position, ArenaConstants.CrateTypeId, inventory, isContainer: true));
            state.Arena.CrateSpawnTimes[id] = state.ElapsedTime;
            events.LootableSpawned(id, position, ArenaConstants.CrateTypeId);
        }

        static bool TryPickFreePoint(RaidState state, IReadOnlyList<Vector3> points, out Vector3 position)
        {
            int start = Random.Range(0, points.Count);
            for (int i = 0; i < points.Count; i++)
            {
                position = points[(start + i) % points.Count];
                bool taken = false;
                foreach (var lootable in state.Lootables)
                    if (lootable.IsContainer && (lootable.Position - position).sqrMagnitude < 1f)
                        taken = true;
                if (!taken) return true;
            }
            position = default;
            return false;
        }

        static Vector3 PickFarFromPlayers(RaidState state, IReadOnlyList<Vector3> points)
        {
            var best = points[0];
            float bestDistance = -1f;
            int start = Random.Range(0, points.Count);
            for (int i = 0; i < points.Count; i++)
            {
                var point = points[(start + i) % points.Count];
                float distance = DistanceToNearestPlayer(state, point);
                if (distance >= ArenaConstants.BotSpawnMinPlayerDistance) return point;
                if (distance <= bestDistance) continue;
                bestDistance = distance;
                best = point;
            }
            return best;
        }

        static float DistanceToNearestPlayer(RaidState state, Vector3 point)
        {
            float nearest = float.MaxValue;
            if (state.PlayerEntity != null)
                nearest = Vector3.Distance(state.PlayerEntity.Position, point);
            foreach (var bot in state.Bots)
                if (bot.IsRemote && bot.Remote.IsPlayer)
                    nearest = Mathf.Min(nearest, Vector3.Distance(bot.Position, point));
            return nearest;
        }

        static void TrimLitter(RaidState state, IRaidEvents events)
        {
            int corpses = 0;
            foreach (var lootable in state.Lootables)
                if (!lootable.IsContainer) corpses++;

            for (int i = 0; i < state.Lootables.Count && corpses > ArenaConstants.MaxCorpses;)
            {
                if (state.Lootables[i].IsContainer)
                {
                    i++;
                    continue;
                }
                RemoveLootable(state, i, events);
                corpses--;
            }

            while (state.GroundItems.Count > ArenaConstants.MaxGroundItems)
            {
                events.GroundItemDespawned(state.GroundItems[0].Id);
                state.GroundItems.RemoveAt(0);
            }
        }

        public static void RemoveLootable(RaidState state, int index, IRaidEvents events)
        {
            var id = state.Lootables[index].Id;
            if (state.PlayerEntity != null && state.PlayerEntity.LootTargetId == id)
                state.PlayerEntity.LootTargetId = EId.None;
            state.Lootables.RemoveAt(index);
            events.LootableDespawned(id);
        }
    }
}
