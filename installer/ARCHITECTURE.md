# Sincroniza installer architecture

This document describes how the installer code is organized, what each part is responsible for and how a run proceeds.

## Overview

The installer prepares a Hollow Knight installation for Sincroniza. It accepts any copy whose files can be changed, such as the Steam and GOG versions, and only refuses folders protected by Windows (Microsoft Store and Xbox). It installs the Modding API, the HKMP 3.0.0 fork prepared for Sincroniza, and the four Sincroniza mod libraries, then enables HKMP's Full Synchronisation option. Management is available only when the expected HKMP and mod files are installed.

The code is split into three projects:

| Project | Type | Responsibility |
|---|---|---|
| `src/Sincroniza.Installer.Core` | Library (.NET Framework 4.7.2) | All logic: reading the disk, deciding the state, planning actions and running the installation. It does not depend on any user interface. |
| `src/Sincroniza.Installer.App` | WPF application | The screens. It presents the diagnosis, collects the user's decisions and drives the Core. |
| `tests/Sincroniza.Installer.Core.Tests` | xUnit tests | Checks the Core against fake installations created in temporary folders. |

This split ensures that every business rule can be tested without opening windows, and that the interface makes no decisions about files.

## Principles

1. **Read before writing.** The diagnosis only reads files. No file is created or changed before the user presses the install button. The installation log stays in memory until then.
2. **Everything is declared.** Every change corresponds to a planned action, shown to the user before it runs and written to the log while it runs.
3. **Pure rules apart from disk access.** Inspectors read facts from disk; the state resolver and the action planner are pure functions over those facts.
4. **One responsibility per class.** Each installation action is its own step. No class accumulates rules from different domains.
5. **Interfaces only where substitution is real.** There are two platform interfaces, `IProcessProbe` and `IDownloader`, because tests need to replace the process check and the download. Every other dependency is a concrete class.
6. **Security values pinned in code.** The Modding API URL and hashes live in `ApiRelease.Official`. A download with a different hash is discarded before it reaches the game folder.

## Core

### Domain

Data types without input or output behavior.

| File | Contents |
|---|---|
| `InstallState.cs` | States E0 to E11. The number defines the order in which they are checked. |
| `ComponentStatus.cs` | The state of the Modding API (`ApiStatus`), HKMP (`HkmpStatus`) and Sincroniza (`ModStatus`). |
| `InstallationFacts.cs` | The facts read from disk. |
| `PlannedAction.cs`, `ActionKind.cs` | An action declared to the user and its kind. |
| `Diagnosis.cs` | The diagnosis result: facts, state, text, blocking steps and actions. |
| `ApiRelease.cs` | The expected Modding API release: game version, API version, URL, archive hash and the hash of each file. |

### Localization

User-facing texts are never written in code. Rules produce a `Message`, which holds a key and arguments. The text is only built when displayed, in the active language, so switching languages refreshes the screen without running the diagnosis again.

| File | Responsibility |
|---|---|
| `Message.cs` | A key and its arguments. Arguments that are messages themselves are translated into the same language. |
| `Language.cs` | The supported languages, each with its own native name, and English as the fallback. |
| `Localizer.cs` | The session's active language and text lookup. A key missing in a language falls back to the English text. |
| `LanguagePreference.cs` | Reads and writes the language choice in `Sincroniza.settings.json`, in the executable's folder or, without permission, in `%APPDATA%\Sincroniza`. It only writes when the user makes a choice. |
| `Strings/en.json`, `Strings/pt-BR.json` | The texts of each language, embedded in the library. They are JSON files rather than `.resx` because `.resx` produces satellite assemblies in one subfolder per language. |

To add a language, add a file to `Strings/`, register it as an embedded resource and declare the language in `Language.Supported`. The `Every_language_has_exactly_the_same_keys` test ensures no key is missing.

### Reading

| File | Responsibility |
|---|---|
| `AssemblyConstants.cs` | Reads constants from assemblies through their metadata, with Mono.Cecil, without loading or running them. |
| `Hashing.cs` | Computes SHA-256. |

### Platform

