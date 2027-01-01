using System.Collections.Generic;
using ApplicationCore;
using Constants;
using State;
using Systems;
using UnityEngine;
using UnityEngine.UIElements;
using View.UI.Notifications;
using View.UI.Tooltip;

namespace View.UI.Inventory
{
    public partial class InventoryWindow
    {
        string _page = "bag";
        Button _stashButton;
        VisualElement _tradeTabs, _buyback;
        Button _stockTab, _buybackTab;
        ScrollView _soldItems;
        bool _buybackOpen;
        LootableContainerState _vendor;
        int _saleCount = -1, _saleCredits = -1;
        int _sourceCount = -1;
        int _pageVersion = -1;
        bool _builder;
        int _cellPixels;
        // Leave room for four source slots, their gaps, the divider and the scrollbar.
        int SourceCellSize(LootSubPanelElement panel) =>
            panel.ClassListContains("shop-grid") ? 112 : Mathf.Min(_cellPixels, 112);
        AtomicVitals _vitals;
        DropdownField _filter;
        VisualElement _detail;
        VisualElement _actions;
        InventorySlotElement _selection;
        ItemState _selectedItem;
        int _selectedStack;
        int _lastCredits;
        EId _target;

        void BuildPages()
        {
            if (_window == null) return;
            BuildSettings();
            _backdrop.RegisterCallback<GeometryChangedEvent>(_ => ApplyLayout());
            _inner.RegisterCallback<GeometryChangedEvent>(_ => PositionSidePanel());
            _vitals = new AtomicVitals(_window);
            _detail = _inner.Q("detail");
            _actions = _detail.Q("actions");
            _stashButton = _window.Q<Button>("stashTab");
            _tradeTabs = _inner.Q("tradeTabs");
            _buyback = _inner.Q("buyback");
            _soldItems = _buyback.Q<ScrollView>("soldItems");
            _stockTab = _tradeTabs.Q<Button>("stockTab");
            _buybackTab = _tradeTabs.Q<Button>("buybackTab");
            BuildRepairs();
            _stockTab.clicked += () => SelectTradeTab(false);
            _buybackTab.clicked += () => SelectTradeTab(true);
            foreach (string page in new[] { "bag", "stash", "quests" })
                _window.Q<Button>(page + "Tab").clicked += () => SelectInventoryTab(page);
            _filter = _window.Q<DropdownField>("filter");
            _filter.choices = new List<string> { "All", "Weapons", "Equipment", "Medical", "Supplies" };
            _filter.index = 0;
            _filter.RegisterValueChangedCallback(_ => RefreshGrid());
            _window.Q<Button>("sort").clicked += () => SortItems(false);

            AddUnit(_helmetSlot, "Helmet", "helmet");
            AddUnit(_armorSlot, "Armor", "armor");
            AddUnit(_weaponSlots[0], "Primary", "primary-gun");
            AddUnit(_weaponSlots[1], "Secondary", "secondary-gun");
        }

        // Match the HTML's 1600-wide stage within the project's 1920-wide reference panel.
        SliderInt _cellSize;
        SliderInt _opacity;
        Toggle _wide;
        Toggle _originalPortrait;
        VisualElement _settings;

        void BuildSettings()
        {
            _settings = _inner.Q("preferences");
            _cellSize = _settings.Q<SliderInt>("cellSize");
            _opacity = _settings.Q<SliderInt>("opacity");
            _wide = _settings.Q<Toggle>("wide");
            _originalPortrait = _settings.Q<Toggle>("original");
            _window.Q<Button>("preferencesBtn").clicked += () =>
            {
                ClearSelection();
                _settings.ToggleInClassList("visible");
                PositionSidePanel();
            };
            _settings.Q<Button>("done").clicked += () =>
            {
                _settings.RemoveFromClassList("visible");
                PositionSidePanel();
            };
            _settings.Q<Button>("reset").clicked += () =>
            {
                _cellSize.value = 88;
                _opacity.value = 94;
                _wide.value = false;
                _originalPortrait.value = false;
            };
            _cellSize.RegisterValueChangedCallback(_ => ApplyLayout());
            _opacity.RegisterValueChangedCallback(_ => ApplyLayout());
            _wide.RegisterValueChangedCallback(_ => ApplyLayout());
            _originalPortrait.RegisterValueChangedCallback(evt =>
                _equipmentRow.EnableInClassList("original", evt.newValue));
        }

