using System.Collections.Generic;
using State;

namespace Constants
{
    /// <summary>
    /// Every helmet and body armor. Each class has two pieces: a standard one and an elite
    /// repaint of the same model, which stays in its class but has more protection and
    /// durability, a higher price and a much rarer drop.
    /// </summary>
    public static class ArmorCatalog
    {
        // Less than half a class, so an elite piece still counts as its own class.
        const float EliteBonusPoints = 5f;

        public static void AddTo(Dictionary<string, ItemDefinition> reg)
        {
            // id, name, class, durability, price, drop weight
            Helmet("Helmet_HardHat",    "Taped Hard Hat",            1,  90,  180, 18f);
            Helmet("Helmet_Steel",      "Steel Pot Helmet",          2, 140,  450, 9f);
            Helmet("Helmet_Tactical",   "Tactical Helmet",           3, 120,  700, 5f);
            Helmet("Helmet_Ranger",     "Ranger Helmet",             4, 140, 1300, 2f);
            Helmet("Helmet_Riot",       "Riot Helmet",               5, 210, 2900, 0.4f);
            Helmet("Helmet_Juggernaut", "Juggernaut Helmet",         6, 240, 4500, 0.1f);

            Helmet("Helmet_AlleyCat",   "Alley Cat Hard Hat",        1, 130,  320, 4f, EliteBonusPoints);
            Helmet("Helmet_Lynx",       "Lynx Steel Helmet",         2, 180,  700, 2.5f, EliteBonusPoints);
            Helmet("Helmet_Tiger",      "Tiger Tactical Helmet",     3, 170, 1100, 1.2f, EliteBonusPoints);
            Helmet("Helmet_Panther",    "Panther Ranger Helmet",     4, 200, 2200, 0.5f, EliteBonusPoints);
            Helmet("Helmet_Jaguar",     "Jaguar Riot Helmet",        5, 280, 4200, 0.1f, EliteBonusPoints);
            Helmet("Helmet_Hellcat",    "Hellcat Juggernaut Helmet", 6, 330, 7500, 0.03f, EliteBonusPoints);

            Body("Armor_Scrap",         "Scrap Plate",               1, 115,  290, 13f);
            Body("Armor_Flak",          "Flak Armor",                2, 165,  760, 7f);
            Body("Armor_PlateCarrier",  "Plate Carrier",             3, 195, 1300, 2.8f);
            Body("Armor_Ranger",        "Ranger Armor",              4, 170, 1900, 1.6f);
            Body("Armor_HeavyPlate",    "Heavy Plate Armor",         5, 265, 3800, 0.35f);
            Body("Armor_Juggernaut",    "Juggernaut Armor",          6, 300, 6000, 0.1f);

            Body("Armor_AlleyCat",      "Alley Cat Plate",           1, 160,  520, 3f, EliteBonusPoints);
            Body("Armor_Lynx",          "Lynx Flak Armor",           2, 220, 1150, 1.8f, EliteBonusPoints);
            Body("Armor_Tiger",         "Tiger Plate Carrier",       3, 260, 1850, 0.8f, EliteBonusPoints);
            Body("Armor_Panther",       "Panther Ranger Armor",      4, 275, 3200, 0.4f, EliteBonusPoints);
            Body("Armor_Jaguar",        "Jaguar Heavy Armor",        5, 350, 5700, 0.1f, EliteBonusPoints);
            Body("Armor_Hellcat",       "Hellcat Juggernaut Armor",  6, 400, 9900, 0.03f, EliteBonusPoints);

            void Helmet(string id, string name, int armorClass, float durability, int price,
                float dropWeight, float bonusPoints = 0f) =>
                Add(id, name, ItemSlotType.Helmet, armorClass, durability, price, dropWeight, bonusPoints);

            void Body(string id, string name, int armorClass, float durability, int price,
                float dropWeight, float bonusPoints = 0f) =>
                Add(id, name, ItemSlotType.BodyArmor, armorClass, durability, price, dropWeight, bonusPoints);

            void Add(string id, string name, ItemSlotType slot, int armorClass, float durability,
                int price, float dropWeight, float bonusPoints) =>
                reg.Add(id, new ItemDefinition
                {
                    Id = id,
                    DisplayName = name,
                    Category = ItemCategory.Armor,
                    AllowedSlots = slot | ItemSlotType.Backpack,
                    ArmorPoints = armorClass * ArmorConstants.ArmorPointsPerClass + bonusPoints,
                    MaxDurability = durability,
                    ArmorPrefabId = id,
                    Value = price,
                    DropWeight = dropWeight,
                });
        }
    }
}
