<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="assets/readme/wordmark-dark.png">
    <img src="assets/readme/wordmark-light.png" alt="Sincroniza" width="440">
  </picture>
</p>

<p align="center"><i>“Whoever has a friend, even a single one, no matter where they find themselves, will never suffer from loneliness.”</i><br><sub>Amyr Klink</sub></p>

<p align="center">
  <a href="https://github.com/vinicius-paraujo/sincroniza/releases">Download</a> ·
  <a href="https://sincroniza.markineo.com.br">Documentation</a> ·
  <a href="#installation">Installation</a>
</p>

---

## What is Sincroniza

Sincroniza lets you play Hollow Knight in multiplayer. Unlike plain HKMP, every event is synchronized, and the game rewards you for playing together. Fights, items and the world's entities are shared, adapted and balanced for a group.

## Documentation

If you're interested in the mod, see the **[documentation](https://sincroniza.markineo.com.br)**. It covers installation, how to play and how to get past CGNAT so other players can reach you over UDP, the protocol the game's multiplayer uses. Developers may find it useful too, but it's written for players.

## One World for Everyone

Every enemy is shared. Bosses, regular enemies and anything that spawns mid-fight have the same position and health for everyone, and every player's hits count. One player's game runs the room; if that player leaves, someone else takes over and the fight goes on.

## Wait for Everyone

Boss fights and enemy arenas don't start until everyone taking part is there. If you arrive first, your knight waits at the entrance and can't take damage. When the last player walks in, a three-second countdown starts, and everyone gets control back at the same moment.

The fight is balanced for the size of the group. Every hit the boss takes is divided by a factor that grows more slowly than the group: about 1.7 with two players and 2.4 with four, so each player still lands fewer hits than alone. Before each attack, the boss picks the closest living player in the room. If someone disconnects, the fight keeps the balance it started with.

<p align="center"><img src="assets/readme/waiting.gif" alt="A player waiting at a boss arena until the second player arrives, followed by the countdown" width="640"></p>

## Keep Watching

If you die during a fight, you come back to the arena as a spectator and watch through the eyes of a player who's still fighting. The screen shows a mask for each living player, and left and right switch between them. When the fight ends, you return to your bench.

<p align="center"><img src="assets/readme/spectator.gif" alt="A dead player watching the rest of the boss fight through another player" width="640"></p>

## Share the Journey

Abilities, charms, spells, keys, upgrades, masks and soul vessels belong to the whole group. So do the map, the bosses you've beaten, the shortcuts you've opened and the Hunter's Journal. Geo and essence go into one shared purse: shops take from it, and when you die, your shade holds only your share until you get it back.

Geo dropped by enemies goes into the same purse. The server checks the value of each coin, so a coin is counted once, no matter who picks it up.

Each player gets a seat of their own on a bench: your knight walks to a free spot and sits beside the others. When anyone rests, the world's rooms reset for everyone, as they do after a rest in the game.

Your knight is still yours. Health, soul, lifeblood, equipped charms and the bench you respawn at are your own, so everyone can build their own way.

<p align="center"><img src="assets/readme/bench.gif" alt="Two knights sitting side by side on the same bench, one getting up and sitting down again" width="640"></p>

## Stay Connected

If a player loses the connection to the server, their game pauses and shows a reconnection screen while it tries to reconnect on its own, for up to two minutes. Nothing done during the pause is saved. When the server answers, the game resumes; if it doesn't, the player goes back to the menu and the progress stays saved on the server. The host never pauses.

Players can also connect from inside a save. The game re-enters the current room through the nearest entrance, or through the bench if the knight is sitting.

<p align="center"><img src="assets/readme/reconnection.gif" alt="The reconnection screen counting the attempts, then announcing that the connection was restored" width="640"></p>

## Skins

