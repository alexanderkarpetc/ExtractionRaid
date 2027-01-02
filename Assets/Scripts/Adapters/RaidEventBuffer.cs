using System.Collections.Generic;
using State;
using UnityEngine;

namespace Adapters
{
    public enum RaidEventType : byte
    {
        RaidStarted,
        RaidEnded,
        PlayerSpawned,
        ProjectileSpawned,
        ProjectileDespawned,
        EntityDamaged,
        EntityDied,
        GroundItemSpawned,
        GroundItemDespawned,
        BotSpawned,
        BotDespawned,
        WeaponFired,
        WeaponEquipStarted,
        WeaponUnequipStarted,
        WeaponEquipFinished,
        WeaponReloadStarted,
        WeaponReloadFinished,
        WeaponDryFired,
        GrenadeSpawned,
        GrenadeExploded,
        GrenadeDespawned,
        ProjectileHit,
        MedkitUseStarted,
        MedkitUseStopped,
        HitConfirmed,
        StatusEffectApplied,
        StatusEffectRemoved,
        LootableSpawned,
        LootableDespawned,
        DamageNumber,
        ArmorBroken,
        ProjectileRicochet,
        WeaponAssemblyFailed,
        WeaponChargeStarted,
        WeaponChargeCompleted,
        WeaponChargeCancelled,
        EntityHit,
        PlayerDespawned,
        LootTaken,
        LootTakenAll,
        LootDropped,
        LootDeposited,
        ItemMoved,
        StackSplit,
        StacksMerged,
        InventorySorted,
        ArmorEquipped,
        ArmorUnequipped,
        InventoryWeaponEquipped,
        InventoryWeaponUnequipped,
        ItemSold,
        ItemPurchased,
        MedkitCompleted,
        BandageApplied,
        ItemCrafted,
        BuildingUpgraded,
        PurchaseRejected,
        CraftRejected,
        WeaponBuilt,
        AttachmentInstalled,
        AttachmentRemoved,
        QuestAccepted,
        QuestClaimed,
        ProgressionUnlocked,
        WorkbenchRejected,
        QuestRejected,
        ProgressionRejected,
        WeaponRoundLoaded,
    }

    public struct RaidEvent
    {
        public RaidEventType Type;
        public EId Id;
        public EId KillerId;
        public Vector3 Position;
        public Vector3 Direction;
        public Vector3 Velocity;
        public Vector3 ImpactImpulse;
        public float ReloadDuration;
        public float CurrentHp;
        public float MaxHp;
        public float Damage;
        public string StringPayload;
        public string StringPayload2;
        // Delivery firing pattern для WeaponFired event — let CameraShakePresenter and other
        // view consumers dispatch per-archetype без читання WeaponEntityState.
        public FiringPattern DeliveryPattern;
        // Payload archetype (A2) для ProjectileHit + EntityHit events — drives per-payload
        // impact VFX swap, blood-decal suppression, rim-flash tint.
        public PayloadArchetypeKey Archetype;
        public GrenadeType Grenade; // GrenadeSpawned, GrenadeExploded
        // Arena: came from another peer. Views react to it as usual, but it is neither
        // sent back nor allowed to create authoritative results such as loot.
        public bool IsReplicated;
    }

    public class RaidEventBuffer : IRaidEvents
    {
        readonly List<RaidEvent> _events = new();

        public IReadOnlyList<RaidEvent> All => _events;

        public void ItemPurchased() => _events.Add(new RaidEvent { Type = RaidEventType.ItemPurchased });
        public void ItemSold() => _events.Add(new RaidEvent { Type = RaidEventType.ItemSold });
        public void ItemCrafted() => _events.Add(new RaidEvent { Type = RaidEventType.ItemCrafted });
        public void BuildingUpgraded() => _events.Add(new RaidEvent { Type = RaidEventType.BuildingUpgraded });
        public void WeaponBuilt() => _events.Add(new RaidEvent { Type = RaidEventType.WeaponBuilt });
        public void AttachmentInstalled() => _events.Add(new RaidEvent { Type = RaidEventType.AttachmentInstalled });
        public void AttachmentRemoved() => _events.Add(new RaidEvent { Type = RaidEventType.AttachmentRemoved });
        public void QuestAccepted() => _events.Add(new RaidEvent { Type = RaidEventType.QuestAccepted });
        public void QuestClaimed() => _events.Add(new RaidEvent { Type = RaidEventType.QuestClaimed });
        public void ProgressionUnlocked() => _events.Add(new RaidEvent { Type = RaidEventType.ProgressionUnlocked });

