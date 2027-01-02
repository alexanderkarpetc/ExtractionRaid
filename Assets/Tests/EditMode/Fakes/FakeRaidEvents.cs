using Adapters;
using State;
using UnityEngine;

namespace Tests.EditMode.Fakes
{
    public class FakeRaidEvents : IRaidEvents
    {
        public bool PlayerSpawnedCalled;
        public EId SpawnedId;

        public void RaidStarted() { }
        public void RaidEnded() { }

        public void PlayerSpawned(EId id)
        {
            PlayerSpawnedCalled = true;
            SpawnedId = id;
        }

        public void ProjectileSpawned(EId id, Vector3 position, Vector3 direction, float damage,
            string payloadArchetype = null, float chargeRatio = 1f) { }
        public void ProjectileDespawned(EId id) { }
        public void ProjectileHit(EId id, Vector3 position, Vector3 normal, string hitType = "surface",
            PayloadArchetypeKey archetype = PayloadArchetypeKey.Ballistic, Vector3 impactImpulse = default,
            string audioSurface = null) { }

        public bool EntityDamagedCalled;
        public EId EntityDamagedId;
        public bool EntityDiedCalled;
        public EId EntityDiedId;
        public EId EntityDiedKillerId;

        public void EntityDamaged(EId id, float currentHp, float maxHp, bool isBleed = false)
        {
            EntityDamagedCalled = true;
            EntityDamagedId = id;
        }

        public void EntityDied(EId id, EId killerId = default,
            Vector3 hitPoint = default, Vector3 hitDirection = default, float damage = 0f,
            bool isHeadshot = false, Vector3 victimVelocity = default)
        {
            EntityDiedCalled = true;
            EntityDiedId = id;
            EntityDiedKillerId = killerId;
        }

        public bool GroundItemSpawnedCalled;
        public EId GroundItemSpawnedId;
        public bool GroundItemDespawnedCalled;
        public EId GroundItemDespawnedId;

        public void GroundItemSpawned(EId id, Vector3 position, string definitionId)
        {
            GroundItemSpawnedCalled = true;
            GroundItemSpawnedId = id;
        }
        public void GroundItemDespawned(EId id)
        {
            GroundItemDespawnedCalled = true;
            GroundItemDespawnedId = id;
        }

        public bool BotSpawnedCalled;
        public EId BotSpawnedId;
        public string BotSpawnedTypeId;
        public bool BotDespawnedCalled;
        public EId BotDespawnedId;

        public void BotSpawned(EId id, Vector3 position, string typeId)
        {
            BotSpawnedCalled = true;
            BotSpawnedId = id;
            BotSpawnedTypeId = typeId;
        }

        public void BotDespawned(EId id)
        {
            BotDespawnedCalled = true;
            BotDespawnedId = id;
        }
        public bool WeaponFiredCalled;
        public EId WeaponFiredShooterId;
        public void WeaponFired(EId shooterId, Vector3 position, Vector3 direction,
            string payloadArchetype = null, float chargeRatio = 1f,
            FiringPattern deliveryPattern = FiringPattern.Single)
        {
            WeaponFiredCalled = true;
            WeaponFiredShooterId = shooterId;
        }

        public bool WeaponEquipStartedCalled;
        public string WeaponEquipStartedPrefabId;
        public void WeaponEquipStarted(string prefabId)
        {
            WeaponEquipStartedCalled = true;
            WeaponEquipStartedPrefabId = prefabId;
        }

        public bool WeaponUnequipStartedCalled;
        public string WeaponUnequipStartedPrefabId;
        public void WeaponUnequipStarted(string prefabId)
        {
            WeaponUnequipStartedCalled = true;
            WeaponUnequipStartedPrefabId = prefabId;
        }

        public bool WeaponEquipFinishedCalled;
        public string WeaponEquipFinishedPrefabId;
        public void WeaponEquipFinished(string prefabId)
        {
            WeaponEquipFinishedCalled = true;
            WeaponEquipFinishedPrefabId = prefabId;
        }

        public float ReloadDuration;
        public bool WeaponReloadStartedCalled;
        public string WeaponReloadStartedPrefabId;
        public void WeaponReloadStarted(string prefabId, float duration)
        {
            WeaponReloadStartedCalled = true;
            ReloadDuration = duration;
            WeaponReloadStartedPrefabId = prefabId;
        }

        public int RoundsLoaded;
        public void WeaponRoundLoaded(EId ownerId, Vector3 position, float nextDuration) => RoundsLoaded++;

        public bool WeaponReloadFinishedCalled;
        public string WeaponReloadFinishedPrefabId;
        public void WeaponReloadFinished(string prefabId)
        {
            WeaponReloadFinishedCalled = true;
            WeaponReloadFinishedPrefabId = prefabId;
        }

        public bool WeaponDryFiredCalled;
        public string WeaponDryFiredPrefabId;
        public void WeaponDryFired(string prefabId)
        {
            WeaponDryFiredCalled = true;
            WeaponDryFiredPrefabId = prefabId;
        }

        public readonly System.Collections.Generic.List<string> WeaponChargeStartedPrefabs = new();
        public readonly System.Collections.Generic.List<string> WeaponChargeCompletedPrefabs = new();
        public readonly System.Collections.Generic.List<string> WeaponChargeCancelledPrefabs = new();

