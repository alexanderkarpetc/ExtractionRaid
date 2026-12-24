using System.Collections.Generic;
using Adapters;
using Constants;
using State;
using UnityEngine;

namespace Systems
{
    public enum InteractableType : byte { None, Lootable, GroundItem, Workbench, DeployPoint, Npc }

    public struct InteractableResult
    {
        public EId Id;
        public InteractableType Type;
        public bool IsValid => Id.IsValid;
    }

    public static class LootSystem
    {
        public const float LootRange = 3f;

        // Loot closer than this can be taken whichever way the player faces: it is underfoot.
        const float AnyFacingRange = 1f;
        // Cosine of the widest allowed angle between facing and loot (about 110 degrees).
        const float BehindDot = -0.35f;
        const float ReachHeight = BotConstants.PlayerEyeHeight;

        // Chance a killed bot also drops one weapon attachment mod (loot-gated economy).
        // Placeholder — promote to DevCheats if runtime tuning is wanted.
        const float BotModDropChance = 0.25f;

        /// <summary>
        /// Spawns a container: its hardcoded contents first (a starting chest's pistol always
        /// makes it in), then <c>MinDrops..MaxDrops</c> rolls from its category pool. The
        /// container config decides the MIX; <see cref="ItemBalanceAsset"/> decides which item
        /// inside a bucket and how big each stack is.
        /// </summary>
        public static void CreateContainer(RaidState state, in ContainerTypeConfig config, Vector3 position,
            IRaidEvents events)
        {
            var id = state.AllocateEId();
            var inventory = new InventoryState();

            int capacity = Mathf.Min(
                config.SlotCount > 0 ? config.SlotCount : InventoryState.BackpackSize,
                inventory.Backpack.Length);

            int slot = 0;

            var guaranteed = config.GuaranteedDrops;
            if (guaranteed != null)
                for (int i = 0; i < guaranteed.Length && slot < capacity; i++)
                    SpawnDrop(state, inventory, ref slot, capacity, in guaranteed[i]);

            int rolls = Random.Range(config.MinDrops, config.MaxDrops + 1);
            for (int i = 0; i < rolls && slot < capacity; i++)
            {
                if (!LootRoller.TryRollPool(config.RandomPool, out var itemId)) break;
                DropStacks(state, inventory, ref slot, itemId, LootRoller.RollCount(itemId), capacity);
            }

            var lootable = LootableContainerState.Create(id, position, config.TypeId, inventory, isContainer: true);
            state.Lootables.Add(lootable);
            events.LootableSpawned(id, position, config.TypeId);
        }

        // One hardcoded drop. Weapon presets spawn the fully-assembled weapon (payload +
        // delivery + optional exotic/attachments) rather than a plain stackable item — same
        // build path as the "Give Weapon Preset" devcheat.
        static void SpawnDrop(RaidState state, InventoryState inventory, ref int slot, int capacity,
            in LootDrop drop)
        {
            if (slot >= capacity) return;

            if (drop.IsWeaponPreset)
            {
                inventory.Backpack[slot++] = ItemState.CreateWeapon(state.AllocateEId(),
                    drop.WeaponPreset.WeaponDefinitionId, drop.WeaponPreset.BuildConfiguration());
                return;
            }

            DropStacks(state, inventory, ref slot, drop.DefinitionId, LootRoller.RollCount(in drop), capacity);
        }

