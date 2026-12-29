using System;
using System.Collections.Generic;
using Adapters;
using State;
using Systems;

namespace View.UI.WeaponBuilder
{
    /// <summary>
    /// Plain-C# presenter for the Weapon Builder UI (no MonoBehaviour, no UnityEngine
    /// types in its signatures — fully unit-testable). Owns transient selection state,
    /// exposes the list of available modules pulled from the registry, composes a live
    /// preview via <see cref="WeaponStatComposer"/>, and commits a built weapon to
    /// the player inventory on <see cref="TryBuild"/>.
    ///
    /// See docs/ai/weapons.md
    /// </summary>
    public class WeaponBuilderPresenter
    {
        readonly ICoreDefinitionRegistry _registry;
        readonly InventoryState _inventory;
        readonly Func<EId> _allocateEId;
        readonly Func<List<ItemState>> _reachableStash;

        /// <param name="reachableStash">The stash while the player can use it (in the hideout), otherwise null.</param>
        public WeaponBuilderPresenter(
            ICoreDefinitionRegistry registry,
            InventoryState inventory,
            Func<EId> allocateEId,
            Func<List<ItemState>> reachableStash = null)
        {
            _registry    = registry    ?? throw new ArgumentNullException(nameof(registry));
            _inventory   = inventory   ?? throw new ArgumentNullException(nameof(inventory));
            _allocateEId = allocateEId ?? throw new ArgumentNullException(nameof(allocateEId));
            _reachableStash = reachableStash;
            State        = WeaponBuilderState.Empty;
        }

        /// <summary>Fires whenever the selection state changes.</summary>
        public event Action StateChanged;

        public WeaponBuilderState State { get; private set; }

        public IReadOnlyList<PayloadCoreDefinition>  AllPayloads   => _registry.AllPayloads;
        public IReadOnlyList<DeliveryCoreDefinition> AllDeliveries => _registry.AllDeliveries;

        // ── Selection mutators ────────────────────────────────

        public void SelectPayload(string definitionId)
        {
            var next = State;
            next.SelectedPayload = string.IsNullOrEmpty(definitionId)
                ? default
                : new PayloadCoreInstance(definitionId, RarityTier.Common);
            Apply(next);
        }

        public void SelectDelivery(string definitionId)
        {
            var next = State;
            next.SelectedDelivery = string.IsNullOrEmpty(definitionId)
                ? default
                : new DeliveryCoreInstance(definitionId, RarityTier.Common);
            Apply(next);
        }

        public void ClearSelection()
        {
            Apply(WeaponBuilderState.Empty);
        }

        /// <summary>
        /// Chooses the mod for its slot, replacing the one chosen there; choosing the same mod again
        /// clears the slot. Ignored when the mod does not fit the selected cores.
        /// </summary>
        public void ToggleMod(string modId)
        {
            var def = AttachmentInstallSystem.Resolve(_registry, modId);
            if (def == null || !Fits(State, def)) return;

            var next = State;
            next.SelectedMods = AttachmentInstallSystem.WithSlot(State.SelectedMods, def.Slot,
                IsModSelected(modId) ? (AttachmentInstance?)null : new AttachmentInstance(def.Slot, modId));
            Apply(next);
        }

        public bool IsModSelected(string modId)
        {
            if (State.SelectedMods == null) return false;
            foreach (var mod in State.SelectedMods)
                if (mod.DefinitionId == modId) return true;
            return false;
        }

        /// <summary>Every mod that fits the selected cores, owned or not. Empty until both cores are chosen.</summary>
        public IReadOnlyList<AttachmentDefinition> FittingMods
        {
            get
            {
                var list = new List<AttachmentDefinition>();
                foreach (var def in _registry.AllAttachments)
                    if (def != null && Fits(State, def)) list.Add(def);
                return list;
            }
        }

        // The selection as an unbuilt weapon, so the rules are the ones used for real weapons.
        bool Fits(WeaponBuilderState selection, AttachmentDefinition def) =>
            selection.HasPayload && selection.HasDelivery &&
            AttachmentInstallSystem.CanInstall(
                ItemState.CreateWeapon(default, "Weapon", ConfigurationOf(selection)), def, _registry);

