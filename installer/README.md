# Sincroniza: installer

This project builds a Windows executable that prepares a Hollow Knight installation for Sincroniza. Any copy whose files can be changed is accepted, such as the Steam and GOG versions; compatibility is decided by the game version. The code organization is described in [ARCHITECTURE.md](ARCHITECTURE.md).

## Building and testing

Requirements: .NET SDK 6 or later. The executable targets .NET Framework 4.7.2, which ships with Windows 10 and 11.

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

The script builds the installer and writes `dist/Sincroniza/` and `dist/Sincroniza-HKMP-3.0.0.zip`, adding the readme and the third-party licenses from `packaging/`, and prints the SHA-256 of every file. The `dist/` folder is for local testing and is never committed.

## Texts and languages

User-facing texts live in `src/Sincroniza.Installer.Core/Localization/Strings/`, one file per language. A new language is only added when its translation is written or reviewed by a fluent speaker.

## Updating pinned versions

- **HKMP:** the payload is built from the project's HKMP fork, which is commit `f7c35d96f84c3d7b671fc4283795a07b4df97227` of the `Extremelyd1/HKMP` repository plus a fix for scene host transfers when an entity's host object was destroyed and a save description that shares the inventory, the map and the world-changing NPC progress between players, and a server reset of the room objects that return when a player rests. To update it, build the new commit from an export without the `.git` folder (for example, `git archive`), copy `HKMP.dll` and `BouncyCastle.Cryptography.dll` to `src/Sincroniza.Installer.Core/Payload/` and update the pinned SHA-256 hashes in `HkmpPackage.cs`.
- **Modding API:** update the URL, size and hashes in `src/Sincroniza.Installer.Core/Domain/ApiRelease.cs`.

## Known limitations

- The executable is not signed yet, so Windows SmartScreen may show a warning.
- The user interface flow has only been checked manually up to the opening of the window. The logic is covered by automated tests.
