# Contributing to Sincroniza

Thanks for wanting to help. This file is the short version; the [Contribute](https://sincroniza.markineo.com.br/contributing/pull-requests/) section of the documentation goes through each step in detail.

Sincroniza is in beta, and the code changes often between versions. Before starting something big, open an [issue](https://github.com/vinicius-paraujo/sincroniza/issues) or talk to us on [Discord](https://discord.gg/HVKdkHvQ9t), so nobody spends days on a solution that would have to be redone.

## Where everything lives

Sincroniza has two repositories:

- **this one**, with the mod (`mod`), the installer (`installer`) and the skin package (`skins`). Most changes belong here;
- **[HKMP Sincronizado](https://github.com/vinicius-paraujo/hkmp-sincronizado)**, the HKMP fork, with whatever had to change inside HKMP itself: the connection, the *scene host* and how enemies are handed over. Its [README](https://github.com/vinicius-paraujo/hkmp-sincronizado#why-a-fork-and-not-a-contribution-to-hkmp) explains why it exists.

If an enemy freezes, disappears or comes back to life after the scene host changes, the cause is almost always in the fork. If the problem is a group rule, such as the wait, the difficulty or the Geo, it's here.

Inside `mod/src`, the code is split by what each part does:

| Folder | What's in it | When to touch it |
|---|---|---|
| `Sincroniza.Core` | The group's rules, with no dependency on the game or HKMP | When changing a rule, such as how Geo is split or the difficulty factor |
| `Sincroniza.Server` | The server side, the only authority over shared decisions | When changing what the server decides or passes on |
| `Sincroniza.Client` | The game side: watches the game, asks the server and applies the answer | When changing how the mod acts in the game or what shows on screen |
| `Sincroniza.Protocol` | The packets between client and server | When adding a message |
| `Sincroniza.Client/Bosses/Data` | One JSON file per fight | When adding or fixing a fight |
| `Sincroniza.Client/Strings` | The texts players read, one file per language | When changing any text |

`mod/debug` holds the development mod, which runs automated scenarios inside the game. It's never shipped. See [mod/README.md](mod/README.md) and [mod/debug/README.md](mod/debug/README.md) for more.

## Opening an issue

Search the open issues first. If the problem is already there, add your case in the comments.

A good bug report says what you did, what happened, what should have happened, how many players there were and who was hosting, whether it happens again and which Sincroniza version you use. A short video or a screenshot helps a lot with visual problems.

Attach the logs of **every** player involved, the host's included, because the server's log lives in the host's game:

| Log | Where it is |
|---|---|
| `Sincroniza.log` | `hollow_knight_Data\Managed\Mods\Sincroniza` in the game folder (`Hollow Knight_Data` on GOG) |
| `ModLog.txt` | `%USERPROFILE%\AppData\LocalLow\Team Cherry\Hollow Knight` |
| Installation log | The installer's **Logs** button |

`Sincroniza.log` is recreated every time the game opens, so copy it before opening the game again. Logs can contain HKMP usernames and folder paths; replace them if you'd rather.

A feature request starts with the situation where you missed it, not with how to build it. Requests that change a group rule usually go through a discussion first.

Issues opened from unauthorised copies of the game are closed without investigation.

## Setting up

You need Windows, Hollow Knight 1.5.78.11833 from Steam or GOG, Sincroniza installed through its installer (which brings the Modding API and the HKMP build Sincroniza needs), the .NET SDK 6 or newer and Git. The HKMP from the original repository won't do: the mod uses parts that only exist in the fork.

1. In `mod`, copy `LocalBuildProperties.example.props` to `LocalBuildProperties.props` and point `HollowKnightManaged` at the game's `hollow_knight_Data\Managed` folder. That file is yours alone and isn't versioned.
2. Build and run the tests, with the game closed:

   ```
   dotnet build -c Release
   dotnet test -c Release
   ```

The optional properties `SincronizaGameDirs`, `SincronizaDebugGameDirs`, `SincronizaGameIndex` and `SincronizaServerDirs` copy each build to your test copies, enable the game file tests and feed standalone servers. They're described in [Development environment](https://sincroniza.markineo.com.br/contributing/environment/), along with how to run two game copies side by side. The installer has its own solution in `installer`, built with the same commands.

## Testing a change

Cover a change in the cheapest layer that can show it:

1. **`Sincroniza.Core.Tests`** for rules and shipped data files. A rule written in Core is tested in milliseconds; the same rule in the client would need two game copies.
2. **`Sincroniza.GameFiles.Tests`** checks that every scene, state machine, state and event a fight file names exists in the game. It reads an index built from your own install and is skipped without one.
3. **A scenario in the game,** through the development mod, for what only the game can show, such as syncing between two players or how a screen looks.

## How the code is written

- The code follows .NET's C# conventions, and `.editorconfig` applies the format.
- Each project's entry point only puts objects together. Features live in small classes with one job, which receive what they need through their constructors.
- Comments are in English and explain why the code does what it does, not the history of the change.
- Texts players read never live in the code. They go in the `Strings` files, in English and Brazilian Portuguese, and English is the fallback. The tests fail when a language misses a key or changes a placeholder.
- Nothing from Hollow Knight goes into the repository: no code, images or text from the game, and no session logs. The mod uses the game installed on each computer.

When in doubt, follow the code next door.

## Sending a change

1. Fork the repository on GitHub, clone your copy and create a branch from `main`.
2. Make the change and run the tests.
3. Open the pull request against `main`.

- **Commits.** In English, one sentence saying what the commit does. One change per commit.
- **Description.** Say what changes for the player and how you tested it. For changes you can see in the game, a screenshot or a short video helps the review a lot.
- **Changes in both repositories.** When a fix needs a part in the fork and a part here, open a pull request in each, say in each description which depends on which, and make sure the mod still builds against the current fork, or say that it needs the new one. The fork's pull request is reviewed first.

You don't need to touch the installer's HKMP build or its hashes; that happens when a version is released.

## License

By contributing, you agree that your code is licensed under the [GNU General Public License v3.0](LICENSE.md), like the rest of the code. The Sincroniza name, logo and artwork aren't covered by that license.