        static WeaponConfiguration ConfigurationOf(WeaponBuilderState selection) =>
            new WeaponConfiguration(selection.SelectedPayload, selection.SelectedDelivery, exotic: null, ammoInMagazine: 0)
            {
                Attachments = selection.SelectedMods,
            };

        // Changing a core drops the mods that no longer fit. A cleared core keeps them until the next one is chosen.
        void DropUnfitMods(ref WeaponBuilderState selection)
        {
            if (selection.SelectedMods == null || !selection.HasPayload || !selection.HasDelivery) return;
            foreach (var mod in selection.SelectedMods)
            {
                var def = AttachmentInstallSystem.Resolve(_registry, mod.DefinitionId);
                if (def == null || !Fits(selection, def))
                    selection.SelectedMods = AttachmentInstallSystem.WithSlot(selection.SelectedMods, mod.Slot, null);
            }
        }

        void Apply(WeaponBuilderState next)
        {
            DropUnfitMods(ref next);
            State = next;
            StateChanged?.Invoke();
        }

        // ── Preview (derived) ─────────────────────────────────

        /// <summary>
        /// Composed <see cref="WeaponStats"/> preview. Null if either core slot is
        /// unselected or the registry can't resolve the selection.
        /// </summary>
        public WeaponStats? PreviewStats
        {
            get
            {
                if (!TryResolveSelection(out _, out _)) return null;
                return WeaponAssemblySystem.TryAssemble(ConfigurationOf(State), _registry, out var result, out _)
                    ? result.Stats
                    : (WeaponStats?)null;
            }
        }

        /// <summary>
        /// Archetype label (e.g. "Ballistic Pistol"). Empty string when both slots are empty;
        /// otherwise returns whichever part is available (via <see cref="WeaponArchetypeLabel.Compose"/>).
        /// </summary>
        public string PreviewArchetype
        {
            get
            {
                var payloadDef  = TryGetPayloadDefinition();
                var deliveryDef = TryGetDeliveryDefinition();
                return WeaponArchetypeLabel.Compose(payloadDef, deliveryDef);
            }
        }

        /// <summary>
        /// True when both cores are selected, resolvable via registry, AND both
        /// the modules and mods are in the backpack or the reachable stash.
        /// Free-slot check is intentionally absent: consuming the modules frees a slot
        /// for the weapon in the backpack or in the stash.
        /// </summary>
        public bool CanBuild =>
            TryResolveSelection(out _, out _) &&
            IsModuleAvailable(State.SelectedPayload.DefinitionId) &&
            IsModuleAvailable(State.SelectedDelivery.DefinitionId) &&
            MissingMod() == null;

        /// <summary>
        /// True when the currently selected payload triggers a charge-up phase before
        /// every shot. Hint shown in the preview pane before the player builds, so they
        /// don't get surprised by "click attack → nothing fires" after equip.
        /// </summary>
        public bool PreviewRequiresCharge =>
            WeaponChargeResolver.RequiresChargeUp(TryGetPayloadDefinition());

        /// <summary>
        /// Charge duration (seconds) of the currently selected payload at its selected
        /// rarity. 0 for non-charge-up payloads — caller should check
        /// <see cref="PreviewRequiresCharge"/> first.
        /// </summary>
        public float PreviewChargeTime
        {
            get
            {
                var def = TryGetPayloadDefinition();
                return def != null
                    ? WeaponChargeResolver.GetChargeTime(def, State.SelectedPayload.Rarity)
                    : 0f;
            }
        }

        /// <summary>
        /// One-line flavor text describing how the current archetype feels in play
        /// (e.g. "Reliable single-shot sidearm"). Empty when one of the slots is
        /// unselected or the combination is not yet mapped in
        /// <see cref="WeaponArchetypeFlavor"/>.
        /// </summary>
        public string PreviewArchetypeFlavor
        {
            get
            {
                if (!State.HasPayload || !State.HasDelivery) return string.Empty;
                return WeaponArchetypeFlavor.For(
                    State.SelectedPayload.DefinitionId,
                    State.SelectedDelivery.DefinitionId);
            }
        }

