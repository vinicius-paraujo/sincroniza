# Sincroniza: mod

Sincroniza is a Hollow Knight mod that balances the game for cooperative play. It is loaded by the Modding API and depends on HKMP, whose addon interface it uses as its network channel. This folder contains its source code.

## Projects

| Project | Responsibility |
|---|---|
| `src/Sincroniza.Core` | Pure game rules. It references neither Unity, the game nor HKMP, so every rule can be tested without the game. |
| `src/Sincroniza.Protocol` | Packet identifiers, packets and the addon identity shared by client and server. |
| `src/Sincroniza.Server` | The server side, registered as an HKMP server addon and the only authority over shared decisions. It runs inside the game when a player hosts and inside the standalone HKMP server. |
| `src/Sincroniza.Client` | The Modding API mod (`SincronizaMod`), which registers both sides with HKMP, and the client side, which observes the game, sends requests and applies the server's decisions. It also holds the user-facing texts. |
| `tests/Sincroniza.Core.Tests` | Automated tests for the Core and for the shipped text files. |
| `tests/Sincroniza.GameFiles.Tests` | Checks that every scene, state machine, state, event and boss object named in the fight files exists in the game. It reads an index of the installed game's state machines, built locally and never committed, and is skipped when `SincronizaGameIndex` is not set. |
| `debug/` | A development mod that runs test scenarios inside the game. It is never shipped; see [debug/README.md](debug/README.md). |

Each project's entry point only composes objects. Features live in their own classes and receive their dependencies through constructors.

## Building

Requirements: .NET SDK 6 or later and a Hollow Knight installation with the Modding API and HKMP 3.0.0.

1. Copy `LocalBuildProperties.example.props` to `LocalBuildProperties.props` and set `HollowKnightManaged` to your game's `hollow_knight_Data\Managed` folder. HKMP is referenced from `Mods\HKMP` inside it.
2. Build and test:

```bash
dotnet build -c Release
```

```bash
dotnet test -c Release
```

Optionally, `SincronizaGameDirs` lists the `Managed` folders of local game copies and `SincronizaServerDirs` lists standalone HKMP server folders. Every build then copies the mod to `Mods\Sincroniza` in each game copy and the server side to each server folder.

## Versions

The mod follows semantic versioning, and the version is defined once in `Sincroniza.Core/Versioning/ModVersion.cs`. HKMP only accepts a client whose addon version matches the server's exactly, so the addons report only the major and minor numbers to HKMP. Players on the same minor version can therefore play together with different patch versions. The full version is exchanged right after connecting and appears in the log.

## Boss fights

Each boss fight is described by one JSON file in `src/Sincroniza.Client/Bosses/Data/`: the scenes, the state machine events that start the fight, the signal that ends it, the boss objects whose damage is divided and what happens to the players' positions afterwards. Adding a boss means adding a file; the tests reject incomplete files.

The `targets` entries name each boss FSM, its target variables and the states that prepare an attack. At those states the scene host selects the nearest living player in the room, excluding spectators. With nobody eligible, the boss keeps its previous target, or the local knight if it has none. The target stays with that attack; the game's own actions still determine its direction, trajectory and limits. Each boss has a private target reference, leaving the global `Hero` and other FSMs untouched. State-entry interception preserves action indexes used by HKMP and reapplies the binding when HKMP creates a new FSM from a template.

Player positions and room presence come from HKMP. Sincroniza reports combat status only when it changes and relays it through the server, including a snapshot for a newly connected client. An unreported player is ineligible until its status arrives. Spectating is an explicit Sincroniza state, independent of visibility.

## Skins and HUDs

The pause menu's Skins screen has two tabs, Knight and HUD, and follows the game's menu navigation. Both list the catalog of `skins.markineo.com.br`, read when the game starts and when the menu opens. The images are downloaded when someone wears or browses a skin, checked against the catalog's SHA-256 and kept in the `SkinCache` folder next to the mod. When the site does not answer, the saved catalog is used and only downloaded skins can be chosen.

A skin replaces the Knight texture and, when it has one, the Sprint texture, preserving native animation and collision geometry. A HUD replaces the HUD atlas, the soul orb or both. The formats are described in [the art notes](src/Sincroniza.Client/Visuals/Art/README.md). Only the default Knight's portrait is embedded in the client library.

Choices are kept in global settings between sessions. The server relays each player's skin and HUD numbers and supplies existing choices to late joiners; no images travel over the network. A player's HUD is drawn only in their own game, except for its mask, which the others see in the waiting indicator and the spectator screen.

Each body owns its skin materials. The tk2d material-selection hook supplies the chosen atlas before a frame's material is assigned, so native flash blocks can be replaced or cleared without removing the look. Other sprite collections retain their native materials. Remote bodies are bound on room entry and on receipt of a newer choice. Server states use HKMP collections so multiple players' choices survive the same pending network update.

## Save backups

The first time a save slot is loaded in a session, before the game or the mod writes to it, the slot's files are copied to `Sincroniza Backups/slot<n>/<date and time>` in the game's save folder. The five newest backups of each slot are kept. To restore one, close the game and copy its files back to the save folder.

## Logs

Diagnostics go to the Modding API log (`ModLog.txt`) and to `Sincroniza.log`, next to the mod's assemblies. Game copies on the same machine share `ModLog.txt`, so the file of its own keeps each copy's record. It is recreated every session and never contains player data.

## Texts and languages

User-facing texts are never written in code. They live in `src/Sincroniza.Client/Strings/`, one JSON file per language, and fall back to English when a text or a language is missing. The tests fail if a language lacks a key, changes a placeholder or leaves a text empty. A new language is only added when its translation is written or reviewed by a fluent speaker.

## License

The code is licensed under the GNU General Public License v3.0; see [LICENSE.md](../LICENSE.md). The Sincroniza name, logo and artwork are not covered by that license.
