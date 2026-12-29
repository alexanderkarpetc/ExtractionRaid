using System.Collections.Generic;
using ApplicationCore;
using Constants;
using State;
using Systems;
using UnityEngine;
using UnityEngine.UIElements;
using View.UI.Inventory;
using View.UI.Tooltip;
using View.UI.Tooltip.Builders;
using View.UI.WeaponBuilder.Elements;

namespace View.UI.WeaponBuilder
{
    /// <summary>
    /// Weapon Builder window: the 3D weapon with its stats on the left, modules and mods on the right.
    /// Selection and building belong to <see cref="WeaponBuilderPresenter"/>. While open, it holds the
    /// <see cref="PlayerEntityState.BuilderTargetId"/> input gate; InventoryUI closes it on Tab and Escape
    /// and keeps the inventory closed.
    ///
    /// See docs/ai/weapons.md
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class WeaponBuilderWindow : MonoBehaviour
    {
        public static WeaponBuilderWindow Instance { get; private set; }

        const int    FadeDurationMs = 160;          // USS .wb-window transition (0.15s) + 10ms
        const string FadingClass    = "wb-window-fading";

        // Non-zero id used as BuilderTargetId while the window is open.
        static readonly EId BuilderSentinelEId = new EId(int.MaxValue - 1);

        WeaponBuilderPresenter _presenter;
        ItemIconRegistryAsset _icons;
        InventoryBackdrop _worldBlur;

        VisualElement _root;
        VisualElement _window;
        int _fadeGen;                               // bumps on each Open/Close to invalidate stale timers
        bool _isVisible;

        VisualElement _payloadGrid;
        VisualElement _deliveryGrid;
        VisualElement _modsHost;
        WeaponPreviewElement _model;
        Label _archetypeLabel;
        Label _archetypeFlavor;
        Label _chargeHint;
        VisualElement _rarityRow;
        VisualElement _rarityCost;
        VisualElement _statsGrid;
        Label _errorLabel;
        Button _buildBtn;

        readonly List<ModuleCardElement> _payloadCards  = new();
        readonly List<ModuleCardElement> _deliveryCards = new();
        readonly List<ModuleCardElement> _modCards      = new();
        readonly List<Button> _rarityButtons         = new();   // index = RarityTier
        string _modsShownFor;

        // Neighbours share a row in the mods column.
        static readonly AttachmentSlot[] ModSlotOrder =
        {
            AttachmentSlot.Optic, AttachmentSlot.Magazine, AttachmentSlot.Muzzle, AttachmentSlot.Grip,
            AttachmentSlot.Buttstock,
        };

        public bool IsOpen => _isVisible;

        void Awake()
        {
            Instance = this;
            _worldBlur = new InventoryBackdrop();
            BuildDocument();
            if (_root != null) _root.style.display = DisplayStyle.None;
        }

        void OnDestroy()
        {
            _worldBlur?.Dispose();
            if (Instance == this) Instance = null;
            if (_presenter != null) _presenter.StateChanged -= RefreshAll;
        }

        public void Initialize(WeaponBuilderPresenter presenter)
        {
            if (_presenter != null) _presenter.StateChanged -= RefreshAll;
            _presenter = presenter;
            if (_presenter != null) _presenter.StateChanged += RefreshAll;
        }

        public void SetIconRegistry(ItemIconRegistryAsset icons) => _icons = icons;

        // ── Open / close ──────────────────────────────────────

        public void Toggle()
        {
            if (_isVisible) Close(); else Open();
        }

        public void Open()
        {
            if (_presenter == null)
            {
                Debug.LogWarning("[WeaponBuilder] Cannot Open — presenter not initialized.");
                return;
            }
            if (_root == null) return;

            BuildModuleCards();
            _presenter.ClearSelection();            // fires StateChanged → RefreshAll

            // Mounted invisible; the class is dropped next frame so the opacity transition runs.
            int gen = ++_fadeGen;
            _root.style.display = DisplayStyle.Flex;
            _window.AddToClassList(FadingClass);
            _isVisible = true;
            _worldBlur.SetVisible(true);
            SetInputGate(true);

            _root.schedule.Execute(() =>
            {
                if (gen == _fadeGen) _window.RemoveFromClassList(FadingClass);
            }).StartingIn(0);
        }

        public void Close()
        {
            if (_root == null || !_isVisible) return;

            // The player regains control at once, without waiting for the fade.
            int gen = ++_fadeGen;
            _isVisible = false;
            _worldBlur.SetVisible(false);
            SetInputGate(false);
            TooltipController.Instance?.Hide();
            _window.AddToClassList(FadingClass);

            _root.schedule.Execute(() =>
            {
                if (gen != _fadeGen) return;
                _root.style.display = DisplayStyle.None;
                _model.Release();
                _window.RemoveFromClassList(FadingClass);
            }).StartingIn(FadeDurationMs);
        }

        static void SetInputGate(bool open)
        {
            var player = App.Instance?.RaidSession?.RaidState?.PlayerEntity;
            if (player != null)
                player.BuilderTargetId = open ? BuilderSentinelEId : EId.None;
        }

        // ── Setup ─────────────────────────────────────────────

        void BuildDocument()
        {
            var tree  = Resources.Load<VisualTreeAsset>("UI/WeaponBuilder/WeaponBuilderWindow");
            var panel = Resources.Load<PanelSettings>("UI/WeaponBuilder/WeaponBuilderPanelSettings");
            if (tree == null || panel == null)
            {
                Debug.LogWarning("[WeaponBuilder] Missing UXML or PanelSettings at Resources/UI/WeaponBuilder/.");
                return;
            }

            // Set in code because Unity can keep a stale copy of the asset. See docs/ai/ui-styling.md.
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1920, 1080);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = 0.5f;

            var doc = gameObject.AddComponent<UIDocument>();
            doc.panelSettings   = panel;
            doc.visualTreeAsset = tree;

            _root = doc.rootVisualElement;
            _root.style.position = Position.Absolute;
            _root.style.left = _root.style.right = _root.style.top = _root.style.bottom = 0;

            _window          = _root.Q<VisualElement>("window");
            _payloadGrid     = _root.Q<VisualElement>("payloadGrid");
            _deliveryGrid    = _root.Q<VisualElement>("deliveryGrid");
            _modsHost        = _root.Q<VisualElement>("modsHost");
            _archetypeLabel  = _root.Q<Label>("archetypeLabel");
            _archetypeFlavor = _root.Q<Label>("archetypeFlavor");
            _chargeHint      = _root.Q<Label>("chargeHint");
            _rarityRow       = _root.Q<VisualElement>("rarityRow");
            _rarityCost      = _root.Q<VisualElement>("rarityCost");
            _statsGrid       = _root.Q<VisualElement>("statsGrid");
            _errorLabel      = _root.Q<Label>("errorLabel");
            _buildBtn        = _root.Q<Button>("buildBtn");

            _model = new WeaponPreviewElement();
            _model.AddToClassList("wb-model");
            _root.Q<VisualElement>("modelHost").Add(_model);

            BuildRarityButtons();

            _root.Q<Button>("closeBtn").clicked  += Close;
            _root.Q<Button>("cancelBtn").clicked += Close;
            _buildBtn.clicked += OnBuildClicked;
        }

