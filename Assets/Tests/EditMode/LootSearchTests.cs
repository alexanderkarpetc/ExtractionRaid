using System.Collections.Generic;
using NUnit.Framework;
using State;
using View.UI.Inventory;

namespace Tests.EditMode
{
    public class LootSearchTests
    {
        [Test]
        public void SuccessiveSourcesShareOneSearchBudget()
        {
            var first = new[] { new ItemState() };
            var next = new[] { new ItemState() };
            var a = new LootSearch(first);
            var b = new LootSearch(next);
            b.Advance(next, a.Advance(first, LootSearch.SecondsPerItem * .75f));
            Assert.Less(b.Progress(next[0]), 0);
            b.Advance(next, a.Advance(first, LootSearch.SecondsPerItem * .5f));
            Assert.False(a.IsHidden(first[0]));
            Assert.That(b.Progress(next[0]), Is.EqualTo(.25f).Within(.001f));
        }

        [Test]
        public void SparseContainer_RevealsOneAtATime_AndKeepsRemainder()
        {
            var a = new ItemState();
            var b = new ItemState();
            var items = new[] { null, a, null, b };
            var search = new LootSearch(items);
            Assert.True(search.IsHidden(a));
            Assert.True(search.IsHidden(b));
            search.Advance(items, LootSearch.SecondsPerItem * 1.25f);
            Assert.False(search.IsHidden(a));
            Assert.True(search.IsHidden(b));
            Assert.That(search.Progress(b), Is.EqualTo(.25f).Within(.001f));
            search.Advance(items, LootSearch.SecondsPerItem);
            Assert.False(search.IsHidden(b));
        }

        [Test]
        public void CompactingStash_DoesNotUncoverNextItemOrHideDeposit()
        {
            var items = new List<ItemState> { new(), new() };
            var search = new LootSearch(items);
            search.Advance(items, LootSearch.SecondsPerItem * 1.5f);
            items.RemoveAt(0);
            items.Add(new ItemState());
            search.Advance(items, 0);
            Assert.True(search.IsHidden(items[0]));
            Assert.That(search.Progress(items[0]), Is.EqualTo(.5f).Within(.001f));
            Assert.False(search.IsHidden(items[1]));
        }

        [Test]
        public void ConcealedSlot_DoesNotExposeDataToInteractions()
        {
            var items = new[] { new ItemState { DefinitionId = "Bandage" } };
            var slot = new InventorySlotElement(InventorySlotElement.SlotKind.Backpack);
            slot.Bind(InventorySlotRef.BackpackSlot(0), items[0], -1, null, new LootSearch(items));
            Assert.IsTrue(slot.IsConcealed);
            Assert.IsNull(slot.CurrentItem);
            slot.Bind(default, null, -1, null);
            Assert.IsFalse(slot.IsConcealed);
        }
    }
}