        public static void CreateLootable(RaidState state, BotEntityState bot, in BotTypeConfig config,
            IRaidEvents events)
        {
            var id = state.AllocateEId();
            var inventory = new InventoryState();

            int backpackSlot = 0;

            // Tier 4a — drop bot's actual weapon з current ammo state. Reconstruct
            // WeaponConfiguration from bot.Weapon fields → ItemState carries that config.
            // Placed in the BACKPACK (not an equipment slot): the loot panel only renders
            // backpack slots, so equipment-slot loot would be invisible/unlootable. The
            // player drags it onto a weapon slot after looting (AllowedSlots = Weapon|Backpack).
            if (bot.Weapon != null)
            {
                var droppedConfig = new WeaponConfiguration(
                    payload:        bot.Weapon.PayloadCore,
                    delivery:       bot.Weapon.DeliveryCore,
                    exotic:         bot.Weapon.HasExotic ? bot.Weapon.ExoticMod : (ExoticModInstance?)null,
                    ammoInMagazine: bot.Weapon.AmmoInMagazine)
                {
                    AmmoId = bot.Weapon.AmmoId,
                    Attachments = bot.Weapon.Attachments,
                };
                var weaponItemId = state.AllocateEId();
                inventory.Backpack[backpackSlot++] = ItemState.CreateWeapon(weaponItemId, "Weapon", droppedConfig);
            }

            // Grenades the bot was carrying (leftovers after combat) — always drop, like the
            // weapon and armor. The carried count comes from the loot config (see BotSpawnSystem).
            int grenades = bot.Blackboard.GrenadesRemaining;
            for (int i = 0; i < grenades && backpackSlot < InventoryState.BackpackSize; i++)
                inventory.Backpack[backpackSlot++] = ItemState.Create(state.AllocateEId(), "Grenade");

            // Extra loot: a BotLootConfigAsset (if assigned) fully drives ammo / meds /
            // category loot; otherwise the legacy default drop applies. Weapon + armor
            // always drop from the bot's equipment regardless.
            if (config.HasLootTable)
                ApplyLootTable(state, inventory, ref backpackSlot, bot, in config);
            else
                ApplyDefaultDrop(state, inventory, ref backpackSlot, bot);

            DropArmor(state, inventory, ref backpackSlot, bot, in config);

            var lootable = LootableContainerState.Create(id, bot.Position, config.TypeId, inventory);
            state.Lootables.Add(lootable);
            events.LootableSpawned(id, bot.Position, config.TypeId);
        }

        // Legacy default drop (bots with no loot table): caliber ammo, carried
        // meds/bandages, and a small chance of an attachment mod. (Grenades drop
        // unconditionally in CreateLootable, so they're not repeated here.)
        static void ApplyDefaultDrop(RaidState state, InventoryState inventory, ref int backpackSlot,
            BotEntityState bot)
        {
            var ammoDefId = StandardRoundOf(bot.Weapon);
            if (!string.IsNullOrEmpty(ammoDefId))
                DropStacks(state, inventory, ref backpackSlot, ammoDefId, 30);

            int medkits = bot.Blackboard.MedkitsRemaining;
            for (int i = 0; i < medkits && backpackSlot < InventoryState.BackpackSize; i++)
                inventory.Backpack[backpackSlot++] = ItemState.Create(state.AllocateEId(), "Medkit", 1);

            DropStacks(state, inventory, ref backpackSlot, "Bandage", bot.Blackboard.BandagesRemaining);

            // Chance to also drop one weapon attachment. Which one is a balance-weighted pick
            // across the curated attachment set, so the pricey optics stay the rare find.
            if (backpackSlot < InventoryState.BackpackSize && Random.value < BotModDropChance)
            {
                var modId = LootRoller.PickWeighted(LootConstants.AttachmentIds);
                if (!string.IsNullOrEmpty(modId))
                    inventory.Backpack[backpackSlot++] = ItemState.Create(state.AllocateEId(), modId, 1);
            }
        }

        // Config-driven drop (bots with a BotLootConfigAsset).
        static void ApplyLootTable(RaidState state, InventoryState inventory, ref int backpackSlot,
            BotEntityState bot, in BotTypeConfig config)
        {
            if (config.AmmoLoot.HasValue)
                DropCaliberAmmo(state, inventory, ref backpackSlot, bot, config.AmmoLoot.Value);

            if (config.GuaranteedItems != null)
            {
                foreach (var rule in config.GuaranteedItems)
                {
                    if (backpackSlot >= InventoryState.BackpackSize) break;
                    int count = Random.Range(rule.Min, rule.Max + 1);
                    DropStacks(state, inventory, ref backpackSlot, rule.Id, count);
                }
            }

            if (config.CategoryLoot != null)
            {
                foreach (var rule in config.CategoryLoot)
                {
                    if (backpackSlot >= InventoryState.BackpackSize) break;
                    DropCategoryLoot(state, inventory, ref backpackSlot, rule);
                }
            }
        }

        static string StandardRoundOf(WeaponEntityState weapon) => AmmoCatalog.CaliberOf(
            weapon?.PayloadDefinition?.AmmoType, weapon?.DeliveryDefinition?.Id);

