# Weapons

This file owns weapon composition, runtime firing, ammo, collision, aiming and crosshair contracts.

## Composition and attachments

A persistent weapon configuration stores stable payload, delivery, exotic and attachment IDs.
Inventory owns that configuration; the definition registry and stateless assembly systems resolve it
into cached runtime stats. `WeaponSyncSystem` rebuilds equipped state when the source item changes.

- Payload defines what is launched; delivery defines how it fires; an exotic adds an optional
  behavior hook. Rarity belongs to the cores.
- A payload prefab is the held base and a delivery prefab is its barrel. `_modelOverrides` on the payload
  swaps both models for one delivery; it is visual only.
- `Raid → Weapons → Build Weapon Models` puts the meshes from `Prefabs/Modules/Models` into the module
  prefabs. Their Blender generator is `Weapons/ModularWeapons` in ArtSource.
- A visible mod has `_modelPrefab` on its definition. `WeaponView.SetAttachments` puts it on the
  `<Slot>Mount` transform: `OpticMount` in the payload prefab, `MuzzleMount` in the delivery prefab. The
  mount's scale fits the mod to that gun. A `MuzzleTip` in the mod moves the muzzle point forward. Grip,
  Buttstock and Magazine mods have no models yet.
- `Raid → Weapons → Build Weapon Attachments` builds the mod prefabs, mounts and links. Existing mounts are kept.
- `WeaponPreviewElement` is the 3D weapon picture in the Weapon Builder and the attachment editor.
- [WeaponIconCache](../../Assets/Scripts/View/UI/WeaponIconCache.cs) belongs to App. Inventory, shops,
  buyback, repair and hotbar share a picture by payload, delivery and sorted visible attachment slots/IDs.
  Install/remove must replace the attachment array so bound slots detect changes. Stats, ammo and
  attachments without a model do not invalidate the picture.
- First display queues one capture using WeaponPreviewElement. Keep the pair art in
  `UI/WeaponIcons/Icon_Weapon_<PayloadId>_<DeliveryId>` and its Atomic shadow as a loading/error
  fallback. The registry Weapon sprite covers missing pairs. The interactive builder remains live 3D.
- Generated PNGs under `Application.persistentDataPath/WeaponIcons/<version>` are disposable local
  data. Bump WeaponIconCache.Version when replacing models, mounts, materials or render settings
  under unchanged IDs. In-memory textures live until App shutdown.
- Attachment slots and compatibility are data-driven. Installation is authoritative in
  `AttachmentInstallSystem`; UI may preview but cannot decide compatibility or stat application.
  The attachment editor also takes mods from the stash in the hideout, after the backpack. Removed mods
  always return to the backpack.
- The Weapon Builder offers every mod that fits the chosen cores; mods the player lacks can be tried on the
  model but block Build. Parts come from the backpack first, then, in the hideout, from the stash. The weapon goes
  to the backpack, or to the stash when the backpack is full.
- `WeaponRaritySystem` maps the Weapon Builder level to the best rarity it can make (Lv. 1 Common to Lv. 5
  Legendary) and holds the extra materials each rarity costs, one set per delivery plus one item per payload
  (a new core needs its own row there). One rarity applies to both cores.
- Mutations preserve the item instance and bump versions used by equipped sync and UI refresh.
- Add new definitions through the registry and explicit stateless behavior. Do not add string
  dispatch, view-owned weapon rules or a parallel stat-composition path.

## Runtime state machine

`WeaponEntityState` caches composed stats and mutable phase/ammo/recoil data. Phase transitions are
driven by `WeaponStateMachineSystem`; shooting requests do not skip equip, reload, charge, burst or
cooldown timing.

- Single/Scatter/LeverAction fire once per press.
- Auto may fire while held subject to cadence.
- The player's fire interval runs from shot to shot and carries at most one frame of overshoot, so
  cadence matches `FireInterval` at any frame rate; a frame never fires more than one shot.
- Charge payloads capture charge on release; burst delivery owns its remaining-shot state until done.
- Empty magazines dry-fire and require reload; switching weapons preserves the source item state.
- The live magazine, count and kind of round, is written back to the equipped item every tick, without bumping its config
  version. Attachments that shrink the magazine return the extra rounds to the backpack.
- Shotguns and lever rifles load round by round (`AmmoSystem.LoadsByRound`), for the player and bots.
  `ReloadTime` is still the time from empty to full. The trigger or a weapon swap stops the reload and keeps
  the loaded rounds.
- Manual and automatic reloads publish the effective duration, including progression modifiers.
  The audio presenter uses that duration and stops playback when the reload ends or is interrupted.

## Ammo and composition

Payload and delivery together select the caliber; `AmmoCatalog` owns that mapping and every round.
A caliber is named by the ID of its standard round and comes in three tiers: higher ones pierce more.
Advanced hurts flesh slightly less; ultra is better at everything and limited by price and rarity. A new payload or delivery needs its calibers added there, otherwise it
falls back to the payload's own ammo ID.

At fire time, composed weapon stats and the loaded round produce projectile damage, penetration,
armor damage and bleed chance. A delivery may also scale payload damage and projectile speed. Magazine
capacity is a hard invariant on all spawn/sync/reload paths. Ammo availability tests ensure every
offered round is usable and restockable.

