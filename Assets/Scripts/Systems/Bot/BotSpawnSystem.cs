using System.Collections.Generic;
using Adapters;
using ApplicationCore;
using Constants;
using State;
using UnityEngine;

namespace Systems.Bot
{
    public static class BotSpawnSystem
    {
        const float EscortSpawnRadius = 2.5f;

        /// <summary>
        /// Spawns the escort listed on the leader's type in a ring around it. The followers share its
        /// patrol route, so they carry on along it when the leader dies.
        /// </summary>
        public static void SpawnEscort(RaidState state, BotEntityState leader, INavMeshAdapter navMesh,
            IRaidEvents events, ICoreDefinitionRegistry coreDefinitions = null)
        {
            var config = BotConstants.GetConfig(leader.TypeId);
            if (!config.HasEscort) return;

            int total = 0;
            foreach (var rule in config.Escort) total += rule.Count;

            int slot = 0;
            foreach (var rule in config.Escort)
                for (int i = 0; i < rule.Count; i++, slot++)
                {
                    var offset = Quaternion.Euler(0f, 360f / total * slot, 0f) * Vector3.forward * EscortSpawnRadius;
                    SpawnFollower(state, leader, rule.TypeId,
                        ReachablePoint(navMesh, leader.Position, leader.Position + offset),
                        slot, events, coreDefinitions);
                }
        }

        public static BotEntityState SpawnFollower(RaidState state, BotEntityState leader, string typeId,
            Vector3 position, int slot, IRaidEvents events, ICoreDefinitionRegistry coreDefinitions = null)
        {
            // Own copy: SearchNode may rebase a single patrol point.
            var route = (Vector3[])leader.Blackboard.PatrolWaypoints?.Clone();
            var bot = SpawnBot(state, typeId, position, route, events, coreDefinitions);
            bot.Ability ??= new BotAbilityState();
            bot.Ability.LeaderId = leader.Id;
            bot.Ability.SquadSlot = slot;
            return bot;
        }

        static readonly Vector3[] PathScratch = new Vector3[32];

        static Vector3 ReachablePoint(INavMeshAdapter navMesh, Vector3 origin, Vector3 wanted)
        {
            if (navMesh == null) return wanted;
            return navMesh.SamplePosition(wanted, 1f, out var point)
                   && navMesh.CalculatePath(origin, point, PathScratch, requireComplete: true) > 0
                ? point
                : origin;
        }