        void ApplyLayout()
        {
            if (_settings == null) return;
            int columns = !_builder && _wide.value ? 6 : 4;
            float height = _backdrop.resolvedStyle.height;
            // Reserve space for the quick slots, including on ultrawide panels.
            int cell = Mathf.RoundToInt(_builder ? 74 * 1.2f : _cellSize.value * (columns == 4 ? 1.27f : 1.2f));
            if (!_builder && height > 0)
                cell = Mathf.Clamp(Mathf.FloorToInt((height - 440f) / (columns == 4 ? 5f : 4f)), 80, cell);
            _cellPixels = cell;
            int pitch = cell + 8;
            int grid = columns * pitch;
            int side = _builder ? 2 * pitch + 33 : 514;
            _inner.style.marginBottom = _repairOpen ? 0 : _builder ? 35 : 124;
            _window.style.unityBackgroundImageTintColor = new Color(1, 1, 1, _opacity.value / 100f);
            _inner.Q("sourceWindow").style.unityBackgroundImageTintColor = _window.style.unityBackgroundImageTintColor;
            _settings.Q<Label>("sizeLabel").text = $"Cell size    {cell} px";
            _settings.Q<Label>("opacityLabel").text = $"Opacity    {_opacity.value}%";
            // Keep the gear and backpack dimensions stable when adding the source column.
            int rows = (_backpackSlots.Length + columns - 1) / columns;
            int contentHeight = Mathf.Max(455 + 105, 45 + rows * pitch);
            _window.style.width = side + grid + 55;
            _window.Q(className: "inv-body").style.height = _builder
                ? StyleKeyword.Null : contentHeight + 18 + 19;
            _window.Q("bag").style.width = grid;
            _backpackGrid.style.width = grid;
            _backpackGrid.style.height = rows * pitch;
            // Use the same column count as the height calculation. At fractional
            // panel scales a flex row can wrap its last slot onto an extra line.
            for (int i = 0; i < _backpackSlots.Length; i++)
            {
                var slot = _backpackSlots[i];
                slot.style.width = slot.style.height = cell;
                slot.style.left = (i % columns) * pitch;
                slot.style.top = (i / columns) * pitch;
            }

            foreach (var panel in _subPanels.Values) panel.SetCellSize(SourceCellSize(panel));
            _window.Q("side").style.width = side;
            _equipmentRow.style.width = _builder ? 2 * pitch + 1 : StyleKeyword.Null;
            foreach (var slot in _equipmentRow.Query<InventorySlotElement>().ToList())
                slot.style.width = slot.style.height = _builder ? cell : StyleKeyword.Null;
            _window.Q("preferencesBtn").SetEnabled(!_builder);
            _wide.SetEnabled(!_builder);
            PositionSidePanel();
        }

        void AddUnit(InventorySlotElement slot, string title, string position)
        {
            var unit = new VisualElement();
            unit.AddToClassList("unit");
            unit.AddToClassList(position);
            if (position.EndsWith("-gun")) unit.AddToClassList("weapon");
            var caption = new Label(title);
            caption.AddToClassList("caption");
            unit.Add(caption);
            unit.Add(slot);
            _equipmentRow.Add(unit);
        }

        void SelectInventoryTab(string page)
        {
            if (page == "stash" && !CanBrowseStash) return;
            bool leavingStash = _stashTab;
            _stashTab = page == "stash";
            SwitchPage(_stashTab || (page == "bag" && !leavingStash && _sourceCount > 0) ? "loot" : page);
        }

