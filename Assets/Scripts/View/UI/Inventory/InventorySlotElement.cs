using Adapters;
using ApplicationCore;
using Constants;
using State;
using Systems;
using UnityEngine;
using UnityEngine.UIElements;

namespace View.UI.Inventory
{
    /// <summary>
    /// One inventory slot — backpack OR equipment, distinguished by USS class.
    /// Renders item display name (via <see cref="WeaponDisplayName"/>),
    /// stack count or armor rating, durability bar для armor, optional hotbar
    /// key badge. Items з category Quest show a small quest marker dot.
    /// Drag/drop manipulator is wired externally by <see cref="InventoryWindow"/>.
    /// </summary>
    public class InventorySlotElement : VisualElement
    {
        public enum SlotKind { Backpack, Equipment }
        public enum SlotSource { Player, Loot, Floor, Stash }


        public SlotKind Kind { get; }

        /// <summary>
        /// Which source this slot represents. <see cref="SlotSource.Player"/>
        /// for the main inventory window; the others tag floating sub-panels.
        /// </summary>
        public SlotSource Source { get; set; } = SlotSource.Player;

        /// <summary>
        /// Only meaningful when <see cref="Source"/> is <see cref="SlotSource.Loot"/>
        /// — points at the lootable container whose Inventory backs this slot.
        /// </summary>
        public EId SourceLootableId { get; set; }

        public InventorySlotRef SlotRef { get; private set; }
        public ItemState CurrentItem { get; private set; }

        // Right-pane only: index into the active source (loot container backpack,
        // floor items list, or stash list). -1 для player-pane slots.
        public int RightIndex { get; set; } = -1;

        readonly Label _name;
        readonly Label _resource;
        readonly Label _quickSlotKey;
        readonly Label _emptyLabel;
        readonly Label _priceBadge;
        readonly VisualElement _icon;
        readonly VisualElement _shadow;
        string _shadowKey;
        readonly VisualElement _quest;
        readonly VisualElement _durabilityRoot;
        readonly VisualElement _durabilityFill;
        readonly VisualElement _rarityTl;
        readonly VisualElement _rarityBr;
        readonly VisualElement _modPips;

        ItemIconRegistryAsset _iconRegistry;

        public InventorySlotElement(SlotKind kind, string emptyPlaceholder = "")
        {
            Kind = kind;
            AddToClassList("inv-slot");
            AddToClassList(kind == SlotKind.Backpack ? "inv-slot--bp" : "inv-slot--eq");

            _emptyLabel = new Label(emptyPlaceholder);
            _emptyLabel.AddToClassList("inv-slot__empty");
            _emptyLabel.pickingMode = PickingMode.Ignore;
            Add(_emptyLabel);

            var glow = new VisualElement { pickingMode = PickingMode.Ignore };
            glow.AddToClassList("slot-glow");
            Add(glow);
            _shadow = new VisualElement { pickingMode = PickingMode.Ignore };
            _shadow.AddToClassList("item-shadow");
            Add(_shadow);
            _icon = new VisualElement();
            _icon.AddToClassList("inv-slot__icon");
            _icon.pickingMode = PickingMode.Ignore;
            _icon.style.display = DisplayStyle.None;
            Add(_icon);

            _name = new Label();
            _name.AddToClassList("inv-slot__name");
            _name.pickingMode = PickingMode.Ignore;
            Add(_name);

            // Reserve the bottom edge for durability or stack count.
            var footer = new VisualElement();
            footer.AddToClassList("inv-slot__footer");
            footer.pickingMode = PickingMode.Ignore;
            Add(footer);

            _priceBadge = new Label();
            _priceBadge.AddToClassList("inv-slot__price");
            _priceBadge.pickingMode = PickingMode.Ignore;
            _priceBadge.style.display = DisplayStyle.None;
            Add(_priceBadge);

            _resource = new Label();
            _resource.AddToClassList("inv-slot__resource");
            _resource.pickingMode = PickingMode.Ignore;
            footer.Add(_resource);

            _quickSlotKey = new Label();
            _quickSlotKey.AddToClassList("inv-slot__key");
            _quickSlotKey.pickingMode = PickingMode.Ignore;
            Add(_quickSlotKey);

            _quest = new VisualElement();
            _quest.AddToClassList("inv-slot__quest");
            _quest.pickingMode = PickingMode.Ignore;
            Add(_quest);

            _durabilityRoot = new VisualElement();
            _durabilityRoot.AddToClassList("inv-slot__durability");
            _durabilityRoot.pickingMode = PickingMode.Ignore;
            _durabilityFill = new VisualElement();
            _durabilityFill.AddToClassList("inv-slot__durability-fill");
            _durabilityFill.pickingMode = PickingMode.Ignore;
            _durabilityRoot.Add(_durabilityFill);
            Add(_durabilityRoot);

            _rarityTl = new VisualElement();
            _rarityTl.AddToClassList("inv-slot__rarity-tl");
            _rarityTl.pickingMode = PickingMode.Ignore;
            _rarityTl.style.display = DisplayStyle.None;
            Add(_rarityTl);

            _rarityBr = new VisualElement();
            _rarityBr.AddToClassList("inv-slot__rarity-br");
            _rarityBr.pickingMode = PickingMode.Ignore;
            _rarityBr.style.display = DisplayStyle.None;
            Add(_rarityBr);

            _modPips = new VisualElement();
            _modPips.AddToClassList("inv-slot__mod-pips");
            _modPips.pickingMode = PickingMode.Ignore;
            _modPips.style.display = DisplayStyle.None;
            Add(_modPips);
        }

