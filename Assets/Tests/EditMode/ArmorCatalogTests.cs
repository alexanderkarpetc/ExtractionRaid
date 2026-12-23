using System.Linq;
using Constants;
using NUnit.Framework;
using State;
using Systems;

namespace Tests.EditMode
{
    [TestFixture]
    public class ArmorCatalogTests
    {
        static ItemDefinition[] Pieces(ItemSlotType slot) => ItemDefinition.Registry.Values
            .Where(d => d.Category == ItemCategory.Armor && (d.AllowedSlots & slot) != 0)
            .ToArray();

        static bool IsElite(ItemDefinition d) =>
            d.ArmorPoints > d.ArmorClass * ArmorConstants.ArmorPointsPerClass;

        [TestCase(ItemSlotType.Helmet, ArmorConstants.MaxHelmetClass)]
        [TestCase(ItemSlotType.BodyArmor, ArmorConstants.MaxBodyArmorClass)]
        public void EveryClass_HasAStandardAndAnElitePiece(ItemSlotType slot, int maxClass)
        {
            var pieces = Pieces(slot);
            Assert.AreEqual(maxClass * 2, pieces.Length);

            for (int armorClass = 1; armorClass <= maxClass; armorClass++)
            {
                var pair = pieces.Where(d => d.ArmorClass == armorClass)
                    .OrderBy(d => d.MaxDurability).ToArray();
                Assert.AreEqual(2, pair.Length, $"class {armorClass}");
                Assert.IsFalse(IsElite(pair[0]), pair[0].Id);
                Assert.IsTrue(IsElite(pair[1]), pair[1].Id);
                Assert.Less(pair[0].MaxDurability, pair[1].MaxDurability);
                Assert.Less(ItemBalanceAsset.PriceOf(pair[0].Id), ItemBalanceAsset.PriceOf(pair[1].Id));
                Assert.Greater(ItemBalanceAsset.DropWeightOf(pair[0].Id), ItemBalanceAsset.DropWeightOf(pair[1].Id));
            }
        }

        [TestCase(ItemSlotType.Helmet)]
        [TestCase(ItemSlotType.BodyArmor)]
        public void HigherClass_CostsMoreAndDropsLess_WithinItsTier(ItemSlotType slot)
        {
            // An elite piece may be rarer than a standard one of the next class, so compare like with like.
            var pieces = Pieces(slot);
            foreach (var low in pieces)
                foreach (var high in pieces.Where(d => d.ArmorClass > low.ArmorClass && IsElite(d) == IsElite(low)))
                {
                    Assert.Greater(ItemBalanceAsset.PriceOf(high.Id), ItemBalanceAsset.PriceOf(low.Id),
                        $"{high.Id} vs {low.Id}");
                    Assert.Less(ItemBalanceAsset.DropWeightOf(high.Id), ItemBalanceAsset.DropWeightOf(low.Id),
                        $"{high.Id} vs {low.Id}");
                }
        }

        [TestCase(1, 2f / 3f)]
        [TestCase(2, 0.5f)]
        [TestCase(3, 0.4f)]
        [TestCase(4, 1f / 3f)]
        public void ClassesAbovePenetration_ScaleDamage(int classes, float expected)
        {
            Assert.AreEqual(expected,
                ArmorSystem.CalcDamageMultiplier(classes * ArmorConstants.ArmorPointsPerClass, 0f), 0.001f);
        }
    }
}