        // ── Rarity ────────────────────────────────────────────

        void BuildRarityButtons()
        {
            for (var rarity = RarityTier.Common; rarity <= RarityTier.Legendary; rarity++)
            {
                var tier = rarity;
                var button = new Button(() => _presenter?.SelectRarity(tier));
                button.AddToClassList("wb-rarity");
                _rarityRow.Add(button);
                _rarityButtons.Add(button);
            }
        }

        void RefreshRarity()
        {
            for (int i = 0; i < _rarityButtons.Count; i++)
            {
                var tier = (RarityTier)i;
                bool selected = tier == _presenter.State.Rarity;
                bool unlocked = _presenter.IsRarityUnlocked(tier);
                var button = _rarityButtons[i];
                button.text = unlocked ? tier.ToString() : $"{tier}  Lv. {WeaponRaritySystem.RequiredLevel(tier)}";
                button.style.color = RarityVisuals.Color(tier);
                button.style.borderBottomColor = selected ? RarityVisuals.Color(tier) : Color.clear;
                button.EnableInClassList("wb-rarity--selected", selected);
                button.EnableInClassList("wb-rarity--locked", !unlocked);
            }

            _rarityCost.Clear();
            var cost = _presenter.RarityCost;
            AddCostLabel(
                _presenter.State.Rarity == RarityTier.Common ? "No extra materials"
                : cost.Count == 0 ? "Extra materials depend on the gun: choose both modules"
                : "Extra", "wb-cost-title");
            foreach (var material in cost)
            {
                var icon = new VisualElement();
                icon.AddToClassList("wb-cost-icon");
                var sprite = _icons != null ? _icons.GetIcon(material.ItemId) : null;
                if (sprite != null) icon.style.backgroundImage = new StyleBackground(sprite);
                _rarityCost.Add(icon);

                int owned = _presenter.CountOwned(material.ItemId);
                AddCostLabel($"{ItemDefinition.Get(material.ItemId)?.DisplayName ?? material.ItemId}  {owned}/{material.Count}",
                    owned < material.Count ? "wb-cost-missing" : "wb-cost-owned");
            }
        }

