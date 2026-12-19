# Team arena (network mode)

Blue vs Red up to 100 points on `FactoryArena`: 10 for a player of the other team, 1 for a bot.
Two to eight players over Netcode for GameObjects, through Steam or by IP address.

## Run it

1. `Raid > Arena > Build Playable Scene` once. It copies `Scenes/Concepts/FactoryArena_Environment`
   to `Assets/Scenes/FactoryArena.unity`, bakes the NavMesh, adds `ArenaSpawnPoint`s, the camera,
   `AppBootstrap` (launch mode `Arena`) and the EventSystem. Re-running rebuilds the copy.
2. `Window > Multiplayer > Multiplayer Play Mode`, enable Player 2, press Play.
3. Host by IP in one window, join `127.0.0.1` in the other, pick sides.

### Through Steam

Needs two computers with two Steam accounts that are friends; one account cannot connect to itself,
so two editor windows only work by IP. Both players open the arena (main menu > Team Arena) with
Steam running. The host presses Host through Steam and invites from the list on the side-selection
screen; the friend accepts in Steam. Friends can also use Join Game in the Steam friend list.

The app id is 480 (Spacewar, Steam's test app) in `SteamLobby.AppId`. Until the game has its own id,
an invite only reaches a game that is already open on the arena screen: otherwise Steam starts
Spacewar. With an own id, also handle the `+connect_lobby` launch argument.

## Who decides what

| Thing | Owner |
|---|---|
| Player movement, shooting, inventory, HP | the player's own peer |
| Bots, crates, score, match phase | the host (peer 0) |
| Hit detection | the shooter's peer |
| Damage | the victim's peer |
| Loot | whoever touched it last |

Every peer runs a full `RaidSession`. Characters of other peers are entries in `RaidState.Bots`
with `BotEntityState.Remote` set (`IsRemote`); AI systems skip them and the bot views draw them.
EIds come from per-peer ranges, so `ArenaIds.PeerOf(id)` gives the owner. Ids below the first range
are scene destructibles, which each peer breaks locally.

## Code map

- `State/ArenaState.cs`: match, roster, remote motion. `RaidState.Arena` is null in other modes.
- `Systems/Arena*System.cs`: score, loadout, bot and crate spawning, motion interpolation.
- `Session/Arena/ArenaSession.cs`: messages and the hooks called from `RaidSession.Tick`
  (`BeginTick`, `FilterHits`, `ApplyInboundHits`, `OnCharacterDied`, `EndTick`) and from
  `App.LateTick` (`FlushEvents`).
- `Session/Arena/ArenaCodec.cs`: wire format. Change a write and its read together.
- `Adapters/IArenaLink.cs`: transport boundary, implemented by `NgoArenaLink`.
- `Adapters/Steam/`: `SteamLobby` (Steam startup, friends-only lobby, invites) and `SteamTransport`
  (Netcode over Steam relays).
- `View/UI/Arena/ArenaWindow.cs`, `View/ArenaWorldMarkers.cs`: UI, team rings, crate beacons.
- Tuning: `Constants/ArenaConstants.cs`. It also caps bot sight and gunshot hearing: the camera
  viewport gate is off in the arena, so raid values let bots shoot from off-screen.

Combat events travel as `RaidEvent`s with `IsReplicated` set. Views treat them as local ones; a new
event type that other peers must see goes into `ArenaSession.IsShared`.

## Known limits

- Clients are trusted: there is no cheat protection.
- No grenades: they are not replicated, so loadouts and bots do not get them.
- Two players taking the same item in the same instant can both get it.
- The host leaving ends the match for everyone.
- Arena never writes the save file. Both test windows share it.
