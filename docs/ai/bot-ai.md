# Bot AI Contract

## Pipeline

Each tick runs:

```text
Perception → Behavior Tree → intents → Movement / Combat
```

Perception updates observations and memory. The behavior tree selects intent. Movement and combat
execute that intent through adapters and domain events. Nodes do not move transforms, spawn Unity
objects or call App.

`BotDormancySystem` runs first. Idle bots far from the player (and from an open scope) sleep: the
systems above skip them and `BotPresenter` deactivates their view, colliders included, so bullets
pass through. A target, damage or an action in progress keeps a bot awake at any distance. Keep the
sleep distance above gunshot hearing range. Dormancy is off in the arena.

## Decision model

The tree is a priority selector. Survival actions pre-empt offensive actions; combat requires alert
state; search/chase bridge lost contact; patrol is the fallback. Behavior flags configure which
branches a bot type can use without creating separate AI implementations.

Long actions return `Running` and keep their timing/state on the blackboard. Cooldowns and timestamps
are per bot, never static.

## Perception and memory

- Vision uses range, field of view and static-environment occlusion (`Default`, `NonXRay`, `Ground`, `NavigationObstacle`, `PropsStatic`). The same mask gates cover/FOV/sound/grenade occlusion.
- Hearing records an approximate last-known position without granting exact tracking.
- Aiming down sights immediately puts walking in the quiet hearing tier regardless of armor or
  aim blend. Slow movement can also qualify. The reductions do not stack or suppress gunshots.
- Damage alerts may acquire the attacker/impact direction without bypassing reaction delay.
- Target memory decays after loss of contact; expiry or arrival at the last-known position triggers
  a bounded search before forgetting. Search owns its full window and cannot be cut short by memory.
- Alert/reaction gates aiming, facing and firing so acquisition is readable to the player.
- After search, patrol resumes from the nearest route point. A single spawn fallback is rebased to
  the search area instead of pulling the bot back across the map.

## Combat behavior

- Bots fire in bursts, consume magazine ammo and reload; `ShootNode` decides trigger intent while
  `BotCombatSystem` performs the shot.
- Accuracy combines authored config with per-spawn personality and current conditions.
- Headshots are a per-projectile roll. Each bot rolls its chance at spawn from the range on its
  `BotTypeConfigAsset`; stronger types get a higher range. The helmet then protects the player.
- Cover selection must have a valid NavMesh path and meaningful protection from the remembered
  threat. Peek/fire/duck behavior remains interruptible by damage and reload.
- Heal and grenade actions expose cast/commit windows and cannot secretly execute while another
  incompatible action is active.
- Ranged bots must enter an inset camera viewport before combat tactics may fire. A wider exit
  boundary prevents edge flicker, while combat execution independently rejects off-screen fire
  intents produced by any behavior branch. All of them ask `BotAbilityMoves.IsInView`; snipers may use the
  screen up to its very edge. Test-only `FireForward` turrets are exempt.

## Bosses and escorts

- Abilities are behavior flags with tuning in `BotAbilityConfig`; runtime memory is
  `BotEntityState.Ability` (null on regular bots). A new boss is a new asset that combines them.
- Ability nodes sit above heal, dodge and the camera-entry branch: once started, an ability runs from its
  warning to its recovery. It starts only against a visible target with the boss on screen.
- Every heavy attack has a warning that stops tracking before it lands, and a recovery the player can use.
- `BotSquadSystem` runs between perception and the trees. It shares the target (a called-out position is
  not sight), gives orders, enrages the leader when the escort is dead and frees the escort when the
  leader is. Squad members do not damage each other.
- The escort is listed on the leader's asset and spawns with it, so a map needs one spawn point.
  Escort types have the `Escort` flag and never wear elite armor.
- Nodes write `Telegraph` and `Cue`; `BotAbilityView` only draws them. Ground warnings show even when the
  boss is hidden by the fog.
- The raid loot simulator counts spawn points and does not know about escorts.

## Movement

The brain writes desired destinations/velocity; `BotMovementSystem` resolves NavMesh movement and
facing. Repath is throttled, stuck paths fail cleanly, and movement never changes authoritative
combat results directly.

## Tuning and tests

Bot type data and behavioral values live in `BotConstants` and context configs. The Raid State/BT
debuggers are the runtime inspection tools. Unit tests should lock branch priority, perception
boundaries, action state machines and intent execution; feel tuning still requires an editor playtest.
