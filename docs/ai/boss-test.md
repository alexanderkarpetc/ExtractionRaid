# Boss test fights

`Raid > Boss Test`: pick a map and a boss, press Play. Editor only.

- Maps are the scenes in `Assets/Scenes/Concepts`. They stay pure environment: no bootstrap, camera
  or NavMesh setup of their own. A new scene in the folder appears in the list.
- Bosses are the `BotTypeConfigAsset`s in `Assets/Resources/Configs/Bots`, `Boss*` first.
- `Assets/Scenes/BossTest.unity` holds the only bootstrap, camera and EventSystem. The tool creates
  it on the first Play from the same objects as the arena; delete the scene to rebuild it.

On Play the tool loads the map next to `BossTest`, turns off the map's cameras, bakes the NavMesh in
memory, adds spawn points and only then enables the camera and bootstrap. A `BotSpawnPoint` or `PlayerSpawnPoint`
on the map wins, then empty objects named `BossSpawn` and `PlayerSpawn` (Scene Builder recipes add
these). Otherwise the boss gets a central spot and the player the farthest reachable one.

The NavMesh agent climbs only 5 cm: keep every walkable collider of a map at the same height, a low
step already cuts the path.

The fight uses `LaunchMode.TestFight`: throwaway player, test-range loadout, no raid timer, no save.
Next on the death screen and Restart Fight start over on the same map; broken props stay broken.

## Bosses

Each boss wears its own elite set and has one readable weakness. Assets are created by the tool when
missing (`BossContent`, on opening the window or pressing Play); tune them there. Delete an asset to get
the starting values back.

| Boss | Fight | Weakness | Try it on |
|---|---|---|---|
| `BossPanther` | Alone, pushes with a shotgun | Range | any |
| `BossAlleyCat` | Pistol, a pack of runners, calls more at two health thresholds | Weak armor; kill him before the next call | GasStation, FactoryArena |
| `BossLynx` | Alone, laser runs ahead of your walk, a quick series of heavy shots, new spot | Roll, stop or turn at every lock; rush during the reload | ConstructionSite, GasStation |
| `BossTiger` | Rifle, three guards, orders: cover, flank, push | Split the guards; enrages when they die | Shelter17, FactoryArena |
| `BossJaguar` | Alone, dashes up to you, laser shotgun | Get away after the dash; push while it loads cell by cell | TrialBunker, MilitaryGarage |
| `BossHellcat` | Slow machine gun, grenades at hiders, two medics | Kill medics, circle it, shoot while overheated | UndergroundLab |

The maps are suggestions: bosses need no placed content. Jaguar needs room to dash, Lynx needs
long sight lines, Hellcat needs cover to break them.

- `Magazine Size` on a bot type sets the capacity in the bot's hands (Panther: 8 shells). The gun it drops
  keeps its normal capacity.
- Loot is `Loot/<type>Loot`. Panther: gun and armor as always, plain, advanced and ultra rounds, meds,
  three picks from the `BossGoods` bucket and one from `BossTrophies` (`LootConstants`, weights in
  `ItemBalance`). Created the same way, also on Play.
- Elite armor marks bosses, see [combat.md](combat.md#armor-model).
- Mods change stats and drop with the gun. Only optics and muzzle devices have models.
