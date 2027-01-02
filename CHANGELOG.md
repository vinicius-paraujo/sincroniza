# Changelog

Every notable change to Sincroniza and to the HKMP build made for it, newest first.

## Unreleased

### Added

- The host chooses how bosses are balanced. **Global** waits for every connected player and counts all of them.
  **Room only** waits for and counts only who is in the room, so a group can split up and fight in several rooms at
  once. The number is fixed when the fight starts.
- Damage between players (PvP) is chosen when hosting, without restarting the game. It left HKMP's mod menu.

### Changed

- The multiplayer menu has a new layout, and its options and buttons are animated.
- The spectator screen has a new look, with a mask for each living player from that player's HUD.
- The spectator screen and the skins menu use the game's own menu arrows.

### Fixed

- The chosen HUD is kept when the game is reopened.
- The spectator screen follows a change of the game's language.
- Hosting without HKMP's settings file keeps Full Synchronisation on. Before, every player who joined was asked for a
  save and enemies were not shared.
- A skin published while the game was open is found when another player wears it. Before, that player kept the game's
  knight until the game was reopened.
- A HUD, the player's own or another player's, is requested again when its download fails. While the skins site is
  unreachable, files are requested at most every 30 seconds instead of without pause.
- When a server refuses a player over its addons, the message names every addon that differs, and so does the server's
  log.
- When a server fails while a player is entering, the player is refused with a message about the failure. Before, the
  player could be left without an answer.

## 1.2.0b (2026-12-20)

### Full enemy sync

**All entities are shared between all players.** Regular enemies, bosses and anything spawned mid-fight have the
same position and health for everyone, and every player's hits count.

- Enemies go after the closest living player, final bosses and fights outside the list included.
- If the player running the room leaves, someone else takes over and the fight goes on.
- Spawned enemies, like Aspid Mother's young, Ooma's cores, Flukeman halves and Flukemarm's flies, are synced too.
- Fights outside the list still start without the wait and keep the boss's solo health.

### Added

- HUD skins, in a new HUD tab of the skin menu. Your HUD is only yours. 60 to start with, some with a variant.
- HUD submissions on the site: Hud.png, OrbFull.png or both.
- SincronizaServer.zip, a standalone server published with each release, with Full Synchronisation on.

### Changed

- Each mask in the pre-fight waiting indicator now uses that player's HUD.
- Skin lists are sorted alphabetically.
- Confirm, Author's source and Back moved below the skin list.
- The skin list scrolls with the mouse wheel.
- Skins without a sprint animation use the original one, which unlocks 23 more skins.

### Fixed

- Enemies that spawn objects when the room loads, like Mawlek Turrets, now do it for every player.

## 1.1.1b (2026-12-10)

### Changed

- The installer checks for updates automatically.
- The installer uses the same fonts as the documentation: Cinzel for titles and Cormorant Garamond for the rest.
- The installer doesn't mention the old Skin Pack anymore. It still deletes the pack if it finds one.
- The waiting indicator before a fight shows the game's own masks, larger, and one fills up when a player arrives.

### Fixed

- Vengeflies, husks, Mosquitos and other enemies don't stand still anymore.
- The Geo counter shows up with the first Geo of a new save. Before, it stayed hidden until you went to another
  room.

## 1.1.0b (2026-12-06)

### Changed

- Skins now come from skins.markineo.com.br, and the game downloads them when it needs them. The Skin Pack and its
  installer option are gone, and updating deletes the old pack. The Silly Knight and the Patriot Knight don't come
  with the mod anymore.
- When another player wears a skin you don't have, the game asks you to pause and offers to download it. If you
  turned on the option in the skin menu, it just downloads it.
- Changing your skin during a boss fight asks you to confirm first.
- You can only join a server on the same minor version as yours, like 1.1.x.
- The multiplayer menu looks like the game's own menus now, and the whole screen behind it darkens.
- In the skin menu, the option to download other players' skins automatically sits right below the title, so you can
  reach it with a controller. You can also drag the list's scroll bar with the mouse.

### Fixed

- Enemies notice every player in the room. Before, only the player who controlled the room could wake an enemy by
  walking into its range.
- If you reconnect through a new connection, you see the other players in the room and know who's hosting it. If the
  description of a room gets lost on the way, your game asks the server for it again.
- Nothing gets lost around a reconnection. Messages that arrive before your game is ready wait until it is, and data
  your game can't read is skipped without breaking the rest of the message.
- When one player breaks a wall or a floor, or changes any other room object, it changes right away for everyone
  already in the room. Before, it kept its old look and stayed solid until you left and came back. Same goes for
  levers, gates, chests, vines, dream plants and their orbs, and items on the ground, about 1,270 objects in all.
  Arenas and boss fights are handled by the fight sync instead.
- Each item in the shared world counts once, no matter how many players pick it up. Before, a mask shard picked up
  with three players in the room counted three times, and rescuing two grubs could unlock every one of the
  Grubfather's rewards. The server now decides masks, soul vessels, grubs, the Grubfather's rewards, relics, keys,
  Rancid Eggs, Pale Ore and charm notches, so two players gaining or spending them at the same time never lose or
  double anything.
- If two players spend a key, an egg or Pale Ore at the same time, it's spent once. Only one door opens with the
  last key, and only one payment goes through with the last egg or ore. Same goes for relics sold to the Relic
  Seeker.
- Items a shop sells only once, like Sly's key, can be bought by one player only, and only that player pays.
- Geo from geo rocks and chests shows up for everyone in the room, in the same spot, and anyone can pick it up.
  Before, only the player who broke the rock saw it. Same goes for where the Geo dropped by enemies comes to rest,
  which used to differ a little from one screen to another.
- A geo rock or a chest pays exactly what it holds, even when two players strike it at once. Before, a rock hit by
  both players could pay half again as much, and a rock could break a hit early.
- Opening a chest with Geo inside drops its Geo again. Before, it could open without dropping anything.
- If another player takes an item while you walk up to it or kneel to pick it up, you get your control back. Before,
  you could stay stuck kneeling.
- A vine platform in Greenpath cut by another player lands on the ground for everyone. Before, it could fall through
  the floor and out of the room for the players who didn't cut it.
- Enemies that wake only when they see you, like the Squits in Greenpath, now see every player in the room. Before,
  they only woke for the player who controlled the room.

## 1.0.0b (2026-12-02)

The first beta of Sincroniza, a multiplayer mod for Hollow Knight built on HKMP.

### Added

- Wait for everyone: boss fights and enemy arenas only start once every player taking part has arrived, after a
  three-second countdown. Damage to the boss scales with the size of the group.
- Keep watching: if you die in a fight, you watch the rest of it through another player.
- Shared progress: the group shares abilities, charms, spells, keys, upgrades, masks, soul vessels, the map, defeated
  bosses, opened shortcuts, the Hunter's Journal, Geo and Essence.
- Benches for everyone: each player gets a seat of their own, and resting resets the world's rooms for everyone.
- Reconnection: if you lose the connection, your game pauses for up to two minutes while it reconnects.
- Skins: a skin selector in the pause menu, which the other players see too. Three skins come with the mod, plus an
  optional Skin Pack with skins made by artists from the Hollow Knight community.
- An installer that sets up the Modding API, the HKMP build made for Sincroniza and the mod.