        public static BotEntityState SpawnBot(RaidState state, string typeId, Vector3 position,
            Vector3[] patrolWaypoints, IRaidEvents events,
            ICoreDefinitionRegistry coreDefinitions = null,
            WeaponConfiguration? weaponOverride = null,
            string helmetOverride = null, string bodyArmorOverride = null)
        {
            var config = BotConstants.GetConfig(typeId);
            var id = state.AllocateEId();
            var bot = BotEntityState.Create(id, typeId, position, patrolWaypoints);
            if (config.UsesAbilityState) bot.Ability = new BotAbilityState();

            // Tier 4a — bot weapon assembled через same Builder pipeline as player.
            // Build a transient ItemState wrapping the bot's WeaponConfiguration → run it
            // through WeaponSyncSystem.BuildWeaponForItem → composed Stats з Penetration,
            // ArmorDamage, BleedChance, HeadshotMultiplier, etc. (No more hardcoded per-bot
            // stats у BotConstants.)
            // Fallback на App.Instance.CoreDefinitions if registry not passed — match'ить
            // pattern PlayerSpawnSystem.cs which also resolves через App. Tests can override
            // by passing explicit registry.
            // Weapon: roll from the weighted equipment pool if this type provides one,
            // otherwise use the fixed WeaponConfig.
            // A pool entry carries an authored rarity — respect it. The fixed WeaponConfig is
            // Common/Common by construction, so roll each module there instead of shipping every
            // bot with the same grey gun. Types with random mods keep their rarity: it decides the slots.
            var weaponConfig = weaponOverride
                ?? (TryPickWeighted(config.WeaponPool, w => w.Weight, out var rolledWeapon)
                    ? rolledWeapon.Config
                    : config.RandomMods ? config.WeaponConfig : RollModuleRarities(config.WeaponConfig));
            var weaponId   = state.AllocateEId();
            var weaponItem = ItemState.CreateWeapon(weaponId, "Weapon", weaponConfig);
            var registry   = coreDefinitions ?? (App.IsInitialized ? App.Instance.CoreDefinitions : null);
            if (config.RandomMods && weaponOverride == null)
                weaponItem.WeaponConfiguration.Attachments = RollMods(weaponItem, registry);
            bot.Weapon     = WeaponSyncSystem.BuildWeaponForItem(weaponItem, registry, events);

            if (bot.Weapon != null && config.MagazineSize > 0 && weaponOverride == null)
                bot.Weapon.Stats.MagazineSize = config.MagazineSize;
            // The ability sets the pace of a sniper; the gun must be ready for the next shot of a series.
            if (bot.Weapon != null && config.Has(BotBehaviorFlags.Snipe))
                bot.Weapon.Stats.FireInterval =
                    Mathf.Min(bot.Weapon.Stats.FireInterval, config.Abilities.SnipeFollowUpTime * 0.9f);

            // Start on a full magazine, derived rather than authored. Capacity depends on the
            // rolled rarity (and later attachments), so a fixed number in BotConstants can only
            // ever be right for one tier — the pistol's authored 12 sat in a 6-round magazine.
            // This is also where the bot's own first reload would land it (BotCombatSystem).
            if (bot.Weapon != null && bot.Weapon.Stats.MagazineSize > 0)
                bot.Weapon.AmmoInMagazine = bot.Weapon.Stats.MagazineSize;

            bot.Blackboard.MedkitsRemaining = config.MedkitCount;
            // Grenade count: loot-config range (rolled per spawn) takes precedence over the
            // built-in/legacy fixed GrenadeCount. Drives both throwing behaviour and leftover drop.
            bot.Blackboard.GrenadesRemaining = config.GrenadeMaxCount > 0
                ? Random.Range(config.GrenadeMinCount, config.GrenadeMaxCount + 1)
                : config.GrenadeCount;
            // Every enemy carries 0-4 bandages so they're easy to scavenge.
            bot.Blackboard.BandagesRemaining = Random.Range(0, 5);

            // Personality: one dice-roll per spawn so bots of the same type aren't clones.
            // Slow-twitch vs jumpy (reaction), sharp vs sloppy (accuracy), and aggression
            // (burst length/pause, strafe energy) all vary per individual.
            bot.Blackboard.ReactionTimeMult = Random.Range(BotConstants.ReactionTimeMultMin, BotConstants.ReactionTimeMultMax);
            bot.Blackboard.AccuracyMult     = Random.Range(BotConstants.AccuracyMultMin,     BotConstants.AccuracyMultMax);
            bot.Blackboard.Aggression       = Random.Range(BotConstants.AggressionMin,       BotConstants.AggressionMax);
            bot.Blackboard.HeadshotChance   = RollFraction(config.HeadshotChanceMin, config.HeadshotChanceMax);

            state.Bots.Add(bot);
            state.HealthMap[id] = HealthState.Create(config.MaxHp);

            // Armor: pools (when supplied) override the fixed ids and are rolled per spawn;
            // a rolled entry with a null id means "no item" (bare head / no vest). An explicit
            // override from the caller beats both.
            string helmetId = helmetOverride ?? (TryPickWeighted(config.HelmetPool, h => h.Weight, out var rolledHelmet)
                ? rolledHelmet.Id
                : config.HelmetDefinitionId);
            string bodyArmorId = bodyArmorOverride ?? (TryPickWeighted(config.BodyArmorPool, a => a.Weight, out var rolledArmor)
                ? rolledArmor.Id
                : config.BodyArmorDefinitionId);

            if (helmetId != null || bodyArmorId != null)
            {
                var armorSlots = new ArmorSlotState();
                if (helmetId != null)
                {
                    var def = ItemDefinition.Get(helmetId);
                    if (def != null)
                    {
                        armorSlots.Helmet = ArmorState.Create(def.ArmorPoints, def.MaxDurability);
                        armorSlots.Helmet.CurrentDurability =
                            RollFraction(config.HelmetDurabilityMin, config.HelmetDurabilityMax) * def.MaxDurability;
                        armorSlots.HelmetDefinitionId = helmetId;
                    }
                }
                if (bodyArmorId != null)
                {
                    var def = ItemDefinition.Get(bodyArmorId);
                    if (def != null)
                    {
                        armorSlots.BodyArmor = ArmorState.Create(def.ArmorPoints, def.MaxDurability);
                        armorSlots.BodyArmor.CurrentDurability =
                            RollFraction(config.BodyArmorDurabilityMin, config.BodyArmorDurabilityMax) * def.MaxDurability;
                        armorSlots.BodyArmorDefinitionId = bodyArmorId;
                    }
                }
                if (armorSlots.Helmet != null || armorSlots.BodyArmor != null)
                    state.ArmorMap[id] = armorSlots;
            }

            events.BotSpawned(id, position, typeId);
            return bot;
        }