The pause menu has a skin selector, and the other players see the skin you pick. The skins are made by artists from the Hollow Knight community and kept on skins.markineo.com.br; the game downloads each one the first time it is needed. Each skin shows its author and a link to the original source. If you made one of them and want it removed, tell us on the [Sincroniza Discord](https://discord.gg/HVKdkHvQ9t).

The menu also has a HUD tab, with community HUDs for your health and soul. Your HUD is only yours; the others only see its mask, in the wait before a fight and when they spectate you.

When another player wears a skin you don't have, the game asks you to pause and offers to download it. The skin menu has an option to download them automatically.

If you use another skin mod, turn off Sincroniza's skins under **Settings** in the installer.

<p align="center"><img src="assets/readme/skins.gif" alt="The skin menu opened from the pause menu, going through community skins and applying one, then choosing a HUD in the HUD tab" width="640"></p>

## Installation

Sincroniza runs on Windows, with the Steam or GOG version of Hollow Knight. Everyone in the group needs it.

<p align="center"><img src="assets/readme/installer.gif" alt="The installer from the first screen, through installing, to the management screen" width="640"></p>

1. Download the latest `Sincroniza.zip` from [Releases](https://github.com/vinicius-paraujo/sincroniza/releases) and extract it anywhere.
2. Run `Sincroniza.exe`. It finds the game in your Steam library; for other copies, like GOG, you pick the game folder.
3. Click **Install**. The installer adds the Modding API, the HKMP build prepared for Sincroniza and Sincroniza itself, and turns on HKMP's Full Synchronisation, which Sincroniza needs.
4. Click **Start the game**. Steam copies open through Steam. You'll see a **Start Multiplayer** button on the main menu.

To play, one player picks **Host** and chooses a save, and everyone else picks **Connect** and types the host's address. Whoever connects gets the host's save, so the whole group plays the same game. The [documentation](https://sincroniza.markineo.com.br) covers opening the network port and playing over the internet.

Run the installer again to start the game, change HKMP's options under **Settings** or repair the installation. It checks for a new version when it opens and updates itself when you click **Update**. Damage between players is off by default and can be turned on there.

Players need the same minor version to play together: 1.2.0 plays with 1.2.1, but not with 1.1.0. If versions don't match, the game tells you before connecting; updating to the latest release fixes it.

Each release also includes `SincronizaServer.zip`, a [standalone server](https://sincroniza.markineo.com.br/play/standalone-server/) that keeps the room open without anyone hosting from the game.

## Safety

- **Open source.** The mod and the installer are both in this repository. Each release lists the SHA-256 hash of every file, so you can check that your download is the published one.
- **Official sources.** The installer downloads the Modding API from its official source and checks the file before using it. The HKMP version it installs is fixed and checked by its hash. Updates come only from this repository's releases and are checked against the published hashes.
- **Limited changes.** The installer only writes to the game folder and to the settings files of HKMP and Sincroniza, and backs them up before changing them. It never reads or shows your HKMP authentication key.
- **Save backups.** The first time a save loads in each session, Sincroniza copies it to a backup folder before anything writes to it. It keeps the five newest copies of each slot.
- **No data collection.** The mod talks to the HKMP server you're playing on and to skins.markineo.com.br, where it reads the skin list and downloads skins. It doesn't collect or send anything else.

The installer isn't digitally signed yet, so Windows SmartScreen may warn you before it opens. Choose **More info** and then **Run anyway**, or compare the file's hash with the one in the release first.

## Credits and License

Sincroniza is built on [HKMP](https://github.com/Extremelyd1/HKMP), by Extremelyd1, and on the [Hollow Knight Modding API](https://github.com/hk-modding/api). The source code is under the [GPL-3.0 license](LICENSE.md). The mascot was drawn by [geonono](https://www.instagram.com/geonono.art/). The Sincroniza name, mascot and logo aren't covered by it; see the [artwork notice](assets/readme/NOTICE.md).

---

<p align="center"><sub>Sincroniza is a fan project and has no relation to Team Cherry. Hollow Knight is a trademark of Team Cherry.</sub></p>
