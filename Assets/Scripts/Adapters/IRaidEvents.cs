using State;
using UnityEngine;

namespace Adapters
{
    public interface IRaidEvents
    {
        void RaidStarted();
        void RaidEnded();
        void PlayerSpawned(EId id);
        void ProjectileSpawned(EId id, Vector3 position, Vector3 direction, float damage,
            string payloadArchetype = null, float chargeRatio = 1f);
        void ProjectileDespawned(EId id);
        void ProjectileHit(EId id, Vector3 position, Vector3 normal, string hitType = "surface",
            PayloadArchetypeKey archetype = PayloadArchetypeKey.Ballistic, Vector3 impactImpulse = default,
            string audioSurface = null);
        void EntityDamaged(EId id, float currentHp, float maxHp, bool isBleed = false);
        void EntityDied(EId id, EId killerId = default,
            Vector3 hitPoint = default, Vector3 hitDirection = default, float damage = 0f,
            bool isHeadshot = false, Vector3 victimVelocity = default);
        void GroundItemSpawned(EId id, Vector3 position, string definitionId);
        void GroundItemDespawned(EId id);

        void BotSpawned(EId id, Vector3 position, string typeId);
        void BotDespawned(EId id);
        void WeaponFired(EId shooterId, Vector3 position, Vector3 direction, string payloadArchetype = null,
            float chargeRatio = 1f, FiringPattern deliveryPattern = FiringPattern.Single);
        void WeaponEquipStarted(string prefabId);
        void WeaponUnequipStarted(string prefabId);
        void WeaponEquipFinished(string prefabId);
        void WeaponReloadStarted(string prefabId, float duration);
        /// <summary>A gun loaded by hand took one more round. The next takes nextDuration, 0 = it was the last.</summary>
        void WeaponRoundLoaded(EId ownerId, Vector3 position, float nextDuration);
        void WeaponReloadFinished(string prefabId);
        void WeaponDryFired(string prefabId);
        void WeaponChargeStarted(string prefabId);
        void WeaponChargeCompleted(string prefabId);
        void WeaponChargeCancelled(string prefabId);

        void GrenadeSpawned(EId id, Vector3 position, Vector3 velocity, GrenadeType type = GrenadeType.Frag);
        void GrenadeExploded(EId id, Vector3 position, GrenadeType type = GrenadeType.Frag);
        void GrenadeDespawned(EId id);

        void MedkitUseStarted();
        void MedkitUseStopped();
        void MedkitCompleted();
        void BandageApplied();
        void ItemPurchased();
        void ItemSold();
        void ItemCrafted();
        void BuildingUpgraded();
        void WeaponBuilt();
        void AttachmentInstalled();
        void AttachmentRemoved();
        void QuestAccepted();
        void QuestClaimed();
        void ProgressionUnlocked();

        void HitConfirmed(bool isKill, bool isHeadshot = false,
            float absorptionRatio = 0f, bool isRicochet = false);

        /// <summary>
        /// Per-target hit event for view-layer feedback (hit flash, future blood spray, decal projection).
        /// Emitted for all hits regardless of projectile owner (HitConfirmed, by contrast,
        /// fires only for player-owned shots and drives crosshair markers).
        /// </summary>
        void EntityHit(EId targetEid, Vector3 hitPoint, Vector3 projectileDirection,
            bool isHeadshot, bool isRicochet, bool isKill, float absorptionRatio,
            PayloadArchetypeKey archetype = PayloadArchetypeKey.Ballistic);
        void StatusEffectApplied(EId entityId, string effectType);
        void StatusEffectRemoved(EId entityId, string effectType);

        void LootableSpawned(EId id, Vector3 position, string typeId);
        void LootableDespawned(EId id);

        void DamageNumberSpawned(Vector3 worldPos, float damage, bool isHeadshot, bool isKill, Vector3 bulletDir,
            float absorptionRatio = 0f, bool isRicochet = false, bool isBleed = false);

        void ArmorBroken(EId entityId, bool isHelmet);
        void ProjectileRicochet(EId projectileId, Vector3 position, Vector3 direction);

        /// <summary>Emitted when a <c>WeaponConfiguration</c> fails to assemble — per D7 ghost-weapon pattern.</summary>
        void WeaponAssemblyFailed(string weaponIdentifier, string reason);
    }
}
