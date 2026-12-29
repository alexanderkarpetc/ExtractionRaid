using System;
using System.IO;
using Constants;
using State;
using UnityEditor;
using UnityEngine;

namespace Editor
{
    /// <summary>
    /// Starting content of the bosses with abilities: type, loot and escort assets. Every asset is
    /// created once, when it is missing; later tuning happens in the asset. Panther lives in BossTestSetup.
    /// </summary>
    static class BossContent
    {
        const string LootFolder = BossTestSetup.BossFolder + "/Loot";
        const string Body = "Assets/Resources/Prefabs/Bodies/Bots/BotBodyRegular.prefab";
        const string Ballistic = "Assets/Resources/WeaponBuilder/Payloads/BallisticRound.asset";
        const string Laser = "Assets/Resources/WeaponBuilder/Payloads/LaserCharge.asset";
        const string Deliveries = "Assets/Resources/WeaponBuilder/Deliveries/";

        const BotBehaviorFlags Fighter = BotBehaviorFlags.Patrol | BotBehaviorFlags.Chase | BotBehaviorFlags.Shoot;

        public static void EnsureAll()
        {
            BossTestSetup.EnsurePanther();

            AlleyCat();
            Lynx();
            Tiger();
            Jaguar();
            Hellcat();
        }

        // Gang leader: weak armor, a pack of runners, calls more of them twice.
        static void AlleyCat()
        {
            var runner = Create("EscortAlleyCat", type =>
            {
                type.Weapon(Ballistic, "SingleAction", RarityTier.Common);
                type.Text("_helmetDefinitionId", "Helmet_HardHat");
                type.Durability(0.4f, 0.8f);
                type.Health(40f);
                type.Speed(4f, 2f, 5.6f);
                type.Senses(28f, 130f, 0.5f);
                type.Fire(0.45f, 6f, 0f, 0.05f);
                type.Behaviors(Fighter | BotBehaviorFlags.Escort);
            });

            Create("BossAlleyCat", type =>
            {
                type.Weapon(Ballistic, "SingleAction", RarityTier.Uncommon, magazine: 10, mods: true);
                type.Armor("AlleyCat");
                type.Health(240f, medkits: 1, heal: 50f);
                type.Speed(4.5f, 2f, 5.4f);
                type.Senses(35f, 150f, 0.35f);
                type.Fire(0.65f, 13f, 0.05f, 0.1f);
                type.Float("_dodgeCooldown", 2.5f);
                type.Behaviors(Fighter | BotBehaviorFlags.Heal | BotBehaviorFlags.Dodge | BotBehaviorFlags.Rally);
                type.Escort(runner, 4);
                type.Float("_abilities.KeepDistance", 8f);
                type.Ref("_loot", Loot("BossAlleyCat", "Ammo_Pistol", 30, 45, goods: 3, trophies: 1));
            });
        }

        // Sniper, alone: a visible laser, a quick series of heavy shots, a new spot. Two series, then a reload.
        static void Lynx() => Create("BossLynx", type =>
        {
            type.Weapon(Ballistic, "LeverAction", RarityTier.Rare, magazine: 6, mods: true);
            type.Armor("Lynx");
            type.Health(200f, medkits: 1, heal: 50f);
            type.Speed(4.5f, 2f, 5.8f);
            type.Senses(60f, 150f, 0.4f);
            // No headshots: two thirds of the player's health per hit is enough.
            // The range covers the far corner of the screen.
            type.Fire(0.97f, 30f, 0f, 0f);
            type.Float("_abilities.SnipeAimTime", 1.1f);
            type.Float("_abilities.SnipeLockTime", 0.3f);
            type.Float("_abilities.SnipeTurnRate", 100f);
            type.Int("_abilities.SnipeShots", 3);
            type.Float("_abilities.SnipeFollowUpTime", 0.65f);
            type.Float("_abilities.SnipePause", 0.35f);
            type.Float("_abilities.RelocateTime", 2f);
            type.Behaviors(BotBehaviorFlags.Patrol | BotBehaviorFlags.Chase | BotBehaviorFlags.Heal
                           | BotBehaviorFlags.Snipe);
            type.Ref("_loot", Loot("BossLynx", "Ammo_Lever", 10, 16, goods: 3, trophies: 1, grenades: 3));
        });