        // Ammo drop for the gun's OWN caliber — resolved from the weapon, never authored,
        // so a bot can only ever drop rounds its weapon could actually fire.
        static void DropCaliberAmmo(RaidState state, InventoryState inventory, ref int backpackSlot,
            BotEntityState bot, in AmmoLootRule rule)
        {
            var ammoId = StandardRoundOf(bot.Weapon);
            if (string.IsNullOrEmpty(ammoId) || ItemDefinition.Get(ammoId) == null) return;

            int rounds = Random.Range(rule.MinRounds, rule.MaxRounds + 1);
            if (rounds <= 0) return;

            DropStacks(state, inventory, ref backpackSlot, ammoId, rounds);
        }

        // Balance-weighted pick of distinct items from a category bucket. Both the item choice
        // (DropWeight — pricier = rarer) and the stack size come from ItemBalanceAsset; the
        // rule only says how MANY distinct things this bot carries.
        static void DropCategoryLoot(RaidState state, InventoryState inventory, ref int backpackSlot,
            in CategoryLootRule rule)
        {
            var candidates = LootConstants.CandidatesFor(rule.Category);
            if (candidates.Count == 0) return;

            var taken = new List<string>();
            int picks = Mathf.Min(Random.Range(rule.MinPicks, rule.MaxPicks + 1), candidates.Count);
            for (int p = 0; p < picks && backpackSlot < InventoryState.BackpackSize; p++)
            {
                var id = LootRoller.PickFromCategory(rule.Category, taken);
                if (string.IsNullOrEmpty(id)) break;
                taken.Add(id); // distinct picks — no duplicates in one roll
                DropStacks(state, inventory, ref backpackSlot, id, LootRoller.RollCount(id));
            }
        }

        // Armor loot — dropped into the backpack (same reason as the weapon), preserving
        // combat durability. Prefer the armor id recorded at spawn (covers armor rolled
        // from an equipment pool); fall back to the static config id.
        static void DropArmor(RaidState state, InventoryState inventory, ref int backpackSlot,
            BotEntityState bot, in BotTypeConfig config)
        {
            if (!state.ArmorMap.TryGetValue(bot.Id, out var armorSlots)) return;

            var helmetId = !string.IsNullOrEmpty(armorSlots.HelmetDefinitionId)
                ? armorSlots.HelmetDefinitionId
                : config.HelmetDefinitionId;
            if (armorSlots.Helmet != null && !armorSlots.Helmet.IsBroken
                && !string.IsNullOrEmpty(helmetId)
                && backpackSlot < InventoryState.BackpackSize)
            {
                var helmetItem = ItemState.Create(state.AllocateEId(), helmetId);
                helmetItem.CurrentDurability = armorSlots.Helmet.CurrentDurability;
                helmetItem.MaxDurability = armorSlots.Helmet.MaxDurability;
                inventory.Backpack[backpackSlot++] = helmetItem;
            }

            var bodyArmorId = !string.IsNullOrEmpty(armorSlots.BodyArmorDefinitionId)
                ? armorSlots.BodyArmorDefinitionId
                : config.BodyArmorDefinitionId;
            if (armorSlots.BodyArmor != null && !armorSlots.BodyArmor.IsBroken
                && !string.IsNullOrEmpty(bodyArmorId)
                && backpackSlot < InventoryState.BackpackSize)
            {
                var armorItem = ItemState.Create(state.AllocateEId(), bodyArmorId);
                armorItem.CurrentDurability = armorSlots.BodyArmor.CurrentDurability;
                armorItem.MaxDurability = armorSlots.BodyArmor.MaxDurability;
                inventory.Backpack[backpackSlot++] = armorItem;
            }
        }

        // Drops `count` of an item into the backpack, splitting across stacks by MaxStackSize.
        // `capacity` bounds how many slots may be used (a container's SlotCount can be smaller
        // than the backpack array).
        static void DropStacks(RaidState state, InventoryState inventory, ref int backpackSlot,
            string itemId, int count, int capacity = InventoryState.BackpackSize)
        {
            if (string.IsNullOrEmpty(itemId) || count <= 0) return;
            var def = ItemDefinition.Get(itemId);
            if (def == null) return;

            int stackMax = Mathf.Max(1, def.MaxStackSize);
            while (count > 0 && backpackSlot < capacity)
            {
                int add = Mathf.Min(count, stackMax);
                inventory.Backpack[backpackSlot++] = ItemState.Create(state.AllocateEId(), itemId, add);
                count -= add;
            }
        }