        // Partial pickup is a success even when the ground item survives.
        public bool ConfirmLootTake(bool moved, bool batch = false)
        {
            if (moved)
                _events.Add(new RaidEvent { Type = batch ? RaidEventType.LootTakenAll : RaidEventType.LootTaken });
            return moved;
        }

        public void LootDropped(Vector3 position) =>
            _events.Add(new RaidEvent { Type = RaidEventType.LootDropped, Position = position });

        public void RaidStarted()
        {
            _events.Add(new RaidEvent { Type = RaidEventType.RaidStarted });
        }

        public void RaidEnded()
        {
            _events.Add(new RaidEvent { Type = RaidEventType.RaidEnded });
        }

        public void PlayerSpawned(EId id)
        {
            _events.Add(new RaidEvent { Type = RaidEventType.PlayerSpawned, Id = id });
        }

        public void PlayerDespawned(EId id)
        {
            _events.Add(new RaidEvent { Type = RaidEventType.PlayerDespawned, Id = id });
        }

        public void Append(in RaidEvent raidEvent)
        {
            _events.Add(raidEvent);
        }

        public void ProjectileSpawned(EId id, Vector3 position, Vector3 direction, float damage,
            string payloadArchetype = null, float chargeRatio = 1f)
        {
            _events.Add(new RaidEvent
            {
                Type = RaidEventType.ProjectileSpawned,
                Id = id,
                Position = position,
                Direction = direction,
                Damage = damage,
                CurrentHp = chargeRatio, // Charge level (0..1) — read by BeamFlashPresenter for VFX scaling
                StringPayload = payloadArchetype,
            });
        }

        public void ProjectileDespawned(EId id)
        {
            _events.Add(new RaidEvent { Type = RaidEventType.ProjectileDespawned, Id = id });
        }

        public void ProjectileHit(EId id, Vector3 position, Vector3 normal, string hitType = "surface",
            PayloadArchetypeKey archetype = PayloadArchetypeKey.Ballistic, Vector3 impactImpulse = default,
            string audioSurface = null)
        {
            _events.Add(new RaidEvent
            {
                Type = RaidEventType.ProjectileHit,
                Id = id,
                Position = position,
                Direction = normal,
                ImpactImpulse = impactImpulse,
                StringPayload = hitType,
                StringPayload2 = audioSurface,
                Archetype = archetype,
            });
        }

        public void EntityDamaged(EId id, float currentHp, float maxHp, bool isBleed = false)
        {
            _events.Add(new RaidEvent
            {
                Type = RaidEventType.EntityDamaged,
                KillerId = new EId(isBleed ? 2 : 0), // same bleed bit as DamageNumberSpawned
                Id = id,
                CurrentHp = currentHp,
                MaxHp = maxHp,
            });
        }

        public void EntityDied(EId id, EId killerId = default,
            Vector3 hitPoint = default, Vector3 hitDirection = default, float damage = 0f,
            bool isHeadshot = false, Vector3 victimVelocity = default)
        {
            _events.Add(new RaidEvent
            {
                Type = RaidEventType.EntityDied,
                Id = id,
                KillerId = killerId,
                Position = hitPoint,
                Direction = hitDirection,
                Velocity = victimVelocity,
                Damage = damage,
                MaxHp = isHeadshot ? 1f : 0f, // pack — Ragdoll consumes це
            });
        }

        public void GroundItemSpawned(EId id, Vector3 position, string definitionId)
        {
            _events.Add(new RaidEvent
            {
                Type = RaidEventType.GroundItemSpawned,
                Id = id,
                Position = position,
                StringPayload = definitionId,
            });
        }

        public void GroundItemDespawned(EId id)
        {
            _events.Add(new RaidEvent { Type = RaidEventType.GroundItemDespawned, Id = id });
        }

        public void BotSpawned(EId id, Vector3 position, string typeId)
        {
            _events.Add(new RaidEvent
            {
                Type = RaidEventType.BotSpawned,
                Id = id,
                Position = position,
                StringPayload = typeId,
            });
        }

        public void BotDespawned(EId id)
        {
            _events.Add(new RaidEvent { Type = RaidEventType.BotDespawned, Id = id });
        }