        void SwitchPage(string page)
        {
            ClearSelection();
            ClearHoverFeedback();
            _contextMenu.Hide();
            _lastClickSlot = null;
            _inner.RemoveFromClassList(_page);
            _window.Q<Button>("bagTab").RemoveFromClassList("chosen");
            _stashButton.RemoveFromClassList("chosen");
            _window.Q<Button>("questsTab").RemoveFromClassList("chosen");
            _page = page;
            _settings.RemoveFromClassList("visible");
            PositionSidePanel();
            ApplyLayout();
            _inner.AddToClassList(page);
            _inner.EnableInClassList("with-gear", page == "bag" || page == "loot");
            _window.Q<Button>(page == "quests" ? "questsTab" : _stashTab ? "stashTab" : "bagTab").AddToClassList("chosen");
            _inner.EnableInClassList("station", IsStationOpen);
            _window.Q<Label>("heading").text = page == "craft" ? "Craft" : "Inventory";
            _inner.Q<Label>("sourceHeading").text = ShowingStash ? "Stash" : "Loot";
            _pageVersion = -1;

        }

        void RefreshPages(InventoryState inv)
        {
            var state = App.Instance?.RaidSession?.RaidState;
            _vitals.Refresh(state);

            var target = state?.PlayerEntity?.LootTargetId ?? EId.None;
            bool builder = IsBuilderOpen();
            if (_sourceCount != _subPanels.Count || _builder != builder || target != _target)
            {
                _sourceCount = _subPanels.Count;
                _target = target;
                _builder = builder;
                _worldBlur.SetVisible(!builder);
                ApplyLayout();
                _backdrop.EnableInClassList("builder", builder);
                _window.Q<Button>("questsTab").SetEnabled(!builder);
                if (builder || (_page == "loot" && _sourceCount == 0)) SwitchPage("bag");
                else if (_page == "bag" && _sourceCount > 0) SwitchPage("loot");
            }

            if (_selection != null && (_selection.panel == null || _selection.style.display == DisplayStyle.None ||
                !ReferenceEquals(_selection.CurrentItem, _selectedItem))) ClearSelection();
            int credits = App.Instance.Player.Credits;
            if (_lastCredits != credits)
            {
                _lastCredits = credits;
                if (_contextMenu.IsVisible) _contextMenu.Hide();
            }
            if (_pageVersion == inv.Version) return;
            _pageVersion = inv.Version;
            if (_selection != null && _selectedItem.StackCount != _selectedStack) ClearSelection();
            RefreshGrid();
            if (_page == "craft") RefreshRecipes(inv);
            else if (_page == "quests") RefreshQuests();
        }

        void SortItems(bool stash)
        {
            var player = App.Instance?.Player;
            if (player == null || _draggedSlot != null || (stash && !ShowingStash)) return;
            ClearSelection();
            ClearHoverFeedback();
            _lastClickSlot = null;
            bool changed = stash ? StashSystem.Sort(player) : InventorySystem.SortBackpack(player.Inventory);
            if (changed) ReportInventoryAction(Adapters.RaidEventType.InventorySorted);
            RefreshAll();
        }

        static void ApplyFilter(InventorySlotElement slot, int filter)
        {
            var item = slot.CurrentItem;
            int group = item?.Definition?.Category switch
            {
                ItemCategory.Weapon => 1,
                ItemCategory.Armor or ItemCategory.WeaponMod => 2,
                ItemCategory.Meds => 3,
                _ => 4
            };
            slot.EnableInClassList("dim", item != null && filter > 0 && group != filter);
        }

        void RefreshGrid()
        {
            int used = 0;
            foreach (var slot in _backpackSlots)
            {
                if (slot.CurrentItem != null) used++;
                ApplyFilter(slot, _filter.index);
            }
            _window.Q<Label>("count").text = $"{used} / {_backpackSlots.Length}";
        }

