# UI Toolkit Guidelines

## Scaling and sizing

- Runtime panels use `ScaleWithScreenSize` with the shared reference resolution and match policy.
- Apply the project PanelSettings baseline in code when creating a window; serialized assets are not
  trusted to stay synchronized.
- Full-screen roots fill the panel. Modal content uses shared width/height limits and edge padding
  rather than per-window magic numbers.
- Use tokens from `Assets/Resources/UI/Theme/_tokens.uss`; do not copy token values into docs or
  local stylesheets.
- Scroll views need an explicit bounded height/flex relationship or they resolve unpredictably.

## Window lifecycle

Each window owns one root GameObject/UIDocument and exposes a small `Open/Close/IsOpen` surface.
Creation loads UXML/USS/PanelSettings from Resources, attaches the root once and starts hidden.

On open:

1. Validate required session/state.
2. Refresh authoritative data.
3. Show and focus the panel.
4. Gate gameplay input through the shared window policy.

On close, release callbacks/transient drag state and restore input only if no other modal owns it.
Escape closes the topmost eligible window before opening pause. Do not implement independent Escape
logic that competes with `PauseMenuWindow`.

Reload Domain is off: reset static `Instance`/cache/event state on subsystem registration and clear
it on destroy.

## Layering

Sort order is owned by the concrete PanelSettings/assets and registration code. Use semantic tiers:

- world/HUD;
- standard windows;
- modal editors/builders;
- tooltip/drag/notification overlays;
- pause and blocking confirmation.

When adding a panel, inspect existing assets rather than copying a numeric table from documentation.

## Input and coordinates

Views may read UI navigation/escape/pointer input but must route gameplay mutations to systems.
Pointer-over-UI state controls gameplay cursor visibility and aim suppression.

uGUI and UI Toolkit use different scaling/origins. Convert through panel/runtime APIs; do not assume
raw screen pixels equal panel coordinates. Validate drag/drop at non-reference resolutions.

## Runtime gotchas

- `resolvedStyle` is zero while an element is `display: none`; show/measure on a later layout pass.
- Reusing one `PanelSettings` across windows can couple scale and sort behavior; clone/configure when
  isolation is required.
- Register callbacks once and unregister symmetric callbacks on rebuild/destroy.
- UI caches should invalidate from state/version changes, not poll and rebuild every frame.

## Review checklist

- Uses shared tokens and scaling baseline.
- Has bounded modal/scroll sizing.
- Participates in shared input/Escape gating.
- Contains no gameplay rules.
- Handles reload-domain-off lifecycle.
- Works at multiple resolutions and panel scales.

## Atomic inventory

The backpack and equipment share a page. Weapon Builder is a centered window of its own with the same
surfaces, fonts and item icons; the inventory stays closed while it is open.
Inventory and Quests are the permanent tabs. Equipment stays on the left and the backpack in the middle during looting or stash access.
Stash and loot share a separate framed window on the right. Both windows scale together and accept
direct transfers between storage and compatible equipment slots. A container interaction opens the
selected source first, then nearby nonempty crates and corpses in a shared scrolling list.
One search budget advances in list order. Trading stays separate. Removing the active
corpse continues with remaining nearby loot. Leaving loot range clears the target.
The Crafting and Stash building dialogues open their own views in this document.
Only visible slots in the active page participate in drag targeting. Sorting changes visual
order only. Keep the original slot reference for transfers and quick bindings.

LootSearch tracks the first inspection of each inventory in memory. The Loot page
reveals occupied slots in order and pauses when hidden. Shops and loose floor
items are immediately visible. Concealed slots bind no item, reject swaps and
keep Take all disabled. Drag previews reuse the source slot's resolved artwork.

The item registry has priority. For missing art, see the fallback mapping in
[AtomicArt](../../Assets/Scripts/View/UI/AtomicVitals.cs) and the replaceable PNG modules
in [UI/Atomic](../../Assets/Resources/UI/Atomic). Keep alpha and original aspect ratios
on import (Non Power of 2 set to None). The atom opens session-local layout settings.

Edit the Amplify graphs in [Shaders/Atomic](../../Assets/Shaders/Atomic) and their shared
SDF code in AtomicSurface.cginc. Run **Raid → UI → Bake Atomic surfaces** after changing
the graphs or item artwork. This builds the sliced textures and item shadow masks in
UI/Atomic/Surfaces. UI Toolkit handles hover and press transitions. InventoryBackdrop
filters the main camera once for the entire window while the inventory is open.