        public void WeaponFired(EId shooterId, Vector3 position, Vector3 direction, string payloadArchetype = null,
            float chargeRatio = 1f, FiringPattern deliveryPattern = FiringPattern.Single)
        {
            _events.Add(new RaidEvent
            {
                Type = RaidEventType.WeaponFired,
                Id = shooterId,
                Position = position,
                Direction = direction,
                Damage = chargeRatio, // 0..1 charge level — used by BeamFlashPresenter for VFX scaling
                StringPayload = payloadArchetype,
                DeliveryPattern = deliveryPattern,
            });
        }

        public void WeaponEquipStarted(string prefabId)
        {
            _events.Add(new RaidEvent
            {
                Type = RaidEventType.WeaponEquipStarted,
                StringPayload = prefabId,
            });
        }

        public void WeaponUnequipStarted(string prefabId)
        {
            _events.Add(new RaidEvent
            {
                Type = RaidEventType.WeaponUnequipStarted,
                StringPayload = prefabId,
            });
        }

        public void WeaponEquipFinished(string prefabId)
        {
            _events.Add(new RaidEvent
            {
                Type = RaidEventType.WeaponEquipFinished,
                StringPayload = prefabId,
            });
        }

        public void WeaponReloadStarted(string prefabId, float duration)
        {
            _events.Add(new RaidEvent
            {
                Type = RaidEventType.WeaponReloadStarted,
                ReloadDuration = duration,
                StringPayload = prefabId,
            });
        }

        public void WeaponRoundLoaded(EId ownerId, Vector3 position, float nextDuration)
        {
            _events.Add(new RaidEvent
            {
                Type = RaidEventType.WeaponRoundLoaded,
                Id = ownerId,
                Position = position,
                ReloadDuration = nextDuration,
            });
        }

        public void WeaponReloadFinished(string prefabId)
        {
            _events.Add(new RaidEvent
            {
                Type = RaidEventType.WeaponReloadFinished,
                StringPayload = prefabId,
            });
        }

        public void WeaponDryFired(string prefabId)
        {
            _events.Add(new RaidEvent
            {
                Type = RaidEventType.WeaponDryFired,
                StringPayload = prefabId,
            });
        }

        public void GrenadeSpawned(EId id, Vector3 position, Vector3 velocity, GrenadeType type = GrenadeType.Frag)
        {
            _events.Add(new RaidEvent
            {
                Type = RaidEventType.GrenadeSpawned,
                Grenade = type,
                Id = id,
                Position = position,
                Direction = velocity,
            });
        }

        public void GrenadeExploded(EId id, Vector3 position, GrenadeType type = GrenadeType.Frag)
        {
            _events.Add(new RaidEvent
            {
                Type = RaidEventType.GrenadeExploded,
                Grenade = type,
                Id = id,
                Position = position,
            });
        }

        public void GrenadeDespawned(EId id)
        {
            _events.Add(new RaidEvent { Type = RaidEventType.GrenadeDespawned, Id = id });
        }

        public void MedkitUseStarted()
        {
            _events.Add(new RaidEvent { Type = RaidEventType.MedkitUseStarted });
        }

        public void MedkitUseStopped()
        {
            _events.Add(new RaidEvent { Type = RaidEventType.MedkitUseStopped });
        }

        public void MedkitCompleted() => _events.Add(new RaidEvent { Type = RaidEventType.MedkitCompleted });
        public void BandageApplied() => _events.Add(new RaidEvent { Type = RaidEventType.BandageApplied });

        public void HitConfirmed(bool isKill, bool isHeadshot = false,
            float absorptionRatio = 0f, bool isRicochet = false)
        {
            _events.Add(new RaidEvent
            {
                Type = RaidEventType.HitConfirmed,
                Damage = isKill ? 1f : 0f,
                Direction = new Vector3(isHeadshot ? 1f : 0f, 0f, 0f),
                CurrentHp = absorptionRatio,
                MaxHp = isRicochet ? 1f : 0f,
            });
        }

        public void StatusEffectApplied(EId entityId, string effectType)
        {
            _events.Add(new RaidEvent
            {
                Type = RaidEventType.StatusEffectApplied,
                Id = entityId,
                StringPayload = effectType,
            });
        }