        // Commander: three riflemen take his orders, he keeps behind them and rages when they are dead.
        static void Tiger()
        {
            var guard = Create("EscortTiger", type =>
            {
                type.Weapon(Ballistic, "Auto", RarityTier.Common);
                type.Text("_helmetDefinitionId", "Helmet_Tactical");
                type.Text("_bodyArmorDefinitionId", "Armor_PlateCarrier");
                type.Durability(0.3f, 0.6f);
                type.Health(80f);
                type.Speed(4.2f, 2f, 5f);
                type.Senses(32f, 130f, 0.5f);
                type.Fire(0.4f, 14f, 0f, 0.05f);
                type.Behaviors(Fighter | BotBehaviorFlags.Escort);
            });

            Create("BossTiger", type =>
            {
                type.Weapon(Ballistic, "Auto", RarityTier.Uncommon, magazine: 24, mods: true);
                type.Armor("Tiger");
                type.Health(260f, medkits: 2, heal: 60f);
                type.Speed(4.2f, 2f, 5f);
                type.Senses(35f, 140f, 0.4f);
                type.Fire(0.6f, 15f, 0.05f, 0.1f);
                type.Float("_dodgeCooldown", 5f);
                type.Float("_grenadeCooldown", 14f);
                type.Behaviors(Fighter | BotBehaviorFlags.Heal | BotBehaviorFlags.Dodge
                               | BotBehaviorFlags.ThrowGrenade | BotBehaviorFlags.SquadOrders);
                type.Escort(guard, 3);
                type.Float("_abilities.KeepDistance", 9f);
                type.Ref("_loot", Loot("BossTiger", "Ammo_Rifle", 40, 60, goods: 3, trophies: 1, grenades: 3));
            });
        }

        // Brawler, alone: dashes up to the player and works with a laser shotgun, loaded cell by cell.
        static void Jaguar() => Create("BossJaguar", type =>
        {
            type.Weapon(Laser, "Scatter", RarityTier.Uncommon, magazine: 4, mods: true);
            type.Armor("Jaguar");
            type.Health(280f);
            type.Speed(3.8f, 1.8f, 4.6f);
            type.Senses(35f, 150f, 0.35f);
            type.Fire(0.6f, 7f, 0f, 0.05f);
            type.Behaviors(Fighter | BotBehaviorFlags.Charge);
            type.Ref("_loot", Loot("BossJaguar", "Ammo_EnergyShotgun", 8, 14, goods: 4, trophies: 1));
        });

        // Walking machine gun: long bursts, overheating, grenades for those who hide, two medics behind.
        static void Hellcat()
        {
            var medic = Create("EscortHellcat", type =>
            {
                type.Weapon(Ballistic, "SingleAction", RarityTier.Common);
                type.Text("_helmetDefinitionId", "Helmet_Steel");
                type.Text("_bodyArmorDefinitionId", "Armor_Flak");
                type.Durability(0.4f, 0.7f);
                type.Health(70f);
                type.Int("_medkitCount", 1);
                type.Speed(4f, 2f, 4.8f);
                type.Senses(28f, 130f, 0.6f);
                type.Fire(0.4f, 12f, 0f, 0.05f);
                type.Behaviors(Fighter | BotBehaviorFlags.Escort | BotBehaviorFlags.HealLeader);
            });

            Create("BossHellcat", type =>
            {
                type.Weapon(Ballistic, "Auto", RarityTier.Uncommon, magazine: 120);
                type.Armor("Hellcat");
                type.Health(300f);
                type.Speed(2.4f, 1.5f, 2.8f);
                type.Senses(35f, 150f, 0.45f);
                type.Fire(0.45f, 15f, 0f, 0.05f);
                type.Behaviors(Fighter | BotBehaviorFlags.Barrage | BotBehaviorFlags.GrenadeVolley);
                type.Escort(medic, 2);
                type.Ref("_loot", Loot("BossHellcat", "Ammo_Rifle", 40, 60, goods: 2, trophies: 2, grenades: 6));
            });
        }

        static BotTypeConfigAsset Create(string typeId, Action<Fields> fill)
        {
            string path = $"{BossTestSetup.BossFolder}/{typeId}.asset";
            if (File.Exists(path)) return AssetDatabase.LoadAssetAtPath<BotTypeConfigAsset>(path);

            var asset = ScriptableObject.CreateInstance<BotTypeConfigAsset>();
            var fields = new Fields(asset);
            fields.Text("_typeId", typeId);
            fields.Ref("_bodyPrefab", AssetDatabase.LoadMainAssetAtPath(Body));
            fields.Float("_targetMemoryDuration", 12f);
            fill(fields);
            fields.Apply();

            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssetIfDirty(asset);
            return asset;
        }