        /// <summary>
        /// Human-readable reason why the Build action is unavailable. Empty string when
        /// <see cref="CanBuild"/> is true. Shown as the disabled Build button's tooltip
        /// so the player can see what's blocking them without trial-and-error.
        /// Order: missing selection → invalid registry → missing inventory module.
        /// </summary>
        public string DisabledReason
        {
            get
            {
                if (!State.HasPayload)  return "Select a payload";
                if (!State.HasDelivery) return "Select a delivery";
                if (!TryResolveSelection(out _, out _)) return "Selected modules unavailable";
                if (!IsModuleAvailable(State.SelectedPayload.DefinitionId))
                    return $"No payload module in the {SearchedPlaces}";
                if (!IsModuleAvailable(State.SelectedDelivery.DefinitionId))
                    return $"No delivery module in the {SearchedPlaces}";
                return MissingModReason(MissingMod());
            }
        }

        // ── Commit ────────────────────────────────────────────

        /// <summary>
        /// Materialises the current selection into an <see cref="ItemState"/> in the first free
        /// backpack slot, or in the stash when the backpack is full. Consumes the modules and mods,
        /// backpack first. Magazine starts full.
        /// Returns false on any failure (no selection, invalid config, missing module).
        /// </summary>
        public bool TryBuild(out string failReason, IRaidEvents events = null)
        {
            if (!State.HasPayload)
            {
                failReason = "Select a payload before building.";
                return false;
            }
            if (!State.HasDelivery)
            {
                failReason = "Select a delivery before building.";
                return false;
            }
            if (!TryResolveSelection(out var payloadDef, out var deliveryDef))
            {
                failReason = "Selected modules are not present in the registry.";
                return false;
            }

            if (!CanBuild)
            {
                failReason = DisabledReason;
                return false;
            }
            if (!WeaponAssemblySystem.TryAssemble(ConfigurationOf(State), _registry, out var assembled, out failReason))
                return false;

            var stats = assembled.Stats; // with the mods
            var config = ConfigurationOf(State);
            config.AmmoInMagazine = stats.MagazineSize;

            // Consumed first, so the weapon has somewhere to land even when everything was full.
            var stash = _reachableStash?.Invoke();
            BuildingSystem.ConsumeOneBackpackFirst(_inventory, stash, State.SelectedPayload.DefinitionId);
            BuildingSystem.ConsumeOneBackpackFirst(_inventory, stash, State.SelectedDelivery.DefinitionId);
            if (config.Attachments != null)
                foreach (var mod in config.Attachments)
                    BuildingSystem.ConsumeOneBackpackFirst(_inventory, stash, mod.DefinitionId);

            // DefinitionId "Weapon" as a generic marker — identity lives in
            // WeaponConfiguration. DisplayName derived via WeaponArchetypeLabel.
            var weapon = ItemState.CreateWeapon(_allocateEId(), "Weapon", config);
            int freeSlot = _inventory.FindFreeBackpackSlot();
            BuiltIntoStash = freeSlot < 0;
            if (!BuiltIntoStash)
            {
                _inventory.Backpack[freeSlot] = weapon;
            }
            else
            {
                // A full backpack means the modules came from the stash and left gaps there.
                int gap = stash.IndexOf(null);
                if (gap >= 0) stash[gap] = weapon;
                else          stash.Add(weapon);
            }

            // Grant a reserve of matching ammo so the build is usable immediately —
            // without this the player builds a Laser, fires the full magazine, then
            // the first reload finds 0 EnergyCells in inventory and the weapon is dead.
            // 2× MagazineSize is enough for one full reload + a partial. Silent if
            // there's no inventory room — Build itself does not fail.
            GrantAmmoReserve(Constants.AmmoCatalog.CaliberOf(payloadDef.AmmoType, State.SelectedDelivery.DefinitionId), stats.MagazineSize * 2);
            _inventory.Version++;

            if (ApplicationCore.App.IsInitialized)
            {
                var app = ApplicationCore.App.Instance;
                QuestSystem.OnWeaponBuilt(app.Player.QuestProgress, app.QuestDatabase,
                    State.SelectedPayload.DefinitionId, State.SelectedDelivery.DefinitionId);
            }

            events?.WeaponBuilt();
            failReason = null;
            return true;
        }