        public static EId FindNearestLootable(RaidState state, Vector3 playerPosition)
        {
            float bestDist = float.MaxValue;
            EId bestId = EId.None;

            for (int i = 0; i < state.Lootables.Count; i++)
            {
                float dist = Vector3.Distance(playerPosition, state.Lootables[i].Position);
                if (dist <= LootRange && dist < bestDist)
                {
                    bestDist = dist;
                    bestId = state.Lootables[i].Id;
                }
            }

            return bestId;
        }

        public static InteractableResult FindNearestInteractable(RaidState state, Vector3 playerPosition,
            Vector3 facingDirection)
        {
            float bestScore = float.MaxValue;
            var result = new InteractableResult();

            for (int i = 0; i < state.Lootables.Count; i++)
            {
                var lootable = state.Lootables[i];
                float dist = Vector3.Distance(playerPosition, lootable.Position);
                if (dist > LootRange || lootable.IsBehindWall) continue;
                if (!lootable.IsShop && IsBehind(playerPosition, facingDirection, lootable.Position)) continue;
                float score = ScoreInteractable(playerPosition, facingDirection, state.Lootables[i].Position, dist);
                if (score < bestScore)
                {
                    bestScore = score;
                    result.Id = state.Lootables[i].Id;
                    result.Type = InteractableType.Lootable;
                }
            }

            for (int i = 0; i < state.GroundItems.Count; i++)
            {
                var ground = state.GroundItems[i];
                if (!CanReach(playerPosition, ground)) continue;
                if (IsBehind(playerPosition, facingDirection, ground.Position)) continue;
                float dist = Vector3.Distance(playerPosition, ground.Position);
                float score = ScoreInteractable(playerPosition, facingDirection, state.GroundItems[i].Position, dist);
                if (score < bestScore)
                {
                    bestScore = score;
                    result.Id = state.GroundItems[i].Id;
                    result.Type = InteractableType.GroundItem;
                }
            }

            for (int i = 0; i < state.Workbenches.Count; i++)
            {
                var workbench = state.Workbenches[i];
                if (!IsInsideWorkbenchZone(workbench, playerPosition)) continue;
                float dist = Vector3.Distance(playerPosition, workbench.Position);
                float score = ScoreInteractable(playerPosition, facingDirection, state.Workbenches[i].Position, dist);
                if (score < bestScore)
                {
                    bestScore = score;
                    result.Id = state.Workbenches[i].Id;
                    result.Type = InteractableType.Workbench;
                }
            }

            for (int i = 0; i < state.DeployPoints.Count; i++)
            {
                float dist = Vector3.Distance(playerPosition, state.DeployPoints[i].Position);
                if (dist > LootRange) continue;
                float score = ScoreInteractable(playerPosition, facingDirection, state.DeployPoints[i].Position, dist);
                if (score < bestScore)
                {
                    bestScore = score;
                    result.Id = state.DeployPoints[i].Id;
                    result.Type = InteractableType.DeployPoint;
                }
            }

            for (int i = 0; i < state.Npcs.Count; i++)
            {
                float dist = Vector3.Distance(playerPosition, state.Npcs[i].Position);
                if (dist > LootRange) continue;
                float score = ScoreInteractable(playerPosition, facingDirection, state.Npcs[i].Position, dist);
                if (score < bestScore)
                {
                    bestScore = score;
                    result.Id = state.Npcs[i].Id;
                    result.Type = InteractableType.Npc;
                }
            }

            return result;
        }

        public static bool IsInsideWorkbenchZone(WorkbenchState workbench, Vector3 playerPosition)
        {
            var size = workbench.InteractionSize;
            if (size.x <= 0f || size.y <= 0f || size.z <= 0f) return false;
            var local = Quaternion.Inverse(workbench.InteractionRotation)
                * (playerPosition - workbench.InteractionCenter);
            var half = size * 0.5f;
            return Mathf.Abs(local.x) <= half.x
                && Mathf.Abs(local.y) <= half.y
                && Mathf.Abs(local.z) <= half.z;
        }

