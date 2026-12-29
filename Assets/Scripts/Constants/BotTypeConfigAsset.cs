using System;
using System.Collections.Generic;
using State;
using UnityEngine;
using UnityEngine.Serialization;

namespace Constants
{
    public enum BotEquipmentSource
    {
        // Use the weapon + armor configured directly on this asset.
        FromThisConfig,
        // Roll weapon + armor from the assigned Equipment config's weighted pools.
        RandomFromEquipment,
    }

    [CreateAssetMenu(fileName = "BotTypeConfig", menuName = "Bots/Bot Type Config")]
    public class BotTypeConfigAsset : ScriptableObject
    {
        [Serializable]
        public class EscortEntry
        {
            public BotTypeConfigAsset config;
            [Min(1)] public int count = 1;
        }

        [Header("Identity")]
        [SerializeField] string _typeId = "Scav";
        [SerializeField] string _shellPrefabId = "BotShell";

        [Header("Visuals")]
        [Tooltip("CharacterBody prefab instantiated under the bot shell. Direct reference — bypasses Resources.Load when set.")]
        [SerializeField] GameObject _bodyPrefab;

        // ── Loadout (weapon + armor). Drawn by BotTypeConfigAssetEditor, which shows the
        // inline fields below only when EquipmentSource == FromThisConfig, and the Equipment
        // config link only when RandomFromEquipment. Headers come from the editor. ──────────
        [Tooltip("FromThisConfig: this bot uses the weapon + armor set directly below. " +
                 "RandomFromEquipment: each bot rolls its weapon + armor from the Equipment config.")]
        [FormerlySerializedAs("_weaponSource")]
        [SerializeField] BotEquipmentSource _equipmentSource = BotEquipmentSource.FromThisConfig;

        [Tooltip("Shared equipment pools (weapon / helmet / armor) rolled per spawn. Used when " +
                 "Equipment Source is RandomFromEquipment.")]
        [SerializeField] BotEquipmentConfigAsset _equipment;

        [Tooltip("Payload core — the projectile/ammo nature (Ballistic, Laser, ...). Drives damage, " +
                 "penetration, bleed, headshot multiplier. Leave null to fall back to Ballistic Round.")]
        [SerializeField] PayloadCoreDefinition _payload;
        [Tooltip("Delivery core — the firing mechanism (Single-Action, Auto, Scatter, ...). Drives fire " +
                 "rate, spread, magazine size, recoil. Leave null to fall back to Auto.")]
        [SerializeField] DeliveryCoreDefinition _delivery;
        [Tooltip("Optional Exotic mod. Leave null for none.")]
        [SerializeField] ExoticModDefinition _exotic;
        [Tooltip("Rarity tier applied to both cores (visual-only until per-tier stats are authored).")]
        [SerializeField] RarityTier _weaponRarity = RarityTier.Common;
        [Tooltip("Rounds loaded in the magazine at spawn.")]
        [SerializeField] int _magazineAmmo = 30;
        [Tooltip("Magazine capacity while this bot holds the weapon, mods included. 0 = the weapon's own. " +
                 "The gun it drops keeps its normal capacity.")]
        [Min(0)]
        [SerializeField] int _magazineSize;
        [Tooltip("Fill every mod slot unlocked by the weapon rarity with a random compatible mod. " +
                 "Also keeps Weapon Rarity as authored instead of rolling it per spawn.")]
        [SerializeField] bool _randomMods;

        [Tooltip("Helmet worn (and dropped on death). (None) for a bare head.")]
        [ItemIdPicker(ItemSlotType.Helmet)]
        [SerializeField] string _helmetDefinitionId;
        [Tooltip("Body armor worn (and dropped on death). (None) for no vest.")]
        [ItemIdPicker(ItemSlotType.BodyArmor)]
        [SerializeField] string _bodyArmorDefinitionId;

        [Tooltip("Helmet durability at spawn/drop as a fraction of its max (x = min, y = max). " +
                 "(1,1) = pristine; lower it to model a bot that's already been shot.")]
        [SerializeField] Vector2 _helmetDurability = Vector2.one;
        [Tooltip("Body armor durability at spawn/drop as a fraction of its max (x = min, y = max). " +
                 "(1,1) = pristine.")]
        [SerializeField] Vector2 _bodyArmorDurability = Vector2.one;

        [Header("Loot")]
        [Tooltip("Optional loot table — what this bot drops beyond its weapon and armor " +
                 "(ammo mix, specific items, category loot). Leave null for the default drop.")]
        [SerializeField] BotLootConfigAsset _loot;