- A magazine holds one kind of round. Switching makes the next tier the player carries active and
  empties the magazine into the backpack; the player reloads separately. Without room for the old
  rounds the switch is refused.
- A reload loads the active kind. Only an empty magazine with no such rounds left falls back to the
  lowest tier carried.
- Bots fight on weapon base stats, plus random mods if their type has `Random Mods` on (they drop
  with the gun), and drop the standard rounds of their caliber.
- `Raid → Weapons → Set Up Lever Rifle and Ammo` adds missing assets, icons, balance rows and stock.

## Projectile collision

- Ignore the projectile owner in start-overlap and sweep paths.
- Probe initial overlap before sphere-casting so point-blank shots cannot tunnel from inside a body.
- Every player shot, burst follow-ups included, spawns on the player's side of a wall the muzzle clips through.
- Every player shot, burst follow-ups included, resolves its direction and target through `ResolveAim`.
- Characters have no head collider: a hit is a headshot when the projectile's `TargetedEntityId` is
  the victim. Players set it from the reticle, bots from their headshot roll.
- Resolve the earliest valid hit and emit one authoritative hit result.
- Systems calculate damage; projectile views/adapters report geometry and render the outcome.

## Plasma impacts

Plasma shares energy calibers with lasers and uses the delivery's normal trigger and cadence.
Snapshot the delivery pattern and origin on the projectile. Changing the equipped weapon while
a bolt is in flight must not change its impact.

Character hits go through direct armor resolution before detonation. Plasma does not ricochet.
World collisions also detonate, while lifetime expiry simply removes the bolt. Area damage uses
horizontal falloff, a cover check and grenade-style HP damage, including risk to the shooter.
Auto charges belong to a shooter and victim pair. Only surface hits leave Scatter pools.
The presenter reads the same transient raid areas that drive gameplay.

## Physical prop impacts

Range targets use the surface collision path. Only player projectiles hitting marked targets
add damage to the shared DPS display. Each pellet counts separately. Only target hits advance
the series. Misses leave the reading and its expiry unchanged. Round only for display.
Keep the target marker on the collider and animate only its visual child. The scoreboard
displays session state and is never persisted to a player profile.

Payload tier stats author `ImpactImpulse` independently of damage, in N*s per projectile
(each scatter pellet carries this amount). Zero disables pushing; existing assets default to zero.
Player, burst and bot shots snapshot the composed value into projectile state at spawn.
`ProjectileSystem.ResolveCollision` resolves the impulse along travel direction and emits it
with the surface-hit event before despawning; duplicate collision signals cannot apply it twice.
The projectile view retains the hit prop binding until that event is presented, keeping Unity
references out of state. Destroyed/disabled targets safely ignore the delayed response.

To opt in a scenery object, add `ImpactReactiveProp` on its non-kinematic `Rigidbody` object,
with a non-trigger collider on that object or its children (convex if using a MeshCollider).
Author this through Unity Editor. Mass, damping and constraints control displacement/rotation;
the impulse applies at the hit point. Do not mark moving props static or bake them as fixed
navigation/lighting geometry. This response is for scenery, not character knockback or
domain-owned loot/interaction objects whose positions are snapshotted at raid startup.

## Aiming

Player intent is `RawAimPoint`; `WeaponAimPoint` is the smoothed, recoil-affected point used by
shooting and scope reveal. `AimDirection` is derived from weapon origin to that point.
This keeps projectile convergence and visuals on the same model.

Inside `MinAimDistance` the weapon aim is pushed out onto that radius (anti-flip). `AimVisualPoint`
undoes only that push and is what the crosshair and scope circle are drawn at, so the reticle can
reach the player instead of orbiting him. Direction is unchanged, so it never lies about the shot.

ADS blends authored weapon handling/vision values. Low ergonomics may lag and overshoot through the
aim spring; views must not add a second smoothing layer.

## Barrel pullback

Weapon presentation may retract against nearby geometry/characters to avoid clipping. This is a
view-only pose adjustment and must not change projectile origin, range or damage rules.

## Crosshair and pointer

`CrosshairPresenter` renders resolved weapon phases, charge, recoil and hit events. Ballistic and
laser weapons may use different visuals, but the presenter never recalculates accuracy, hit type,
damage or range. Presentation animation state must reset across play/scene lifecycles.

`PointerOverUiTracker` is the shared authority for pointer-over-UI and OS cursor visibility. When UI
owns the pointer, gameplay aim/fire is gated and the cursor uses the same screen position. Windows
must not implement local cursor rules.

## Piercing shots

A projectile with `PierceRemaining > 0` survives a character hit: `DamageSystem` spends one pierce
and remembers the body so repeat hits from inside it are ignored. `ProjectileView` reads the budget
once at spawn and keeps casting through bodies; walls and props always stop the shot. Today only the
laser pistol's full-charge (overdrive) shot pierces; its tap/overdrive damage replaces the generic
charge → damage curve for that weapon.

## Configuration and extension

Gameplay values enter through `RaidContext` configs and are not duplicated here. When extending the
weapon model, register definitions, author assets in Unity Editor, and cover composition, behavior,
ammo availability and persistence. Update this contract only when system boundaries change.
