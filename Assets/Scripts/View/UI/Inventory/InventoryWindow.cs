using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Adapters;
using ApplicationCore;
using Constants;
using State;
using Systems;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using View.UI.Compare;
using View.UI.Notifications;
using View.UI.Hotbar;
using View.UI.Tooltip;
using View.UI.Tooltip.Builders;

namespace View.UI.Inventory
{
    /// <summary>
    /// Runtime UI Toolkit inventory modal — canonical inventory UI.
    ///
    /// Inventory and quests share a frame. Interactions open loot or station content.
    /// Weapon Builder keeps the compact left anchor. InventoryUI owns visibility.
    ///
    /// Drag pattern mirrors WeaponBuilderWindow — pointer-capture state machine
    /// з 4-px threshold, absolute-positioned ghost, suppress-next-click flag.
    /// Sub-panels reconcile by source key; the dictionary holds long-lived
    /// elements so they don't recycle slot references mid-drag.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public partial class InventoryWindow : MonoBehaviour
    {
        public static InventoryWindow Instance { get; private set; }

        // ── Document ──────────────────────────────────────────
        UIDocument _doc;
        VisualElement _root;
        VisualElement _backdrop;
        VisualElement _inner;
        VisualElement _window;
        Button _closeBtn;
        Label _creditsLabel;

        // ── Fade animation ────────────────────────────────────
        const int FadeDurationMs = 160;
        const string FadingClass = "inv-fading";
        int _fadeGen;

        // Player-pane rebind gate. Skips the 24-slot rebind loop (which
        // allocates strings via WeaponDisplayName.For + stack-count interp)
        // when the inventory hasn't been mutated since last bind. Sub-panel
        // refresh always runs — it depends on player position для distance
        // filtering of loot/floor. Reset to -1 on Open() to force a fresh
        // bind. ItemState mutations (stack count change via reload etc) are
        // NOT covered — those rarely happen while inv window open.
        int _lastPlayerInvVersion = -1;

        VisualElement _equipmentRow;
        VisualElement _backpackGrid;
        InventorySlotElement[] _weaponSlots;
        InventorySlotElement _helmetSlot;
        InventorySlotElement _armorSlot;
        InventorySlotElement[] _backpackSlots;

        // ── Floating sub-panels ───────────────────────────────
        VisualElement _subPanelsHost;
        ScrollView _lootList;
        readonly List<LootableContainerState> _lootSources = new();
        int _listIndex;
        readonly Dictionary<string, LootSubPanelElement> _subPanels = new();
        readonly List<GroundItemState> _floorItems = new();
        readonly List<string> _scratchRemoveKeys = new();

        // Scratch HashSet reused each RefreshSubPanels frame instead of new'd
        // per call (~250-400 B/frame saved). Cleared at the start of each pass.
        readonly HashSet<string> _scratchWanted = new();

        // ── Context menu (right-click) ────────────────────────
        ContextMenuElement _contextMenu;
        readonly List<ContextMenuElement.Option> _scratchOptions = new();

        // ── Drag state ────────────────────────────────────────
        const float DragThreshold = 4f;
        InventorySlotElement _draggedSlot;
        bool _splitHalf;
        int _dragPointerId = -1;
        Vector2 _dragStartPanelPos;
        bool _isDragging;
        VisualElement _dragGhost;
        Vector2 _dragPosition;

        // ── Double-click quick transfer ───────────────────────
        const double DoubleClickSeconds = 0.35;
        InventorySlotElement _lastClickSlot;
        EId _lastClickItemId;
        EId _lastClickShopId;
        double _lastClickTime;

        ItemIconRegistryAsset _iconRegistry;

        // ── Hover state (for tooltip + hover-key quick-slot bind) ─
        InventorySlotElement _hoveredSlot;

        // ── Weapon-compare state (hovering a weapon → side-by-side vs equipped baseline) ─
        ItemState _compareItem;
        Vector2 _comparePos;
        bool _compareAltHeld;
        IReadOnlyList<ItemState> _compareCandidates;
        string _compareHoveredTag;
        int _compareSelectedSlot;
        LootableContainerState _compareShopCtx;
        bool _compareItemIsInShop;
        bool _compareCanModify;

        bool _isVisible;

        public bool IsOpen => _isVisible;

        // True once a drag has passed the threshold and the ghost is up (set in
        // OnSlotPointerMove). Read by PointerOverUiTracker to keep IsPointerOverUi
        // sticky during drag — without this, dragging the ghost outside the inventory
        // window flips the cursor back to crosshair + un-gates attack input,
        // and the player starts shooting mid-drag. Resets on drop / cancel.
        public bool IsDragging => _isDragging;

        InventoryBackdrop _worldBlur;

        void Awake()
        {
            Instance = this;
            _worldBlur = new InventoryBackdrop();
            BuildDocument();
            BuildPlayerSlots();
            BuildPages();
            HideImmediate();
        }

        void OnEnable() => _worldBlur?.SetVisible(_isVisible && !IsBuilderOpen());

        void OnDisable() => _worldBlur?.SetVisible(false);

        void OnDestroy()
        {
            _worldBlur?.Dispose();
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (!_isVisible) return;
            if (_isDragging && _page == "loot")
            {
                if (ShowingStash && _subPanels.TryGetValue("stash", out var panel))
                    panel.ScrollDuringDrag(_dragPosition);
                else if (!ShowingStash)
                    LootSubPanelElement.ScrollDuringDrag(_lootList, _dragPosition);
                // Scrolling can change the target under a stationary pointer.
                UpdateSlotHover(_dragPosition);
            }
            RefreshAll();
            HandleQuickSlotKeys();
            HandleFKey();
            HandleCompareFlip();
        }

        // Holding Alt peeks the other equipped weapon as the baseline; releasing returns to the
        // active one. Re-renders only on the press/release edge while the panel is up.
        void HandleCompareFlip()
        {
            if (_compareItem == null || _compareCandidates == null || _compareCandidates.Count <= 1) return;
            var panel = WeaponComparePanel.Instance;
            if (panel == null || !panel.IsVisible) return;
            var kb = Keyboard.current;
            if (kb == null) return;

            bool held = kb[Key.LeftAlt].isPressed;
            if (held == _compareAltHeld) return;
            _compareAltHeld = held;
            var baseline = WeaponCompareTarget.Pick(_compareCandidates, held ? 1 : 0);
            panel.Show(_compareItem, _compareHoveredTag, baseline,
                       BaselineTag(baseline, App.Instance?.Player?.Inventory, _compareSelectedSlot),
                       hasMore: true, _comparePos,
                       _compareShopCtx, _compareItemIsInShop, _compareCanModify);
        }

        void HandleFKey()
        {
            if (_repairOpen) return;
            var hovered = _hoveredSlot;
            if (hovered == null || hovered.CurrentItem == null) return;
            var kb = Keyboard.current;
            if (kb == null || !kb[Adapters.ControlBindings.Bound("F")].wasPressedThisFrame) return;

            switch (hovered.Source)
            {
                case InventorySlotElement.SlotSource.Loot:
                    CtxPickUpFromLoot(hovered); // shop → buy, free loot → pick up
                    break;
                case InventorySlotElement.SlotSource.Floor:
                    CtxPickUpFromFloor(hovered);
                    break;
                case InventorySlotElement.SlotSource.Stash:
                    CtxTakeFromStash(hovered);
                    break;
                case InventorySlotElement.SlotSource.Player:
                    if (hovered.SlotRef.Type != SlotType.Backpack) break;
                    var shop = FindNearbyShop();
                    if (shop != null) CtxSellToShop(hovered, shop);
                    else if (App.Instance != null && App.Instance.IsInHideout)
                        CtxStashPlayer(hovered);
                    else
                        ConfirmDrop(hovered);
                    break;
            }
        }

        // ── Public API ────────────────────────────────────────

        public void SetIconRegistry(ItemIconRegistryAsset registry)
        {
            _iconRegistry = registry;
            if (_weaponSlots != null)
                foreach (var s in _weaponSlots) s.SetIconRegistry(registry);
            _helmetSlot?.SetIconRegistry(registry);
            _armorSlot?.SetIconRegistry(registry);
            if (_backpackSlots != null)
                foreach (var s in _backpackSlots) s.SetIconRegistry(registry);
            foreach (var panel in _subPanels.Values) panel.SetIconRegistry(registry);
        }

        public void Toggle()
        {
            if (_isVisible) Close(); else Open();
        }

        BuildingKind? _station;
        bool _stashTab;
        bool ShowingStash => _stashTab || _station == BuildingKind.Stash;
        bool CanBrowseStash => !IsStationOpen && !IsBuilderOpen() && App.Instance?.IsInHideout == true
            && App.Instance.RaidSession?.RaidState?.PlayerEntity?.LootTargetId == EId.None;
        internal bool IsStationOpen => _station.HasValue;

        internal void OpenAtStation(BuildingKind kind)
        {
            _station = kind;
            Open();
        }

        public void Open() => Open(false);

        internal void Open(bool repair)
        {
            if (_root == null) return;

            _root.Q<Label>("closeHint").text = Adapters.ControlBindings.Label("Tab") + "   Close";
            // Mount invisible, then drop the fading class next frame so the
            // USS opacity transition runs (0 → 1). Mirrors WeaponBuilderWindow.
            int gen = ++_fadeGen;
            _isVisible = true;
            _worldBlur.SetVisible(!IsBuilderOpen());
            _sourceCount = -1;
            _lootList.scrollOffset = Vector2.zero;
            SwitchPage(repair ? "repair" : _station == BuildingKind.Crafting ? "craft" : "bag");
            if (repair)
            {
                SelectTradeTab(false);
                _tradeTabs.style.display = DisplayStyle.None;
                _vendor = FindNearbyShop();
                _repairVersion = -1;
                _repairItems.scrollOffset = Vector2.zero;
            }
            _lastPlayerInvVersion = -1; // force first bind on open
            _root.style.display = DisplayStyle.Flex;
            if (_inner != null) _inner.AddToClassList(FadingClass);
            RefreshAll();

            _root.schedule.Execute(() =>
            {
                if (gen != _fadeGen) return;
                if (_inner != null) _inner.RemoveFromClassList(FadingClass);
            }).StartingIn(0);
        }

        public void Close()
        {
            if (_root == null) return;
            CancelActiveDrag();
            if (_repairOpen)
            {
                ClearRepairs();
                _vendor = null;
            }
            ClearSelection();
            _contextMenu?.Hide();
            ClearHoverFeedback();

            // Start fade-out, then collapse display after the transition.
            int gen = ++_fadeGen;
            _isVisible = false;
            _station = null;
            _stashTab = false;
            _worldBlur?.SetVisible(false);
            if (_inner != null) _inner.AddToClassList(FadingClass);

            _root.schedule.Execute(() =>
            {
                if (gen != _fadeGen) return;
                _root.style.display = DisplayStyle.None;
                RemoveAllSubPanels();
                _target = EId.None;
                _floorItems.Clear();
                if (_inner != null) _inner.RemoveFromClassList(FadingClass);
            }).StartingIn(FadeDurationMs);
        }

        // ── Build ─────────────────────────────────────────────

        void BuildDocument()
        {
            _doc = GetComponent<UIDocument>();
            if (_doc == null) _doc = gameObject.AddComponent<UIDocument>();

            var panel = Resources.Load<PanelSettings>("UI/Inventory/InventoryPanelSettings");
            if (panel != null)
            {
                // Re-apply scale config in code — Unity caches PanelSettings
                // asset edits unreliably across domain reloads. See
                // docs/ai/ui-styling.md "Override PanelSettings scale fields in code".
                panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                panel.referenceResolution = new Vector2Int(1920, 1080);
                panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                panel.match = 0.5f;
                _doc.panelSettings = panel;
            }
            else
            {
                Debug.LogWarning("[InventoryWindow] InventoryPanelSettings missing at Resources/UI/Inventory/.");
            }

            var visualTree = Resources.Load<VisualTreeAsset>("UI/Inventory/InventoryWindow");
            if (visualTree != null)
                _doc.visualTreeAsset = visualTree;
            else
                Debug.LogWarning("[InventoryWindow] InventoryWindow.uxml missing at Resources/UI/Inventory/.");

            _root = _doc.rootVisualElement;
            if (_root == null) return;

            _backdrop       = _root.Q<VisualElement>("backdrop");
            _inner          = _root.Q<VisualElement>("inner");
            _window         = _root.Q<VisualElement>("window");
            _closeBtn       = _root.Q<Button>("closeBtn");
            _creditsLabel   = _root.Q<Label>("creditsLabel");
            _equipmentRow   = _root.Q<VisualElement>("equipmentRow");
            _backpackGrid   = _root.Q<VisualElement>("backpackGrid");
            _subPanelsHost  = _root.Q<VisualElement>("subPanels");
            _lootList = new ScrollView(ScrollViewMode.Vertical) { name = "lootList",
                horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            _subPanelsHost.Add(_lootList);

            if (_closeBtn != null)
                _closeBtn.clicked += Close;

            _contextMenu = new ContextMenuElement();
            _root.Add(_contextMenu);
            // Capture-phase pointer-down on root dismisses an open menu when
            // the click lands outside the menu's bounds.
            _root.RegisterCallback<PointerDownEvent>(OnRootPointerDown, TrickleDown.TrickleDown);
        }

        void OnRootPointerDown(PointerDownEvent evt)
        {
            if (_contextMenu == null || !_contextMenu.IsVisible) return;
            if (_contextMenu.worldBound.Contains(evt.position)) return;
            _contextMenu.Hide();
        }

        void BuildPlayerSlots()
        {
            if (_equipmentRow == null || _backpackGrid == null) return;

            _weaponSlots = new InventorySlotElement[InventoryState.WeaponSlotCount];
            for (int i = 0; i < InventoryState.WeaponSlotCount; i++)
            {
                var s = new InventorySlotElement(InventorySlotElement.SlotKind.Equipment, "+");
                _weaponSlots[i] = s;
                WireSlotInteractions(s);
            }

            _helmetSlot = new InventorySlotElement(InventorySlotElement.SlotKind.Equipment, "+");
            WireSlotInteractions(_helmetSlot);

            _armorSlot = new InventorySlotElement(InventorySlotElement.SlotKind.Equipment, "+");
            WireSlotInteractions(_armorSlot);

            _backpackSlots = new InventorySlotElement[InventoryState.BackpackSize];
            for (int i = 0; i < InventoryState.BackpackSize; i++)
            {
                var s = new InventorySlotElement(InventorySlotElement.SlotKind.Backpack, "");
                _backpackGrid.Add(s);
                _backpackSlots[i] = s;
                WireSlotInteractions(s);
            }
        }

        // ── Refresh ───────────────────────────────────────────

        void RefreshAll()
        {
            if (_isDragging) return; // Stale slot refs would break if we reconcile mid-drag.

            if (_repairOpen)
            {
                if (!AtRepairCounter) Close();
                else if (_repairVersion != App.Instance.Player.Inventory.Version || _repairBalance != App.Instance.Player.Credits)
                    ListRepairs();
                return;
            }

            if (_creditsLabel != null)
                _creditsLabel.text = $"{App.Instance?.Player?.Credits ?? 0:N0} ¢";

            var inventory = App.Instance?.Player?.Inventory;
            var registry  = App.Instance?.CoreDefinitions;

            if (inventory == null)
            {
                ClearSelection();
                ClearPlayerSlots();
                RemoveAllSubPanels();
                _lastPlayerInvVersion = -1;
                return;
            }

            // Skip player-pane rebind when inventory hasn't been mutated since
            // last frame. Sub-panel refresh below always runs (depends on
            // player position для distance filtering of nearby lootables/floor).
            if (inventory.Version != _lastPlayerInvVersion)
            {
                BindPlayerSlots(inventory, registry);
                _lastPlayerInvVersion = inventory.Version;
            }

            bool canBrowse = CanBrowseStash;
            _stashButton.style.display = canBrowse ? DisplayStyle.Flex : DisplayStyle.None;
            if (_stashTab && !canBrowse) SelectInventoryTab("bag");
            RefreshSubPanels(registry);
            RefreshPages(inventory);
            RefreshTradeTabs();
        }

        void BindPlayerSlots(InventoryState inventory, Adapters.ICoreDefinitionRegistry registry)
        {
            for (int i = 0; i < _weaponSlots.Length; i++)
            {
                var item = i < inventory.WeaponSlots.Length ? inventory.WeaponSlots[i] : null;
                _weaponSlots[i].Bind(InventorySlotRef.Weapon(i), item, quickSlotKey: -1, registry);
            }

            _helmetSlot.Bind(InventorySlotRef.Helmet(), inventory.HelmetSlot, quickSlotKey: -1, registry);
            _armorSlot.Bind(InventorySlotRef.BodyArmor(), inventory.BodyArmorSlot, quickSlotKey: -1, registry);

            for (int i = 0; i < _backpackSlots.Length; i++)
            {
                var item = i < inventory.Backpack.Length ? inventory.Backpack[i] : null;
                _backpackSlots[i].Bind(InventorySlotRef.BackpackSlot(i),
                    item, FindQuickSlotKey(inventory, i), registry);
            }
        }

        void ClearPlayerSlots()
        {
            foreach (var s in _weaponSlots)   s.Bind(default, null, -1, null);
            _helmetSlot?.Bind(default, null, -1, null);
            _armorSlot?.Bind(default, null, -1, null);
            foreach (var s in _backpackSlots) s.Bind(default, null, -1, null);
        }

        // Keep progress across panel rebuilds without retaining inventories after a raid.
        readonly ConditionalWeakTable<IReadOnlyList<ItemState>, LootSearch> _searches = new();
        int _lastSearchFrame = -1;

        int _revealFrame = -1;
        EId _searchTarget, _revealTarget;
        bool _searchContainer, _hasHidden;

        // Dragging suspends panel binding. Keep the target so resuming doesn't replay the latch.
        internal LootSearchFeedback SearchFeedback =>
            isActiveAndEnabled && _isVisible && _page == "loot" &&
            (_lastSearchFrame == Time.frameCount || _isDragging)
                ? new LootSearchFeedback(_searchTarget, _searchContainer, _hasHidden,
                    _revealFrame == Time.frameCount && _revealTarget == _searchTarget, _isDragging)
                : default;

        LootSearch SearchFor(IReadOnlyList<ItemState> items, ref float remaining, out int revealed)
        {
            var search = _searches.GetValue(items, static source => new LootSearch(source));
            remaining = search.Advance(items, remaining, out revealed);
            return search;
        }

        void RefreshSubPanels(Adapters.ICoreDefinitionRegistry registry)
        {
            _searchTarget = EId.None;
            if (_subPanelsHost == null) return;

            // Side-by-side з Builder: ховаємо праву колонку — Builder сидить
            // y тій самій горизонтальній зоні (right-anchored 1280px), а у
            // workbench-режимі лут-джерел поряд все одно немає.
            if (IsBuilderOpen())
            {
                RemoveAllSubPanels();
                return;
            }


            _scratchWanted.Clear();
            _listIndex = 0;
            _lootList.style.display = ShowingStash ? DisplayStyle.None : DisplayStyle.Flex;

            bool inHideout = App.Instance != null && App.Instance.IsInHideout;
            var state  = App.Instance?.RaidSession?.RaidState;
            var player = state?.PlayerEntity;
            if (ShowingStash)
                BindStashPanel(_scratchWanted, registry);
            else if (!IsStationOpen && player != null)
            {
                if (player.LootTargetId != EId.None)
                    BindLootablePanels(state, _scratchWanted, registry);
                if (!inHideout)
                    BindFloorPanel(state, player.Position, _scratchWanted, registry);
            }

            if (_page == "loot") _lastSearchFrame = Time.frameCount;

            // Sweep out sub-panels for sources that disappeared (player walked
            // away, container got cleaned up, hideout returned to raid, etc).
            _scratchRemoveKeys.Clear();
            foreach (var key in _subPanels.Keys)
                if (!_scratchWanted.Contains(key)) _scratchRemoveKeys.Add(key);
            foreach (var key in _scratchRemoveKeys)
            {
                if (_hoveredSlot != null && _subPanels[key].Contains(_hoveredSlot))
                    ClearHoverFeedback();
                _subPanels[key].RemoveFromHierarchy();
                _subPanels.Remove(key);
            }
        }

        void BindStashPanel(HashSet<string> wanted, Adapters.ICoreDefinitionRegistry registry)
        {
            var player = App.Instance.Player;
            if (player == null) return;
            var stash = player.Stash;

            const string key = "stash";
            wanted.Add(key);
            int capacity = StashSystem.Capacity(player);
            int occupied = StashSystem.Occupied(stash);
            int slots = Mathf.Max(capacity, stash.Count);
            string title = $"Slots    {occupied} / {capacity}";
            if (occupied >= capacity) title += "    FULL";
            var panel = EnsureSubPanel(key, title, InventorySlotElement.SlotSource.Stash, default);
            panel.EnsureSlotCount(slots);
            for (int i = 0; i < slots; i++)
            {
                var slot = panel.Slots[i];
                slot.RightIndex = i;
                slot.Bind(InventorySlotRef.BackpackSlot(i), i < stash.Count ? stash[i] : null, -1, registry);
                ApplyFilter(slot, panel.StashFilter.index);
            }
        }

        void BindLootablePanels(RaidState state, HashSet<string> wanted, Adapters.ICoreDefinitionRegistry registry)
        {
            LootSystem.CollectLootSources(state, _lootSources);
            float remaining = _page == "loot" && _lastSearchFrame != Time.frameCount &&
                              (!state.PlayerEntity.IsPaused || App.Instance.Arena != null)
                ? Mathf.Min(Time.unscaledDeltaTime, 0.1f) : 0f;
            foreach (var lootable in _lootSources)
            {
                if (lootable.Inventory == null) continue;

                var inv = lootable.Inventory;

                // Compact view (like floor items) — render only populated backpack
                // slots. Empty positions у corpse/container приховуємо, бо 20-cell
                // sparse grid візуально плутає. Original backpack index лишається
                // у slot.SlotRef для transfer-операцій (TryTransfer/TryMove
                // використовують SlotRef.Index, а не display position).
                int populated = 0;
                for (int i = 0; i < inv.Backpack.Length; i++)
                    if (inv.Backpack[i] != null) populated++;


                var key = "loot:" + lootable.Id;
                wanted.Add(key);
                var title = ResolveLootableTitle(lootable);
                if (!lootable.IsShop) title += $"    {populated} / {inv.Backpack.Length}";
                var panel = EnsureSubPanel(key, title,
                    InventorySlotElement.SlotSource.Loot, lootable.Id);
                panel.EnsureSlotCount(populated);
                int revealed = 0;
                var search = lootable.IsShop ? null : SearchFor(inv.Backpack, ref remaining, out revealed);
                if (revealed > 0)
                {
                    _revealFrame = Time.frameCount;
                    _revealTarget = lootable.Id;
                }

                bool hasHidden = false;
                int displayIdx = 0;
                for (int i = 0; i < inv.Backpack.Length; i++)
                {
                    var item = inv.Backpack[i];
                    if (item == null) continue;
                    var slot = panel.Slots[displayIdx];
                    slot.RightIndex = i; // preserve original backpack index
                    slot.Bind(InventorySlotRef.BackpackSlot(i), item, -1, registry, search);
                    hasHidden |= slot.IsConcealed;
                    slot.SetShopPrice(lootable.IsShop ? ShopSystem.GetBuyPrice(lootable, item) : -1);
                    displayIdx++;
                }
                // Sounds follow only the interacted source. Nearby sources are listed after it.
                if (search != null && lootable.Id == state.PlayerEntity.LootTargetId)
                {
                    _searchTarget = lootable.Id;
                    _hasHidden = hasHidden;
                    _searchContainer = lootable.IsContainer;
                }
                panel.TakeAllButton?.SetEnabled(populated > 0 && !hasHidden);
            }
        }

        void BindFloorPanel(RaidState state, Vector3 playerPos,
            HashSet<string> wanted, Adapters.ICoreDefinitionRegistry registry)
        {
            _floorItems.Clear();
            for (int i = 0; i < state.GroundItems.Count; i++)
            {
                var gi = state.GroundItems[i];
                if (LootSystem.CanReach(playerPos, gi))
                    _floorItems.Add(gi);
            }
            if (_floorItems.Count == 0) return;

            const string key = "floor";
            wanted.Add(key);
            var panel = EnsureSubPanel(key, $"ON THE FLOOR ({_floorItems.Count})",
                InventorySlotElement.SlotSource.Floor, default);
            panel.EnsureSlotCount(_floorItems.Count);
            for (int i = 0; i < _floorItems.Count; i++)
            {
                var gi = _floorItems[i];
                var slot = panel.Slots[i];
                slot.RightIndex = i;
                slot.Bind(InventorySlotRef.BackpackSlot(i), gi.ToItem(), -1, registry);
            }
        }

        LootSubPanelElement EnsureSubPanel(string key, string title,
            InventorySlotElement.SlotSource source, EId lootableId)
        {
            if (!_subPanels.TryGetValue(key, out var panel))
            {
                panel = new LootSubPanelElement(WireSlotInteractions, source == InventorySlotElement.SlotSource.Stash);
                if (_iconRegistry != null) panel.SetIconRegistry(_iconRegistry);
                _subPanels[key] = panel;
                if (source == InventorySlotElement.SlotSource.Stash) _subPanelsHost.Add(panel);
                panel.SetSourceMeta(source, lootableId);
                if (source == InventorySlotElement.SlotSource.Loot && ResolveLootable(lootableId)?.IsShop == true)
                    panel.AddToClassList("shop-grid");
                panel.SetCellSize(SourceCellSize(panel));
                if (source == InventorySlotElement.SlotSource.Stash)
                    panel.AddStashControls(_filter.choices, () => SortItems(true));
                else AddTakeAll(panel);
            }
            if (source != InventorySlotElement.SlotSource.Stash)
            {
                var list = _lootList.contentContainer;
                if (_listIndex >= list.childCount || list[_listIndex] != panel)
                    list.Insert(_listIndex, panel);
                _listIndex++;
            }
            panel.SetTitle(title);
            return panel;
        }

        void RemoveAllSubPanels()
        {
            foreach (var panel in _subPanels.Values) panel.RemoveFromHierarchy();
            _subPanels.Clear();
            _lootSources.Clear();
        }

        static bool IsBuilderOpen()
        {
            var player = App.Instance?.RaidSession?.RaidState?.PlayerEntity;
            return player != null && player.BuilderTargetId != EId.None;
        }

        static string ResolveLootableTitle(LootableContainerState lootable)
        {
            if (lootable == null) return "LOOT";
            // Shop panel surfaces the vendor name + live credit balance so players
            // see what they can afford without opening a separate UI.
            if (lootable.IsShop)
            {
                return string.IsNullOrEmpty(lootable.OwnerNpcId)
                    ? "TRADE"
                    : lootable.OwnerNpcId.ToUpperInvariant();
            }
            if (!string.IsNullOrEmpty(lootable.TypeId)
                && Constants.ContainerConstants.TryGetConfig(lootable.TypeId, out var cfg)
                && !string.IsNullOrEmpty(cfg.DisplayName))
                return cfg.DisplayName.ToUpperInvariant();
            return lootable.IsContainer ? "LOOT" : "CORPSE";
        }

        static int FindQuickSlotKey(InventoryState inventory, int backpackIndex)
        {
            var bindings = inventory.QuickSlotBindings;
            for (int q = 0; q < bindings.Length; q++)
                if (bindings[q] == backpackIndex)
                    return q + InventoryState.QuickSlotKeyOffset;
            return -1;
        }

        void HideImmediate()
        {
            if (_root == null) return;
            _isVisible = false;
            _station = null;
            _stashTab = false;
            _worldBlur?.SetVisible(false);
            _root.style.display = DisplayStyle.None;
        }

        // ── Slot enumeration ──────────────────────────────────

        IEnumerable<InventorySlotElement> EnumerateAllSlots()
        {
            if (_weaponSlots != null)
                foreach (var s in _weaponSlots) yield return s;
            if (_helmetSlot != null) yield return _helmetSlot;
            if (_armorSlot != null)  yield return _armorSlot;
            if (_backpackSlots != null)
                foreach (var s in _backpackSlots) yield return s;
            foreach (var panel in _subPanels.Values)
                for (int i = 0; i < panel.Slots.Count; i++) yield return panel.Slots[i];
        }

        // Player-pane slots that can hold a weapon or a mod (the only slots the attachment
        // compatibility highlight touches). Helmet/armor + right-pane sources excluded.
        IEnumerable<InventorySlotElement> EnumeratePlayerItemSlots()
        {
            if (_weaponSlots != null)
                foreach (var s in _weaponSlots) if (s != null) yield return s;
            if (_backpackSlots != null)
                foreach (var s in _backpackSlots) if (s != null) yield return s;
        }

        // ── Attachment compatibility cross-highlight ──────────
        // Hovering (or dragging) a mod lights up the weapons it can install on; hovering a
        // weapon lights up the mods that fit it. Shared yellow-orange "can upgrade" accent.

        void ApplyCompatHighlight(InventorySlotElement subject)
        {
            ClearCompatHighlight();
            var item = subject?.CurrentItem;
            if (item == null) return;
            var reg = App.Instance?.CoreDefinitions;
            if (reg == null) return;

            var subjectMod = AttachmentInstallSystem.Resolve(reg, item.DefinitionId);
            if (subjectMod != null)
            {
                // Subject is a mod → highlight weapons with a FREE matching slot (can add, not swap).
                foreach (var s in EnumeratePlayerItemSlots())
                {
                    if (s == subject) continue;
                    var w = s.CurrentItem;
                    if (w != null && w.HasWeaponConfiguration && AttachmentInstallSystem.CanInstallIntoFreeSlot(w, subjectMod, reg))
                        s.SetCompatible(true);
                }
                return;
            }

            if (item.HasWeaponConfiguration)
            {
                // Subject is a weapon → highlight mods whose slot is FREE on it (can add, not swap).
                foreach (var s in EnumeratePlayerItemSlots())
                {
                    if (s == subject) continue;
                    var modItem = s.CurrentItem;
                    if (modItem == null) continue;
                    var md = AttachmentInstallSystem.Resolve(reg, modItem.DefinitionId);
                    if (md != null && AttachmentInstallSystem.CanInstallIntoFreeSlot(item, md, reg))
                        s.SetCompatible(true);
                }
            }
        }

        void ClearCompatHighlight()
        {
            foreach (var s in EnumeratePlayerItemSlots())
                s.SetCompatible(false);
        }

        // ── Drag-and-drop ─────────────────────────────────────

        void WireSlotInteractions(InventorySlotElement slot)
        {
            slot.RegisterCallback<PointerDownEvent>(evt => OnSlotPointerDown(slot, evt));
            slot.RegisterCallback<PointerMoveEvent>(evt => OnSlotPointerMove(slot, evt));
            slot.RegisterCallback<PointerUpEvent>(evt   => OnSlotPointerUp(slot, evt));
            slot.RegisterCallback<PointerCaptureOutEvent>(evt => OnSlotPointerCaptureOut(slot, evt));
            slot.RegisterCallback<PointerEnterEvent>(evt => OnSlotPointerEnter(slot, evt));
            slot.RegisterCallback<PointerLeaveEvent>(evt => OnSlotPointerLeave(slot, evt));
        }

        void OnSlotPointerEnter(InventorySlotElement slot, PointerEnterEvent evt)
        {
            // Close() keeps the hierarchy mounted during the fade-out. Do not
            // let pointer movement in that interval resurrect a dismissed tooltip.
            if (!_isVisible) return;

            _hoveredSlot = slot;
            if (_isDragging) return;
            if (slot.CurrentItem == null) return;

            // Resolve shop context: if hovering a shop slot use that shop directly
            // (Buy price). Otherwise use any nearby shop (Sell price) — gives stash /
            // loot / player slots a value indicator while trading.
            // Resolved before the compare branch: the panel takes over from the tooltip whenever
            // a weapon is equipped, so it needs the same pricing context to work in a shop.
            LootableContainerState shopCtx = null;
            bool itemIsInShop = false;
            if (slot.Source == InventorySlotElement.SlotSource.Loot)
            {
                var lootable = ResolveLootable(slot.SourceLootableId);
                if (lootable != null && lootable.IsShop)
                {
                    shopCtx = lootable;
                    itemIsInShop = true;
                }
            }
            if (shopCtx == null) shopCtx = FindNearbyShop();

            // Weapon → side-by-side compare vs the equipped baseline (auto). Falls back to the
            // normal single tooltip when nothing is equipped to compare against, or when the
            // hovered weapon is itself equipped.
            if (TryShowWeaponCompare(slot, evt.position, shopCtx, itemIsInShop)) return;

            var tooltip = TooltipController.Instance;
            if (tooltip == null) return;

            var model = ItemTooltipBuilder.For(slot.CurrentItem,
                App.Instance?.CoreDefinitions, App.Instance?.QuestDatabase,
                shopCtx, itemIsInShop,
                // "Right-click to modify" only for player-owned weapons — Modify is offered in
                // BuildPlayerOptions (SlotSource.Player), not for Loot/Floor/Stash.
                canModify: slot.Source == InventorySlotElement.SlotSource.Player);
            tooltip.ShowFromPanel(model, evt.position, EquippedWeaponTag(slot));

            // Cross-highlight: hovering a mod lights up weapons it fits (and vice-versa).
            ApplyCompatHighlight(slot);
        }

        void OnSlotPointerLeave(InventorySlotElement slot, PointerLeaveEvent _)
        {
            if (_hoveredSlot == slot) _hoveredSlot = null;
            TooltipController.Instance?.Hide();
            if (!_isDragging) ClearCompatHighlight();
            HideWeaponCompare();
        }

        void ClearHoverFeedback()
        {
            _hoveredSlot = null;
            TooltipController.Instance?.Hide();
            ClearCompatHighlight();
            HideWeaponCompare();
        }

        // Shows the two-column weapon compare (hovered vs equipped baseline) and returns true
        // when it took over from the normal tooltip. False → caller shows the normal tooltip
        // (item isn't a weapon, is itself equipped, or nothing is equipped to compare against).
        bool TryShowWeaponCompare(InventorySlotElement slot, Vector2 panelPos,
            LootableContainerState shopCtx = null, bool itemIsInShop = false)
        {
            var panel = WeaponComparePanel.Instance;
            var item = slot.CurrentItem;
            if (panel == null || item == null || !item.HasWeaponConfiguration) return false;

            var inv = App.Instance?.Player?.Inventory;
            if (inv == null) return false;
            int selected = App.Instance?.RaidSession?.RaidState?.PlayerEntity?.SelectedHotbarSlot ?? -1;

            var candidates = WeaponCompareTarget.Candidates(inv.WeaponSlots, selected, item);
            if (candidates.Count == 0) return false; // nothing to compare → fall back to normal tooltip

            _compareItem = item;
            _comparePos = panelPos;
            _compareCandidates = candidates;
            _compareSelectedSlot = selected;
            _compareHoveredTag = HoveredTag(slot);
            _compareShopCtx = shopCtx;
            _compareItemIsInShop = itemIsInShop;
            // Same rule as the tooltip: Modify is only offered on player-owned weapons.
            _compareCanModify = slot.Source == InventorySlotElement.SlotSource.Player;
            // If Alt is already held when the hover starts, open straight on the alternative.
            _compareAltHeld = Keyboard.current != null && Keyboard.current[Key.LeftAlt].isPressed;

            var baseline = WeaponCompareTarget.Pick(candidates, _compareAltHeld ? 1 : 0);
            TooltipController.Instance?.Hide(); // make sure the single tooltip isn't also up
            panel.Show(item, _compareHoveredTag, baseline, BaselineTag(baseline, inv, selected),
                       candidates.Count > 1, panelPos,
                       shopCtx, itemIsInShop, _compareCanModify);
            return true;
        }

        // Header for the hovered column. Equipped weapons never get here (single tooltip).
        static string HoveredTag(InventorySlotElement slot)
        {
            return slot.Source switch
            {
                InventorySlotElement.SlotSource.Player => "BACKPACK",
                InventorySlotElement.SlotSource.Stash  => "STASH",
                _ => "LOOT",
            };
        }

        // Header for the single tooltip of a weapon sitting in an equipment slot; null otherwise.
        static string EquippedWeaponTag(InventorySlotElement slot)
        {
            if (slot.Source != InventorySlotElement.SlotSource.Player
                || slot.SlotRef.Type != SlotType.Weapon
                || slot.CurrentItem == null || !slot.CurrentItem.HasWeaponConfiguration)
                return null;
            int selected = App.Instance?.RaidSession?.RaidState?.PlayerEntity?.SelectedHotbarSlot ?? -1;
            return BaselineTag(slot.CurrentItem, App.Instance?.Player?.Inventory, selected);
        }

        // Header for an equipped weapon; the currently-selected one is also marked IN HAND.
        static string BaselineTag(ItemState baseline, InventoryState inv, int selectedSlot)
        {
            if (inv != null && selectedSlot >= 0 && selectedSlot < inv.WeaponSlots.Length
                && ReferenceEquals(inv.WeaponSlots[selectedSlot], baseline))
                return "EQUIPPED · IN HAND";
            return "EQUIPPED";
        }

        void HideWeaponCompare()
        {
            _compareItem = null;
            _compareCandidates = null;
            WeaponComparePanel.Instance?.Hide();
        }

        // While inventory open + cursor over a player-backpack consumable,
        // pressing 3..9 binds that item to the quick slot directly (no menu).
        // Mirrors the legacy LootPopupView.HandleQuickSlotKeys path.
        void HandleQuickSlotKeys()
        {
            if (_repairOpen) return;
            var hovered = _hoveredSlot;
            if (hovered == null || hovered.CurrentItem == null) return;
            if (hovered.Source != InventorySlotElement.SlotSource.Player) return;
            if (hovered.SlotRef.Type != SlotType.Backpack) return;
            if (!QuickSlotRules.IsAssignable(hovered.CurrentItem.DefinitionId)) return;

            var kb = Keyboard.current;
            if (kb == null) return;

            var inv = App.Instance?.Player?.Inventory;
            if (inv == null) return;

            for (int qi = 0; qi < Adapters.ControlBindings.Slots.Length - 2; qi++)
            {
                if (!kb[Adapters.ControlBindings.Bound(Adapters.ControlBindings.Slots[qi + 2])].wasPressedThisFrame) continue;

                int backpackIndex = hovered.SlotRef.Index;

                // Clear any prior binding pointing at this same backpack slot
                // so a single item can't occupy two quick slots.
                for (int i = 0; i < inv.QuickSlotBindings.Length; i++)
                    if (inv.QuickSlotBindings[i] == backpackIndex)
                        inv.QuickSlotBindings[i] = -1;

                inv.QuickSlotBindings[qi] = backpackIndex;
                inv.Version++; // hotbar badge cache invalidate
                break;
            }
        }

        void OnSlotPointerDown(InventorySlotElement slot, PointerDownEvent evt)
        {
            // Ignore input during fade-out — window's `_root` still has
            // display:Flex while opacity transitions, so pointer events can
            // technically fire. Starting a drag here would orphan the ghost
            // when Close()'s scheduled callback collapses display.
            if (!_isVisible) return;
            if (_repairOpen) return;

            if (evt.button == 1)
            {
                _lastClickSlot = null;
                ClearSelection();
                ShowContextMenu(slot, evt.position);
                evt.StopPropagation();
                return;
            }
            if (evt.button != 0) return;
            ClearSelection();
            if (slot.CurrentItem == null) return;
            if (_draggedSlot != null) return;

            _splitHalf = evt.ctrlKey && InventorySystem.HalfStack(slot.CurrentItem) > 0;
            _draggedSlot       = slot;
            _dragPointerId     = evt.pointerId;
            _dragStartPanelPos = evt.position;
            _isDragging        = false;
            slot.CapturePointer(evt.pointerId);
        }

        // ── Context menu ──────────────────────────────────────

        void ShowContextMenu(InventorySlotElement slot, Vector2 panelPos)
        {
            if (slot.CurrentItem == null) { _contextMenu?.Hide(); return; }
            TooltipController.Instance?.Hide();

            _scratchOptions.Clear();
            BuildContextOptions(slot, _scratchOptions);
            if (_scratchOptions.Count == 0) { _contextMenu.Hide(); return; }

            _contextMenu.Show(panelPos, _scratchOptions);
        }

        void BuildContextOptions(InventorySlotElement slot, List<ContextMenuElement.Option> opts)
        {
            switch (slot.Source)
            {
                case InventorySlotElement.SlotSource.Player:
                    BuildPlayerOptions(slot, opts);
                    break;
                case InventorySlotElement.SlotSource.Loot:
                    BuildLootOptions(slot, opts);
                    break;
                case InventorySlotElement.SlotSource.Floor:
                    opts.Add(new ContextMenuElement.Option {
                        Label = "Pick up", Hotkey = Adapters.ControlBindings.Label("F"),
                        OnClick = () => CtxPickUpFromFloor(slot) });
                    break;
                case InventorySlotElement.SlotSource.Stash:
                    opts.Add(new ContextMenuElement.Option {
                        Label = "Take", Hotkey = Adapters.ControlBindings.Label("F"),
                        OnClick = () => CtxTakeFromStash(slot) });
                    break;
            }
        }

        void BuildPlayerOptions(InventorySlotElement slot, List<ContextMenuElement.Option> opts)
        {
            var inv = App.Instance?.Player?.Inventory;
            if (inv == null) return;

            if (!App.Instance.IsInHideout && slot.SlotRef.Type == SlotType.Backpack &&
                (QuickSlotRules.IsMedkit(slot.CurrentItem?.DefinitionId) ||
                 QuickSlotRules.IsBandage(slot.CurrentItem?.DefinitionId)))
            {
                var captured = slot;
                opts.Add(new ContextMenuElement.Option {
                    Label = "Use",
                    OnClick = () => CtxUseMedicine(captured) });
            }

            AddItemActions(slot, opts);

            // Weapon attachment editing — opens the modal editor anywhere (P2.2c).
            if (slot.CurrentItem != null && slot.CurrentItem.HasWeaponConfiguration)
            {
                var weapon = slot.CurrentItem;
                opts.Add(new ContextMenuElement.Option {
                    Label = "Modify",
                    OnClick = () => View.UI.Attachments.AttachmentEditorWindow.Instance?.Open(weapon) });
            }

            // Quick-slot bind options for backpack consumables.
            if (slot.SlotRef.Type == SlotType.Backpack &&
                slot.CurrentItem != null &&
                QuickSlotRules.IsAssignable(slot.CurrentItem.DefinitionId))
            {
                int srcIdx = slot.SlotRef.Index;
                int boundAt = -1;
                for (int i = 0; i < inv.QuickSlotBindings.Length; i++)
                    if (inv.QuickSlotBindings[i] == srcIdx) { boundAt = i; break; }

                for (int qi = 0; qi < InventoryState.QuickSlotCount; qi++)
                {
                    int captured = qi;
                    int keyNum = qi + InventoryState.QuickSlotKeyOffset;
                    if (qi == boundAt)
                        opts.Add(new ContextMenuElement.Option {
                            Label = $"Unbind from {Adapters.ControlBindings.Slot(keyNum)}",
                            OnClick = () => CtxUnbindQuickSlot(captured) });
                    else
                        opts.Add(new ContextMenuElement.Option {
                            Label = $"Bind to {Adapters.ControlBindings.Slot(keyNum)}",
                            OnClick = () => CtxBindToQuickSlot(srcIdx, captured) });
                }
            }

            if (App.Instance.IsInHideout)
                opts.Add(new ContextMenuElement.Option {
                    Label = "Stash", Hotkey = "Del",
                    OnClick = () => CtxStashPlayer(slot) });
            else
                opts.Add(new ContextMenuElement.Option {
                    Label = "Drop", Hotkey = "Del",
                    OnClick = () => ConfirmDrop(slot) });

            // Sell — only when a shop is in range. We show the actual sell price so
            // the player doesn't have to drag-and-guess. Picks the first in-range
            // shop; with one NPC at a time this is unambiguous.
            var item = slot.CurrentItem;
            if (item != null && slot.SlotRef.Type == SlotType.Backpack)
            {
                var shop = FindNearbyShop();
                if (shop != null)
                {
                    int price = ShopSystem.GetSellPrice(shop, item);
                    var captured = slot;
                    var capturedShop = shop;
                    opts.Add(new ContextMenuElement.Option {
                        Label = $"Sell ({price}¢)",
                        OnClick = () => CtxSellToShop(captured, capturedShop) });
                }
            }
        }

        void BuildLootOptions(InventorySlotElement slot, List<ContextMenuElement.Option> opts)
        {
            // Buy label when the source is a shop, with the actual cost. Falls back
            // to "Pick up" for free loot / corpses.
            var lootable = ResolveLootable(slot.SourceLootableId);
            if (lootable != null && lootable.IsShop)
            {
                int price = ShopSystem.GetBuyPrice(lootable, slot.CurrentItem);
                int missing = price - App.Instance.Player.Credits;
                opts.Add(new ContextMenuElement.Option {
                    Label = missing > 0 ? $"Buy ({price}¢)\nNeed {missing}¢ more" : $"Buy ({price}¢)",
                    InsufficientFunds = missing > 0,
                    Hotkey = missing > 0 ? null : Adapters.ControlBindings.Label("F"),
                    OnClick = () => CtxPickUpFromLoot(slot) });
                return;
            }

            opts.Add(new ContextMenuElement.Option {
                Label = "Pick up", Hotkey = Adapters.ControlBindings.Label("F"),
                OnClick = () => CtxPickUpFromLoot(slot) });
            opts.Add(new ContextMenuElement.Option {
                Label = "Drop", Hotkey = "Del",
                OnClick = () => CtxDropFromLoot(slot) });
        }

        LootableContainerState FindNearbyShop()
        {
            var state = App.Instance?.RaidSession?.RaidState;
            var player = state?.PlayerEntity;
            if (player == null || player.LootTargetId == EId.None) return null;
            var target = LootSystem.GetLootable(state, player.LootTargetId);
            return target != null && target.IsShop && IsLootableInRange(target.Id) ? target : null;
        }

        void CtxSellToShop(InventorySlotElement slot, LootableContainerState shop)
        {
            var player = App.Instance?.Player;
            if (player == null || shop == null || slot.CurrentItem == null ||
                player.Inventory.GetSlot(slot.SlotRef) != slot.CurrentItem) return;
            if (SellItem(shop, slot.SlotRef)) ClearHoverFeedback();
        }

        static bool SellItem(LootableContainerState shop, InventorySlotRef slot)
        {
            var app = App.Instance;
            return ShopSystem.TrySell(app.Player, shop, slot, app.QuestDatabase, app.RaidSession?.TransactionEvents);
        }

        // ── Context actions ──────────────────────────────────

        void CtxUseMedicine(InventorySlotElement slot)
        {
            var session = App.Instance?.RaidSession;
            var inventory = App.Instance?.Player?.Inventory;
            if (session?.RaidState == null || inventory == null) return;

            int backpackIndex = slot.SlotRef.Index;
            string definitionId = inventory.Backpack[backpackIndex]?.DefinitionId;
            if (QuickSlotRules.IsMedkit(definitionId))
                MedkitSystem.TryStartFromInventory(
                    session.RaidState, inventory, backpackIndex, session.ConsumeEvents());
            else if (QuickSlotRules.IsBandage(definitionId))
                BandageSystem.TryStartFromInventory(
                    session.RaidState, inventory, backpackIndex, session.ConsumeEvents());
        }

        void CtxBindToQuickSlot(int backpackIndex, int qi)
        {
            var inv = App.Instance?.Player?.Inventory;
            if (inv == null) return;
            // Clear any prior binding pointing at this same backpack slot.
            for (int i = 0; i < inv.QuickSlotBindings.Length; i++)
                if (inv.QuickSlotBindings[i] == backpackIndex)
                    inv.QuickSlotBindings[i] = -1;
            inv.QuickSlotBindings[qi] = backpackIndex;
            inv.Version++; // hotbar badge у slot view depends on bindings — invalidate cache
        }

        void CtxUnbindQuickSlot(int qi)
        {
            var inv = App.Instance?.Player?.Inventory;
            if (inv == null) return;
            if (qi < 0 || qi >= inv.QuickSlotBindings.Length) return;
            inv.QuickSlotBindings[qi] = -1;
            inv.Version++;
        }

        void CtxDropPlayer(InventorySlotElement slot) =>
            DropItem(App.Instance.Player?.Inventory, slot.SlotRef);

        void CtxStashPlayer(InventorySlotElement slot)
        {
            var inv = App.Instance?.Player?.Inventory;
            if (inv == null) return;
            PushToStash(inv, slot.SlotRef);
        }

        static void ReportInventoryAction(RaidEventType action, ItemState weapon = null)
        {
            var session = App.Instance.RaidSession;
            if (session == null || session.Arena != null) return;
            var evt = new RaidEvent { Type = action };
            if (weapon != null)
            {
                var id = weapon.WeaponConfiguration.Delivery.DefinitionId;
                var registry = App.Instance.CoreDefinitions;
                evt.DeliveryPattern = !string.IsNullOrEmpty(id) && registry != null &&
                    registry.TryGetDelivery(id, out var delivery) && delivery != null
                    ? delivery.Pattern : FiringPattern.Auto;
            }
            session.ConsumeEvents().Append(evt);
        }

        static bool ConfirmMove(bool moved, InventorySlotRef? from, InventorySlotRef? to, bool merged = false)
        {
            if (!moved) return false;
            var inventory = App.Instance.Player.Inventory;
            var action = InventoryFeedback.Move(inventory, from, to, merged);
            // Read the actual item after the swap, including a replacement dragged
            // from the backpack into the old weapon's slot by a reverse drag.
            ItemState weapon = action switch
            {
                RaidEventType.InventoryWeaponEquipped =>
                    inventory.GetSlot(to?.Type == SlotType.Weapon ? to.Value : from.Value),
                RaidEventType.InventoryWeaponUnequipped => inventory.GetSlot(to.Value),
                _ => null
            };
            ReportInventoryAction(action, weapon);
            return true;
        }

        static bool MovePlayerItem(InventoryState inventory, InventorySlotRef from, InventorySlotRef to)
        {
            var item = inventory.GetSlot(from);
            int before = item?.StackCount ?? 0;
            if (!InventorySystem.TryMove(inventory, from, to)) return false;
            return ConfirmMove(true, from, to, item.StackCount < before);
        }

        // Report the outermost action only. Take all collects each transfer's return value.
        static bool ConfirmLootTake(bool moved, bool batch = false)
        {
            var session = App.Instance.RaidSession;
            return session == null || session.Arena != null ? moved :
                session.ConsumeEvents().ConfirmLootTake(moved, batch);
        }

        static void ReportPurchaseFailure(int price, bool targeted = false)
        {
            int missing = price - App.Instance.Player.Credits;
            string title = missing > 0 ? "Not enough credits" : targeted ? "Slot unavailable" : "Backpack full";
            string detail = missing > 0 ? $"You need {missing}¢ more."
                : targeted ? "Choose an empty, compatible slot." : "Make room for the entire item or stack.";
            NotificationOverlay.Instance?.Push(NotificationKind.Danger, "Shop", title, detail, 3f);
            ReportInventoryAction(RaidEventType.PurchaseRejected);
        }

        bool CtxPickUpFromLoot(InventorySlotElement slot, int preferredSlot = -1, bool batch = false)
        {
            var playerInv = App.Instance?.Player?.Inventory;
            var lootable  = ResolveLootable(slot.SourceLootableId);
            if (playerInv == null || lootable == null || !IsLootableInRange(slot.SourceLootableId)) return false;
            if (lootable.IsShop)
            {
                if (batch) return false;
                var stock = lootable.Inventory.GetSlot(slot.SlotRef);
                if (stock == null) return false;
                bool bought = ShopSystem.TryBuyToBackpack(App.Instance.Player, lootable, slot.SlotRef,
                    preferredSlot, App.Instance.RaidSession?.TransactionEvents);
                if (!bought) ReportPurchaseFailure(ShopSystem.GetBuyPrice(lootable, stock));
                return bought;
            }
            bool moved = LootSystem.TryTake(lootable.Inventory, slot.SlotRef, playerInv, preferredSlot);
            return batch ? moved : ConfirmLootTake(moved);
        }

        void CtxDropFromLoot(InventorySlotElement slot)
        {
            if (!IsLootableInRange(slot.SourceLootableId)) return;
            DropItem(ResolveLootInventory(slot.SourceLootableId), slot.SlotRef);
        }

        static void DropItem(InventoryState inventory, InventorySlotRef slot)
        {
            var session = App.Instance?.RaidSession;
            var state   = session?.RaidState;
            var player  = state?.PlayerEntity;
            if (player == null || inventory == null) return;

            var dropPos = session.DropPosition();
            var events = session.ConsumeEvents();
            if (InventorySystem.TryDrop(state, inventory, slot, dropPos, events) && session.Arena == null)
                events.LootDropped(dropPos);
        }

        bool CtxPickUpFromFloor(InventorySlotElement slot, int preferredSlot = -1)
        {
            if ((uint)slot.RightIndex >= _floorItems.Count) return false;
            var session = App.Instance?.RaidSession;
            if (session?.RaidState == null) return false;
            return ConfirmLootTake(InventorySystem.TryPickUp(session.RaidState, App.Instance.Player?.Inventory,
                _floorItems[slot.RightIndex].Id, session.ConsumeEvents(), preferredSlot));
        }

        bool CtxTakeFromStash(InventorySlotElement slot, int preferredSlot = -1) =>
            ConfirmLootTake(StashSystem.TryTake(App.Instance?.Player?.Stash, slot.RightIndex,
                App.Instance?.Player?.Inventory, preferredSlot));

        void OnSlotPointerMove(InventorySlotElement slot, PointerMoveEvent evt)
        {
            if (_draggedSlot != slot) return;
            if (!slot.HasPointerCapture(evt.pointerId)) return;

            if (!_isDragging)
            {
                Vector2 delta = (Vector2)evt.position - _dragStartPanelPos;
                if (delta.sqrMagnitude < DragThreshold * DragThreshold) return;
                _isDragging = true;
                _lastClickSlot = null;
                TooltipController.Instance?.Hide();
                HideWeaponCompare();
                CreateGhost(slot);
                if (slot.Source == InventorySlotElement.SlotSource.Stash ||
                    slot.Source == InventorySlotElement.SlotSource.Loot)
                {
                    ClearCompatHighlight();
                    foreach (var gear in _equipmentRow.Query<InventorySlotElement>().ToList())
                        gear.EnableInClassList("inv-slot--equip-target", CanDropOnTarget(gear));
                }
                else ApplyCompatHighlight(slot);
            }

            _dragPosition = evt.position;
            UpdateGhostPosition(evt.position);
            if (!_splitHalf && slot.Source == InventorySlotElement.SlotSource.Player && slot.SlotRef.Type == SlotType.Backpack)
                HotbarOverlay.Instance?.PreviewBackpackDrop(Mouse.current?.position.ReadValue() ?? Vector2.zero,
                    slot.SlotRef.Index);
            UpdateSlotHover(evt.position);
        }

        void OnSlotPointerUp(InventorySlotElement slot, PointerUpEvent evt)
        {
            if (_draggedSlot != slot) return;

            if (slot.HasPointerCapture(evt.pointerId))
                slot.ReleasePointer(evt.pointerId);

            if (_isDragging)
            {
                TryDropOnSlot(evt.position);
                DestroyGhost();
                ClearAllSlotHover();
            }
            else
            {
                // Released without crossing the drag threshold — this was a click, and the second
                // one inside the window is the quick-transfer gesture. Resolved here rather than on
                // pointer-down because at press time a click is indistinguishable from a drag start.
                if (_splitHalf || evt.ctrlKey)
                {
                    _lastClickSlot = null;
                    if (_splitHalf || InventorySystem.HalfStack(slot.CurrentItem) > 0)
                        SplitHalf(slot, null);
                    else QuickTransfer(slot);
                }
                else RegisterClick(slot);
            }

            _draggedSlot   = null;
            _dragPointerId = -1;
            _isDragging    = false;
        }

        // ── Double-click quick transfer ───────────────────────

        void RegisterClick(InventorySlotElement slot)
        {
            // Unscaled: the inventory is usable while the game is paused, where Time.time stands
            // still and every click would look simultaneous.
            double now = Time.unscaledTimeAsDouble;
            var item = slot.CurrentItem;
            if (item == null) { _lastClickSlot = null; return; }
            var shop = _page == "loot" && !ShowingStash ? FindNearbyShop() : null;
            var shopId = shop?.Id ?? EId.None;
            bool isDoubleClick = slot == _lastClickSlot && item.Id == _lastClickItemId &&
                shopId == _lastClickShopId && now - _lastClickTime <= DoubleClickSeconds;

            if (isDoubleClick)
            {
                _lastClickSlot = null;   // a third click starts a fresh pair, not another transfer
                _lastClickTime = 0d;
                if (shop == null) QuickTransfer(slot);
                else if (slot.Source == InventorySlotElement.SlotSource.Player && slot.SlotRef.Type == SlotType.Backpack)
                    CtxSellToShop(slot, shop);
                return;
            }

            _lastClickSlot = slot;
            _lastClickItemId = item.Id;
            _lastClickShopId = shopId;
            _lastClickTime = now;
        }

        /// <summary>
        /// Double-click = "send this item to the other side", with the destination slot chosen
        /// automatically. Every branch delegates to the same System-layer call the context menu
        /// uses — no transfer rules live here.
        ///
        /// Shop double-clicks are handled separately so Ctrl-click never initiates a sale.
        /// </summary>
        void QuickTransfer(InventorySlotElement slot)
        {
            if (slot.CurrentItem == null) return;

            bool moved;
            switch (slot.Source)
            {
                case InventorySlotElement.SlotSource.Loot:
                {
                    var lootable = ResolveLootable(slot.SourceLootableId);
                    if (lootable == null || lootable.IsShop) return;
                    moved = CtxPickUpFromLoot(slot);
                    break;
                }
                case InventorySlotElement.SlotSource.Floor:
                    moved = CtxPickUpFromFloor(slot);
                    break;
                case InventorySlotElement.SlotSource.Stash:
                    moved = CtxTakeFromStash(slot);
                    break;
                case InventorySlotElement.SlotSource.Player:
                    moved = QuickSendFromPlayer(slot);
                    break;
                default:
                    return;
            }

            // Slot contents are re-bound by the per-frame RefreshAll in Update; only the tooltip
            // needs a nudge, since it is pinned to an item that just moved out from under the cursor.
            if (moved) TooltipController.Instance?.Hide();
        }

        /// <summary>
        /// The mirror direction: player slot → whatever container is open on the right. An open
        /// loot container wins over the stash (if you opened a crate, that's where you're packing);
        /// shops are skipped by generic transfers.
        /// </summary>
        bool QuickSendFromPlayer(InventorySlotElement slot)
        {
            var playerInv = App.Instance?.Player?.Inventory;
            if (playerInv == null) return false;

            LootSubPanelElement stashPanel = null;
            foreach (var panel in _subPanels.Values)
            {
                if (panel.SlotSource == InventorySlotElement.SlotSource.Stash)
                {
                    stashPanel = panel;
                    continue;
                }
                if (panel.SlotSource != InventorySlotElement.SlotSource.Loot) continue;

                var lootable = ResolveLootable(panel.LootableId);
                if (lootable == null || lootable.IsShop) continue;
                if (TrySendToSubPanel(panel, playerInv, slot.SlotRef, allowShopSell: false))
                    return true;
            }

            return stashPanel != null
                   && TrySendToSubPanel(stashPanel, playerInv, slot.SlotRef, allowShopSell: false);
        }

        void OnSlotPointerCaptureOut(InventorySlotElement slot, PointerCaptureOutEvent _)
        {
            if (_draggedSlot != slot) return;
            DestroyGhost();
            ClearAllSlotHover();
            _draggedSlot   = null;
            _dragPointerId = -1;
            _isDragging    = false;
        }

        void CancelActiveDrag()
        {
            if (_draggedSlot == null) return;
            if (_dragPointerId >= 0 && _draggedSlot.HasPointerCapture(_dragPointerId))
                _draggedSlot.ReleasePointer(_dragPointerId);
            DestroyGhost();
            ClearAllSlotHover();
            _draggedSlot   = null;
            _dragPointerId = -1;
            _isDragging    = false;
        }

        // ── Drop / hover detection ────────────────────────────

        InventoryState SplitLootInventory(EId id)
        {
            var loot = ResolveLootable(id);
            return loot != null && !loot.IsShop && IsLootableInRange(id) ? loot.Inventory : null;
        }

        void SplitHalf(InventorySlotElement source, InventorySlotElement target, LootSubPanelElement panel = null)
        {
            var app = App.Instance;
            var player = app?.Player;
            var bag = player?.Inventory;
            var item = source.CurrentItem;
            int amount = InventorySystem.HalfStack(item);
            if (bag == null || amount == 0 || source == target || target?.IsConcealed == true ||
                (target != null && target.SlotRef.Type != SlotType.Backpack)) return;

            InventoryState owner = null;
            GroundItemState ground = null;
            switch (source.Source)
            {
                case InventorySlotElement.SlotSource.Player:
                    owner = bag;
                    break;
                case InventorySlotElement.SlotSource.Loot:
                    owner = SplitLootInventory(source.SourceLootableId);
                    if (owner == null) return;
                    break;
                case InventorySlotElement.SlotSource.Stash:
                    if ((uint)source.RightIndex >= player.Stash.Count || player.Stash[source.RightIndex] != item) return;
                    break;
                case InventorySlotElement.SlotSource.Floor:
                    if ((uint)source.RightIndex >= _floorItems.Count) return;
                    ground = _floorItems[source.RightIndex];
                    if (!ground.Id.Equals(item.Id) || ground.StackCount != item.StackCount) return;
                    break;
                default: return;
            }
            if (owner != null && owner.GetSlot(source.SlotRef) != item) return;

            // Ctrl-click uses the opposite pane. Without a container, split locally.
            if (target == null && panel == null && owner == bag && _page == "loot")
                foreach (var candidate in _subPanels.Values)
                    if (candidate.SlotSource == InventorySlotElement.SlotSource.Stash ||
                        candidate.SlotSource == InventorySlotElement.SlotSource.Loot)
                    {
                        panel = candidate;
                        break;
                    }

            var kind = target?.Source ?? panel?.SlotSource ?? InventorySlotElement.SlotSource.Player;
            if (kind == InventorySlotElement.SlotSource.Floor ||
                (ground != null && kind != InventorySlotElement.SlotSource.Player)) return;

            bool moved;
            if (ground != null)
                moved = InventorySystem.TryTakeGroundHalf(app.RaidSession.RaidState, ground, bag,
                    target?.SlotRef.Index ?? -1, app.AllocateEId);
            else if (kind == InventorySlotElement.SlotSource.Stash)
                moved = StashSystem.TrySplitToStash(player, item, owner, target?.RightIndex ?? -1, app.AllocateEId);
            else
            {
                var destination = kind == InventorySlotElement.SlotSource.Loot
                    ? SplitLootInventory(target?.SourceLootableId ?? panel.LootableId) : bag;
                moved = InventorySystem.TrySplitToBackpack(item, owner, amount, destination,
                    target?.SlotRef.Index ?? -1, app.AllocateEId);
            }
            if (!moved) return;
            ReportInventoryAction(InventoryFeedback.Split(source.Source, kind, target?.CurrentItem != null));
            TooltipController.Instance?.Hide();
            ClearSelection();
            RefreshAll();
        }

        void TryDropOnSlot(Vector2 panelPos)
        {
            if (_draggedSlot == null) return;
            var target = SlotUnder(panelPos);
            if (target?.IsConcealed == true) return;
            if (_splitHalf)
            {
                var panel = target == null ? FindSubPanelAt(panelPos) : null;
                if (target != null || panel != null) SplitHalf(_draggedSlot, target, panel);
                return;
            }

            // Drop outside any slot → priority order:
            //  1. backpack→hotbar drag-bind (only when item is QuickSlotRules-assignable);
            //  2. silent cancel if drop landed on ANY UTK panel (inv body, sub-panel
            //     gap, hotbar but not over a slot, builder palette, tooltip, etc);
            //  3. drop-to-ground/stash if drop is completely outside pick-enabled UI.
            // Uses panel.Pick across all live docs so future modals automatically
            // count as "do not drop here".
            if (target == null)
            {
                Vector2 mouseScreen = UnityEngine.InputSystem.Mouse.current?.position.ReadValue() ?? Vector2.zero;

                if (_draggedSlot.Source == InventorySlotElement.SlotSource.Player &&
                    _draggedSlot.SlotRef.Type == SlotType.Backpack &&
                    HotbarOverlay.Instance != null &&
                    HotbarOverlay.Instance.TryBindFromBackpack(mouseScreen, _draggedSlot.SlotRef.Index))
                {
                    RefreshAll();
                    return;
                }

                // Drop landed inside a sub-panel's empty area (not on a slot) —
                // treat as "transfer to this panel" by auto-picking a free slot.
                var subPanel = FindSubPanelAt(panelPos);
                if (subPanel != null && TryDropOnSubPanel(subPanel))
                {
                    RefreshAll();
                    return;
                }

                if (UiPanelHitTest.IsScreenPointOverUi(mouseScreen)) return;
                DropOutsideSlot();
                return;
            }
            if (target == _draggedSlot) return;

            bool ok = false;
            if (_draggedSlot.Source == InventorySlotElement.SlotSource.Player &&
                target.Source == InventorySlotElement.SlotSource.Player)
            {
                var inv = App.Instance?.Player?.Inventory;
                var state = App.Instance?.RaidSession?.RaidState;

                // Attachment install in EITHER direction (mod→weapon or weapon→mod) — ahead of the
                // weapon-swap / plain-move paths. Same resolver + Install as CanDropOnTarget and
                // the hover/drag highlight, so the two drag directions are identical by
                // construction. Mutates the weapon's config + bumps inventory.Version, so
                // RefreshAll re-binds (pips/icons) below.
                ItemState installWeapon = null;
                string installModId = null;
                bool installMod = inv != null
                    && TryResolveAttachmentInstall(_draggedSlot, target, out installWeapon, out installModId);

                // Weapon↔weapon swap during a raid must route through HotbarWeaponSystem so the
                // equipped weapon follows to its new slot + magazines are preserved (plain TryMove
                // only swaps inventory refs → WeaponSyncSystem rebuilds → selection stuck on the
                // index + mag reset). Outside a raid (no PlayerEntity) there's no equipped weapon —
                // fall through to the plain inventory swap.
                bool weaponSwap = _draggedSlot.SlotRef.Type == SlotType.Weapon
                                  && target.SlotRef.Type == SlotType.Weapon;
                if (installMod)
                {
                    ok = AttachmentInstallSystem.Install(installWeapon,
                        App.Instance.CoreDefinitions, inv, App.Instance.AllocateEId, installModId, out var error,
                        App.Instance.RaidSession?.TransactionEvents);
                    var mod = AttachmentInstallSystem.Resolve(App.Instance.CoreDefinitions, installModId);
                    HideoutFeedback.Attachment(ok, false, mod?.DisplayName ?? installModId, error);
                }
                else if (inv != null && weaponSwap && state?.PlayerEntity != null)
                {
                    int version = inv.Version;
                    HotbarWeaponSystem.SwapWeaponSlots(state, inv,
                        _draggedSlot.SlotRef.Index, target.SlotRef.Index);
                    ok = ConfirmMove(inv.Version != version, _draggedSlot.SlotRef, target.SlotRef);
                }
                else
                {
                    ok = inv != null && MovePlayerItem(inv, _draggedSlot.SlotRef, target.SlotRef);
                }
            }
            else
            {
                ok = TryCrossSourceDrop(_draggedSlot, target);
            }

            if (ok) RefreshAll();
        }

        bool TryCrossSourceDrop(InventorySlotElement src, InventorySlotElement tgt)
        {
            var playerInv = App.Instance?.Player?.Inventory;
            if (playerInv == null) return false;

            // Player → Right
            if (src.Source == InventorySlotElement.SlotSource.Player)
            {
                switch (tgt.Source)
                {
                    case InventorySlotElement.SlotSource.Loot:
                    {
                        if (!IsLootableInRange(tgt.SourceLootableId)) return false;
                        var tgtLootable = ResolveLootable(tgt.SourceLootableId);
                        if (tgtLootable == null) return false;
                        if (tgtLootable.IsShop)
                            return SellItem(tgtLootable, src.SlotRef);
                        return ConfirmMove(LootSystem.TryTransfer(playerInv, src.SlotRef,
                            tgtLootable.Inventory, tgt.SlotRef), src.SlotRef, null);
                    }
                    case InventorySlotElement.SlotSource.Stash:
                        return PushToStash(playerInv, src.SlotRef, tgt.RightIndex);
                    case InventorySlotElement.SlotSource.Floor:
                        return false; // floor cells are read-only as drop targets
                    default:
                        return false;
                }
            }

            // Right → Player
            if (tgt.Source == InventorySlotElement.SlotSource.Player)
            {
                // Dropped on an empty backpack cell: fill matching stacks first, the rest lands here.
                if (tgt.SlotRef.Type == SlotType.Backpack && playerInv.GetSlot(tgt.SlotRef) == null)
                    switch (src.Source)
                    {
                        case InventorySlotElement.SlotSource.Loot:
                            return CtxPickUpFromLoot(src, tgt.SlotRef.Index);
                        case InventorySlotElement.SlotSource.Stash:
                            return CtxTakeFromStash(src, tgt.SlotRef.Index);
                        case InventorySlotElement.SlotSource.Floor:
                            return CtxPickUpFromFloor(src, tgt.SlotRef.Index);
                    }

                switch (src.Source)
                {
                    case InventorySlotElement.SlotSource.Loot:
                    {
                        if (!IsLootableInRange(src.SourceLootableId)) return false;
                        var srcLootable = ResolveLootable(src.SourceLootableId);
                        if (srcLootable == null) return false;
                        if (srcLootable.IsShop)
                        {
                            var stock = srcLootable.Inventory.GetSlot(src.SlotRef);
                            if (stock == null) return false;
                            bool bought = ShopSystem.TryBuy(App.Instance.Player, srcLootable, src.SlotRef,
                                tgt.SlotRef, App.Instance.RaidSession?.TransactionEvents);
                            if (!bought) ReportPurchaseFailure(ShopSystem.GetBuyPrice(srcLootable, stock), true);
                            return bought;
                        }
                        return ConfirmMove(LootSystem.TryTransfer(srcLootable.Inventory, src.SlotRef,
                            playerInv, tgt.SlotRef), null, tgt.SlotRef);
                    }
                    case InventorySlotElement.SlotSource.Stash:
                        return PullFromStash(src.RightIndex, playerInv, tgt.SlotRef);
                    case InventorySlotElement.SlotSource.Floor:
                        return PickUpFloorTo(src.RightIndex, tgt.SlotRef);
                    default:
                        return false;
                }
            }

            var item = src.CurrentItem;
            int before = item?.StackCount ?? 0;
            if (src.Source == InventorySlotElement.SlotSource.Stash &&
                tgt.Source == InventorySlotElement.SlotSource.Stash)
            {
                if (!StashSystem.TryMove(App.Instance.Player, src.RightIndex, tgt.RightIndex)) return false;
                return ConfirmMove(true, null, null, item?.StackCount < before);
            }

            // Reorder within one loot container.
            if (src.Source == InventorySlotElement.SlotSource.Loot &&
                tgt.Source == InventorySlotElement.SlotSource.Loot &&
                src.SourceLootableId == tgt.SourceLootableId)
            {
                if (!IsLootableInRange(src.SourceLootableId)) return false;
                var lootInv = ResolveLootInventory(src.SourceLootableId);
                if (lootInv == null || !InventorySystem.TryMove(lootInv, src.SlotRef, tgt.SlotRef)) return false;
                return ConfirmMove(true, null, null, item?.StackCount < before);
            }

            return false;
        }

        // Re-check at drop time that the lootable is still within LootRange. UI
        // sub-panels are reconciled to keep nearby-only, але mid-drag refresh
        // is skipped (RefreshAll early-out on _isDragging), тож player може
        // walk out of range while a drag is in flight. Без цієї гарантії
        // TryTransfer would succeed against an out-of-range container.
        bool IsLootableInRange(EId lootableId)
        {
            var state  = App.Instance?.RaidSession?.RaidState;
            return LootSystem.CanAccessLoot(state, lootableId);
        }

        InventoryState ResolveLootInventory(EId lootableId)
        {
            var state = App.Instance?.RaidSession?.RaidState;
            if (state == null) return null;
            return LootSystem.GetLootable(state, lootableId)?.Inventory;
        }

        LootableContainerState ResolveLootable(EId lootableId)
        {
            var state = App.Instance?.RaidSession?.RaidState;
            return state != null ? LootSystem.GetLootable(state, lootableId) : null;
        }

        LootSubPanelElement FindSubPanelAt(Vector2 panelPos)
        {
            if (_page != "loot" || _buybackOpen) return null;
            if (!ShowingStash && !_lootList.contentViewport.worldBound.Contains(panelPos)) return null;
            foreach (var p in _subPanels.Values)
                if (p.worldBound.Contains(panelPos)) return p;
            return null;
        }

        bool TryDropOnSubPanel(LootSubPanelElement subPanel)
        {
            var playerInv = App.Instance?.Player?.Inventory;
            if (playerInv == null || _draggedSlot == null) return false;
            if (_draggedSlot.Source != InventorySlotElement.SlotSource.Player) return false;

            return TrySendToSubPanel(subPanel, playerInv, _draggedSlot.SlotRef, allowShopSell: true);
        }

        /// <summary>
        /// Player slot → a right-hand sub-panel, picking the destination slot itself. Shared by the
        /// drag-onto-panel drop and by double-click quick transfer; the latter passes
        /// <paramref name="allowShopSell"/> = false so a stray double-click can't sell gear.
        /// </summary>
        bool TrySendToSubPanel(LootSubPanelElement subPanel, InventoryState playerInv,
            InventorySlotRef src, bool allowShopSell)
        {
            switch (subPanel.SlotSource)
            {
                case InventorySlotElement.SlotSource.Loot:
                {
                    var lootable = ResolveLootable(subPanel.LootableId);
                    if (lootable == null) return false;
                    if (!IsLootableInRange(subPanel.LootableId)) return false;
                    if (lootable.IsShop)
                        return allowShopSell
                               && SellItem(lootable, src);
                    int free = lootable.Inventory.FindFreeBackpackSlot();
                    if (free < 0) return false;
                    return ConfirmMove(LootSystem.TryTransfer(playerInv, src,
                        lootable.Inventory, InventorySlotRef.BackpackSlot(free)), src, null);
                }
                case InventorySlotElement.SlotSource.Stash:
                    return PushToStash(playerInv, src);
                default:
                    return false;
            }
        }

        // Thin View-side adapters that route to the System layer. State
        // mutations + event emission live у StashSystem / InventorySystem —
        // View contains no gameplay rules (docs/ai/CLAUDE.md).

        static bool PushToStash(InventoryState playerInv, InventorySlotRef src, int destination = -1)
        {
            var player = App.Instance?.Player;
            if (player == null) return false;
            if (StashSystem.TryDeposit(playerInv, player.Stash, src, BuildingSystem.GetLevel(player, BuildingKind.Stash), destination))
                return ConfirmMove(true, src, null);
            if (StashSystem.IsFull(player))
                NotificationOverlay.Instance?.Push(NotificationKind.Danger, "Storage", "Stash full",
                    BuildingSystem.IsMaxLevel(player, BuildingKind.Stash)
                        ? "Withdraw an item to free a slot."
                        : "Free a slot or upgrade the stash.");
            return false;
        }

        static bool PullFromStash(int stashIndex, InventoryState playerInv, InventorySlotRef tgt) =>
            ConfirmMove(StashSystem.TryWithdraw(App.Instance?.Player?.Stash, stashIndex, playerInv, tgt), null, tgt);

        bool PickUpFloorTo(int floorIndex, InventorySlotRef tgt)
        {
            if (floorIndex < 0 || floorIndex >= _floorItems.Count) return false;
            var gi = _floorItems[floorIndex];

            var playerInv = App.Instance?.Player?.Inventory;
            var session   = App.Instance?.RaidSession;
            var state     = session?.RaidState;
            if (playerInv == null || state?.PlayerEntity == null) return false;
            if (!LootSystem.CanReach(state.PlayerEntity.Position, gi)) return false;

            return ConfirmMove(InventorySystem.TryPickUpToSlot(state, playerInv, gi.Id, tgt,
                session.ConsumeEvents()), null, tgt);
        }

        void DropOutsideSlot()
        {
            if (_draggedSlot == null) return;
            // Only player-owned items can drop out (loot/floor/stash items stay
            // in their source if released outside any cell — silent cancel).
            if (_draggedSlot.Source != InventorySlotElement.SlotSource.Player) return;

            var playerInv = App.Instance?.Player?.Inventory;
            if (playerInv == null) return;

            if (App.Instance.IsInHideout)
            {
                if (PushToStash(playerInv, _draggedSlot.SlotRef))
                    RefreshAll();
                return;
            }

            ConfirmDrop(_draggedSlot);
        }

        bool CanHitSlot(InventorySlotElement slot, Vector2 position)
        {
            if (_buybackOpen && slot.Source != InventorySlotElement.SlotSource.Player) return false;
            if (!slot.worldBound.Contains(position)) return false;
            if (slot.Source != InventorySlotElement.SlotSource.Player)
                return _page == "loot" && slot.GetFirstAncestorOfType<ScrollView>()
                    .contentViewport.worldBound.Contains(position);
            return _page == "bag" || _page == "loot";
        }

        InventorySlotElement SlotUnder(Vector2 panelPos)
        {
            foreach (var s in EnumerateAllSlots())
            {
                if (s.style.display == DisplayStyle.None) continue;
                if (CanHitSlot(s, panelPos)) return s;
            }
            return null;
        }

        void UpdateSlotHover(Vector2 panelPos)
        {
            if (_draggedSlot == null) return;

            foreach (var s in EnumerateAllSlots())
            {
                if (s.style.display == DisplayStyle.None) { s.SetDragOver(false, false); continue; }
                bool over = CanHitSlot(s, panelPos);
                if (!over || s == _draggedSlot)
                {
                    s.SetDragOver(false, false);
                    continue;
                }
                s.SetDragOver(CanDropOnTarget(s), true);
            }
        }

        void ClearAllSlotHover()
        {
            HotbarOverlay.Instance?.ClearBackpackPreview();
            foreach (var s in EnumerateAllSlots())
            {
                s.SetDragOver(false, false);
                s.RemoveFromClassList("inv-slot--equip-target");
            }
            ClearCompatHighlight(); // also drop the drag-time attachment highlight
        }

        // Resolves an attachment-install from a (dragged, target) slot pair in EITHER direction —
        // a mod dropped on a weapon, or a weapon dropped on a mod. Returns the weapon ItemState +
        // the mod id to install when exactly one side is a built weapon and the other is an
        // installable mod the weapon can take. Direction-agnostic on purpose: both drop
        // directions funnel through this one resolver + AttachmentInstallSystem.Install, so the
        // behaviour is identical by construction.
        bool TryResolveAttachmentInstall(InventorySlotElement src, InventorySlotElement tgt,
                                         out ItemState weapon, out string modId)
        {
            weapon = null;
            modId  = null;
            var reg = App.Instance?.CoreDefinitions;
            if (reg == null || src?.CurrentItem == null || tgt?.CurrentItem == null) return false;

            var srcItem = src.CurrentItem;
            var tgtItem = tgt.CurrentItem;

            // src is the mod, tgt is the weapon.
            var srcMod = AttachmentInstallSystem.Resolve(reg, srcItem.DefinitionId);
            if (srcMod != null && tgtItem.HasWeaponConfiguration
                && AttachmentInstallSystem.CanInstall(tgtItem, srcMod, reg))
            {
                weapon = tgtItem; modId = srcMod.Id; return true;
            }

            // src is the weapon, tgt is the mod.
            var tgtMod = AttachmentInstallSystem.Resolve(reg, tgtItem.DefinitionId);
            if (tgtMod != null && srcItem.HasWeaponConfiguration
                && AttachmentInstallSystem.CanInstall(srcItem, tgtMod, reg))
            {
                weapon = srcItem; modId = tgtMod.Id; return true;
            }

            return false;
        }

        // Hover-preview validity. Real drop logic re-validates inside the
        // System call — this just decides green vs red highlight.
        bool CanDropOnTarget(InventorySlotElement target)
        {
            if (target == null || target.IsConcealed || _draggedSlot == null || target == _draggedSlot) return false;
            var item = _draggedSlot.CurrentItem;
            if (item?.Definition == null) return false;

            if (_splitHalf && (target.SlotRef.Type != SlotType.Backpack ||
                (target.CurrentItem != null && !InventorySystem.SameStackType(item, target.CurrentItem)))) return false;
            if (InventorySystem.SameStackType(item, target.CurrentItem) &&
                target.CurrentItem.StackCount >= item.Definition.MaxStackSize) return false;

            // Attachment install (either direction — mod→weapon or weapon→mod), player→player.
            // Valid even though a mod's AllowedSlots is Backpack (not the weapon slot type), so
            // it's checked before the generic slot-type gate below.
            if (_draggedSlot.Source == InventorySlotElement.SlotSource.Player
                && target.Source == InventorySlotElement.SlotSource.Player
                && TryResolveAttachmentInstall(_draggedSlot, target, out _, out _))
                return true;

            var src = _draggedSlot;
            var tgtSlotType = target.SlotRef.ToItemSlotType();

            if (target.Source == InventorySlotElement.SlotSource.Stash)
            {
                var player = App.Instance.Player;
                if (target.RightIndex >= StashSystem.Capacity(player)) return false;
                if (src.Source == InventorySlotElement.SlotSource.Stash) return true;
                if (src.Source != InventorySlotElement.SlotSource.Player) return false;
                if (target.CurrentItem == null) return !StashSystem.IsFull(player);
                var def = target.CurrentItem.Definition;
                return def != null && (def.AllowedSlots & src.SlotRef.ToItemSlotType()) != 0;
            }

            // Floor cells are read-only as drop targets.
            if (target.Source == InventorySlotElement.SlotSource.Floor) return false;

            // Target slot must accept the dragged item's type (all right-pane
            // slots use Backpack-typed refs, so this filters on AllowedSlots).
            if ((item.Definition.AllowedSlots & tgtSlotType) == 0) return false;

            bool srcPlayer = src.Source == InventorySlotElement.SlotSource.Player;
            bool tgtPlayer = target.Source == InventorySlotElement.SlotSource.Player;

            if (srcPlayer && tgtPlayer)
            {
                var inv = App.Instance?.Player?.Inventory;
                if (inv == null) return false;
                var tgtItem = inv.GetSlot(target.SlotRef);
                if (tgtItem == null) return true;
                var srcSlotType = src.SlotRef.ToItemSlotType();
                return tgtItem.Definition != null
                    && (tgtItem.Definition.AllowedSlots & srcSlotType) != 0;
            }

            // Right → Right across different sources — only allowed when both are
            // the same lootable (reorder). Other combos rejected.
            if (!srcPlayer && !tgtPlayer)
            {
                if (src.Source != target.Source) return false;
                if (src.Source == InventorySlotElement.SlotSource.Loot)
                    return src.SourceLootableId == target.SourceLootableId;
                return false;
            }

            // Cross-source (player ↔ right):
            // Loot permits swaps. Floor items need an empty player slot.
            if (target.Source == InventorySlotElement.SlotSource.Loot ||
                src.Source    == InventorySlotElement.SlotSource.Loot)
            {
                var lootInv = ResolveLootInventory(
                    target.Source == InventorySlotElement.SlotSource.Loot
                        ? target.SourceLootableId : src.SourceLootableId);
                if (lootInv == null) return false;
                var tgtItem = tgtPlayer
                    ? App.Instance?.Player?.Inventory?.GetSlot(target.SlotRef)
                    : lootInv.GetSlot(target.SlotRef);
                if (tgtItem == null) return true;
                var srcSlotType = src.SlotRef.ToItemSlotType();
                return tgtItem.Definition != null
                    && (tgtItem.Definition.AllowedSlots & srcSlotType) != 0;
            }

            return tgtPlayer && (src.Source == InventorySlotElement.SlotSource.Stash ||
                App.Instance?.Player?.Inventory?.GetSlot(target.SlotRef) == null);
        }

        // ── Ghost ─────────────────────────────────────────────

        void CreateGhost(InventorySlotElement source)
        {
            DestroyGhost();
            _dragGhost = source.CreateDragGhost();
            if (_splitHalf)
            {
                var count = new Label(InventorySystem.HalfStack(source.CurrentItem).ToString())
                    { pickingMode = PickingMode.Ignore };
                count.AddToClassList("half-count");
                _dragGhost.Add(count);
            }
            _root.Add(_dragGhost);
        }

        void UpdateGhostPosition(Vector2 panelPos)
        {
            if (_dragGhost == null) return;
            _dragGhost.style.left = panelPos.x;
            _dragGhost.style.top = panelPos.y;
        }

        void DestroyGhost()
        {
            if (_dragGhost == null) return;
            _dragGhost.RemoveFromHierarchy();
            _dragGhost = null;
        }
    }
}
