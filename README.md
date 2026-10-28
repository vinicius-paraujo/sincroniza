<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="assets/readme/wordmark-dark.png">
    <img src="assets/readme/wordmark-light.png" alt="Sincroniza" width="440">
  </picture>
</p>

<p align="center"><i>“Whoever has a friend, even a single one, no matter where they find themselves, will never suffer from loneliness.”</i><br><sub>Amyr Klink</sub></p>

<p align="center">
  <a href="https://github.com/vinicius-paraujo/sincroniza/releases/latest">Download</a> ·
  <a href="https://sincroniza.markineo.com.br">Documentation</a> ·
  <a href="#installation">Installation</a>
</p>

---

## What is Sincroniza

Sincroniza lets you and your friends play Hollow Knight as one party. You explore the same world, share what you find and fight every boss together, from Dirtmouth to the end of the game.

Hollow Knight was made for one knight. Put a few more in the room and a boss goes down in seconds, a fight can start while half the group is still on the way, and the charm one player picks up doesn't show up for anyone else. Sincroniza changes exactly that, and leaves the rest of the game the way Team Cherry made it.

## Documentation

The full guide is at **[sincroniza.markineo.com.br](https://sincroniza.markineo.com.br)**: a step-by-step installation tutorial, how to play over the internet, a description of each feature and a closer look at how they are implemented. This README is a summary.

## Wait for Everyone

A boss fight doesn't start until the whole group is in the arena. If you get there first, your knight stops at the entrance and can't take damage, and the screen shows a mask for each player, lit up for the ones who've arrived. When the last player walks in, a three-second countdown starts, and then everyone gets control back at the same moment and the fight starts.

<p align="center"><img src="assets/readme/waiting.gif" alt="The waiting indicator in the Mantis Lords arena, counting the players who arrived and then announcing that the fight begins" width="640"></p>

Don't want to wait? Press dash and you're free to go. The indicator shows your dash button, whether you're on a keyboard or a controller.

## Fight Together

Sincroniza balances each boss fight for the number of players. Bosses get tougher as the group grows: every hit they take is divided by a factor that grows more slowly than the group. With two players a boss takes about 1.7 times the hits of a solo fight, and with four, about 2.4 times, so each player still lands fewer hits than alone. The boss keeps its normal health, so it changes phase at the same points it would in a solo game.

Later versions will also scale how fast bosses move, how hard they hit and how many enemies they summon.

Before each attack, the boss picks the closest player who's alive and in the room, then attacks with its usual moves. Anyone can be the target.

If someone disconnects mid-fight, the division updates to the players who are left. The damage you've already dealt stays.

## Keep Watching

If you die during a boss fight, you go through the normal death animation, but you don't wake up at a bench. You come back to the arena as a spectator, watching through the eyes of a player who's still fighting. Left and right switch between them. When the fight ends, you go back to your bench.

<p align="center"><img src="assets/readme/spectator.gif" alt="The spectator indicator showing the name of the watched player, with arrows to switch between players" width="640"></p>

## Share the Journey

Abilities, charms, spells, keys, upgrades, masks and soul vessels belong to the whole group. So do the map, the bosses you've beaten, the shortcuts you've opened and the Hunter's Journal. Geo and essence go into one shared purse: shops take from it, and when you die, your shade holds only your share until you get it back.

Geo dropped by enemies goes into the same purse. The server checks the value of each coin, so a coin is counted once, no matter who picks it up.

Each player gets a seat of their own on a bench: your knight walks to a free spot and sits beside the others. When anyone rests, the world's rooms reset for everyone, as they do after a rest in the game.

<p align="center"><img src="assets/readme/bench.gif" alt="Two knights sitting side by side on the same bench, one getting up and sitting down again" width="640"></p>

Your knight is still yours. Health, soul, lifeblood, equipped charms and the bench you respawn at are your own, so everyone can build their own way.

## Stay Connected

If a player loses the connection to the server, their game pauses and shows a reconnection screen while it tries to reconnect on its own, for up to two minutes. Nothing done during the pause is saved. When the server answers, the game resumes; if it doesn't, the player goes back to the menu and the progress stays saved on the server. The host never pauses.

<p align="center"><img src="assets/readme/reconnection.gif" alt="The reconnection screen counting the attempts, then announcing that the connection was restored" width="640"></p>

Players can also connect from inside a save. The game re-enters the current room through the nearest entrance, or through the bench if the knight is sitting.

## Skins

The pause menu has a skin selector, and the other players see the skin you pick. Sincroniza ships with three: the default Knight, the Silly Knight and the Patriot Knight. Support for HKSkins is planned for a later version.

<p align="center"><img src="assets/readme/skins.gif" alt="The skin selector going through Patriot Knight, the default Knight and Silly Knight, then the knight resting on a bench as Silly Knight" width="640"></p>

## Looks Like the Game

The indicators use Hollow Knight's own fonts and interface pieces, and the Modding API's loading bar is replaced by a Sincroniza loading screen. Texts are in English and Brazilian Portuguese and follow the language you've picked in the game.

## Installation

Sincroniza runs on Windows, with the Steam or GOG version of Hollow Knight. Everyone in the group needs it.

<p align="center"><img src="assets/readme/installer.png" alt="The installer showing the game folder found in Steam and the planned steps" width="640"></p>

1. Download the latest `Sincroniza.zip` from [Releases](https://github.com/vinicius-paraujo/sincroniza/releases/latest) and extract it anywhere.
2. Run `Sincroniza.exe`. It finds the game in your Steam library; for other copies, like GOG, you pick the game folder.
3. Click **Install**. The installer adds the Modding API, the HKMP build prepared for Sincroniza and Sincroniza itself, and turns on HKMP's Full Synchronisation, which Sincroniza needs.
4. Click **Start the game**. Steam copies open through Steam. You'll see a **Start Multiplayer** button on the main menu.

To play, one player picks **Host** and chooses a save, and everyone else picks **Connect** and types the host's address. Whoever connects gets the host's save, so the whole group plays the same game. The [documentation](https://sincroniza.markineo.com.br) covers opening the network port and playing over the internet.

Run the installer again to start the game, change HKMP's options under **Settings** or repair the installation. Damage between players is off by default and can be turned on there.

Players on the same major version can always play together. If versions don't match, the game tells you before connecting; updating to the latest release fixes it.

## Safety

- **Open source.** The mod and the installer are both in this repository. Each release lists the SHA-256 hash of every file, so you can check that your download is the published one.
- **Official sources.** The installer downloads the Modding API from its official source and checks the file before using it. The HKMP version it installs is fixed and checked by its hash.
- **Limited changes.** The installer only writes to the game folder and to HKMP's settings file, and backs that file up before changing it. It never reads or shows your HKMP authentication key.
- **Save backups.** The first time a save loads in each session, Sincroniza copies it to a backup folder before anything writes to it. It keeps the five newest copies of each slot.
- **No data collection.** The mod only talks to the HKMP server you're playing on. It doesn't collect or send anything else.

The installer isn't digitally signed yet, so Windows SmartScreen may warn you before it opens. Choose **More info** and then **Run anyway**, or compare the file's hash with the one in the release first.

## Credits and License

Sincroniza is built on [HKMP](https://github.com/Extremelyd1/HKMP), by Extremelyd1, and on the [Hollow Knight Modding API](https://github.com/hk-modding/api). The source code is under the [GPL-3.0 license](LICENSE.md). The Sincroniza name, mascot and logo aren't covered by it; see the [artwork notice](assets/readme/NOTICE.md).

---

<p align="center"><sub>Sincroniza is a fan project and has no relation to Team Cherry. Hollow Knight is a trademark of Team Cherry.</sub></p>
