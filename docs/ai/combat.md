# Combat Rules

Stable armor, damage and bleeding contract. Work status lives only in [`tasks.md`](./tasks.md).

## Resolution ownership

Each shot composes weapon and ammo data, then `DamageSystem` and `ArmorSystem` produce the resolved
health, armor, bleed and ricochet result. Values, formulas, caps, thresholds and catalogs live in
code/config and are intentionally not mirrored here.

## Armor model

- Two equipment zones: helmet and body armor. There are no limb hitboxes or plates.
- Helmets and body armor have classes 1-6. A class is a fixed step of armor points, so
  the damage curve stays continuous and wear lowers protection smoothly within and across classes.
- Each class has a standard piece and an elite repaint of it: same model and class, slightly more
  protection, more durability, pricier and rarer.
- On enemies the elite repaints are reserved for bosses, so a painted enemy always reads as a boss.
  Do not give them to regular bots.
- Body armor may absorb part of a hit; it does not create a separate “blocked” state.
- A helmet may ricochet a hit, producing no HP damage while still consuming durability.
- At zero durability armor becomes ineffective and its equipped visual is hidden/detached; the
  player's item then moves to the backpack, or stays equipped while there is no room. Helmets receive
  a physical fly-off effect.
- Looted armor preserves current/max durability through inventory and save flows.
- Armor weight affects movement through the resolved gameplay configuration.
- The resolved hit records the values and flags presenters need, so feedback never recomputes combat.

## Bleeding

- Bleeding has two severity levels and is rolled independently from penetration.
- Reapplying L1 upgrades it to L2; L2 does not stack further.
- Bleed ticks bypass armor and emit ordinary damage feedback.
- A bleed-out death credits the source of the current effect. Bleed ticks do not alert bots or reset
  their time since the last hit.
- One bandage removes one severity level after its cast completes.

## Raid results

The result screen reports elapsed raid time, enemy kills and actual enemy HP lost
to the player after mitigation. Overkill, props and self-damage are excluded.
Bleed damage follows the source that applied or upgraded the current effect.
Extraction snapshots the totals before teardown. Death retains the stopped raid.

## Player feedback

- Every hit communicates the result through the crosshair, damage number, VFX/SFX and armor HUD.
- `WorldHealthBar` reads authoritative current/max health. The dev-only
  `Tools & Cheats → Show numeric HP on health bars` toggle overlays `current / max` on world bars and
  is off by default.
- Blood/spark intensity follows flesh/absorption ratios.
- Ricochet has a distinct marker, sound and physical deflection.
- Armor state uses readable healthy/damaged/critical presentation rather than exposing raw formulas.

## Grenades

- Frag, shock, fire and impact (bursts on contact). Numbers and colours of each type live in `GrenadeCatalog`, the shared throw in
  `GrenadeConstants`; the aim line and the thrown body use the same gravity and launch point.
- The body is a physics object in the view. It only reports its first hit; the system owns both fuses,
  the blast and the fire puddle (`FireSystem`).
- After the first floor hit it keeps a share of its speed and skids past the aimed point on purpose.
- Sounds are in `Audio/Grenades`, made by `ArtSource/Weapons/Grenades/build_sounds.py` in ArtRepo.
- Stun and burning are timed status effects: applying one again extends it. Every system that lets a
  character act must check `StatusEffectSystem.IsStunned`. Bosses are stunned for less, and a stun
  breaks the ability they were running.
- Bots throw frag grenades only.
- Prefabs, icons, prices and shop stock come from `Raid → Weapons → Set Up Grenades`.

## Architectural constraints

- `DamageSystem` and `ArmorSystem` are stateless.
- Tunables arrive through `RaidContext` configs; systems do not read `DevCheats` directly.
- Damage events carry values needed by presenters; view code does not recompute gameplay outcomes.
- Weapon-fire events identify the shooter; player-only recoil, camera and crosshair feedback must
  filter by that ID, while spatial audio and world effects may consume every shot.
- Each tick the player's raid armor is synced from the equipped items before movement and combat, and
  wear is written back to those items right after damage resolves. Swaps, extraction and saves then
  need no extra write-back. Nothing else may change the player's armor wear between ticks.

## Impact and armor FX

FX consumes the resolved event; it must not infer penetration or damage from particle parameters.

| Result | Visual direction |
|---|---|
| Flesh hit | Directional blood with a restrained flash. |
| Armor absorption | Blend blood and sparks from the resolved result. |
| Helmet ricochet | Distinct deflection aligned to the reflected direction. |
| Armor break | One readable break event; a helmet may detach physically. |
| World surface | Material-appropriate impact without character blood. |

Keep effects readable from the top-down camera, pool-safe, and driven by supplied direction/normal.
For world surfaces, add `ImpactSurface` on the collider object or a parent; the nearest component
overrides material detection. Props with `Default` keep generic visuals but use their name for audio.
Vehicle bodies use metal unless a specific surface is authored. Without a marker, VFX retain
the legacy metal fallback. Terrain impact audio uses pavement geometry and painted layers.
Other impact sounds use physics materials,
collider names, renderer materials and parent names. Mark ambiguous or shared-atlas props explicitly.
Assign surface VFX in
`Assets/Resources/Configs/ViewCheats/ImpactVfx.asset`; missing prefabs or disabled impact config use
`BulletImpact`. Surface IDs travel through the existing collision/event path without Unity references.
World hit audio selects a material and weapon bank under `Audio/Impacts/World`. Ballistic
scatter groups the pellets emitted before each `WeaponFired` event, even across impact frames. Character
body and head hits keep their original hard-surface transient and separate damage audio.
Do not encode gameplay values or formulas in VFX graphs. Validate pooled replay, ragdoll transition,
simultaneous hits and the active post-processing profile.
