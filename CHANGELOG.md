# Changelog

All notable changes to Sincroniza and to the HKMP build prepared for it are listed here, newest first.

## 1.1.0b (unreleased)

### Changed

- Skins come from skins.markineo.com.br and are downloaded by the game when needed. The Skin Pack and its
  installer option were removed; updating deletes the old pack. The Silly Knight and the Patriot Knight are no longer
  included.
- When another player wears a skin you don't have, the game asks you to pause and offers to download it, or
  downloads it on its own if the skin menu's option is on.
- Changing skin during a boss fight asks for confirmation.
- Players can only join a server of the same minor version, such as 1.1.x.

### Fixed

- Enemies now notice every player in the room. Before, only the player who controlled the room could wake an enemy
  by walking into its alert range.
- A player who reconnects through a new connection sees the other players in the room and knows who hosts it. If the
  description of a room is lost on the way, the game asks the server for it again.
- No data is lost around a reconnection: messages that arrive before the game is ready are kept and handled once it
  is, and data that the game cannot read is skipped without breaking the rest of the message.
- A breakable wall, floor or other room object changed by one player changes at once for everyone already in the
  room. Before, it kept its old look and stayed solid until the room was entered again. This covers walls, floors,
  levers, gates, chests, vines, dream plants and their orbs, and items on the ground, about 1,270 objects in all.
  Arenas and boss fights are left to the fight synchronisation.
- Each item of the shared world counts once, however many players pick it up. Before, a mask shard picked up with
  three players in the room counted three times, and rescuing two grubs could unlock every reward of the Grubfather.
  The server now decides masks, soul vessels, grubs, the Grubfather's rewards, relics, keys, rancid eggs, pale ore and
  charm notches, so two players gaining or spending them at the same time never lose or double a change.
- A key, an egg or pale ore spent at the same time by two players is spent once: only one door opens with the last
  key, and only one payment goes through with the last egg or ore. Relics sold to the Relic Seeker work the same way.
- An item a shop sells once, such as Sly's key, can be bought by only one player, and only that player pays for it.

## 1.0.0b (2026-12-02)

The first beta of Sincroniza, a multiplayer mod for Hollow Knight built on HKMP.

### Added

- Wait for everyone: boss fights and enemy arenas start only when every player taking part has arrived, after a
  three-second countdown. Damage to the boss is scaled to the size of the group.
- Keep watching: a player who dies in a fight watches the rest of it through another player.
- Shared progress: abilities, charms, spells, keys, upgrades, masks, soul vessels, the map, defeated bosses, opened
  shortcuts, the Hunter's Journal, Geo and essence are shared by the group.
- Benches for everyone: each player sits in a seat of their own, and resting resets the world's rooms for everyone.
- Reconnection: a player who loses the connection is paused for up to two minutes while the game reconnects.
- Skins: a skin selector in the pause menu, seen by the other players, with three skins included, and an optional
  Skin Pack with skins made by artists from the Hollow Knight community.
- An installer that installs the Modding API, the HKMP build prepared for Sincroniza and the mod.
