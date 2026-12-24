using System;
using Adapters;
using Constants;
using State;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Systems
{
    /// <summary>Random arena guns: weak and medium for players, strong for crates and lucky bots.</summary>
    public static class ArenaLoadoutSystem
    {
        static readonly string[] Payloads = { "BallisticRound", "LaserCharge" };
        static readonly string[] Deliveries = { "Auto", "SingleAction", "Scatter", "LeverAction" };

        public static RarityTier PickStarterRarity(float roll01)
            => roll01 < 0.5f ? RarityTier.Common : RarityTier.Uncommon;

        public static RarityTier PickCoolRarity(float roll01)
        {
            float roll = Mathf.Clamp01(roll01) * (ArenaConstants.RareWeight
                + ArenaConstants.EpicWeight + ArenaConstants.LegendaryWeight);
            if (roll < ArenaConstants.RareWeight) return RarityTier.Rare;
            if (roll < ArenaConstants.RareWeight + ArenaConstants.EpicWeight) return RarityTier.Epic;
            return RarityTier.Legendary;
        }

        public static bool IsCool(in WeaponConfiguration weapon)
            => weapon.Payload.Rarity >= RarityTier.Rare || weapon.Delivery.Rarity >= RarityTier.Rare;

        public static WeaponConfiguration RollStarterWeapon(ICoreDefinitionRegistry registry,
            string exceptDelivery = null)
        {
            return Build(registry, Pick(Payloads), PickStarterRarity(Random.value),
                PickDelivery(exceptDelivery), PickStarterRarity(Random.value));
        }

        public static WeaponConfiguration RollCoolWeapon(ICoreDefinitionRegistry registry)
        {
            return Build(registry, Pick(Payloads), PickCoolRarity(Random.value),
                Pick(Deliveries), PickCoolRarity(Random.value));
        }

        /// <summary>Replaces everything the player carries with two guns, ammo and meds.</summary>
        public static void FillPlayer(InventoryState inventory, ICoreDefinitionRegistry registry,
            Func<EId> allocateId)
        {
            inventory.ClearAll();

            var first = RollStarterWeapon(registry);
            var second = RollStarterWeapon(registry, first.Delivery.DefinitionId);
            inventory.WeaponSlots[0] = ItemState.CreateWeapon(allocateId(), "Weapon", first);
            inventory.WeaponSlots[1] = ItemState.CreateWeapon(allocateId(), "Weapon", second);

            inventory.Backpack[0] = ItemState.Create(allocateId(), "Medkit");
            inventory.Backpack[1] = ItemState.Create(allocateId(), "Bandage", 3);
            inventory.QuickSlotBindings[0] = 0;
            inventory.QuickSlotBindings[1] = 1;

            AddAmmo(inventory, registry, in first, ArenaConstants.SpareMagazines, allocateId);
            AddAmmo(inventory, registry, in second, ArenaConstants.SpareMagazines, allocateId);
            inventory.Version++;
        }

        public static void AddAmmo(InventoryState inventory, ICoreDefinitionRegistry registry,
            in WeaponConfiguration weapon, int magazines, Func<EId> allocateId)
        {
            var ammoId = AmmoCatalog.CaliberOf(
                registry?.GetPayload(weapon.Payload.DefinitionId)?.AmmoType, weapon.Delivery.DefinitionId);
            if (string.IsNullOrEmpty(ammoId)) return;

            int count = Mathf.Max(ArenaConstants.MinSpareAmmo, weapon.AmmoInMagazine * magazines);
            InventorySystem.AddToBackpack(inventory, ammoId, count, allocateId);
        }

        static WeaponConfiguration Build(ICoreDefinitionRegistry registry, string payloadId,
            RarityTier payloadRarity, string deliveryId, RarityTier deliveryRarity)
        {
            if (registry == null || !registry.TryGetPayload(payloadId, out var payload))
            {
                payloadId = Payloads[0];
                payload = registry?.GetPayload(payloadId);
            }
            var delivery = registry?.GetDelivery(deliveryId);

            int magazine = payload != null && delivery != null
                ? WeaponStatComposer.Compose(payload, payloadRarity, delivery, deliveryRarity).MagazineSize
                : 0;

            return new WeaponConfiguration(
                new PayloadCoreInstance(payloadId, payloadRarity),
                new DeliveryCoreInstance(deliveryId, deliveryRarity),
                null, magazine);
        }

        static string PickDelivery(string except)
        {
            int index = Random.Range(0, Deliveries.Length);
            return Deliveries[index] == except
                ? Deliveries[(index + Random.Range(1, Deliveries.Length)) % Deliveries.Length]
                : Deliveries[index];
        }

        static string Pick(string[] ids) => ids[Random.Range(0, ids.Length)];
    }
}
