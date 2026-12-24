using System.Linq;
using Constants;
using NUnit.Framework;
using State;

namespace Tests.EditMode
{
    [TestFixture]
    public class AmmoCatalogTests
    {
        static readonly string[] Payloads = { "Ammo_Rifle", "Ammo_EnergyCell" };
        static readonly string[] Deliveries = { "SingleAction", "Scatter", "Auto", "LeverAction" };

        [Test]
        public void EveryPayloadAndDelivery_HasItsOwnCaliberInThreeTiers()
        {
            var calibers = (from payload in Payloads from delivery in Deliveries
                select AmmoCatalog.CaliberOf(payload, delivery)).ToList();

            CollectionAssert.AllItemsAreUnique(calibers);
            foreach (var caliber in calibers)
                for (int tier = 0; tier < AmmoCatalog.TierCount; tier++)
                {
                    var round = ItemDefinition.Get(AmmoCatalog.RoundId(caliber, tier));
                    Assert.IsNotNull(round, $"{caliber} tier {tier}");
                    Assert.AreEqual(caliber, round.AmmoType);
                    Assert.AreEqual(tier + 1, round.AmmoTier);
                }

            Assert.AreEqual(calibers.Count * AmmoCatalog.TierCount,
                ItemDefinition.Registry.Values.Count(d => d.Category == ItemCategory.Ammo));
        }

        [Test]
        public void HigherTier_PiercesMore_CostsMore_DropsLess()
        {
            foreach (var payload in Payloads)
            foreach (var delivery in Deliveries)
            {
                var caliber = AmmoCatalog.CaliberOf(payload, delivery);
                for (int tier = 1; tier < AmmoCatalog.TierCount; tier++)
                {
                    var worse = ItemDefinition.Get(AmmoCatalog.RoundId(caliber, tier - 1));
                    var better = ItemDefinition.Get(AmmoCatalog.RoundId(caliber, tier));
                    Assert.Greater(better.Penetration, worse.Penetration, better.Id);
                    Assert.Greater(better.Value, worse.Value, better.Id);
                    Assert.Less(better.DropWeight, worse.DropWeight, better.Id);
                }
            }
        }

        [Test]
        public void Damage_AdvancedBelowStandard_UltraAboveWithHeadshotBonus()
        {
            foreach (var payload in Payloads)
            foreach (var delivery in Deliveries)
            {
                var caliber = AmmoCatalog.CaliberOf(payload, delivery);
                ItemDefinition Round(int tier) => ItemDefinition.Get(AmmoCatalog.RoundId(caliber, tier));

                Assert.Less(Round(1).DamageMultiplier, Round(0).DamageMultiplier, caliber);
                Assert.AreEqual(Round(0).DamageMultiplier * 1.05f, Round(2).DamageMultiplier, 0.001f, caliber);
                Assert.AreEqual(0f, Round(1).HeadshotBonus, caliber);
                Assert.AreEqual(0.1f, Round(2).HeadshotBonus, 0.001f, caliber);
            }
        }

        [Test]
        public void Penetration_GrowsFromShotgunToPistolToRifleToLever()
        {
            foreach (var payload in Payloads)
                for (int tier = 0; tier < AmmoCatalog.TierCount; tier++)
                {
                    float Pen(string delivery) => ItemDefinition.Get(
                        AmmoCatalog.RoundId(AmmoCatalog.CaliberOf(payload, delivery), tier)).Penetration;

                    Assert.Less(Pen("Scatter"), Pen("SingleAction"));
                    Assert.Less(Pen("SingleAction"), Pen("Auto"));
                    Assert.Less(Pen("Auto"), Pen("LeverAction"));
                }
        }

        [Test]
        public void RoundOrStandard_RejectsRoundsOfAnotherCaliber()
        {
            Assert.AreEqual("Ammo_Pistol_Ultra", AmmoCatalog.RoundOrStandard("Ammo_Pistol", "Ammo_Pistol_Ultra"));
            Assert.AreEqual("Ammo_Pistol", AmmoCatalog.RoundOrStandard("Ammo_Pistol", "Ammo_Rifle_Ultra"));
            Assert.AreEqual("Ammo_Pistol", AmmoCatalog.RoundOrStandard("Ammo_Pistol", null));
        }
    }
}