        void SetPicture(VisualElement picture, ItemState item)
        {
            var icon = item.HasWeaponConfiguration
                ? App.Instance.WeaponIcons?.Request(item.WeaponConfiguration) : null;
            if (icon != null && icon.Pending)
                icon.Ready += () => picture.style.backgroundImage = new StyleBackground(icon.Icon);
            var weapon = icon?.Icon ?? AtomicArt.ForWeapon(item);
            if (weapon != null) picture.style.backgroundImage = new StyleBackground(weapon);
            else SetPicture(picture, item.DefinitionId);
        }

        void SetPicture(VisualElement picture, string id)
        {
            var sprite = _iconRegistry?.GetIcon(id);
            var texture = sprite == null ? AtomicArt.For(id) : null;
            picture.style.backgroundImage = sprite != null ? new StyleBackground(sprite)
                : new StyleBackground(texture != null ? texture : Resources.Load<Texture2D>("UI/Atomic/crate"));
        }

        void RefreshQuests()
        {
            var list = _window.Q<ScrollView>("recipes");
            list.Clear();
            var db = App.Instance?.QuestDatabase;
            var progress = App.Instance?.Player?.QuestProgress;
            if (db == null || progress == null) return;
            var quests = QuestSystem.GetAllActiveQuests(progress, db);
            quests.AddRange(QuestSystem.GetAllCompletedQuests(progress, db));
            if (quests.Count == 0) list.Add(new Label("No quests yet"));
            foreach (var quest in quests)
            {
                var status = progress.GetProgress(quest.Id);
                var card = new VisualElement();
                card.AddToClassList("recipe");
                var icon = new VisualElement();
                icon.AddToClassList("picture");
                icon.AddToClassList("journal");
                card.Add(icon);
                var copy = new VisualElement();
                copy.AddToClassList("copy");
                var title = new Label(quest.DisplayName);
                title.AddToClassList("name");
                copy.Add(title);
                var description = new Label(quest.Description);
                description.AddToClassList("ingredients");
                copy.Add(description);
                for (int i = 0; quest.Tasks != null && i < quest.Tasks.Count; i++)
                {
                    int count = i < status.Tasks.Count ? status.Tasks[i].CurrentCount : 0;
                    var task = quest.Tasks[i];
                    var line = new Label($"{task.Description}   {count}/{task.RequiredCount}");
                    line.AddToClassList("objective");
                    copy.Add(line);
                }
                card.Add(copy);
                var tag = new Label(status.Status.ToString());
                tag.AddToClassList("objective");
                card.Add(tag);
                list.Add(card);
            }
        }

        static string CraftProblem(InventoryState inv, CraftRecipe recipe)
        {
            switch (CraftingSystem.Check(inv, recipe))
            {
                case CraftBlocker.None: return null;
                case CraftBlocker.BackpackFull: return "Backpack full. Make room for the whole batch.";
                case CraftBlocker.MissingMaterials:
                    var missing = new List<string>();
                    foreach (var part in recipe.Ingredients)
                    {
                        int count = part.Count - CraftingSystem.CountIngredient(inv, part.DefinitionId);
                        if (count <= 0) continue;
                        var name = ItemDefinition.Get(part.DefinitionId)?.DisplayName ?? part.DefinitionId;
                        missing.Add($"{name} ×{count}");
                    }
                    return "Missing " + string.Join(", ", missing);
                default: return "Recipe unavailable.";
            }
        }

        void Craft(CraftRecipe recipe)
        {
            var app = App.Instance;
            if (_page != "craft" || app?.RaidSession == null) return;
            if (app.RaidSession.RequestCraft(recipe.RecipeId))
            {
                NotificationOverlay.Instance?.Push(NotificationKind.Success, "Crafted",
                    $"{recipe.DisplayName} ×{recipe.ResultCount}", "Added to your backpack.", 3f);
                return;
            }

            var reason = CraftProblem(app.Player.Inventory, recipe) ?? "Recipe unavailable.";
            NotificationOverlay.Instance?.Push(NotificationKind.Danger, "Crafting",
                $"Cannot craft {recipe.DisplayName}", reason, 3f);
            ReportInventoryAction(Adapters.RaidEventType.CraftRejected);
        }