        public void SetIconRegistry(ItemIconRegistryAsset registry) => _iconRegistry = registry;

        public void SetShopPrice(int price)
        {
            EnableInClassList("shop-item", price >= 0);
            if (price < 0)
            {
                _priceBadge.style.display = DisplayStyle.None;
                return;
            }
            _priceBadge.text = price + "¢";
            _priceBadge.style.display = DisplayStyle.Flex;
        }

        internal VisualElement CreateDragGhost()
        {
            var ghost = new VisualElement { pickingMode = PickingMode.Ignore };
            ghost.AddToClassList("inv-slot");
            ghost.AddToClassList("inv-drag-ghost");
            ghost.AddToClassList("has-item");
            ghost.style.width = resolvedStyle.width;
            ghost.style.height = resolvedStyle.height;
            if (_icon.style.display == DisplayStyle.Flex)
            {
                var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                icon.AddToClassList("inv-slot__icon");
                icon.style.backgroundImage = _icon.style.backgroundImage;
                ghost.Add(icon);
            }
            else
            {
                var label = new Label(_name.text) { pickingMode = PickingMode.Ignore };
                label.AddToClassList("inv-slot__name");
                ghost.Add(label);
            }
            return ghost;
        }

        public bool IsConcealed { get; private set; }
        VisualElement _cover, _spinner, _progress;

        static VisualElement SearchPart(VisualElement parent, string className)
        {
            var part = new VisualElement { pickingMode = PickingMode.Ignore };
            part.AddToClassList(className);
            parent.Add(part);
            return part;
        }

        void SetSearchCover(bool hidden, float progress)
        {
            if (!hidden && !IsConcealed) return;
            if (_cover == null)
            {
                _cover = SearchPart(this, "search-cover");
                var question = new Label("?") { pickingMode = PickingMode.Ignore };
                question.AddToClassList("search-question");
                _cover.Add(question);
                _spinner = SearchPart(_cover, "search-spinner");
                _progress = SearchPart(SearchPart(_cover, "search-track"), "search-progress");
            }
            IsConcealed = hidden;
            EnableInClassList("concealed", hidden);
            EnableInClassList("searching", hidden && progress >= 0);
            if (!hidden || progress < 0) return;
            _spinner.style.rotate = new Rotate(Angle.Degrees(progress * 360f));
            _progress.style.width = Length.Percent(progress * 100f);
        }

        public void Bind(InventorySlotRef slotRef, ItemState item, int quickSlotKey,
                         ICoreDefinitionRegistry registry, LootSearch search = null)
        {
            bool hidden = search?.IsHidden(item) == true;
            SetSearchCover(hidden, hidden ? search.Progress(item) : -1f);
            // Never bind unidentified data to the tooltip, context menu or transfer handlers.
            if (hidden) item = null;
            SlotRef = slotRef;
            CurrentItem = item;
            if (item == null || !item.HasWeaponConfiguration) ClearWeapon();
            EnableInClassList("has-item", item != null);

            if (item == null)
            {
                _emptyLabel.style.display = DisplayStyle.Flex;
                _name.style.display = DisplayStyle.None;
                _resource.text = "";
                _quickSlotKey.style.display = DisplayStyle.None;
                _quest.style.display = DisplayStyle.None;
                _durabilityRoot.style.display = DisplayStyle.None;
                SetShopPrice(-1);
                _icon.style.display = DisplayStyle.None;
                UpdateRarityFrame(null);
                UpdateModPips(null);
                return;
            }

            _emptyLabel.style.display = DisplayStyle.None;
            _name.style.display = DisplayStyle.Flex;
            _name.text = WeaponDisplayName.For(item, registry);

            UpdateResource(item);
            UpdateDurability(item);
            UpdateQuickSlotBadge(quickSlotKey);
            UpdateQuestMarker(item);
            UpdateRarityFrame(item);
            UpdateModPips(item);
            UpdateIcon(item);
        }

