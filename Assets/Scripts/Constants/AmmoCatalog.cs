using System.Collections.Generic;
using State;

namespace Constants
{
    /// <summary>
    /// Every round in the game: eight calibers (payload x delivery), three tiers each.
    /// A caliber is named by the id of its standard round; better rounds add a suffix.
    /// Advanced trades a little flesh damage for penetration; ultra is better at everything
    /// and is held back by price and rarity only.
    /// </summary>
    public static class AmmoCatalog
    {
        public const int TierCount = 3;

        static readonly string[] TierSuffix = { "", "_Advanced", "_Ultra" };
        static readonly string[] TierPrefix = { "", "Advanced ", "Ultra " };
        static readonly float[] TierDamage = { 1f, 0.95f, 1.05f };
        static readonly float[] TierHeadshotBonus = { 0f, 0f, 0.1f };
        static readonly int[] TierPrice = { 1, 3, 15 };
        static readonly float[] TierDropWeight = { 1f, 0.25f, 0.05f };

        // The id a payload declares (its automatic-rifle caliber) + the delivery that fires it.
        static readonly Dictionary<(string PayloadAmmo, string DeliveryId), string> Calibers = new()
        {
            [("Ammo_Rifle", "SingleAction")]      = "Ammo_Pistol",
            [("Ammo_Rifle", "Scatter")]           = "Ammo_Shotgun",
            [("Ammo_Rifle", "LeverAction")]       = "Ammo_Lever",
            [("Ammo_EnergyCell", "SingleAction")] = "Ammo_EnergyPistol",
            [("Ammo_EnergyCell", "Scatter")]      = "Ammo_EnergyShotgun",
            [("Ammo_EnergyCell", "LeverAction")]  = "Ammo_EnergyLever",
        };

        /// <summary>Caliber of a payload + delivery pair; the payload's own id when nothing overrides it.</summary>
        public static string CaliberOf(string payloadAmmoType, string deliveryId) =>
            payloadAmmoType != null && deliveryId != null &&
            Calibers.TryGetValue((payloadAmmoType, deliveryId), out var caliber)
                ? caliber
                : payloadAmmoType;

        /// <summary>Id of a caliber's round at the given tier (0 = standard).</summary>
        public static string RoundId(string caliber, int tier) => caliber + TierSuffix[tier];

        /// <summary>The chosen round when it fits the caliber, otherwise the caliber's standard round.</summary>
        public static string RoundOrStandard(string caliber, string ammoId) =>
            !string.IsNullOrEmpty(ammoId) && ItemDefinition.Get(ammoId)?.AmmoType == caliber
                ? ammoId
                : caliber;

        public static void AddTo(Dictionary<string, ItemDefinition> reg)
        {
            // Penetration comes on top of the payload's own; one armor class is 15 points.
            // caliber, name, penetration x3, armor damage x3, price, stack, drop weight
            Add("Ammo_Pistol",        "Pistol Ammo",        10, 22, 36,  5,  6,  8,  6, 60, 80);
            Add("Ammo_Rifle",         "Rifle Ammo",         18, 34, 52,  5,  7,  9,  8, 60, 80);
            Add("Ammo_Shotgun",       "Shotgun Shells",      4, 14, 27,  5,  5,  6, 12, 30, 60);
            Add("Ammo_Lever",         "Lever Rifle Ammo",   36, 54, 74, 14, 19, 25, 25, 20, 30);
            Add("Ammo_EnergyPistol",  "Pistol Cells",        4, 17, 31,  1,  3,  5, 12, 30, 60);
            Add("Ammo_EnergyCell",    "Rifle Cells",        10, 27, 46,  2,  4,  6, 16, 30, 62);
            Add("Ammo_EnergyShotgun", "Shotgun Cells",       0,  9, 22,  0,  1,  2, 20, 20, 40);
            Add("Ammo_EnergyLever",   "Lever Rifle Cells",  30, 49, 70,  8, 13, 19, 40, 12, 20);

            void Add(string caliber, string name, float pen1, float pen2, float pen3,
                float armor1, float armor2, float armor3, int price, int stack, float dropWeight)
            {
                AddRound(0, pen1, armor1);
                AddRound(1, pen2, armor2);
                AddRound(2, pen3, armor3);

                void AddRound(int tier, float penetration, float armorDamage)
                {
                    string id = RoundId(caliber, tier);
                    reg.Add(id, new ItemDefinition
                    {
                        Id = id,
                        DisplayName = TierPrefix[tier] + name,
                        Category = ItemCategory.Ammo,
                        AllowedSlots = ItemSlotType.Backpack,
                        MaxStackSize = stack,
                        AmmoType = caliber,
                        AmmoTier = tier + 1,
                        Penetration = penetration,
                        ArmorDamage = armorDamage,
                        DamageMultiplier = TierDamage[tier],
                        HeadshotBonus = TierHeadshotBonus[tier],
                        // Every shot has a small chance to bleed.
                        BleedChance = 0.05f,
                        Value = price * TierPrice[tier],
                        DropWeight = dropWeight * TierDropWeight[tier],
                    });
                }
            }
        }
    }
}