        void RefreshRecipes(InventoryState inv)
        {
            var list = _window.Q<ScrollView>("recipes");
            list.Clear();
            foreach (var recipe in CraftConstants.GetAll())
            {
                var card = new VisualElement();
                card.AddToClassList("recipe");
                var art = new VisualElement();
                art.AddToClassList("picture");
                SetPicture(art, recipe.ResultItemId);
                card.Add(art);
                var copy = new VisualElement();
                copy.AddToClassList("copy");
                var title = new Label(recipe.ResultCount > 1
                    ? $"{recipe.DisplayName} ×{recipe.ResultCount}" : recipe.DisplayName);
                title.AddToClassList("name");
                copy.Add(title);
                var parts = new List<string>();
                foreach (var part in recipe.Ingredients)
                {
                    var name = ItemDefinition.Get(part.DefinitionId)?.DisplayName ?? part.DefinitionId;
                    parts.Add($"{name} {CraftingSystem.CountIngredient(inv, part.DefinitionId)}/{part.Count}");
                }
                var ingredients = new Label(recipe.Description + "\n" + string.Join("  ·  ", parts));
                ingredients.AddToClassList("ingredients");
                copy.Add(ingredients);
                var problem = CraftProblem(inv, recipe);
                if (problem != null)
                {
                    var warning = new Label(problem);
                    warning.AddToClassList("craft-warning");
                    copy.Add(warning);
                }
                card.Add(copy);
                var button = new Button(() => Craft(recipe)) { text = "Craft" };
                button.AddToClassList(problem == null ? "primary" : "unavailable");
                card.Add(button);
                list.Add(card);
            }
        }

        void PositionSidePanel()
        {
            float viewport = _backdrop.resolvedStyle.width;
            float width = _inner.resolvedStyle.width;
            if (!(viewport > 0 && width > 0)) return;

            float extra = _settings.ClassListContains("visible") ? 302f : 0f;
            float scale = _builder ? 1f : Mathf.Min(1f, (viewport - 20f) / (width + extra));
            // Fit the whole window above the hotbar instead of compressing its rows.
            float availableHeight = _backdrop.resolvedStyle.height - _inner.style.marginBottom.value.value;
            float height = _inner.resolvedStyle.height;
            if (!_builder && availableHeight > 0 && height > availableHeight)
                scale = Mathf.Min(scale, availableHeight / height);
            float space = (viewport - width * scale) * .5f;
            float shift = Mathf.Max(0, extra * scale - space);
            _inner.style.scale = new Scale(new Vector3(scale, scale, 1));
            _inner.style.translate = new Translate(shift, 0);
        }

        void ClearSelection()
        {
            _selection?.RemoveFromClassList("selected");
            _selection = null;
            _selectedItem = null;
            _detail?.RemoveFromClassList("visible");
            _actions?.Clear();
        }

        void BeginPrompt(InventorySlotElement slot)
        {
            ClearSelection();
            var item = slot.CurrentItem;
            if (item == null || _builder) return;
            Tooltip.TooltipController.Instance?.Hide();
            HideWeaponCompare();
            _settings.RemoveFromClassList("visible");
            _selection = slot;
            _selectedItem = item;
            _selectedStack = item.StackCount;
            slot.AddToClassList("selected");
            _detail.AddToClassList("visible");
            PositionSidePanel();
        }