        public static void UpdateWorkbenchInteractionZones(RaidState state)
        {
            var player = state.PlayerEntity;
            for (int i = 0; i < state.Workbenches.Count; i++)
            {
                var workbench = state.Workbenches[i];
                workbench.IsPlayerInInteractionZone = player != null
                    && IsInsideWorkbenchZone(workbench, player.Position);
            }
        }

        static float ScoreInteractable(Vector3 playerPos, Vector3 facing, Vector3 targetPos, float distance)
        {
            if (distance < 0.01f) return 0f;
            var dirToTarget = targetPos - playerPos;
            dirToTarget.y = 0f;
            var flatFacing = facing;
            flatFacing.y = 0f;
            if (dirToTarget.sqrMagnitude < 0.0001f || flatFacing.sqrMagnitude < 0.0001f)
                return distance;
            float dot = Vector3.Dot(flatFacing.normalized, dirToTarget.normalized);
            return distance * (1f - 0.5f * dot);
        }

        static bool IsBehind(Vector3 playerPos, Vector3 facing, Vector3 targetPos)
        {
            var toTarget = targetPos - playerPos;
            toTarget.y = 0f;
            facing.y = 0f;
            if (toTarget.sqrMagnitude <= AnyFacingRange * AnyFacingRange || facing.sqrMagnitude < 0.0001f)
                return false;
            return Vector3.Dot(facing.normalized, toTarget.normalized) < BehindDot;
        }

        /// <summary>
        /// Marks loot within range that a wall separates from the player. Shops are exempt:
        /// their stock is opened through the NPC, who may stand behind a counter.
        /// </summary>
        public static void UpdateWallBlocking(RaidState state, IPhysicsAdapter physics)
        {
            var player = state.PlayerEntity;
            if (player == null) return;
            foreach (var source in state.Lootables)
                source.IsBehindWall = !source.IsShop && IsWallBetween(player.Position, source.Position, physics);
            foreach (var ground in state.GroundItems)
                ground.IsBehindWall = IsWallBetween(player.Position, ground.Position, physics);
        }

        // Cast from the loot to the player: a ray never hits the collider it starts in, so a
        // tall crate does not block itself. At chest height low props can be reached over.
        static bool IsWallBetween(Vector3 playerPos, Vector3 targetPos, IPhysicsAdapter physics)
        {
            if (physics == null || (targetPos - playerPos).sqrMagnitude > LootRange * LootRange) return false;
            var chest = playerPos + Vector3.up * ReachHeight;
            // Raised loot is checked from just above it, loot on a lower floor from its own chest height.
            float lift = Mathf.Clamp(chest.y - targetPos.y, 0.2f, ReachHeight);
            return physics.IsLineOfSightBlocked(
                targetPos + Vector3.up * lift, chest, BotConstants.VisionBlockingMask);
        }

        /// <summary>In front of the player, or at their feet when a wall is in the way.</summary>
        public static Vector3 DropPosition(PlayerEntityState player, IPhysicsAdapter physics)
        {
            var position = player.Position + player.FacingDirection * 1.5f;
            return IsWallBetween(player.Position, position, physics) ? player.Position : position;
        }

        public static bool CanReach(Vector3 playerPos, GroundItemState ground) =>
            ground != null && !ground.IsBehindWall
            && (ground.Position - playerPos).sqrMagnitude <= LootRange * LootRange;

        static bool InRange(PlayerEntityState player, LootableContainerState source) =>
            source != null && !source.IsBehindWall && (source.Position - player.Position).sqrMagnitude <= LootRange * LootRange;

        // The interacted source leads the list. Keep the rest in stable raid order.
        public static void CollectLootSources(RaidState state, List<LootableContainerState> results)
        {
            results.Clear();
            var player = state.PlayerEntity;
            if (player == null || player.LootTargetId == EId.None) return;
            var target = GetLootable(state, player.LootTargetId);
            if (!InRange(player, target)) return;
            results.Add(target);
            if (target.IsShop) return;
            foreach (var other in state.Lootables)
                if (other != target && !other.IsShop && InRange(player, other) && HasAnyItem(other.Inventory))
                    results.Add(other);
        }

        public static bool CanAccessLoot(RaidState state, EId sourceId)
        {
            var player = state?.PlayerEntity;
            if (player == null || player.LootTargetId == EId.None) return false;
            var target = GetLootable(state, player.LootTargetId);
            if (!InRange(player, target)) return false;
            if (sourceId == target.Id) return true;
            var source = GetLootable(state, sourceId);
            return !target.IsShop && InRange(player, source) && !source.IsShop && HasAnyItem(source.Inventory);
        }