        void AddCostLabel(string text, string className)
        {
            var label = new Label(text);
            label.AddToClassList(className);
            _rarityCost.Add(label);
        }

        // ── Cards ─────────────────────────────────────────────

        void BuildModuleCards()
        {
            _payloadGrid.Clear();
            _payloadCards.Clear();
            foreach (var def in _presenter.AllPayloads)
            {
                if (def == null) continue;
                AddCard(_payloadGrid, _payloadCards, def.Id, def.DisplayName,
                    () => ModuleTooltipBuilder.ForPayload(def),
                    () => _presenter.SelectPayload(_presenter.State.SelectedPayload.DefinitionId == def.Id ? null : def.Id));
            }

            _deliveryGrid.Clear();
            _deliveryCards.Clear();
            foreach (var def in _presenter.AllDeliveries)
            {
                if (def == null) continue;
                AddCard(_deliveryGrid, _deliveryCards, def.Id, def.FormFactor,
                    () => ModuleTooltipBuilder.ForDelivery(def),
                    () => _presenter.SelectDelivery(_presenter.State.SelectedDelivery.DefinitionId == def.Id ? null : def.Id));
            }
        }

        void AddCard(VisualElement grid, List<ModuleCardElement> cards, string id, string title,
            System.Func<TooltipModel> tooltip, System.Action onClick)
        {
            var icon = _icons != null ? _icons.GetIcon(id) : null;
            var card = new ModuleCardElement(id, title, icon, tooltip, onClick);
            grid.Add(card);
            cards.Add(card);
        }

        void BuildModCards()
        {
            _modsHost.Clear();
            _modCards.Clear();

            var mods = _presenter.FittingMods;
            if (mods.Count == 0)
            {
                var hint = new Label("Choose a payload and a delivery to see the mods");
                hint.AddToClassList("wb-mods-hint");
                _modsHost.Add(hint);
                return;
            }
            foreach (var slot in ModSlotOrder)
            {
                VisualElement grid = null;
                foreach (var def in mods)
                {
                    if (def.Slot != slot) continue;
                    if (grid == null)
                    {
                        var block = new VisualElement();
                        block.AddToClassList("wb-mod-slot");
                        var heading = new Label(slot.ToString());
                        heading.AddToClassList("wb-section");
                        block.Add(heading);
                        grid = new VisualElement();
                        grid.AddToClassList("wb-grid");
                        block.Add(grid);
                        _modsHost.Add(block);
                    }
                    AddCard(grid, _modCards, def.Id, def.DisplayName,
                        () => AttachmentTooltipBuilder.For(def), () => _presenter.ToggleMod(def.Id));
                }
            }
        }

        // ── Refresh ───────────────────────────────────────────

        void RefreshAll()
        {
            var state = _presenter.State;
            string shownFor = state.SelectedPayload.DefinitionId + "|" + state.SelectedDelivery.DefinitionId + "|" + state.Rarity;
            if (shownFor != _modsShownFor)
            {
                _modsShownFor = shownFor;
                BuildModCards();
            }

            foreach (var card in _payloadCards)  card.SetSelected(card.DefinitionId == state.SelectedPayload.DefinitionId);
            foreach (var card in _deliveryCards) card.SetSelected(card.DefinitionId == state.SelectedDelivery.DefinitionId);
            foreach (var card in _modCards)      card.SetSelected(_presenter.IsModSelected(card.DefinitionId));
            RefreshAvailability(_payloadCards);
            RefreshAvailability(_deliveryCards);
            RefreshAvailability(_modCards);
            RefreshRarity();
            RefreshWeapon();
        }

