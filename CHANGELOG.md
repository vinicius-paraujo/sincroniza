# Changelog

Every notable change to Sincroniza and to the HKMP build made for it, newest first.

## Unreleased

### Added

- The installer checks GitHub for a newer version each time it opens, pre-releases included. When there is one, a
  card offers to update, links to the release notes and lets you say "Not now". Nothing is downloaded until you
  press Update. The installer then checks every file against the SHA-256 published with the release, replaces
  itself and opens the new version. If anything fails, its files stay as they were.
- If the installer's folder can't be changed, for example when it runs from inside the zip, the card links to the
  release on GitHub instead.

### Changed

- The installer uses the fonts of the documentation site: Cinzel for titles and Cormorant Garamond for the rest of
  the text. Both are embedded and use the SIL Open Font License 1.1.
- The installer no longer mentions the old Skin Pack in the update step. It still deletes the pack if it finds one.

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