        static EId NextLootTarget(RaidState state)
        {
            foreach (var other in state.Lootables)
                if (!other.IsShop && InRange(state.PlayerEntity, other) && HasAnyItem(other.Inventory))
                    return other.Id;
            return EId.None;
        }

        public static void ClearDistantLootTarget(RaidState state)
        {
            var player = state.PlayerEntity;
            if (player == null || player.LootTargetId == EId.None) return;
            var target = GetLootable(state, player.LootTargetId);
            if (!InRange(player, target))
                player.LootTargetId = target == null || target.IsShop ? EId.None : NextLootTarget(state);
        }

        public static LootableContainerState GetLootable(RaidState state, EId id)
        {
            for (int i = 0; i < state.Lootables.Count; i++)
                if (state.Lootables[i].Id == id)
                    return state.Lootables[i];
            return null;
        }

        /// <summary>
        /// Removes depleted bot drops. Authored containers and shops remain in the world
        /// after being emptied; only the temporary corpse-loot marker owns this lifecycle.
        /// </summary>
        public static void RemoveEmptyCorpseLootables(RaidState state, IRaidEvents events)
        {
            for (int i = state.Lootables.Count - 1; i >= 0; i--)
            {
                var lootable = state.Lootables[i];
                if (lootable.IsContainer || lootable.IsShop || HasAnyItem(lootable.Inventory))
                    continue;

                if (state.PlayerEntity != null && state.PlayerEntity.LootTargetId == lootable.Id)
                    state.PlayerEntity.LootTargetId = NextLootTarget(state);

                state.Lootables.RemoveAt(i);
                events.LootableDespawned(lootable.Id);
            }
        }

        public static bool HasAnyItem(InventoryState inventory)
        {
            if (inventory == null) return false;
            if (inventory.HelmetSlot != null || inventory.BodyArmorSlot != null) return true;

            for (int i = 0; i < inventory.WeaponSlots.Length; i++)
                if (inventory.WeaponSlots[i] != null) return true;

            for (int i = 0; i < inventory.Backpack.Length; i++)
                if (inventory.Backpack[i] != null) return true;

            return false;
        }

        /// <summary>
        /// Takes an item into the backpack: fills matching stacks first, the rest goes to
        /// preferredSlot if empty, else a free slot. What does not fit stays in the source.
        /// </summary>
        public static bool TryTake(InventoryState from, InventorySlotRef fromSlot,
            InventoryState bag, int preferredSlot = -1)
        {
            var item = from?.GetSlot(fromSlot);
            if (item == null || bag == null || from == bag) return false;

            bool moved = InventorySystem.FillStacks(item, bag);
            if (item.StackCount <= 0)
            {
                from.SetSlot(fromSlot, null);
                return true;
            }
            if (moved) from.Version++;

            int free = InventorySystem.FreeSlot(bag, preferredSlot);
            if (free < 0) return moved;
            return TryTransfer(from, fromSlot, bag, InventorySlotRef.BackpackSlot(free)) || moved;
        }

        public static bool TryTransfer(InventoryState from, InventorySlotRef fromSlot,
            InventoryState to, InventorySlotRef toSlot)
        {
            if (from == to && fromSlot.Equals(toSlot)) return false;

            var sourceItem = from.GetSlot(fromSlot);
            if (sourceItem == null) return false;

            var def = sourceItem.Definition;
            if (def == null) return false;

            var targetSlotType = toSlot.ToItemSlotType();
            if ((def.AllowedSlots & targetSlotType) == 0) return false;

            var targetItem = to.GetSlot(toSlot);

            if (targetItem != null)
            {
                var targetDef = targetItem.Definition;
                var sourceSlotType = fromSlot.ToItemSlotType();
                if (targetDef == null || (targetDef.AllowedSlots & sourceSlotType) == 0)
                    return false;
            }

            if (InventorySystem.SameStackType(sourceItem, targetItem))
                return InventorySystem.MergeInventorySlots(from, fromSlot, to, toSlot);

            from.SetSlot(fromSlot, targetItem);
            to.SetSlot(toSlot, sourceItem);
            return true;
        }

    }
}