| File | Responsibility |
|---|---|
| `IProcessProbe.cs` | Checks whether a process is running. |
| `IDownloader.cs` | Downloads a file over HTTPS. |
| `WriteAccess.cs` | Checks write permission without changing the file and rejects symbolic links. |
| `KnownFolders.cs` | Locates the Windows `LocalLow` folder. |

### Steam

| File | Responsibility |
|---|---|
| `GamePaths.cs` | The paths of a game installation, including the executable and data folder names used by each store (`hollow_knight.exe` and `hollow_knight_Data` on Steam, `Hollow Knight.exe` and `Hollow Knight_Data` on GOG), and the check for folders protected by Windows. |
| `VdfReader.cs` | Extracts the libraries and the beta branch from Steam's VDF files. It is a pure function. |
| `SteamLocator.cs` | Finds a Steam installation through the Windows registry and reads the selected branch. Other installations are chosen by the user. |

### Packages

| File | Responsibility |
|---|---|
| `HkmpPackage.cs` | Gives access to the HKMP 3.0.0 files in the `payload/` folder next to the executable. Rejects files whose SHA-256 does not match the one pinned in code and checks whether HKMP is installed. |
| `ModPackage.cs` | Verifies the four mod libraries against hashes embedded during the installer build, reads the version from metadata and checks whether the complete mod is installed. |
| `ApiDownload.cs` | Downloads the Modding API and checks the archive hash. |
| `ApiArchive.cs` | Extracts only the files declared in the release, checking the hash of each one. Rejects unexpected entries, including paths that try to escape the destination folder. |

### Settings

| File | Responsibility |
|---|---|
| `HkmpOptions.cs` | The three HKMP options the installer manages: `FullSynchronisation`, `DisplayPing` and `ServerSettings.IsPvpEnabled`. |
| `JsonBooleanEditor.cs` | Changes boolean keys in the JSON text without rewriting the rest, and checks that no other key changed. |
| `HkmpSettingsFile.cs` | Reads and writes `HkmpMod.GlobalSettings.json`, keeping a copy before writing. It never logs the value of `AuthKey`. |

### Inspection

| File | Responsibility |
|---|---|
| `ApiInspector.cs` | Determines the state of the installed Modding API. |
| `HkmpInspector.cs` | Determines the state of the installed HKMP. |
| `ModInspector.cs` | Requires all four expected mod libraries before management is available, and offers repair for missing or different files. |
| `FactsCollector.cs` | Gathers all facts. Stops reading at the first fact that blocks the installation. |
| `StateResolver.cs` | Turns the facts into a state, user-facing text and blocking steps. It is a pure function. |
| `ActionPlanner.cs` | Turns the facts into the list of actions. It only plans what is outdated, unless the user asks for a reinstall. It is a pure function. |
| `Diagnostician.cs` | Chains collection, resolution and planning. |

### Installation

| File | Responsibility |
|---|---|
| `IInstallStep.cs` | The contract of a step: the action kind it handles and how it runs. |
| `Steps/*.cs` | One step per action kind: download the API, back up the game's original files, back up the previous API, install the API, back up the previous HKMP, install HKMP and enable Full Synchronisation. |
| `InstallContext.cs` | Data shared between the steps of a run. |
| `Transaction.cs` | Keeps the previous state of every changed file and restores all of them on failure. |
| `FileOps.cs` | File and folder copies used by the steps. |
| `Installer.cs` | Runs the steps in plan order, reports progress and commits or rolls back the transaction. |

### Composition

`InstallerServices.cs` is the only place where objects are built and wired together. The application uses `CreateDefault()`, with the official release, the real download and the real process check. Tests use `Create(...)` with a fake release, a local download and simulated processes. This way the tests exercise exactly the same wiring the application uses.

## App

The application follows the MVVM pattern: ViewModels hold screen state and Views only render it.