        [Header("Health")]
        [SerializeField] float _maxHp = 100f;
        [SerializeField] float _healAmount = 0f;
        [SerializeField] float _healThreshold = 0f;
        [SerializeField] float _healCooldown = 0f;
        [SerializeField] float _emergencyHealThreshold = 0.3f;
        [SerializeField] float _emergencyHealDelay = 1.5f;
        [SerializeField] float _emergencyHealCooldown = 8f;
        [SerializeField] float _healSafeDelay = 3f;
        [SerializeField] float _healSafeEnemyDistance = 10f;
        [SerializeField] int _medkitCount = 0;

        [Header("Movement")]
        [SerializeField] float _moveSpeed = 4f;
        [SerializeField] float _patrolSpeed = 2f;
        [SerializeField] float _chaseSpeed = 5f;

        [Header("Perception")]
        [SerializeField] float _visionRange = 30f;
        [SerializeField] float _visionAngle = 120f;
        [SerializeField] float _hearingRange = 6f;
        [SerializeField] float _targetMemoryDuration = 8f;

        [Header("Combat")]
        [SerializeField] float _reactionTime = 0.5f;
        [SerializeField] float _accuracy = 0.6f;
        [SerializeField] float _engageRange = 20f;
        [Tooltip("Chance (0..1) that a bullet hitting the player counts as a headshot (x = min, y = max). " +
                 "Each bot rolls its own value at spawn. Raise it for stronger types; (0,0) = never.")]
        [SerializeField] Vector2 _headshotChance = new(0.05f, 0.1f);

        [Header("Dodge")]
        [SerializeField] float _dodgeCooldown = 0f;

        [Header("Grenade (combat tuning — carried count lives in the Loot config)")]
        [SerializeField] float _grenadeCooldown = 0f;
        [SerializeField] float _grenadeMinThrowDist = 5f;

        [Header("Melee")]
        [SerializeField] float _meleeAttackRadius = 1.5f;
        [SerializeField] float _meleeAttackDamage = 10f;
        [SerializeField] float _meleeAttackCooldown = 1f;

        [Header("Behavior")]
        [SerializeField] BotBehaviorFlags _behaviors = BotBehaviorFlags.Patrol | BotBehaviorFlags.Chase | BotBehaviorFlags.Shoot;

        [Header("Boss")]
        [Tooltip("Bots that spawn together with this one and follow it. Give their type the Escort behavior.")]
        [SerializeField] EscortEntry[] _escort;
        [Tooltip("Tuning of the boss abilities enabled in Behaviors.")]
        [SerializeField] BotAbilityConfig _abilities = new();

        public string TypeId => _typeId;
        public GameObject BodyPrefab => _bodyPrefab;

