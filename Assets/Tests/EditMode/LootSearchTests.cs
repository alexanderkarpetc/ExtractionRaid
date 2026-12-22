using System.Collections.Generic;
using NUnit.Framework;
using State;
using View.Audio;
using View.UI.Inventory;

namespace Tests.EditMode
{
    public class ContainerLatchTests
    {
        [Test]
        public void SearchCompletionDoesNotCloseLidAndReopeningStillClicks()
        {
            var latch = new ContainerLatch();
            var id = new EId(1);
            var searching = new LootSearchFeedback(id, true, true, false, false);
            var searched = new LootSearchFeedback(id, true, false, true, false);
            var empty = new LootSearchFeedback(id, true, false, false, false);
            Assert.AreEqual((true, false), latch.Update(id, searching));
            Assert.AreEqual((false, false), latch.Update(id, searched));
            Assert.AreEqual((false, true), latch.Update(EId.None, default));
            Assert.AreEqual((false, false), latch.Update(EId.None, default));
            Assert.AreEqual((true, false), latch.Update(id, empty));
            Assert.AreEqual((false, true), latch.Update(EId.None, default));
        }

        [Test]
        public void SuspendedSearchAndHiddenPanelDoNotReplayLatch()
        {
            var latch = new ContainerLatch();
            var id = new EId(2);
            var panel = new LootSearchFeedback(id, true, true, false, false);
            latch.Update(id, panel);
            Assert.AreEqual((false, false), latch.Update(id, new LootSearchFeedback(id, true, true, false, true)));
            Assert.AreEqual((false, false), latch.Update(id, default));
            Assert.AreEqual((false, false), latch.Update(id, panel));
        }

        [Test]
        public void OnlyContainersHaveLatchesAndStalePanelsCannotReopenThem()
        {
            var latch = new ContainerLatch();
            var id = new EId(3);
            var next = new EId(4);
            var empty = new LootSearchFeedback(id, true, false, false, false);
            Assert.AreEqual((true, false), latch.Update(id, empty));
            Assert.AreEqual((false, true), latch.Update(next, empty));
            Assert.AreEqual((false, false), latch.Update(next, new LootSearchFeedback(next, false, true, false, false)));
            Assert.AreEqual((false, false), latch.Update(EId.None, default));
        }
    }

    public class LootSearchTests
    {
        static int Found(LootSearch search, IReadOnlyList<ItemState> items, float seconds)
        {
            search.Advance(items, seconds, out int revealed);
            return revealed;
        }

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
            Assert.AreEqual(1, Found(search, items, LootSearch.SecondsPerItem * 1.25f));
            Assert.False(search.IsHidden(a));
            Assert.True(search.IsHidden(b));
            Assert.That(search.Progress(b), Is.EqualTo(.25f).Within(.001f));
            Assert.AreEqual(1, Found(search, items, LootSearch.SecondsPerItem));
            Assert.False(search.IsHidden(b));
            Assert.Zero(Found(search, items, LootSearch.SecondsPerItem));
        }

        [Test]
        public void RemovingHiddenItemDoesNotReportAFindOrCarryItsProgress()
        {
            var items = new List<ItemState> { new(), new() };
            var search = new LootSearch(items);
            float half = LootSearch.SecondsPerItem / 2;
            Assert.Zero(Found(search, items, half));
            items.RemoveAt(0);
            Assert.Zero(Found(search, items, half));
            Assert.Zero(Found(search, items, 0));
            Assert.AreEqual(1, Found(search, items, half));
        }

        [Test]
        public void MultipleRevealsAreReportedTogetherOnce()
        {
            var items = new[] { new ItemState(), null, new ItemState() };
            var search = new LootSearch(items);
            Assert.AreEqual(2, Found(search, items, LootSearch.SecondsPerItem * 3));
            Assert.Zero(Found(search, items, LootSearch.SecondsPerItem));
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