| Folder | Contents |
|---|---|
| `Mvvm/` | `ObservableObject` (change notification) and `RelayCommand` (button commands). |
| `Localization/` | The `Tr` markup extension, which lets XAML reference a text by key (`{loc:Tr ui.folder.title}`) and follow language changes. |
| `ViewModels/` | `MainViewModel` picks the screen and keeps the language. `WelcomeViewModel` drives the first launch. `InstallViewModel` drives the installation. `ManageViewModel` drives the management screen. `PrimaryButton` defines the text, appearance and intent of the main button in each state. `StatusTone` defines the status color. `ActionRowViewModel` represents a row of the action list. |
| `Views/` | `MainWindow` (header and screen switching), `WelcomeView`, `InstallView`, `ManageView`, `LogWindow`, `LanguagePicker` (language selector reused on the welcome screen and in the header) and `Templates.xaml` (action row and converters). |
| `Converters/` | Value converters used by the Views. |
| `Services/` | Windows integrations: folder picking, restarting as administrator and the dark title bar. |
| `Theme.xaml` | Colors, fonts and control styles. |

`App.xaml.cs` builds the services and opens the window. The installer neither embeds libraries or binaries in the executable nor loads them from memory. Antivirus heuristics classify that pattern as a *dropper*, so the Core, Mono.Cecil and the HKMP payload ship as ordinary files.

## How a run proceeds

1. The application looks for the game in Steam (other installations are chosen by the user), or uses the folder passed through the `--pasta` argument after a restart as administrator, and starts the diagnosis in the background.
2. Without a saved language preference, the application opens the welcome screen, which shows only the project name and the language selector. Choosing a language saves the preference and shows the next button in that language. With a saved preference, this screen is skipped.
3. The diagnosis defines the next screen. State E8 means the dependencies are up to date; the management screen additionally requires the expected Sincroniza libraries. Otherwise the application opens the installation screen with an installation or repair plan.
4. On the installation screen, the user sees the status and the list of what will be done. Changing the folder runs the diagnosis again.
5. The main button carries out the intent defined by `PrimaryButton`: install, check again, restart as administrator, reinstall or move on.
6. During the installation, `Installer` writes the log to `Sincroniza.log`, runs each step and marks the matching row as done. A failure restores every changed file.
7. At the end, the list title switches to what was done, and the next button leads to the management screen.
8. On the management screen, the user turns HKMP options on or off and saves, or reinstalls Sincroniza.

## System access scope

| Operation | Location |
|---|---|
| Read | Windows registry (Steam path), `libraryfolders.vdf`, `appmanifest_367520.acf`, the game folder and `HkmpMod.GlobalSettings.json`. |
| Write | The game folder, `HkmpMod.GlobalSettings.json` and `Sincroniza.settings.json` (executable folder or `%APPDATA%\Sincroniza`). |
| Network | Only the official Modding API release URL. |
| Temporary | A folder in `%TEMP%`, removed at the end of the installation. |

## Tests

Tests create fake installations in temporary folders. The fake assemblies are generated with Mono.Cecil and contain only the constants the installer reads, so no file from the game or from the real Modding API is used.

| File | What it checks |
|---|---|
| `Inspection/DiagnosisStateTests.cs` | Each state from E0 to E11, from an installation built for it. |
| `Inspection/ActionPlanTests.cs` | The actions planned for each situation, reinstallation and that only the HKMP backup is optional. |
| `Installation/InstallerTests.cs` | A full installation from the base game, preservation of the original and user files, the log, rejection of a tampered download and restoration after a failure. |
| `Packages/ApiArchiveTests.cs` | Extraction limited to the declared files and rejection of different hashes, unexpected entries and incomplete files. |
| `Settings/HkmpSettingsTests.cs` | That only managed keys change, including nested PvP settings; preservation of formatting and unknown settings; backup, rollback, file creation, default values and the absence of `AuthKey` from the log. |
| `Steam/VdfReaderTests.cs` | Reading the libraries and the beta branch. |
| `Localization/LocalizationTests.cs` | The same keys and placeholders in every language, translation into the active language, the English fallback and mapping of the Windows language. |
| `Localization/LanguagePreferenceTests.cs` | No writes before a choice, reading a saved choice, the `%APPDATA%` fallback and rejection of invalid content. |
| `Support/` | Builders for fake installations and replacements for processes and the download. |

To run the tests:

```bash
dotnet test -c Release
```