        public void WeaponChargeStarted(string prefabId)   => WeaponChargeStartedPrefabs.Add(prefabId);
        public void WeaponChargeCompleted(string prefabId) => WeaponChargeCompletedPrefabs.Add(prefabId);
        public void WeaponChargeCancelled(string prefabId) => WeaponChargeCancelledPrefabs.Add(prefabId);

        public bool GrenadeSpawnedCalled;
        public EId GrenadeSpawnedId;
        public Vector3 GrenadeSpawnedVelocity;
        public GrenadeType GrenadeSpawnedType;
        public void GrenadeSpawned(EId id, Vector3 position, Vector3 velocity, GrenadeType type = GrenadeType.Frag)
        {
            GrenadeSpawnedCalled = true;
            GrenadeSpawnedId = id;
            GrenadeSpawnedVelocity = velocity;
            GrenadeSpawnedType = type;
        }

        public bool GrenadeExplodedCalled;
        public EId GrenadeExplodedId;
        public void GrenadeExploded(EId id, Vector3 position, GrenadeType type = GrenadeType.Frag)
        {
            GrenadeExplodedCalled = true;
            GrenadeExplodedId = id;
        }

        public bool GrenadeDespawnedCalled;
        public EId GrenadeDespawnedId;
        public void GrenadeDespawned(EId id)
        {
            GrenadeDespawnedCalled = true;
            GrenadeDespawnedId = id;
        }

        public bool MedkitUseStartedCalled;
        public void MedkitUseStarted() { MedkitUseStartedCalled = true; }

        public bool MedkitUseStoppedCalled;
        public void MedkitUseStopped() { MedkitUseStoppedCalled = true; }
        public int MedkitCompletions;
        public int BandagesApplied;
        public void MedkitCompleted() => MedkitCompletions++;
        public void BandageApplied() => BandagesApplied++;
        public void ItemPurchased() { }
        public void ItemSold() { }
        public void ItemCrafted() { }
        public void BuildingUpgraded() { }
        public void WeaponBuilt() { }
        public void AttachmentInstalled() { }
        public void AttachmentRemoved() { }
        public void QuestAccepted() { }
        public void QuestClaimed() { }
        public void ProgressionUnlocked() { }

        public bool HitConfirmedCalled;
        public bool HitConfirmedIsKill;
        public float HitConfirmedAbsorptionRatio;
        public bool HitConfirmedIsRicochet;
        public void HitConfirmed(bool isKill, bool isHeadshot = false,
            float absorptionRatio = 0f, bool isRicochet = false)
        {
            HitConfirmedCalled = true;
            HitConfirmedIsKill = isKill;
            HitConfirmedAbsorptionRatio = absorptionRatio;
            HitConfirmedIsRicochet = isRicochet;
        }

        public readonly System.Collections.Generic.List<(EId targetEid, Vector3 hitPoint, Vector3 dir,
            bool isHeadshot, bool isRicochet, bool isKill, float absorptionRatio)> EntityHits = new();

        public void EntityHit(EId targetEid, Vector3 hitPoint, Vector3 projectileDirection,
            bool isHeadshot, bool isRicochet, bool isKill, float absorptionRatio,
            PayloadArchetypeKey archetype = PayloadArchetypeKey.Ballistic)
        {
            EntityHits.Add((targetEid, hitPoint, projectileDirection,
                isHeadshot, isRicochet, isKill, absorptionRatio));
        }

        public bool StatusEffectAppliedCalled;
        public string StatusEffectAppliedType;
        public void StatusEffectApplied(EId entityId, string effectType)
        {
            StatusEffectAppliedCalled = true;
            StatusEffectAppliedType = effectType;
        }

        public bool StatusEffectRemovedCalled;
        public string StatusEffectRemovedType;
        public void StatusEffectRemoved(EId entityId, string effectType)
        {
            StatusEffectRemovedCalled = true;
            StatusEffectRemovedType = effectType;
        }

        public bool LootableSpawnedCalled;
        public EId LootableSpawnedId;
        public string LootableSpawnedTypeId;
        public void LootableSpawned(EId id, Vector3 position, string typeId)
        {
            LootableSpawnedCalled = true;
            LootableSpawnedId = id;
            LootableSpawnedTypeId = typeId;
        }

        public bool LootableDespawnedCalled;
        public EId LootableDespawnedId;
        public void LootableDespawned(EId id)
        {
            LootableDespawnedCalled = true;
            LootableDespawnedId = id;
        }

        public void DamageNumberSpawned(Vector3 worldPos, float damage, bool isHeadshot, bool isKill, Vector3 bulletDir,
            float absorptionRatio = 0f, bool isRicochet = false, bool isBleed = false) { }

        public bool ArmorBrokenCalled;
        public EId ArmorBrokenEntityId;
        public bool ArmorBrokenIsHelmet;
        public void ArmorBroken(EId entityId, bool isHelmet)
        {
            ArmorBrokenCalled = true;
            ArmorBrokenEntityId = entityId;
            ArmorBrokenIsHelmet = isHelmet;
        }

        public bool RicochetCalled;
        public EId RicochetProjectileId;
        public void ProjectileRicochet(EId projectileId, Vector3 position, Vector3 direction)
        {
            RicochetCalled = true;
            RicochetProjectileId = projectileId;
        }

        public readonly System.Collections.Generic.List<(string weaponId, string reason)> WeaponAssemblyFailures = new();

        public void WeaponAssemblyFailed(string weaponIdentifier, string reason)
        {
            WeaponAssemblyFailures.Add((weaponIdentifier, reason));
        }
    }
}
