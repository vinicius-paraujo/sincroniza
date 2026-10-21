# Sincroniza Debug

A development mod that runs test scenarios inside the game without anyone playing. It is never part of the installer or of a release.

## How it works

When the game starts with `--sincroniza-scenario=<file>`, the mod reads the scenario, runs its steps one per frame, writes `<file>.report.txt` next to it and closes the game. Without that argument the mod does nothing.

Every step has a time limit, so a scenario always ends. The first failure stops the run, and a step that times out reports what it was waiting for. Loading a save switches saving off, so scenarios never change the save they use.

## Projects

| Project | Responsibility |
|---|---|
| `src/Sincroniza.Debug.Core` | Scenario files, the runner, time limits and the report. It does not reference the game, so it is tested without it. |
| `src/Sincroniza.Debug` | The Modding API mod and one class per game step. |
| `tests/Sincroniza.Debug.Core.Tests` | Tests for the runner and the scenario setup. |

## Running a scenario

1. In `mod/LocalBuildProperties.props`, set `SincronizaDebugGameDirs` to the `Managed` folder of the game copy that runs scenarios. A copy that starts without a launcher, such as the GOG version, works best.
2. Build the solution; the mod is copied to `Mods\SincronizaDebug` in that copy.
3. Run:

```powershell
./run-scenario.ps1 -Scenario scenarios/smoke.json -Game "D:\Games\Hollow Knight\Hollow Knight.exe"
```

The script starts the game, waits for it to close and prints the report. Screenshots go to `scenarios/<name>.output/`. Reports and screenshots are not committed.

## Scenario files

A scenario is a JSON file with a name and a list of steps. Each step has an `action`, its `args` and an optional `timeoutSeconds` (30 by default).

| Action | Arguments | What it does |
|---|---|---|
| `waitForMenu` | | Waits until the title menu is ready. |
| `loadSave` | `slot` | Loads a save slot as the menu would and waits until the knight is in the room. Saving is switched off. |
| `goToScene` | `scene`, `gate` | Moves the knight to a room through one of its gates and waits until it can move. |
| `wait` | `seconds` | Waits a fixed time. |
| `screenshot` | `name` | Saves `<name>.png` and records the room it shows. |
| `setSpectator` | `keepLayer` (optional, `true`) | Puts the knight in the state the game uses after death: invisible, not hittable, without physics or input, on the Ignore Raycast layer unless `keepLayer` is set. |
| `moveHeroTo` | `target` | Places the knight at the centre of a named object in the room. |
| `driveCameraLocks` | | From now on, applies camera lock areas from the knight's position instead of from collisions. |
| `observeCamera` | `label` | Records the camera mode, the active lock areas, the camera and knight positions and the knight's layer. |
| `armNextLoad` | `slot`, `scene`, `gate`, `falseFields`, `intFields`, `forget` (all lists optional) | Prepares the next load of the slot, however it is started: saving is switched off, the listed boolean fields become false, `intFields` pairs such as `nailDamage=5` are set, the listed objects of the scene are forgotten, and the knight is taken to the scene through the gate. |
| `hostServer` | `slot`, `username` | Presses "Host" in HKMP's menu with the port from HKMP's settings, loads the save slot and waits until the knight is in the room with the server running. Saving and damage between players are switched off. |
| `joinServer` | `username`, `address` (optional, `127.0.0.1` by default) | Waits until a `hostServer` step on the same machine is ready, presses "Connect" in HKMP's menu and waits until the host's save has loaded the knight into the room. |

Both test copies share HKMP's settings, so each one needs its own `username`; HKMP refuses a second player with a name already in use. `barrier-gog.json` and `barrier-steam.json` use these steps to start a two-player session without touching the menus.

To check the loading screen, which ends before any scenario can run, start the game with `--sincroniza-capture-loading=<folder>`: the development mod saves a screenshot every 1.5 s for the first 24 s.

New actions are added as one class in `src/Sincroniza.Debug/Steps` and one line in `GameSteps.cs`, only when a scenario needs them.

## Boss target checks

Run `run-targeting.ps1 -GogGame "<GOG executable>" -SteamGame "<Steam executable>"` to start both scenarios with visible windows and separate Unity logs. The script clears the local coordination signals and closes both copies on completion, failure or timeout. Both scenarios disable saving. If startup pauses before the development mod loads, bring each window to the foreground until its main menu appears.

The pair checks target changes by distance, reported death and spectator status, absence from the room, and scene-host transfer. It also checks the private target bindings of Hornet and each Mantis Lord. `combatStatus` changes eligibility only; it does not exercise the complete death or spectator flow.

`targeting-mantis.json` is a short offline check for the sleeping Mantis Lord FSM, independent of HKMP's entity initialization. The paired scenario also checks the template replacement performed during network initialization.

| Action | Arguments | Purpose |
|---|---|---|
| `placeForTargeting` | `boss`, `offset` | Holds the knight at a horizontal offset from a boss for repeatable distance comparisons. |
| `combatStatus` | `status`: `Alive`, `Dead` or `Spectating` | Changes Sincroniza's explicit spectator flag and the in-memory health used to report combat status. |
| `assertBossTarget` | `object`, `fsm`, `state`, `expected`: `local`, `remote` or `none`; optional `remoteStatus` | Exercises the production state-entry hook with attack side effects suppressed, then checks the private target references and that global `Hero` is unchanged. |
| `signal`, `waitForSignal` | `name` | Coordinates the two local test copies through files in `targeting.signals/`. |
