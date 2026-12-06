# Sincroniza: installer

This project builds a Windows executable that prepares a Hollow Knight installation for Sincroniza. Any copy whose files can be changed is accepted, such as the Steam and GOG versions; compatibility is decided by the game version. The code organization is described in [ARCHITECTURE.md](ARCHITECTURE.md).

It installs the Sincroniza mod, the HKMP 3.0.0 fork prepared for Sincroniza and the official Modding API when needed. HKMP builds are identified by their hashes: the current fork is accepted, known previous builds are upgraded normally and an unrecognized build requires confirmation before replacement. A copy with only HKMP installed still needs the Sincroniza mod.

The management screen includes an option to allow damage between players (PvP). It defaults to off when no value has been saved. Installation preserves a saved PvP choice, including on reinstallation. Saving writes `ServerSettings.IsPvpEnabled` in `HkmpMod.GlobalSettings.json`, keeps the other settings and creates a backup. Close the game before saving.

## Building and testing

Requirements: .NET SDK 6 or later. The executable targets .NET Framework 4.7.2, which ships with Windows 10 and 11.

Building also builds the mod, using the local game references configured as described in [the mod README](../mod/README.md). This does not deploy it to local game or server folders. Only the four `Sincroniza.*.dll` files enter the installer payload; game assemblies and the development mod are excluded. Their hashes are embedded in the installer during the build.

```bash
dotnet build -c Release
```

```bash
dotnet test -c Release
```

The executable is written to `src/Sincroniza.Installer.App/bin/Release/net472/Sincroniza.exe`. It needs the `Sincroniza.Installer.Core.dll` and `Mono.Cecil.dll` libraries and the `payload/` folder next to it.

To assemble a local distribution package, run:

```powershell
./pack.ps1
```

The script builds the installer and writes `dist/Sincroniza/` and `dist/Sincroniza.zip`, adding the readme and the third-party licenses from `packaging/`, and prints the SHA-256 of every file. It verifies the complete payload before replacing the previous local package. The `dist/` folder is for local testing and is never committed. Rebuild it after changing either the installer or the payload; an old executable still expects its old hashes.

## Texts and languages

User-facing texts live in `src/Sincroniza.Installer.Core/Localization/Strings/`, one file per language. A new language is only added when its translation is written or reviewed by a fluent speaker.

## Updating pinned versions

- **HKMP:** the payload is built from the project's HKMP fork, which is commit `f7c35d96f84c3d7b671fc4283795a07b4df97227` of the `Extremelyd1/HKMP` repository plus a fix for scene host transfers when an entity's host object was destroyed and a save description that shares the inventory, the map and the world-changing NPC progress between players, a server reset of the room objects that return when a player rests, resends of lost reliable data that are kept once per packet, scene host decisions numbered so that clients apply them in order, and update packets received while joining that are held until their handlers exist, so a change made by another player in that moment is not lost, a full server stop before hosting again, a multiplayer save selection that cannot open twice and ends when the player leaves to the main menu, and a handover that initializes each original object only once, so setup that a boss ran at the start of the fight is not undone, and shared item counters that the server owns, so each item of the shared world is collected once. To update it, build the new commit from an export without the `.git` folder (for example, `git archive`), copy `HKMP.dll` and `BouncyCastle.Cryptography.dll` to `src/Sincroniza.Installer.Core/Payload/` and update the pinned SHA-256 hashes in `HkmpPackage.cs`.
- **Modding API:** update the URL, size and hashes in `src/Sincroniza.Installer.Core/Domain/ApiRelease.cs`.
- **Sincroniza:** the installer build compiles the mod and pins the four DLLs automatically. Run `pack.ps1` to assemble the matching executable and payload.

## Known limitations

- The executable is not signed yet, so Windows SmartScreen may show a warning.
- The user interface flow has only been checked manually up to the opening of the window. The logic is covered by automated tests.