        public BotTypeConfig ToBotTypeConfig()
        {
            // Equipment Source governs weapon AND armor together: RandomFromEquipment rolls
            // both from the Equipment config's pools; FromThisConfig uses the inline fields.
            bool useEquipment = _equipment != null && _equipmentSource == BotEquipmentSource.RandomFromEquipment;
            WeightedWeapon[] weaponPool    = useEquipment ? _equipment.BuildWeaponPool()    : null;
            WeightedId[]     helmetPool    = useEquipment ? _equipment.BuildHelmetPool()    : null;
            WeightedId[]     bodyArmorPool = useEquipment ? _equipment.BuildBodyArmorPool() : null;

            // Loot table (optional). Null asset → null rules → LootSystem uses the legacy default drop.
            AmmoLootRule?      ammoLoot        = _loot != null ? _loot.BuildAmmoRule()      : (AmmoLootRule?)null;
            ItemCountRule[]    guaranteedItems = _loot != null ? _loot.BuildItemRules()     : null;
            CategoryLootRule[] categoryLoot    = _loot != null ? _loot.BuildCategoryRules() : null;

            // Grenades the bot carries (thrown in combat + dropped as leftovers) — count lives
            // in the loot config. 0..0 when no loot config, so asset bots carry none by default.
            int grenadeMin = _loot != null ? _loot.grenadeMinCount : 0;
            int grenadeMax = _loot != null ? _loot.grenadeMaxCount : 0;

            // Armor wear: pooled armor takes the range from the equipment asset, inline armor
            // from this asset. Fraction of the item's max durability at spawn/drop.
            Vector2 helmetDur = useEquipment ? _equipment.HelmetDurabilityRange : _helmetDurability;
            Vector2 bodyDur   = useEquipment ? _equipment.BodyArmorDurabilityRange : _bodyArmorDurability;

            return new BotTypeConfig(
                typeId: _typeId,
                prefabId: _shellPrefabId,
                weaponConfig: BuildWeaponConfig(),
                bodyPrefabId: _bodyPrefab != null ? _bodyPrefab.name : "CharacterBody",
                maxHp: _maxHp,
                healAmount: _healAmount,
                healThreshold: _healThreshold,
                healCooldown: _healCooldown,
                emergencyHealThreshold: _emergencyHealThreshold,
                emergencyHealDelay: _emergencyHealDelay,
                emergencyHealCooldown: _emergencyHealCooldown,
                healSafeDelay: _healSafeDelay,
                healSafeEnemyDistance: _healSafeEnemyDistance,
                medkitCount: _medkitCount,
                moveSpeed: _moveSpeed,
                patrolSpeed: _patrolSpeed,
                chaseSpeed: _chaseSpeed,
                visionRange: _visionRange,
                visionAngle: _visionAngle,
                hearingRange: _hearingRange,
                targetMemoryDuration: _targetMemoryDuration,
                reactionTime: _reactionTime,
                accuracy: _accuracy,
                engageRange: _engageRange,
                dodgeCooldown: _dodgeCooldown,
                grenadeCooldown: _grenadeCooldown,
                grenadeMinThrowDist: _grenadeMinThrowDist,
                meleeAttackRadius: _meleeAttackRadius,
                meleeAttackDamage: _meleeAttackDamage,
                meleeAttackCooldown: _meleeAttackCooldown,
                helmetDefinitionId: string.IsNullOrEmpty(_helmetDefinitionId) ? null : _helmetDefinitionId,
                bodyArmorDefinitionId: string.IsNullOrEmpty(_bodyArmorDefinitionId) ? null : _bodyArmorDefinitionId,
                behaviors: _behaviors,
                weaponPool: weaponPool,
                helmetPool: helmetPool,
                bodyArmorPool: bodyArmorPool,
                ammoLoot: ammoLoot,
                guaranteedItems: guaranteedItems,
                categoryLoot: categoryLoot,
                grenadeMinCount: grenadeMin,
                grenadeMaxCount: grenadeMax,
                helmetDurabilityMin: helmetDur.x,
                helmetDurabilityMax: helmetDur.y,
                bodyArmorDurabilityMin: bodyDur.x,
                bodyArmorDurabilityMax: bodyDur.y,
                headshotChanceMin: _headshotChance.x,
                headshotChanceMax: _headshotChance.y,
                randomMods: _randomMods,
                magazineSize: _magazineSize,
                abilities: _abilities,
                escort: BuildEscortRules());
        }

        EscortRule[] BuildEscortRules()
        {
            if (_escort == null) return null;
            var rules = new List<EscortRule>(_escort.Length);
            foreach (var entry in _escort)
                if (entry?.config != null && entry.count > 0)
                    rules.Add(new EscortRule(entry.config.TypeId, entry.count));
            return rules.Count > 0 ? rules.ToArray() : null;
        }

        WeaponConfiguration BuildWeaponConfig() =>
            ComposeWeapon(_payload, _delivery, _exotic, _weaponRarity, _magazineAmmo);

        /// <summary>
        /// Composes a <see cref="WeaponConfiguration"/> from Payload + Delivery cores — the same
        /// assembly the player's Weapon Builder produces, so bot weapon stats flow through the
        /// identical pipeline. Null cores fall back to a plain Ballistic + Auto rifle so a
        /// half-authored asset still spawns a functional bot. Shared by this asset and
        /// <see cref="BotEquipmentConfigAsset"/> so the fallback logic lives in one place.
        /// </summary>
        public static WeaponConfiguration ComposeWeapon(
            PayloadCoreDefinition payload, DeliveryCoreDefinition delivery,
            ExoticModDefinition exotic, RarityTier rarity, int magazineAmmo)
        {
            string payloadId  = payload  != null ? payload.Id  : "BallisticRound";
            string deliveryId = delivery != null ? delivery.Id : "Auto";
            ExoticModInstance? exoticInstance = exotic != null
                ? new ExoticModInstance(exotic.Id)
                : (ExoticModInstance?)null;

            return new WeaponConfiguration(
                payload:        new PayloadCoreInstance(payloadId, rarity),
                delivery:       new DeliveryCoreInstance(deliveryId, rarity),
                exotic:         exoticInstance,
                ammoInMagazine: magazineAmmo);
        }

        public void ApplyToRegistry()
        {
            RegisterType();
            if (_escort == null) return;
            foreach (var entry in _escort)
                if (entry?.config != null)
                    entry.config.RegisterType();
        }

        void RegisterType()
        {
            BotConstants.RegisterOrOverride(ToBotTypeConfig());
            if (_bodyPrefab != null)
                BotConstants.SetBodyPrefabOverride(_typeId, _bodyPrefab);
        }
    }
}