        public void StatusEffectRemoved(EId entityId, string effectType)
        {
            _events.Add(new RaidEvent
            {
                Type = RaidEventType.StatusEffectRemoved,
                Id = entityId,
                StringPayload = effectType,
            });
        }

        public void LootableSpawned(EId id, Vector3 position, string typeId)
        {
            _events.Add(new RaidEvent
            {
                Type = RaidEventType.LootableSpawned,
                Id = id,
                Position = position,
                StringPayload = typeId,
            });
        }

        public void LootableDespawned(EId id)
        {
            _events.Add(new RaidEvent { Type = RaidEventType.LootableDespawned, Id = id });
        }

        public void DamageNumberSpawned(Vector3 worldPos, float damage, bool isHeadshot, bool isKill, Vector3 bulletDir,
            float absorptionRatio = 0f, bool isRicochet = false, bool isBleed = false)
        {
            _events.Add(new RaidEvent
            {
                Type = RaidEventType.DamageNumber,
                Position = worldPos,
                Damage = damage,
                // Pack flags into CurrentHp/MaxHp to free Direction for bullet dir
                CurrentHp = isHeadshot ? 1f : 0f,
                MaxHp = isKill ? 1f : 0f,
                Direction = new Vector3(bulletDir.x, bulletDir.y, bulletDir.z),
                // Pack absorptionRatio into Id.Value (reuse unused field for DamageNumber events)
                Id = new EId(Mathf.RoundToInt(absorptionRatio * 1000f)),
                // Bit-pack v2 flags into KillerId.Value: bit 0 = ricochet, bit 1 = bleed.
                KillerId = new EId((isRicochet ? 1 : 0) | (isBleed ? 2 : 0)),
            });
        }

        public void ArmorBroken(EId entityId, bool isHelmet)
        {
            _events.Add(new RaidEvent
            {
                Type = RaidEventType.ArmorBroken,
                Id = entityId,
                Damage = isHelmet ? 1f : 0f,
            });
        }

        public void ProjectileRicochet(EId projectileId, Vector3 position, Vector3 direction)
        {
            _events.Add(new RaidEvent
            {
                Type = RaidEventType.ProjectileRicochet,
                Id = projectileId,
                Position = position,
                Direction = direction,
            });
        }

        public void WeaponAssemblyFailed(string weaponIdentifier, string reason)
        {
            _events.Add(new RaidEvent
            {
                Type           = RaidEventType.WeaponAssemblyFailed,
                StringPayload  = weaponIdentifier,
                StringPayload2 = reason,
            });
        }

        public void WeaponChargeStarted(string prefabId)
        {
            _events.Add(new RaidEvent { Type = RaidEventType.WeaponChargeStarted, StringPayload = prefabId });
        }

        public void WeaponChargeCompleted(string prefabId)
        {
            _events.Add(new RaidEvent { Type = RaidEventType.WeaponChargeCompleted, StringPayload = prefabId });
        }

        public void WeaponChargeCancelled(string prefabId)
        {
            _events.Add(new RaidEvent { Type = RaidEventType.WeaponChargeCancelled, StringPayload = prefabId });
        }

        public void EntityHit(EId targetEid, Vector3 hitPoint, Vector3 projectileDirection,
            bool isHeadshot, bool isRicochet, bool isKill, float absorptionRatio,
            PayloadArchetypeKey archetype = PayloadArchetypeKey.Ballistic)
        {
            // Packing convention для EntityHit:
            //   Id           = targetEid
            //   Position     = hitPoint
            //   Direction    = projectileDirection
            //   Damage       = absorptionRatio (0..1)
            //   CurrentHp    = isHeadshot ? 1 : 0
            //   MaxHp        = isKill ? 1 : 0
            //   KillerId.Value = isRicochet ? 1 : 0
            //   Archetype    = payload (Ballistic/Laser) for rim-flash tint + decal swap
            _events.Add(new RaidEvent
            {
                Type      = RaidEventType.EntityHit,
                Id        = targetEid,
                Position  = hitPoint,
                Direction = projectileDirection,
                Damage    = absorptionRatio,
                CurrentHp = isHeadshot ? 1f : 0f,
                MaxHp     = isKill     ? 1f : 0f,
                Archetype = archetype,
                KillerId  = new EId(isRicochet ? 1 : 0),
            });
        }

        public void Clear()
        {
            _events.Clear();
        }
    }
}