        void RefreshAvailability(List<ModuleCardElement> cards)
        {
            foreach (var card in cards) card.SetAvailable(_presenter.IsModuleAvailable(card.DefinitionId));
        }

        void RefreshWeapon()
        {
            var state = _presenter.State;
            PayloadCoreDefinition payload = null;
            foreach (var def in _presenter.AllPayloads)
                if (def != null && def.Id == state.SelectedPayload.DefinitionId) payload = def;
            DeliveryCoreDefinition delivery = null;
            foreach (var def in _presenter.AllDeliveries)
                if (def != null && def.Id == state.SelectedDelivery.DefinitionId) delivery = def;
            _model.Show(payload, delivery, state.SelectedMods, App.Instance?.CoreDefinitions);

            bool complete = payload != null && delivery != null;
            _archetypeLabel.text  = complete ? _presenter.PreviewArchetype : "New weapon";
            _archetypeFlavor.text = complete ? _presenter.PreviewArchetypeFlavor : "Choose a payload and a delivery";
            _chargeHint.text = _presenter.PreviewRequiresCharge
                ? $"Requires charge: {_presenter.PreviewChargeTime:0.0} s before each shot"
                : string.Empty;
            RefreshStats();

            bool canBuild = _presenter.CanBuild;
            _buildBtn.EnableInClassList("wb-btn-build--unavailable", !canBuild);
            _errorLabel.text = complete && !canBuild ? _presenter.DisabledReason : string.Empty;
        }

        void RefreshStats()
        {
            _statsGrid.Clear();
            var stats = _presenter.PreviewStats;
            if (!stats.HasValue) return;
            var s = stats.Value;

            var combat = AddStatGroup("Combat");
            AddStat(combat, "Damage",      s.Damage.ToString("0.##"));
            AddStat(combat, "Headshot",    s.HeadshotDamageMultiplier.ToString("0.##") + "×");
            AddStat(combat, "Penetration", s.BasePenetration.ToString("0.##"));

            var cadence = AddStatGroup("Cadence");
            if (_presenter.PreviewRequiresCharge)
                AddStat(cadence, "Charge",    _presenter.PreviewChargeTime.ToString("0.##") + " s");
            AddStat(cadence, "Fire Interval", s.FireInterval.ToString("0.###") + " s");
            AddStat(cadence, "Magazine",      s.MagazineSize.ToString());
            AddStat(cadence, "Reload Time",   s.ReloadTime.ToString("0.##") + " s");

            var pattern = AddStatGroup("Pattern");
            AddStat(pattern, "Projectile Speed", s.ProjectileSpeed.ToString("0.##"));
            AddStat(pattern, "Projectiles/Shot", s.ProjectilesPerShot.ToString());

            // What most mods change. Same scores as in the attachment editor.
            var handling = AddStatGroup("Handling");
            foreach (var row in WeaponStatDisplay.Build(s))
                if (row.Label is "Stability" or "Accuracy" or "Ergonomics" or "Sight Range")
                    AddStat(handling, row.Label, row.Value);
        }

        VisualElement AddStatGroup(string title)
        {
            var group = new VisualElement();
            group.AddToClassList("wb-stat-group");
            var heading = new Label(title);
            heading.AddToClassList("wb-stat-heading");
            group.Add(heading);
            _statsGrid.Add(group);
            return group;
        }

        static void AddStat(VisualElement group, string label, string value)
        {
            var row = new VisualElement();
            row.AddToClassList("wb-stat-row");
            var name = new Label(label);
            name.AddToClassList("wb-stat-label");
            var number = new Label(value);
            number.AddToClassList("wb-stat-value");
            row.Add(name);
            row.Add(number);
            group.Add(row);
        }

        // ── Build ─────────────────────────────────────────────

        void OnBuildClicked()
        {
            if (!_isVisible || _presenter == null) return;
            if (_presenter.TryBuild(out var reason, App.Instance?.RaidSession?.TransactionEvents))
            {
                HideoutFeedback.Success("Weapon assembled", _presenter.PreviewArchetype,
                    _presenter.BuiltIntoStash ? "Backpack full: added to your stash." : "Added to your backpack.");
                Close();
                return;
            }
            _errorLabel.text = reason ?? "Build failed.";
            HideoutFeedback.Reject(Adapters.RaidEventType.WorkbenchRejected,
                "Workbench", "Cannot assemble weapon", _errorLabel.text);
        }
    }
}
