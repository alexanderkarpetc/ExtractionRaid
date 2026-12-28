using NUnit.Framework;
using Session;
using State;
using Systems;
using static Systems.ArmorRepairSystem;

namespace Tests.EditMode
{
    public class ArmorRepairSystemTests
    {
        Player player;
        ItemState item;
        readonly RepairConfig cfg = new RepairConfig(true, lossSpread: 0, targetSpread: 0);
        readonly InventorySlotRef slot = InventorySlotRef.BodyArmor();

        [SetUp]
        public void SetUp()
        {
            player = new Player();
            player.ProfileState.Credits = 1000;
            item = ItemState.Create(new EId(72), "Armor_PlateCarrier");
            item.MaxDurability = 195;
            item.CurrentDurability = 97.5f;
            player.Inventory.BodyArmorSlot = item;
        }

        Offer Preview(Mode service = Mode.Full)
        {
            Assert.IsTrue(TryQuote(player, slot, false, item.Id, service, 1300, cfg, out var quote));
            return quote;
        }

        static Result RepairOne(Player owner, Offer offer, int price, RepairConfig config) =>
            TryRepair(owner, new[] { offer }, _ => price, config);

        Offer StashQuote()
        {
            var helmet = ItemState.Create(new EId(73), "Helmet_Steel");
            helmet.MaxDurability = 140;
            helmet.CurrentDurability = 0;
            player.Stash.Add(helmet);
            Assert.IsTrue(TryQuote(player, InventorySlotRef.BackpackSlot(0), true, helmet.Id,
                Mode.Full, 450, cfg, out var quote));
            return quote;
        }

        static int Price(string id) => id == "Helmet_Steel" ? 450 : 1300;

        [Test]
        public void MixedOrderChargesOnceAndUpdatesBothItemsInPlace()
        {
            var order = new[] { Preview(Mode.Restore), StashQuote() };
            player.ProfileState.Credits = order[0].Cost + order[1].Cost;
            Assert.AreEqual(Result.Success, TryRepair(player, order, Price, cfg));
            Assert.AreEqual(0, player.Credits);
            Assert.AreEqual(1, player.Inventory.Version);
            Assert.AreEqual(134, player.Inventory.BodyArmorSlot.CurrentDurability);
            Assert.AreEqual(191, item.MaxDurability);
            Assert.AreEqual(126, player.Stash[0].CurrentDurability);
            Assert.AreEqual(126, player.Stash[0].MaxDurability);
            Assert.AreEqual(Result.Stale, TryRepair(player, order, Price, cfg));
        }

        [Test]
        public void InvalidOrUnaffordableOrderNeverPartiallyRepairs()
        {
            var order = new[] { Preview(Mode.Restore), StashQuote() };
            int credits = order[0].Cost + order[1].Cost - 1;
            player.ProfileState.Credits = credits;
            Assert.AreEqual(Result.InsufficientFunds, TryRepair(player, order, Price, cfg));
            Assert.AreEqual(Result.Stale, TryRepair(player, new[] { order[0], Preview() }, Price, cfg));
            Assert.AreEqual(Result.Stale, TryRepair(player, new Offer[0], Price, cfg));
            player.Stash[0].Id = new EId(74);
            Assert.AreEqual(Result.Stale, TryRepair(player, order, Price, cfg));
            Assert.AreEqual(credits, player.Credits);
            Assert.AreEqual(0, player.Inventory.Version);
            Assert.AreEqual(97.5f, item.CurrentDurability);
            Assert.AreEqual(195, item.MaxDurability);
            Assert.AreEqual(0, player.Stash[0].CurrentDurability);
            Assert.AreEqual(140, player.Stash[0].MaxDurability);
        }

        [TestCase(Mode.Restore, 143, 134f)]
        [TestCase(Mode.Full, 358, 185f)]
        public void RepairIsAtomic(Mode mode, int cost, float target)
        {
            int version = player.Inventory.Version;
            var offer = Preview(mode);
            Assert.AreEqual(cost, offer.Cost);
            Assert.AreEqual(1000, player.Credits);
            Assert.AreEqual(97.5f, item.CurrentDurability);
            Assert.AreEqual(Result.Success, RepairOne(player, offer, 1300, cfg));
            Assert.AreEqual(Result.Stale, RepairOne(player, offer, 1300, cfg));
            Assert.AreEqual(1000 - cost, player.Credits);
            Assert.AreSame(item, player.Inventory.BodyArmorSlot);
            Assert.AreEqual(target, item.CurrentDurability, 0.001f);
            Assert.AreEqual(mode == Mode.Full ? 185f : 191f, item.MaxDurability, 0.001f);
            Assert.AreEqual(version + 1, player.Inventory.Version);
            Assert.AreEqual(1f, ArmorSystem.EffectiveDurabilityMultiplier(item.CurrentDurability / item.MaxDurability));
            var saved = Save.ItemSaveData.FromSlot(item, 0);
            Assert.AreEqual(target, saved.CurrentDurability, 0.001f);
            Assert.AreEqual(offer.NewMax, saved.MaxDurability);
        }