        void AddItemActions(InventorySlotElement slot, List<ContextMenuElement.Option> options)
        {
            var item = slot.CurrentItem;
            var inv = App.Instance.Player.Inventory;
            if (item == null) return;
            void Move(InventorySlotRef to)
            {
                if (inv.GetSlot(slot.SlotRef) == item) MovePlayerItem(inv, slot.SlotRef, to);
            }
            void Add(string label, System.Action click) =>
                options.Add(new ContextMenuElement.Option { Label = label, OnClick = click });

            if (slot.SlotRef.Type != SlotType.Backpack)
            {
                Add("Unequip", () =>
                {
                    int free = inv.FindFreeBackpackSlot();
                    if (free >= 0) Move(InventorySlotRef.BackpackSlot(free));
                });
                return;
            }
            var allowed = item.Definition?.AllowedSlots ?? ItemSlotType.None;
            if ((allowed & ItemSlotType.Weapon) != 0)
            {
                Add("Equip primary", () => Move(InventorySlotRef.Weapon(0)));
                Add("Equip secondary", () => Move(InventorySlotRef.Weapon(1)));
            }
            if ((allowed & ItemSlotType.Helmet) != 0) Add("Equip", () => Move(InventorySlotRef.Helmet()));
            if ((allowed & ItemSlotType.BodyArmor) != 0) Add("Equip", () => Move(InventorySlotRef.BodyArmor()));
            if (!_builder && item.StackCount > 1 && item.Definition?.IsStackable == true)
                Add("Split", () => ShowSplit(slot, item, inv));
            if (_page == "loot" && FindNearbyShop() == null) Add("Quick move", () => QuickTransfer(slot));
        }

        void ConfirmDrop(InventorySlotElement slot)
        {
            var item = slot.CurrentItem;
            if (item == null) return;
            if (_builder)
            {
                CtxDropPlayer(slot);
                return;
            }
            BeginPrompt(slot);
            _detail.Q<Label>("info").text = $"Drop {item.StackCount} × {item.DisplayName}?";
            var confirm = new Button(() =>
            {
                if (_selection == slot && App.Instance?.Player?.Inventory?.GetSlot(slot.SlotRef) == item)
                    CtxDropPlayer(slot);
                ClearSelection();
            }) { text = "Drop" };
            confirm.AddToClassList("danger");
            _actions.Add(confirm);
            _actions.Add(new Button(ClearSelection) { text = "Cancel" });
        }

        void ShowSplit(InventorySlotElement slot, ItemState item, InventoryState inv)
        {
            if (slot.CurrentItem != item || item.StackCount < 2) return;
            BeginPrompt(slot);
            if (_selection != slot) return;
            var amount = new SliderInt(1, item.StackCount - 1) { value = item.StackCount / 2, showInputField = true };
            _actions.Add(amount);
            _detail.Q<Label>("info").text = $"Split stack  ·  {item.StackCount} items";
            var confirm = new Button(() =>
            {
                if (inv.GetSlot(slot.SlotRef) == item &&
                    InventorySystem.TrySplitStack(inv, slot.SlotRef.Index, amount.value, App.Instance.AllocateEId))
                    ReportInventoryAction(Adapters.RaidEventType.StackSplit);
                ClearSelection();
            }) { text = inv.FindFreeBackpackSlot() < 0 ? "Backpack full" : "Split stack" };
            confirm.SetEnabled(inv.FindFreeBackpackSlot() >= 0);
            _actions.Add(confirm);
            _actions.Add(new Button(ClearSelection) { text = "Cancel" });
        }

        void SelectTradeTab(bool buyback)
        {
            _buybackOpen = buyback;
            _lastClickSlot = null;
            ClearHoverFeedback();
            _contextMenu.Hide();
            _stockTab.EnableInClassList("chosen", !buyback);
            _buybackTab.EnableInClassList("chosen", buyback);
            _subPanelsHost.style.display = buyback ? DisplayStyle.None : DisplayStyle.Flex;
            _buyback.style.display = buyback ? DisplayStyle.Flex : DisplayStyle.None;
            _soldItems.scrollOffset = Vector2.zero;
            if (buyback) RenderSales();
        }

