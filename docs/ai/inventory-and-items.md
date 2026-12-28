# Inventory, Items and Meta Systems

## Ownership

- `ItemDefinition` is immutable catalog data; `ItemState` is a concrete owned instance/stack.
- Player inventory owns equipped slots, backpack and quick-slot bindings.
- Stash is persistent meta inventory; loot containers and ground items are raid state.
- Weapon Builder configuration and armor durability travel with the item instance.

Catalog entries, recipes, container types and balancing values live in code/assets and are not
mirrored here.

## Inventory invariants

- Slot compatibility is validated by systems, never by UI alone.
- Stack operations respect definition identity and maximum stack size.
- Cross-inventory transfers are atomic: destination acceptance is established before source removal.
- Swap/move/drop operations preserve instance data, including weapon configuration and durability.
- Quick-slot bindings refer to inventory positions/IDs and are invalidated when their item disappears.
- Every mutation increments the inventory version used by UI and weapon synchronization.

## Equipment and durability

Equipping projects item data into raid runtime state. Before replacement, raid durability is written
back to the owned item; the newly equipped item then rebuilds runtime armor/weapon state. KIA and
extraction apply persistence policy after this synchronization.

Bastion lists each armor model once alongside the configured non-armor stock. Only the vendor inventory expands.
Bastion offers Repair separately from Trade in the NPC dialogue. The repair window uses the same
range and close checks as trading. Its item list has no buying, selling or drag actions.
Players can choose one service per damaged helmet or vest across equipment, backpack and stash.
Hover previews the result. Selecting a service changes the order only. On confirmation,
[ArmorRepairSystem](../../Assets/Scripts/Systems/ArmorRepairSystem.cs) revalidates every item
and price before one debit. Duplicate, stale or unaffordable orders change nothing.
Repaired items stay in place and permanently lose maximum durability.
Protection uses the remaining maximum. Weight and vendor value use factory durability.
Vendors quote armor from the balance table even when they do not stock it.
Equipped protection updates through the usual inventory sync on the next tick.

Medicine uses one system-owned lifecycle whether started from a bound quick slot or the inventory
`Use` action. UI only submits the backpack slot; systems validate health/status, delay, interruption
and consumption. Resource medkits preserve their remaining charge on the item instance.

### Armor repair

- Repair works only at Bastion in the hideout, never in a raid, the arena or a test fight.
- Quick repair is offered only below the full-protection threshold and brings the piece back to it
  or slightly above. Overhaul restores it to full or nearly full.
- The permanent maximum loss grows with the durability restored and is never zero, so repairing
  scratches can wear a piece out faster than one larger repair.
- The maximum cannot drop below a share of factory durability. The repair that reaches this floor is
  marked `Last`; after it the piece can still be worn or sold, but not repaired.
- Price follows the restored durability and the balance-table price of the piece.
- The exact target and loss vary slightly per piece. They are derived from its model and current
  condition, so reopening the window, moving the item or reloading cannot reroll an offer.
- Tuning lives in `RepairConfig` and reaches the system through `RaidContext`.

## Loot

Loot generation is data-driven by `ItemBalance`/container configuration. Systems create item state;
views only display and route transfer requests. Corpse loot is produced from the victim's actual
equipment/inventory. Ammo drops resolve from the weapon caliber, preventing unusable ammo.

Containers, corpses and ground items must be in range and not behind a wall. `LootSystem` resolves
the wall check every tick into state; the loot window, the floor list and the outline read it.
Starting an interaction also requires the loot not to be behind the player's back, except underfoot.
Turning away does not close an open window. Shops skip both checks. An item dropped against a wall
lands at the player's feet.

Ctrl-click transfers half a stack (rounded down) to a free slot on the opposite side,
or splits locally when only the backpack is open. Ctrl-drag selects the destination.
Items taken into the backpack from the floor, loot, stash or a shop fill matching stacks
first; the rest uses the target or first free slot, and whatever does not fit stays put.
Double-click transfers the whole stack. At an open shop, double-clicking the same backpack
item sells it at the context-menu price. Equipment and shop stock ignore double-clicks.
Ctrl-click never triggers a sale.
The backpack and stash filters dim unmatched slots independently. Sorting is explicit:
merge compatible stacks up to their limits, compact by category and follow quick-slot bindings.
The stash opens immediately without a loot search. Dropping a matching stack onto
another fills it to MaxStackSize and leaves overflow in the source slot.
The stash is usable at building level zero. Each stored stack takes one slot.
The stash list can contain null slots. Keep indices stable on withdrawal and
material consumption. Quick deposits top up compatible stacks in slot order before
using the first gap. If no slot is free, leave the remainder in the backpack. Save occupied slots
with their indices and load legacy entries in their original order.
Capacity follows the saved building level. Existing over-capacity saves retain all
items and allow withdrawals, with deposits blocked until space is available.

## Crafting, shop and building

Crafting previews and commits the same backpack payment in slot order. Check capacity
after the planned payment, including slots freed by ingredients. The whole output must
fit before spending anything. Clear consumed quick bindings before reusing slots, then
fill compatible stacks before putting the remainder in empty slots. Recipe cards show
shortages. An attempt reports the failure or the actual batch added to the backpack.

Buyback belongs to the player profile and is scoped to the vendor ID. Keep the sold
item and the amount paid separately from normal vendor stock. Reopening trade or
reloading the hideout retains sales. Starting a raid expires them for every vendor.
Return an entire lot or leave the balance, inventory and sale intact.

Weapon stock requires a valid preset. Each copy is assembled independently and priced from its
configuration because several presets can share one item ID. Unpriced presets are skipped.

These systems share the same ownership rule: validate the entire cost first, consume through system
helpers, then grant the result. UI previews costs but never performs authoritative accounting.
Progression/building material consumption prefers stash before backpack so prepared raid gear is not
silently consumed when persistent storage covers the cost.

## Quests

Quest definitions are immutable data; player quest state stores accepted/completed progress and
reward status. Gameplay systems emit progress signals; `QuestSystem` interprets them and grants
rewards. NPC/UI code only presents offers and routes accept/hand-in actions.
Claiming rechecks active status, task completion and room for the full reward before
granting anything. Repeated reward lines share the same stack capacity. Unknown items
block the claim. A successful claim emits one confirmation for the whole quest.

## UI contract

Inventory UI is UI Toolkit. It calls system operations for move, split, transfer, equip, shop and
craft actions, then refreshes from inventory versions. Inventory intentionally allows movement and
combat while open; Attack/ADS are blocked when the pointer is over UI. Blocking modals use the shared
window policy. Visual drag state is never authoritative.

## Hideout slot machine

The cabinet uses a workbench zone. A request resolves against the current player and active
zone on the next session tick. The profile receives the whole settlement before animation starts.
Closing the panel cannot refund or replay it. Stops refer to physical positions on the paper strip,
so repeated symbols must compare by identity, not by index.

## Persistence

Save data includes owned item instances, stash, weapon configurations, durability, quest/building
progress and progression allocation. Any new instance field needs explicit save/load coverage and a
migration decision; the release migration task is tracked in `tasks.md`.

`SaveManager` writes a temporary file and swaps it in, keeping the previous save as a backup that
loading falls back to. Unreadable files are set aside, never overwritten. Tests pass an explicit
path so they never touch the real profile.