        [Test]
        public void FactoryValueAndLastService()
        {
            item.MaxDurability = 100f;
            item.CurrentDurability = 0;
            Assert.AreEqual(65, ShopSystem.ArmorSale(item, 1300, .5f));
            var q = Preview();
            Assert.AreEqual(Result.Success, RepairOne(player, q, 1300, cfg));
            Assert.AreEqual(98f, item.MaxDurability);
            Assert.AreEqual(327, ShopSystem.ArmorSale(item, 1300, .5f));
            item.CurrentDurability = 20;
            Assert.IsFalse(TryQuote(player, slot, false, item.Id, Mode.Full, 1300, cfg, out _));
        }

        [TestCase(Mode.Restore, 70, 75)]
        [TestCase(Mode.Full, 95, 100)]
        public void StableIntegerQuotes(Mode service, int low, int high)
        {
            var settings = new RepairConfig(true);
            var rates = new System.Collections.Generic.HashSet<int>();
            var losses = new System.Collections.Generic.HashSet<int>();
            for (int i = 0; i <= 100; i++)
            {
                item.CurrentDurability = i;
                Assert.IsTrue(TryQuote(player, slot, false, item.Id, service, 1300, settings, out var q));
                Assert.That(q.TargetRate, Is.InRange(low, high));
                Assert.That(q.LossRate, Is.InRange(8, 12));
                Assert.AreEqual((int)q.After, q.After);
                Assert.AreEqual((int)q.NewMax, q.NewMax);
                Assert.GreaterOrEqual(q.After / q.NewMax, Constants.ArmorConstants.DurabilityThreshold);
                rates.Add(q.TargetRate);
                losses.Add(q.LossRate);
                Assert.IsTrue(TryQuote(player, slot, false, item.Id, service, 1300, settings, out var again));
                Assert.AreEqual(q, again);
            }
            Assert.Greater(rates.Count, 1);
            Assert.Greater(losses.Count, 1);
        }

        [TestCase(-1f)]
        [TestCase(136.5f)]
        [TestCase(195f)]
        [TestCase(float.NaN)]
        public void NoUnnecessaryRestore(float current)
        {
            item.CurrentDurability = current;
            Assert.IsFalse(TryQuote(player, slot, false, item.Id, Mode.Restore, 1300, cfg, out _));
        }

        [Test]
        public void RejectChangedConditions()
        {
            var quote = Preview();
            Assert.AreEqual(Result.Stale, RepairOne(player, quote, 1300, new RepairConfig(false)));
            Assert.AreEqual(Result.Stale, RepairOne(player, quote, 1400, cfg));
            Assert.AreEqual(Result.Stale, RepairOne(player, quote, 1300, new RepairConfig(true, 60)));
            item.CurrentDurability = 97.51f;
            Assert.AreEqual(Result.Stale, RepairOne(player, quote, 1300, cfg));
            item.CurrentDurability = 97.5f;
            item.Id = new EId(73);
            Assert.AreEqual(Result.Stale, RepairOne(player, quote, 1300, cfg));
            Assert.AreEqual(1000, player.Credits);
            Assert.AreEqual(0, player.Inventory.Version);
        }

        [Test]
        public void RejectInvalidTargets()
        {
            Assert.IsFalse(TryQuote(player, slot, false, item.Id, Mode.Full, 0, cfg, out _));
            Assert.IsFalse(TryQuote(player, InventorySlotRef.BackpackSlot(-1), true, item.Id, Mode.Full, 1300, cfg, out _));
            item.MaxDurability = 0;
            Assert.IsFalse(TryQuote(player, slot, false, item.Id, Mode.Full, 1300, cfg, out _));
            item.MaxDurability = 195;
            item.DefinitionId = "Medkit";
            player.Inventory.Backpack[0] = item;
            Assert.IsFalse(TryQuote(player, InventorySlotRef.BackpackSlot(0), false, item.Id, Mode.Full, 100, cfg, out _));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void BrokenHelmetInStorage(bool stash)
        {
            var helmet = ItemState.Create(new EId(75), "Helmet_Steel");
            helmet.MaxDurability = 140;
            helmet.CurrentDurability = 0;
            var at = InventorySlotRef.BackpackSlot(1);
            if (stash) { player.Stash.Add(null); player.Stash.Add(helmet); }
            else player.Inventory.Backpack[1] = helmet;
            Assert.IsTrue(TryQuote(player, at, stash, helmet.Id, Mode.Full, 450, cfg, out var quote));
            Assert.AreEqual(248, quote.Cost);
            player.ProfileState.Credits = 247;
            Assert.AreEqual(Result.InsufficientFunds, RepairOne(player, quote, 450, cfg));
            Assert.AreEqual(247, player.Credits);
            Assert.AreEqual(0, helmet.CurrentDurability);
            Assert.AreEqual(0, player.Inventory.Version);
            player.Credit(1);
            Assert.AreEqual(Result.Success, RepairOne(player, quote, 450, cfg));
            Assert.AreEqual(0, player.Credits);
            Assert.AreEqual(126f, helmet.CurrentDurability);
            Assert.AreSame(helmet, stash ? player.Stash[1] : player.Inventory.Backpack[1]);
        }
    }
}