        void RefreshTradeTabs()
        {
            var shop = _page == "loot" && !ShowingStash ? FindNearbyShop() : null;
            var player = App.Instance.Player;
            if (_vendor != shop)
            {
                _vendor = shop;
                _saleCount = -1;
                _soldItems.Clear();
                SelectTradeTab(false);
                _tradeTabs.style.display = DisplayStyle.None;
                _inner.Q<Label>("sourceHeading").text = shop != null ? "Shop" : ShowingStash ? "Stash" : "Loot";
            }
            if (shop == null) return;
            if (_saleCount != player.Buyback.Count)
            {
                _saleCount = player.Buyback.Count;
                int vendorCount = 0;
                foreach (var sale in player.Buyback)
                    if (sale.Vendor == shop.OwnerNpcId) vendorCount++;
                _buybackTab.text = $"Buyback ({vendorCount})";
                _buybackTab.SetEnabled(vendorCount > 0);
                _tradeTabs.style.display = vendorCount > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                if (vendorCount == 0 && _buybackOpen) SelectTradeTab(false);
                _saleCredits = -1;
            }
            if (_buybackOpen && _saleCredits != player.Credits) RenderSales();
        }

        void RenderSales()
        {
            var player = App.Instance.Player;
            _saleCredits = player.Credits;
            _soldItems.Clear();
            foreach (var sale in player.Buyback)
            {
                if (sale.Vendor != _vendor.OwnerNpcId) continue;
                var item = sale.Item;
                int price = ShopSystem.BuybackPrice(sale);
                var row = new VisualElement();
                row.AddToClassList("row");
                row.AddToClassList("sale-row");
                var icon = new VisualElement();
                icon.AddToClassList("sale-icon");
                SetPicture(icon, item);
                row.Add(icon);
                var info = new VisualElement();
                info.AddToClassList("sale-info");
                string name = WeaponDisplayName.For(item, App.Instance.CoreDefinitions);
                if (item.StackCount > 1) name += $" ×{item.StackCount}";
                if (item.HasCustomDurability) name += $"  {item.CurrentDurability:0}/{item.MaxDurability:0}";
                if (item.IsResourceItem) name += $"  {item.CurrentResource}/{item.MaxResource}";
                info.Add(new Label(name));
                var paid = new Label($"Sold for {sale.Paid}¢");
                paid.AddToClassList("paid");
                info.Add(paid);
                row.Add(info);
                bool affordable = player.Credits >= price;
                var button = new Button(() =>
                {
                    if (!_buybackOpen || _page != "loot" || _vendor != FindNearbyShop()) return;
                    if (!player.Buyback.Contains(sale)) return;
                    if (!ShopSystem.TryBuyback(player, _vendor, sale, App.Instance.RaidSession?.TransactionEvents))
                        ReportPurchaseFailure(price);
                });
                button.text = affordable ? $"Buy back\n{price}¢" : $"{price}¢\nNeed {price - player.Credits}¢";
                button.AddToClassList(affordable ? "primary" : "unavailable");
                row.Add(button);
                _soldItems.Add(row);
            }
        }

        void AddTakeAll(LootSubPanelElement panel)
        {
            if (panel.SlotSource != InventorySlotElement.SlotSource.Loot ||
                ResolveLootable(panel.LootableId)?.IsShop != false) return;
            var button = new Button(() =>
            {
                if (panel.SlotSource != InventorySlotElement.SlotSource.Loot ||
                    ResolveLootable(panel.LootableId)?.IsShop != false || !IsLootableInRange(panel.LootableId)) return;
                bool moved = false;
                foreach (var slot in panel.Slots)
                    if (slot.style.display != DisplayStyle.None && slot.CurrentItem != null)
                        moved |= CtxPickUpFromLoot(slot, batch: true);
                if (ConfirmLootTake(moved, batch: true)) TooltipController.Instance?.Hide();
            }) { text = "Take all" };
            button.AddToClassList("primary");
            panel.TakeAllButton = button;
            panel.Add(button);
        }
    }
}