        void UpdateResource(ItemState item)
        {
            var def = item.Definition;
            bool hasArmor = def != null && def.ArmorPoints > 0f;

            if (hasArmor)
            {
                float max = item.HasCustomDurability ? item.MaxDurability : def.MaxDurability;
                float cur = item.HasCustomDurability ? item.CurrentDurability : max;
                _resource.text = max > 0f ? $"{cur:0}/{max:0}" : "";
            }
            else if (item.IsResourceItem)
            {
                _resource.text = $"{item.CurrentResource}/{item.MaxResource}";
            }
            else if (item.StackCount > 1)
            {
                _resource.text = item.StackCount.ToString();
            }
            else
            {
                _resource.text = "";
            }
        }

        void UpdateDurability(ItemState item)
        {
            bool show = item.Definition != null && item.Definition.ArmorPoints > 0f;
            _durabilityRoot.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) return;

            var def = item.Definition;
            float max = item.HasCustomDurability ? item.MaxDurability : def.MaxDurability;
            float cur = item.HasCustomDurability ? item.CurrentDurability : max;
            float pct = max > 0f ? Mathf.Clamp01(cur / max) : 0f;

            _durabilityFill.style.width = new Length(pct * 100f, LengthUnit.Percent);

            // Green > yellow > red thresholds for armor durability bar.
            Color c;
            if (pct >= 0.7f)      c = new Color(0.20f, 0.80f, 0.20f, 0.9f);
            else if (pct >= 0.4f) c = new Color(0.90f, 0.75f, 0.10f, 0.9f);
            else                  c = new Color(0.90f, 0.20f, 0.15f, 0.9f);
            _durabilityFill.style.backgroundColor = c;
        }

