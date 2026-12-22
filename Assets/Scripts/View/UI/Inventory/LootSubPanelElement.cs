using System;
using System.Collections.Generic;
using Constants;
using State;
using UnityEngine;
using UnityEngine.UIElements;

namespace View.UI.Inventory
{
    /// <summary>
    /// One floating sub-panel next to the main inventory window. Represents a
    /// single loot source — nearby lootable container, corpse, floor items, or
    /// hideout stash. Owns its own slot pool grown on demand; slots are wired
    /// to the host <see cref="InventoryWindow"/>'s drag/drop manager so the
    /// drag pipeline sees them like any other slot.
    ///
    /// Source identification is by the Dictionary key in <c>InventoryWindow._subPanels</c>
    /// — sub-panels are reconciled between refreshes without recreating
    /// elements (so an active drag survives reconcile).
    /// </summary>
    public class LootSubPanelElement : VisualElement
    {
        public InventorySlotElement.SlotSource SlotSource { get; private set; }
            = InventorySlotElement.SlotSource.Loot;
        public EId LootableId { get; private set; }

        internal Button TakeAllButton { get; set; }
        int _cellSize;
        readonly Label _title;
        readonly VisualElement _grid;
        readonly ScrollView _scroll;
        readonly List<InventorySlotElement> _slots = new();
        readonly Action<InventorySlotElement> _wire;

        ItemIconRegistryAsset _iconRegistry;

        public IReadOnlyList<InventorySlotElement> Slots => _slots;

        public LootSubPanelElement(Action<InventorySlotElement> wireInteractions, bool stash)
        {
            _wire = wireInteractions;
            AddToClassList("inv-subpanel");

            _title = new Label();
            _title.AddToClassList("inv-subpanel__title");
            Add(_title);

            _grid = new VisualElement();
            _grid.AddToClassList("inv-subpanel__grid");
            if (stash)
            {
                _scroll = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
                _scroll.AddToClassList("inv-subpanel__scroll");
                Add(_scroll);
                _scroll.Add(_grid);
            }
            else Add(_grid);
        }

        internal DropdownField StashFilter { get; private set; }

        internal void AddStashControls(List<string> choices, Action sort)
        {
            var header = new VisualElement();
            header.AddToClassList("row");
            header.AddToClassList("stash-head");
            Insert(0, header);
            header.Add(_title);
            StashFilter = new DropdownField(choices, 0) { name = "stashFilter" };
            StashFilter.AddToClassList("item-filter");
            header.Add(StashFilter);
            var button = new Button(() =>
            {
                sort();
                _scroll.scrollOffset = Vector2.zero;
            }) { name = "stashSort", tooltip = "Sort and stack" };
            button.AddToClassList("item-sort");
            header.Add(button);
        }

        public void ScrollDuringDrag(Vector2 pointer) => ScrollDuringDrag(_scroll, pointer);

        internal static void ScrollDuringDrag(ScrollView scroll, Vector2 pointer)
        {
            var bounds = scroll.contentViewport.worldBound;
            if (!bounds.Contains(pointer) || scroll.verticalScroller.highValue <= 0) return;
            const float edge = 44f;
            float speed = Mathf.Clamp01(1 - (bounds.yMax - pointer.y) / edge)
                        - Mathf.Clamp01(1 - (pointer.y - bounds.yMin) / edge);
            if (speed != 0)
                scroll.verticalScroller.value += speed * 640f * Time.unscaledDeltaTime;
        }

        public void SetCellSize(int size)
        {
            if (_cellSize == size) return;
            _cellSize = size;
            foreach (var slot in _slots)
                slot.style.width = slot.style.height = size;
        }

        public void SetTitle(string title) => _title.text = title ?? string.Empty;

        public void SetIconRegistry(ItemIconRegistryAsset registry)
        {
            _iconRegistry = registry;
            foreach (var s in _slots) s.SetIconRegistry(registry);
        }

        public void SetSourceMeta(InventorySlotElement.SlotSource source, EId lootableId)
        {
            SlotSource = source;
            LootableId = lootableId;
            foreach (var s in _slots)
            {
                s.Source = source;
                s.SourceLootableId = lootableId;
            }
        }

        /// <summary>
        /// Ensure the pool has at least <paramref name="needed"/> slots. Extra
        /// slots beyond <paramref name="needed"/> are hidden (display: None).
        ///
        /// Cells wrap within the available equipment column, including when the scrollbar appears.
        /// </summary>
        public void EnsureSlotCount(int needed)
        {
            while (_slots.Count < needed)
            {
                var s = new InventorySlotElement(InventorySlotElement.SlotKind.Backpack, "");
                s.Source = SlotSource;
                s.SourceLootableId = LootableId;
                if (_cellSize > 0) s.style.width = s.style.height = _cellSize;
                _grid.Add(s);
                _slots.Add(s);
                _wire?.Invoke(s);
                if (_iconRegistry != null) s.SetIconRegistry(_iconRegistry);
            }

            for (int i = 0; i < _slots.Count; i++)
                _slots[i].style.display = i < needed ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