        // Rolls a fraction in [min, max] (clamped to 0..1): armor wear, headshot chance.
        static float RollFraction(float min, float max)
        {
            float lo = Mathf.Clamp01(Mathf.Min(min, max));
            float hi = Mathf.Clamp01(Mathf.Max(min, max));
            return Random.Range(lo, hi);
        }

        /// <summary>
        /// Re-rolls payload and delivery rarity independently (see the weights in
        /// <see cref="BotConstants"/>). The exotic slot is left exactly as authored — bots carry
        /// none today, and an exotic is a designed drop, not a dice roll.
        /// </summary>
        static WeaponConfiguration RollModuleRarities(in WeaponConfiguration config)
        {
            var payload  = new PayloadCoreInstance(config.Payload.DefinitionId, PickRarity(Random.value));
            var delivery = new DeliveryCoreInstance(config.Delivery.DefinitionId, PickRarity(Random.value));

            // AmmoInMagazine is carried over untouched. Rarity only ever goes up from the authored
            // Common, so a bigger composed magazine just means the bot starts it partially loaded.
            return new WeaponConfiguration(payload, delivery, config.Exotic, config.AmmoInMagazine);
        }

        /// <summary>One random compatible mod for every slot the weapon's rarity unlocks.</summary>
        static AttachmentInstance[] RollMods(ItemState weapon, ICoreDefinitionRegistry registry)
        {
            if (registry == null) return null;

            var mods = new List<AttachmentInstance>();
            var candidates = new List<AttachmentDefinition>();
            foreach (AttachmentSlot slot in System.Enum.GetValues(typeof(AttachmentSlot)))
            {
                candidates.Clear();
                foreach (var mod in registry.AllAttachments)
                    if (mod != null && mod.Slot == slot && AttachmentInstallSystem.CanInstall(weapon, mod, registry))
                        candidates.Add(mod);
                if (candidates.Count > 0)
                    mods.Add(new AttachmentInstance(slot, candidates[Random.Range(0, candidates.Count)].Id));
            }
            return mods.ToArray();
        }

        /// <summary>
        /// Maps a 0..1 roll onto the bot weapon rarity distribution. Pure on purpose — the
        /// distribution is the thing worth testing, and it can be checked without touching RNG.
        /// </summary>
        public static RarityTier PickRarity(float roll01)
        {
            float total = BotConstants.BotWeaponCommonWeight
                          + BotConstants.BotWeaponUncommonWeight
                          + BotConstants.BotWeaponRareWeight;
            if (total <= 0f) return RarityTier.Common;

            float r = Mathf.Clamp01(roll01) * total;
            if (r < BotConstants.BotWeaponCommonWeight) return RarityTier.Common;
            if (r < BotConstants.BotWeaponCommonWeight + BotConstants.BotWeaponUncommonWeight)
                return RarityTier.Uncommon;
            return RarityTier.Rare;
        }

        // Weighted random pick over a pool. Returns false (picked = default) when the pool
        // is empty or all weights are non-positive, so callers fall back to fixed config.
        static bool TryPickWeighted<T>(T[] pool, System.Func<T, float> weightOf, out T picked)
        {
            picked = default;
            if (pool == null || pool.Length == 0) return false;

            float total = 0f;
            for (int i = 0; i < pool.Length; i++)
                total += Mathf.Max(0f, weightOf(pool[i]));
            if (total <= 0f) return false;

            float r = Random.value * total;
            for (int i = 0; i < pool.Length; i++)
            {
                r -= Mathf.Max(0f, weightOf(pool[i]));
                if (r <= 0f) { picked = pool[i]; return true; }
            }
            picked = pool[pool.Length - 1]; // float drift guard
            return true;
        }
    }
}