        // The first chosen mod the player does not own, or null.
        string MissingMod()
        {
            if (State.SelectedMods != null)
                foreach (var mod in State.SelectedMods)
                    if (!IsModuleAvailable(mod.DefinitionId)) return mod.DefinitionId;
            return null;
        }

        string MissingModReason(string modId) =>
            modId == null ? string.Empty : $"{AttachmentInstallSystem.Resolve(_registry, modId).DisplayName} is not in the {SearchedPlaces}";

        string SearchedPlaces => _reachableStash?.Invoke() != null ? "backpack or stash" : "backpack";

        /// <summary>Whether the last successful build went to the stash because the backpack was full.</summary>
        public bool BuiltIntoStash { get; private set; }

        /// <summary>
        /// True when the module or mod is in the backpack or the reachable stash. The window dims other cards.
        /// </summary>
        public bool IsModuleAvailable(string moduleDefinitionId) =>
            !string.IsNullOrEmpty(moduleDefinitionId) &&
            BuildingSystem.GetAvailable(_inventory, _reachableStash?.Invoke(), moduleDefinitionId) > 0;

        /// <summary>
        /// Stack-then-overflow ammo grant. Mirrors <c>InventorySystem.TryPickUp</c>'s
        /// pattern: phase 1 fills partial stacks of the same definition, phase 2 takes
        /// remaining free slots. Returns silently when ammo type is unknown or there's
        /// no room — this is a UX courtesy, not a Build precondition.
        /// </summary>
        void GrantAmmoReserve(string ammoType, int amount)
        {
            if (string.IsNullOrEmpty(ammoType) || amount <= 0) return;
            var def = ItemDefinition.Get(ammoType);
            if (def == null || def.MaxStackSize <= 0) return;

            // Phase 1: fill existing partial stacks of this ammo type.
            for (int i = 0; i < InventoryState.BackpackSize && amount > 0; i++)
            {
                var slot = _inventory.Backpack[i];
                if (slot == null || slot.DefinitionId != ammoType) continue;
                int space = def.MaxStackSize - slot.StackCount;
                if (space <= 0) continue;
                int add = amount < space ? amount : space;
                slot.StackCount += add;
                amount -= add;
            }

            // Phase 2: overflow into free slots, capped at MaxStackSize per slot.
            while (amount > 0)
            {
                int freeSlot = _inventory.FindFreeBackpackSlot();
                if (freeSlot < 0) return;
                int add = amount < def.MaxStackSize ? amount : def.MaxStackSize;
                _inventory.Backpack[freeSlot] = ItemState.Create(_allocateEId(), ammoType, add);
                amount -= add;
            }
        }

        // ── Helpers ───────────────────────────────────────────

        PayloadCoreDefinition TryGetPayloadDefinition() =>
            State.HasPayload && _registry.TryGetPayload(State.SelectedPayload.DefinitionId, out var def)
                ? def
                : null;

        DeliveryCoreDefinition TryGetDeliveryDefinition() =>
            State.HasDelivery && _registry.TryGetDelivery(State.SelectedDelivery.DefinitionId, out var def)
                ? def
                : null;

        bool TryResolveSelection(
            out PayloadCoreDefinition payloadDef,
            out DeliveryCoreDefinition deliveryDef)
        {
            payloadDef  = TryGetPayloadDefinition();
            deliveryDef = TryGetDeliveryDefinition();
            return payloadDef != null && deliveryDef != null;
        }
    }
}