        // Gun and armor drop on their own. On top: plain, advanced and ultra rounds, meds and boss finds.
        static BotLootConfigAsset Loot(string typeId, string ammo, int minRounds, int maxRounds,
            int goods, int trophies, int grenades = 0)
        {
            string path = $"{LootFolder}/{typeId}Loot.asset";
            if (File.Exists(path)) return AssetDatabase.LoadAssetAtPath<BotLootConfigAsset>(path);

            var asset = ScriptableObject.CreateInstance<BotLootConfigAsset>();
            asset.ammoMinRounds = minRounds;
            asset.ammoMaxRounds = maxRounds;
            asset.grenadeMinCount = asset.grenadeMaxCount = grenades;

            var so = new SerializedObject(asset);
            void Item(string id, int min, int max)
            {
                var entry = Add(so.FindProperty("_items"));
                entry.FindPropertyRelative("definitionId").stringValue = id;
                entry.FindPropertyRelative("minCount").intValue = min;
                entry.FindPropertyRelative("maxCount").intValue = max;
            }
            Item(ammo + "_Advanced", minRounds / 2, maxRounds / 2);
            Item(ammo + "_Ultra", minRounds / 5, maxRounds / 5);
            Item("Medkit", 1, 2);
            Item("Bandage", 2, 3);

            void Picks(LootCategory category, int count)
            {
                var entry = Add(so.FindProperty("_categories"));
                entry.FindPropertyRelative("category").intValue = (int)category;
                entry.FindPropertyRelative("minPicks").intValue = count;
                entry.FindPropertyRelative("maxPicks").intValue = count;
            }
            Picks(LootCategory.BossGoods, goods);
            Picks(LootCategory.BossTrophies, trophies);
            so.ApplyModifiedPropertiesWithoutUndo();

            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssetIfDirty(asset);
            return asset;
        }

        static SerializedProperty Add(SerializedProperty list)
        {
            list.arraySize++;
            return list.GetArrayElementAtIndex(list.arraySize - 1);
        }

        /// <summary>Writes the private fields of a new bot type.</summary>
        sealed class Fields
        {
            readonly SerializedObject _so;
            public Fields(UnityEngine.Object asset) => _so = new SerializedObject(asset);
            public void Apply() => _so.ApplyModifiedPropertiesWithoutUndo();

            public void Float(string name, float value) => _so.FindProperty(name).floatValue = value;
            public void Int(string name, int value) => _so.FindProperty(name).intValue = value;
            public void Text(string name, string value) => _so.FindProperty(name).stringValue = value;
            public void Ref(string name, UnityEngine.Object value) =>
                _so.FindProperty(name).objectReferenceValue = value;
            public void Behaviors(BotBehaviorFlags flags) => Int("_behaviors", (int)flags);

            public void Weapon(string payload, string delivery, RarityTier rarity, int magazine = 0, bool mods = false)
            {
                Ref("_payload", AssetDatabase.LoadMainAssetAtPath(payload));
                Ref("_delivery", AssetDatabase.LoadMainAssetAtPath(Deliveries + delivery + ".asset"));
                Int("_weaponRarity", (int)rarity);
                Int("_magazineSize", magazine);
                _so.FindProperty("_randomMods").boolValue = mods;
            }

            public void Armor(string set)
            {
                Text("_helmetDefinitionId", "Helmet_" + set);
                Text("_bodyArmorDefinitionId", "Armor_" + set);
            }

            public void Durability(float min, float max)
            {
                _so.FindProperty("_helmetDurability").vector2Value = new Vector2(min, max);
                _so.FindProperty("_bodyArmorDurability").vector2Value = new Vector2(min, max);
            }

            public void Health(float maxHp, int medkits = 0, float heal = 0f)
            {
                Float("_maxHp", maxHp);
                Int("_medkitCount", medkits);
                Float("_healAmount", heal);
                Float("_healThreshold", medkits > 0 ? 0.5f : 0f);
                Float("_healCooldown", 12f);
                Float("_emergencyHealCooldown", 12f);
            }

            public void Speed(float move, float patrol, float chase)
            {
                Float("_moveSpeed", move);
                Float("_patrolSpeed", patrol);
                Float("_chaseSpeed", chase);
            }

            public void Senses(float range, float angle, float reaction)
            {
                Float("_visionRange", range);
                Float("_visionAngle", angle);
                Float("_reactionTime", reaction);
            }

            public void Fire(float accuracy, float engageRange, float headshotMin, float headshotMax)
            {
                Float("_accuracy", accuracy);
                Float("_engageRange", engageRange);
                _so.FindProperty("_headshotChance").vector2Value = new Vector2(headshotMin, headshotMax);
            }

            public void Escort(BotTypeConfigAsset type, int count)
            {
                var entry = Add(_so.FindProperty("_escort"));
                entry.FindPropertyRelative("config").objectReferenceValue = type;
                entry.FindPropertyRelative("count").intValue = count;
            }
        }
    }
}
