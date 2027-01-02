using System;
using System.Collections.Generic;
using Constants;
using State;

namespace Systems
{
    /// <summary>
    /// Which weapon rarity the Weapon Builder can make: its level unlocks one tier each, and every tier
    /// above Common costs materials on top of the modules, different for each gun.
    /// </summary>
    public static class WeaponRaritySystem
    {
        static readonly BuildingIngredient[] Free = Array.Empty<BuildingIngredient>();

        // Rows are Uncommon to Legendary. A gun pays its delivery row plus its payload row, so every gun
        // needs its own set of materials. Keep the two free of shared items within a rarity.
        // The Rifle and the Lever Rifle need scarcer materials, and a boss trophy each for Legendary.
        // Every total is worth more than the rarity adds to the sell price, so building to sell never pays.
        static readonly Dictionary<string, BuildingIngredient[][]> DeliveryCosts = new()
        {
            ["SingleAction"] = new[]
            {
                new[] { I("Springs", 4),          I("Mechanical_Parts", 3) },
                new[] { I("Gear_Cluster", 2),     I("Springs", 5) },
                new[] { I("Nano_Filament", 1),    I("Gear_Cluster", 2) },
                new[] { I("Nano_Filament", 3),    I("Gear_Cluster", 4) },
            },
            ["Scatter"] = new[]
            {
                new[] { I("Pipes", 5),            I("Mechanical_Parts", 4) },
                new[] { I("Hydraulic_Seals", 3),  I("Pipes", 6) },
                new[] { I("Magnetic_Alloy", 1),   I("Hydraulic_Seals", 3) },
                new[] { I("Magnetic_Alloy", 3),   I("Plasma_Residue", 2) },
            },
            ["Auto"] = new[]
            {
                new[] { I("Rotary_Motor", 2),     I("Springs", 6) },
                new[] { I("Rotary_Motor", 4),     I("Adaptive_Circuit", 1) },
                new[] { I("Adaptive_Circuit", 2), I("Gyro_Stabilizer", 2) },
                new[] { I("Gyro_Stabilizer", 3),  I("Quantum_Relay", 1) },
            },
            ["LeverAction"] = new[]
            {
                new[] { I("Camera_Optics", 2),    I("Glass", 6) },
                new[] { I("Camera_Optics", 4),    I("Synthetic_Quartz", 1) },
                new[] { I("Synthetic_Quartz", 2), I("Resonance_Plate", 2) },
                new[] { I("Synthetic_Quartz", 3), I("Crystal_Matrix", 1) },
            },
        };

        static readonly Dictionary<string, BuildingIngredient[]> PayloadCosts = new()
        {
            ["BallisticRound"] = new[]
                { I("Gunpowder", 4),   I("Military_Components", 2), I("Military_Components", 4), I("Resonance_Plate", 1) },
            ["Plasma"] = new[]
                { I("Electronics", 5), I("Plasma_Residue", 3), I("Pulse_Emitter", 2), I("Phase_Shard", 3) },
            ["LaserCharge"] = new[]
                { I("Electronics", 5), I("Ion_Battery", 3),         I("Pulse_Emitter", 2),       I("Phase_Shard", 3) },
        };

        static BuildingIngredient I(string itemId, int count) => new(itemId, count);

        /// <summary>Builder level that unlocks the rarity: Common at 1, Legendary at 5.</summary>
        public static int RequiredLevel(RarityTier rarity) => (int)rarity + 1;

        /// <summary>Best rarity at this level. Common even at level 0, where the station itself is locked.</summary>
        public static RarityTier MaxRarity(int builderLevel) =>
            (RarityTier)Math.Clamp(builderLevel - 1, 0, (int)RarityTier.Legendary);

        /// <summary>Extra materials for a gun of these two cores. Empty for Common.</summary>
        public static BuildingIngredient[] Cost(RarityTier rarity, string payloadId, string deliveryId)
        {
            int row = (int)rarity - 1;
            if (row < 0) return Free;

            var cost = new List<BuildingIngredient>();
            if (deliveryId != null && DeliveryCosts.TryGetValue(deliveryId, out var delivery)) cost.AddRange(delivery[row]);
            if (payloadId != null && PayloadCosts.TryGetValue(payloadId, out var payload)) cost.Add(payload[row]);
            return cost.ToArray();
        }
    }
}