        void UpdateQuickSlotBadge(int quickSlotKey)
        {
            // quickSlotKey is the displayed key number (3..9) per
            // InventoryState.QuickSlotKeyOffset.
            bool show = quickSlotKey >= 3 && quickSlotKey <= 9;
            _quickSlotKey.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) return;
            _quickSlotKey.text = Adapters.ControlBindings.Slot(quickSlotKey);
        }

        void UpdateQuestMarker(ItemState item)
        {
            bool show = item?.Definition?.Category == ItemCategory.Quest;
            _quest.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // Dual-rarity corner brackets — Payload (top-left) + Delivery (bottom-right),
        // each tinted by its core's rarity. Shown only for built weapons. Rarity lives
        // on the WeaponConfiguration instance, so no registry lookup is needed.
        void UpdateRarityFrame(ItemState item)
        {
            bool show = item != null && item.HasWeaponConfiguration;
            _rarityTl.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            _rarityBr.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) return;

            var cfg = item.WeaponConfiguration;
            var payloadColor  = RarityVisuals.Color(cfg.Payload.Rarity);
            var deliveryColor = RarityVisuals.Color(cfg.Delivery.Rarity);

            _rarityTl.style.borderLeftColor = payloadColor;
            _rarityTl.style.borderTopColor  = payloadColor;
            _rarityBr.style.borderRightColor  = deliveryColor;
            _rarityBr.style.borderBottomColor = deliveryColor;
        }

        // Mod indicators (top-right): one solid dot per installed attachment, then one
        // yellow-orange "!" per still-free UNLOCKED slot — an at-a-glance "kitted out" readout
        // that doubles as a "you can still upgrade this" call-to-action. The unlocked-slot count
        // is rarity-scaled (Systems.AttachmentSlots). Hidden for non-weapons.
        void UpdateModPips(ItemState item)
        {
            _modPips.Clear();

            if (item == null || !item.HasWeaponConfiguration)
            {
                _modPips.style.display = DisplayStyle.None;
                return;
            }

            int total = AttachmentSlots.TotalUnlocked(item);

            int installed = 0;
            var atts = item.WeaponConfiguration.Attachments;
            if (atts != null)
                for (int i = 0; i < atts.Length; i++)
                    if (!string.IsNullOrEmpty(atts[i].DefinitionId)) installed++;

            int free = total - installed;
            if (free < 0) free = 0;
            if (installed > total) installed = total;

            if (installed <= 0 && free <= 0)
            {
                _modPips.style.display = DisplayStyle.None;
                return;
            }

            // Installed slots → solid dots.
            for (int i = 0; i < installed; i++)
            {
                var pip = new VisualElement();
                pip.AddToClassList("inv-slot__mod-pip");
                pip.pickingMode = PickingMode.Ignore;
                _modPips.Add(pip);
            }

            // Free slots → yellow-orange exclamation marks (install-available hint).
            for (int i = 0; i < free; i++)
            {
                var bang = new Label("!");
                bang.AddToClassList("inv-slot__mod-free");
                bang.pickingMode = PickingMode.Ignore;
                _modPips.Add(bang);
            }

            _modPips.style.display = DisplayStyle.Flex;
        }

        string _fallbackId;
        Texture2D _fallbackArt;
        string _weaponPayload, _weaponDelivery;
        AttachmentInstance[] _weaponMods;
        WeaponIconCache.Picture _picture;
        Texture2D _weaponArt;

        void UpdateIcon(ItemState item)
        {
            var weaponArt = WeaponArt(item);
            var sprite = weaponArt != null ? null : _iconRegistry?.GetIcon(item.DefinitionId);
            if (weaponArt == null && sprite == null && _fallbackId != item.DefinitionId)
            {
                _fallbackId = item.DefinitionId;
                _fallbackArt = AtomicArt.For(_fallbackId);
            }
            var fallback = weaponArt != null ? weaponArt : _fallbackArt;
            bool hasIcon = sprite != null || fallback != null;
            _name.style.display = hasIcon ? DisplayStyle.None : DisplayStyle.Flex;
            _icon.style.display = hasIcon ? DisplayStyle.Flex : DisplayStyle.None;
            string key = sprite != null ? sprite.name : fallback?.name;
            if (key != _shadowKey)
            {
                _shadowKey = key;
                var texture = _picture?.Shadow;
                if (!texture && key != null) texture = Resources.Load<Texture2D>("UI/Atomic/Surfaces/Shadows/" + key);
                _shadow.style.backgroundImage = texture ? new StyleBackground(texture) : StyleKeyword.None;
            }
            if (hasIcon)
                _icon.style.backgroundImage = sprite != null ? new StyleBackground(sprite) : new StyleBackground(fallback);
        }

        void ClearWeapon()
        {
            if (_picture != null && _picture.Pending) _picture.Ready -= OnWeaponReady;
            _picture = null;
            _weaponPayload = _weaponDelivery = null;
            _weaponMods = null;
            _weaponArt = null;
        }

        void OnWeaponReady()
        {
            if (CurrentItem != null) UpdateIcon(CurrentItem);
        }

        // AttachmentInstallSystem replaces the array. Ammo and durability changes reuse the image.
        Texture2D WeaponArt(ItemState item)
        {
            if (!item.HasWeaponConfiguration) return null;
            var build = item.WeaponConfiguration;
            if (_weaponPayload != build.Payload.DefinitionId || _weaponDelivery != build.Delivery.DefinitionId ||
                !ReferenceEquals(_weaponMods, build.Attachments))
            {
                ClearWeapon();
                _weaponPayload = build.Payload.DefinitionId;
                _weaponDelivery = build.Delivery.DefinitionId;
                _weaponMods = build.Attachments;
                if (App.IsInitialized) _picture = App.Instance.WeaponIcons?.Request(build);
                if (_picture != null && _picture.Pending) _picture.Ready += OnWeaponReady;
                if (_picture?.Icon == null) _weaponArt = AtomicArt.ForWeapon(item);
            }
            return _picture?.Icon ?? _weaponArt;
        }

        // ── Drag visuals (Stage 2) ────────────────────────────

        public void SetDragOver(bool valid, bool hovering)
        {
            RemoveFromClassList("inv-slot-drag-valid");
            RemoveFromClassList("inv-slot-drag-invalid");
            if (!hovering) return;
            AddToClassList(valid ? "inv-slot-drag-valid" : "inv-slot-drag-invalid");
        }

        // Attachment compatibility highlight (yellow-orange) — set on weapons when hovering/
        // dragging a mod that fits them, and on mods when hovering a weapon. See InventoryWindow.
        public void SetCompatible(bool on)
        {
            if (on) AddToClassList("inv-slot--compat");
            else    RemoveFromClassList("inv-slot--compat");
        }
    }
}
