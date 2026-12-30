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
| `recordFrames` | `name`, `seconds`, optional `fps` (30) | Saves one numbered screenshot per frame into `<name>/` while the next steps run, for a video. The game runs at a fixed capture rate meanwhile. |
| `setSpectator` | `keepLayer` (optional, `true`) | Puts the knight in the state the game uses after death: invisible, not hittable, without physics or input, on the Ignore Raycast layer unless `keepLayer` is set. |
| `moveHeroTo` | `target` | Places the knight at the centre of a named object in the room. |
| `driveCameraLocks` | | From now on, applies camera lock areas from the knight's position instead of from collisions. |
| `observeCamera` | `label` | Records the camera mode, the active lock areas, the camera and knight positions and the knight's layer. |
| `armNextLoad` | `slot`, `scene`, `gate`, `falseFields`, `intFields`, `forget` (all lists optional) | Prepares the next load of the slot, however it is started: saving is switched off, the listed boolean fields become false, `intFields` pairs such as `nailDamage=5` are set, the listed objects of the scene are forgotten, and the knight is taken to the scene through the gate. |
| `hostServer` | `slot`, `username` | Presses "Host" in HKMP's menu with the port from HKMP's settings, loads the save slot and waits until the knight is in the room with the server running. Saving and damage between players are switched off. |
| `hostServerFails` | `slot`, `username`, `reason` | Presses "Host" and loads the save slot when hosting is expected to fail. Passes once hosting is idle again with the given reason (`PortInUse`, `PortUnavailable`, `ServerFailed` or `LocalConnectionFailed`) and fails if the save ever loaded. |
| `occupyHostPort` | none | Binds the port in HKMP's port field inside this game, as another program would, until `releaseHostPort`. |
| `releaseHostPort` | none | Closes the socket of `occupyHostPort`. |
| `failNextConnection` | none | Makes the next connection attempt of this game's client fail on its socket; the attempt after it runs as usual. |
| `connectObservingSave` | `username`, `port` | Connects to a `hostServer` on the same machine and records whether the player went straight into the host's world or was asked for a save. Either passes. |
| `enterAfterConnect` | `slot` | After `connectObservingSave`, picks the save if one was asked for and waits until the knight is in the room. |
| `expectEnteredWithoutSave` | | Requires that `connectObservingSave` was not asked for a save. |
| `observeSync` | | Records whether this copy runs with full synchronisation, its scene host role and the living enemies it shows. |
| `joinServer` | `username`, `address` (optional, `127.0.0.1` by default) | Waits until a `hostServer` step on the same machine is ready, presses "Connect" in HKMP's menu and waits until the host's save has loaded the knight into the room. |

Both test copies share HKMP's settings, so each one needs its own `username`; HKMP refuses a second player with a name already in use. `barrier-gog.json` and `barrier-steam.json` use these steps to start a two-player session without touching the menus.

To check the loading screen, which ends before any scenario can run, start the game with `--sincroniza-capture-loading=<folder>`: the development mod saves a screenshot every 1.5 s for the first 24 s.

New actions are added as one class in `src/Sincroniza.Debug/Steps` and one line in `GameSteps.cs`, only when a scenario needs them.

## Shared currency checks

Run `run-wallet.ps1 -GogGame "<GOG executable>" -SteamGame "<Steam executable>" -Case shared` with both copies closed. The runner opens visible windows, disables saving, gives each copy a separate Unity log, and closes the processes on completion, failure or timeout. The case checks concurrent Geo and essence gains, two purchases competing for the same remaining money, an interrupted payment, native death and shade recovery. Exactly one of the competing native debits must execute.

Use `-Case bank` for native deposits, withdrawals and insufficient-balance refusals. Use `-Case shop` for the standard shop confirmation: an approved purchase sets the stock flag and takes Geo; a refused purchase does neither. Use `-Case join-death -ThirdGame "<third executable>"` for a third player joining after a death: a 10,000 Geo wallet becomes 5,000, the shade holds 5,000, and recovering it restores 10,000 even though three players are now connected.

Use `-Case death` for lethal native damage, bench respawn and shade recovery, first on the host and then on the client. Both copies check the saved Geo and the HUD counter. Use `-Case death-spikes` for lethal collision with the Queen's Station spikes (`Fungus2_01`), while the other player stays in Dirtmouth. These cases start with 10,000 Geo, expect 5,000 after each death, and recover the original balance from the shade before the next death. They do not add network delay.

Use `-Case death-delay` to reproduce a delayed wallet reply followed by a death in a different room. Only wallet replies are buffered for 12 seconds; transport traffic and connection monitoring continue normally. A native dialogue purchase takes 1,000 from the initial 10,000 Geo. After replies resume, lethal Queen's Station spikes must leave both wallets at 4,500, with 4,500 in the dead player's shade. Recovering it must restore 9,000 on both copies. Before the fix, the six-second wallet timeout left the survivor at 9,000 and the dead player at zero with 9,000 in the shade.

Use `-Case reply-disconnect` to check a pending purchase when the session actually disconnects. Wallet replies are held for eight seconds and then the client disconnects before their delivery. The native purchase must finish locally, while the server refunds its unconfirmed reservation to the remaining player.

`nativePayment` drives the production hold in a real dialogue or bank FSM and leaves all original payment actions enabled. It initializes hidden menus and ticks them when inactive, so their native waits and subsequent balance writes still run. These fixtures check payment interoperability, not an interactively played shop conversation.

| Action | Arguments | Purpose |
|---|---|---|
| `changeCurrency` | `field`, signed `amount` | Changes Geo through the knight's calls, or another integer currency field through `PlayerData.IntAdd`. |
| `expectPlayerInt` | `field`, `value` | Requires the exact value to remain stable for one second. |
| `nativePayment` | `kind`: `dialogue`, `deposit` or `withdraw`; `amount`; `expected`: `accepted`, `declined`, `either` or `cancelled` | Drives a real payment and observes its native Geo write. `cancelled` closes the confirmation before its response arrives. |
| `recoverShade` | | Applies lethal native extra damage to an active shade and waits for its Geo to be released. |
| `fatalHit` | | Applies lethal damage through the knight's native damage method. |
| `fatalSpike` | `target` | Places the knight with one health and no blue health inside an active spike collider; native physics must deliver the lethal hit. |
| `expectGeoDisplay` | `value` | Requires the HUD Geo counter to match for one second and reports the saved balance and shade value. |
| `delayWalletReplies` | `seconds`, optional `disconnect` (`false`) | Temporarily buffers the client's wallet replies, then delivers them in order. With `disconnect: "true"`, disconnects at the end and discards those replies. The following scenario steps keep running while replies are held. |
| `shopPayment` | `amount`, `stock`, `accepted` | Runs the original shop stock flag and debit actions together. Its next transition skips later window animations; the purchase actions remain enabled. |

## Bench seat checks

Run `run-seats.ps1 -GogGame "<GOG executable>" -SteamGame "<Steam executable>" -Case entry` with both copies closed. The runner opens visible windows, keeps separate Unity logs, disables saving and closes its processes when finished. The case checks entry while seated and repeated native sitting from both sides.

Use `-Case rejoin -ThirdGame "<third executable>"` for a seated player leaving and returning after another player takes the previous seat. Use `-Case rejoin-delayed` with the same three copies to delay the next seat reply by two seconds and then interrupt only that player's incoming connection long enough to trigger automatic reconnection. Both the returning player and the host check the resulting seats.

Position checks compare the actual X with the bench centre plus the expected seat offset. These fixtures use benches whose native horizontal adjustment is zero. `assertSeatStable` fails immediately on a wrong position in `Resting` and requires the correct position to remain stable for two seconds. `traceBenchSeats` writes local and remote coordinates to `bench-seats.csv`; its optional `ignoreInput` keeps physical keyboard input from interrupting the automated bench events.

| Action | Arguments | Purpose |
|---|---|---|
| `assertSeatStable` | `seat` | Checks the resting position against `0.85 × seat`, relative to the bench centre. |
| `expectRemoteSeat` | `username`, `seat` | Checks the remote player's position for two seconds. |
| `expectBenchCapacity` | `count` | Checks the seat count calculated from the bench body. |
| `traceBenchSeats` | optional `ignoreInput` (`false`) | Records positions, animation and the native adjustment throughout the scenario. |
| `delaySeatReplies` | `seconds` | Delays the next seat assignment while other traffic continues. |
| `leaveWorld` | | Disconnects and returns to the menu without saving. |

`silenceConnection` accepts an optional `target` username when running on the server, so a reconnection fixture can leave the other players connected.

## Knight looks checks

`visuals-gog.json` and `visuals-steam.json` run as a pair, with separate Unity logs. Build the client and development mod with a `SincronizaVisualArt` folder containing the two test pairs. The host checks that Looks is present in the native pause menu, opens the screen, previews and applies Silly Knight, and checks that browsing alone does not apply it. The other player previews and applies Patriot Knight. Both check each other's renderer texture and then return to the default Knight. Screenshots capture each preview and both characters in the world. The scenarios disable saving and physical input and close on completion.

`visualMenu` takes `kind` (`open`, `preview`, `apply`, `close`, `pause`, `inspect` or `cursor`) and `visual` (0, 1 or 2). `cursor` checks both native cursor sprites on the current selection. `expectVisual` takes `visual` and an optional remote `username`; it requires the expected renderer texture to remain stable for one second. These checks cover menu entry, confirmation and network application; they do not approve unfinished artwork or replace visual inspection of the captures.

For a visual inspection without closing the game, launch the GOG copy with
`--sincroniza-scenario="<absolute path to scenarios/visuals-handover.json>"`.
This scenario loads save 4 with saving disabled, captures the pause entry and the
looks screen, and hands control over with the game still open. It checks screen
access and the available looks; it does not verify remote rendering or layout quality.

`visuals-layout.json` also checks the menu's rendered region bounds and text line
counts, then drives native move, submit and cancel events through the EventSystem.
It covers list wrapping, footer navigation, both custom choices, return to pause,
reopening with the applied choice highlighted, and restoration of the default look.
It keeps the game open for inspection. These event checks exercise the same menu
handlers used by keyboard and controller; they do not simulate a physical controller.
The layout geometry is checked without Unity by the Core test project's linked
layout source before this rendering check is run.

`visuals-preview.json` is a shorter hand-over scenario for the static Silly Knight
portrait with the lollipop. It loads save 4 without saving, opens Looks, browses
Silly Knight, checks the text and region bounds, captures the screen, and keeps
the game open without applying the browsed choice.

`visuals-pause-cursors.json` requires exactly one pause entry to have visible native cursors: the selected one. It checks initial pause, entering and leaving Looks, all four pause rows and wrapping back to Continue. The check accounts for the native empty sprite used by the hidden state, after each hide/reveal transition has settled. It captures the selected entries and closes the game when finished.

`visuals-renderer.json` checks the rendered state rather than a particular player
action. For both custom looks, `assertVisualRenderer` replaces and clears the
property block, replaces the sprite definition's source material and rebuilds it through tk2d, runs the native `SpriteFlash` effect and
its disable cleanup, and switches between Knight and Sprint atlases. It also
checks returning to the default look. End-of-frame samples require the chosen
texture and preserve the foreign flash amount and color. `renderer.csv` records
each sample; screenshots capture both looks, the native effect and the first
failure. Saving is disabled. A failure closes the game; success restores player
control and keeps it open for inspection. This local check exercises the renderer
component shared by local and remote bodies; it does not test network delivery.

Run the cheaper [visual algorithm and HKMP buffer tests](../tests/Sincroniza.Visuals.Tests/README.md) before starting a game. `visuals-continuity.json` then traverses every frame of thirteen body clips for both custom choices and the default, including Focus and Double Jump. It checks the material immediately after each sprite change and block clear, then checks the effective texture after native flashes at the rendered frame. A changed frame also fails the check. `continuity.csv` keeps the two phases separate. Turn, Focus and Double Jump captures can expose unfinished pixels even when every texture assertion passes.

For the final integration check, run `run-visuals.ps1 -GogGame "<GOG executable>" -SteamGame "<Steam executable>"` with both games closed and matching test builds installed. The pair includes the local continuity check, complete networked animation clips in both directions, different choices, room departure and reentry, disconnect and reconnect, a skin swap, and return to default. `network-rendering.csv` records body identity, known choice, animation and material isolation at room-entry callbacks and rendered frames. Each observer must see Dash and Sprint and at least two body entries. Captures show remote dashes and the world with both looks. Choice information not yet received is reported separately. Steam quits on completion; GOG remains open with saving disabled. A failure closes only the runner's own processes. No UI automation is used.

The runner uses 640 × 360 windows; the trace limits the game to 30 FPS with vertical sync and antialiasing disabled. The explicit traversal still checks every sprite frame independently of that frame rate.

These checks establish asset selection and renderer integration, not complete artwork: an atlas may contain native pixels in unfinished positions. They also do not exercise a physically played dash input; complete clips are sent through the native animation controller and native flash methods.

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

## Death and spectator checks

Run `run-spectator.ps1 -GogGame "<GOG executable>" -SteamGame "<Steam executable>"` with both copies closed. The runner opens two visible windows, uses separate Unity logs and closes both processes on completion, failure or timeout. Saving is disabled for the prepared save.

The default case returns the host to the active False Knight fight after a complete native death, checks its isolated body and remote visibility, then drives the configured end state and checks the native bench respawn. The boss's original attack actions remain enabled. Driving the end state checks the spectator's response to that signal; it does not reproduce a complete boss victory.

The host scenario captures `returning.png` while the camera reveal is held and `watching.png` after positioning, in its local `.output` directory. These captures and reports are excluded from version control.

Use `-Case delayed-target` to keep the living player outside the room when the host dies. With nobody alive in the arena, the host must respawn at the bench instead of returning as a spectator, and the fight must stay active for the player who comes back.

Use `-Case switch-death` or `-Case switch-disconnect` with `-ThirdGame "<third executable>"` to run three copies. The host dies and watches the first survivor, switches right and left between the two survivors, and then sees the watched player die or disconnect and the view move to the other one. The third copy joins after the second, so the order of player IDs, and therefore the first player watched, is fixed.

Use `-Case all-dead` to kill the last living participant instead. Use `-Case disconnect` to disconnect the spectator while the survivor remains in the arena. These cases also move the survivor into a camera lock and check that the spectator applies it. The death trace fails if the bench was loaded before the spectator arrived.

Use `-Case bosses` for Hornet and Mantis Lords in one session. Hornet receives lethal native extra damage to exercise the boss-death observation; the Mantis Lords case drives the configured end state. Both check the complete native death, return to the arena, remote visibility and bench respawn.

Hornet's fixture resets `hornetGreenpath` as well as its defeated flag. In `armNextLoad`, `forget: "*"` clears all remembered objects of the prepared room and its `_boss` scene. These changes are in memory with saving disabled. `defeatBoss` addresses the original health manager so HKMP can relay its death; the report includes whether the object was active and whether native death completed.

The extra boss cases check room return and end-signal interoperability. Their reports record inactive boss objects; they do not establish complete, actively played Hornet or Mantis Lords fights. Cycling among several survivors is covered by Core tests; the paired game scenarios have one survivor.

| Action | Arguments | Purpose |
|---|---|---|
| `fightFsm` | `object`, `fsm`, `event` or `state` (both allowed) | Drives a real fight FSM without suppressing its actions. When both are supplied, enters the state before sending the event. |
| `defeatBoss` | `boss` | Applies lethal extra damage through the game's own health manager. |
| `die` | | Sets health to zero and starts the game's own `Die` coroutine, including its animation, shade and respawn sequence. |
| `assertSpectator` | `expected`: `activeFight`, `returning`, `waitingForTarget`, `watching`, `locked`, `remoteHidden`, `liveBoss` or `bench` | Checks authoritative start, held camera reveal, spectator isolation and follow position, camera locks, remote visibility, the living False Knight, or restored bench state. |
| `placeInCameraLock` | | Holds the survivor inside the nearest active camera lock for a repeatable camera check. |
| `disconnect` | | Disconnects the local client through HKMP's public API. |
| `watchedPlayer` | `username`, optional `switch`: `left` or `right` | Optionally switches with the call the left and right buttons make, then checks the watched player's name and that the indicator and the dream border are fully shown. |
| `grant` | `item`: `mask` or `vessel` | Gives a mask or a soul vessel through the game's own calls and HUD events. |
| `recordPlayerData` | `fields` | Remembers whole-number save fields for a later `expectPlayerDataDelta`. |
| `expectPlayerDataDelta` | `field`, `delta` | Waits until a recorded field has changed by the given amount, for values that arrive from another player. |
| `expectPlayerBool` | `field`, `value` | Waits until a boolean save field has the given value. |
| `addMapMarker`, `expectMapMarker` | | Places a red marker at a fixed point of the map, or waits until that marker arrives from another player. |
| `setRoomObject`, `expectRoomObject` | `object`, `value` | Changes, or waits for, the `Activated` variable of a room object in the current scene, such as a lever or a breakable wall. HKMP watches this variable. |
| `setSceneState`, `expectSceneState` | `scene`, `id`, `value` | Writes, or waits for, a room object's state in the game's scene memory, for rooms nobody is in. A missing entry counts as `false`. |
| `rest` | | Rests the way a bench does, through the game's reset of semi-persistent room objects. |
| `sitOnBench` | `offset` | Stands the knight at an offset from the room's bench and starts the game's own sitting flow. |
| `getUp` | | Gets up from the bench. |
| `expectSeat` | `seat` | Waits until the knight rests in the given seat: 0 is the centre, negative seats are to the left. |
| `poseAtBench` | `clip`, `offset`, `faceRight` | Holds the knight in an animation clip at an offset from the bench, for captures. |
| `listAudioClips` | `contains` | Lists the loaded audio clips whose names contain the text, to find a game sound to reuse. |

## Connection drop checks

Run `run-connection.ps1 -GogGame "<GOG executable>" -SteamGame "<Steam executable>" -Case <case>` with both copies closed; the tunnel cases also take `-FrpcExe "<frpc executable>" -FrpcConfig "<frpc configuration>"`. The GOG copy hosts and the Steam copy joins.

- `stall`: both copies talk over 127.0.0.1. Each side stops HKMP's periodic sends for 12 s, so neither hears the other while both disconnect timers keep running. Both must stay in the session and a Geo change made afterwards must reach the host.
- `expired`: only the second copy goes silent, for 40 s, past the 30 s drop deadline, while the host keeps talking, so only the server reaches its deadline. The server ends the session, and the second copy must enter again as a new player.
- `tunnel`: the Steam copy joins through the public address, and the runner stops the `frpc` process for `-OutageSeconds` (12 by default) once the player is in the room. The tunnel cases take `-FrpcExe` and `-FrpcConfig`, the executable and the configuration whose proxy publishes the game port; the runner finds the process by that configuration's full path on its command line and starts it again with that path, so another `frpc` on the machine is never touched. The tunnel comes back on a new port, so the player must pause, reconnect on its own and synchronise again. The frps keeps the old proxy for a while after `frpc` stops, so the game port can stay closed for about half a minute more than `-OutageSeconds`. The runner leaves `frpc` in the state it found it, and it reads none of its configuration. A screenshot of the reconnection screen is saved in `scenarios/connection-tunnel-steam.output`.
- `scene-host`: the Steam copy enters the room first and hosts it. When both copies go silent for 8 s, the host copy must take the room over, and the Steam copy must come back as a client.
- `give-up`: like `tunnel`, but `frpc` stays off for 140 s. The Steam copy must keep retrying, give up after two minutes and reach the main menu with the failure notice. Screenshots of both screens are saved in `scenarios/connection-give-up-steam.output`.
- `leave`: the server stops answering the Steam copy, which presses Enter on the reconnection screen, sent to its window as a real key. It must reach the main menu, and the host must be left with no other player.
- `manual`: like `give-up`, but `frpc` stays off for 115 s while a person hovers and clicks the button on the reconnection screen of the Steam copy. The border must light up under the pointer, and the click must reach the main menu. Unity reads mouse buttons as raw input, so this check is done by hand.
- `vanish`: the runner kills the Steam copy without notice once it is in the room, while the host keeps sending to the closed port. The host must drop the player, accept the copy again when the runner reopens it, and see it under the same name. The runner then checks the host's `ModLog-copy.txt` for failures of the server network loop.
- `three-players`: add `-ThirdGame "<third executable>"`. The Steam copy hosts the room and the third copy is in it too. Both go silent, and the room must move to the GOG copy, the only one still answering; both silent copies must come back as clients. The host's report records the server's rooms and scene hosts at each phase, because copies on the same machine overwrite each other's `ModLog.txt`.

With three copies at once, a scene transition occasionally stalls under the load before any reconnection happens; run the case again when a setup step times out.

## Fight start checks

Run `run-boss-waits.ps1 -GogGame "<GOG executable>" -SteamGame "<Steam executable>"` after the cheaper Core, game-file and [retention tests](../tests/Sincroniza.Client.Tests/README.md). The pair uses 640 × 360 windows, 30 FPS, no vertical sync or antialiasing, separate Unity logs and disabled saving. It closes only its own processes on failure. On success Steam quits and GOG remains open for inspection.

The hand-over step releases the scenario input isolation before returning control.

The older batch covers the previous shared-room policy: Gruz Mother with either client as scene host, cancellation, Brooding Mawlek, False Knight, Xero conversation routes and Vengefly King. Use the individual activation regression below for current readiness rules. Shared-start observers enter the room without driving the disabled replica's FSM. Both clients check the authoritative fight announcement and resumed native behavior.

`hitBoss` invokes native `DamageEnemies.DoDamage` with a five-damage nail source, including `TAKE DAMAGE`, `HitTaker` and `HealthManager`. Calling `HealthManager.Hit` alone omits the waking event and is insufficient for sleeping bosses. It places the source in reach and allows the native proximity sensor to run first. Its optional `held` flag verifies unchanged health. This exercises native damage/event integration, not physical keyboard input or slash collision geometry.

`expectFightWait` takes `fight`, `boss`, `fsm` and `kind` (`waiting`, `cancelled`, `running` or `free`). It samples for two seconds, checking local wait identity, control, invincibility and, on the scene host, the actual retained state. Waiting and cancelled checks reject boss displacement or velocity. The optional `moves` flag requires resumed movement. `barrier.csv` records the observations and the scenarios capture held and remote bodies. A conversation is driven through its native states and actions; these scenarios do not navigate dialogue text.

`prepareBossWorld` takes `scenes`, `falseFields`, `intFields` and an optional `server` flag. After the initial shared save arrives, it resets only the named encounters in memory. On the host it also removes their stored HKMP entries and updates the selected fields in the in-memory server save. It never writes a save file. This matters when the test save has already completed a boss: clearing only the local world before connecting can be overwritten by the canonical network save. The fixture explicitly gets up from the initial bench before preparing the world.

Scenario startup limits rendering to 30 FPS for every scenario. `armNextLoad` waits for stable control after the save's initial transition before requesting another room, and gameplay readiness excludes an active scene transition.


### Individual activation regression

Use `run-card-tests.ps1 -Manifest scenarios/common-bosses/card.json -GogGame "<GOG executable>" -SteamGame "<Steam executable>"` for the current activation rules. It opens the two executables once, then uses the debug mod's local request files to run a card's cases in those processes. The common-bosses manifest keeps one connection and prepares each encounter in memory without saving; `resetSession` is available when a case explicitly needs a disconnect and reload. Every case records PASS or FAIL in `logs/cards/<run>/checklist.md`, with separate reports, captures and Unity logs. A failed case cancels its peer and the next case still runs. Only processes started by the runner may be closed; after a successful final case GOG remains open for inspection.

The twelve pairs cover individual hits on Gruz Mother, Vengefly King and Flukemarm, individual Mantis Lords challenges, all seven dream warriors, and an initial hit on a non-host replica. The second player first checks that presence alone does not start the fight, then performs its own activation. Dream impacts dispatch `DREAMNAIL` through the NPC's native branch. Mantis challenges dispatch the native interaction event after entering its trigger. Native actions remain enabled. These are integration checks of activation, not complete boss victories or physical slash collision geometry.

The older monolithic `boss-waits-*` scenarios describe the previous shared-room policy and must not be used as evidence for individual activation. In particular, a conversation is no longer a dream-warrior confirmation.


`scenarios/common-bosses/interactions.json` isolates Mantis Lords' native eligibility and cancellation checks in two paired cases. `challengeBoss` dispatches `UP PRESSED` only from native interaction range. With `reject: true`, input is briefly unavailable during the native guard and restored afterwards; that attempt must not confirm readiness. The valid case checks cancellation, leaving the prompt, rearm, another interaction, both confirmations and actual boss movement on both clients. The production hold is after `Can Talk?` succeeds, before `Take Control`.

`goToScene` accepts an optional `anchor` object name for stable placement before waiting for scene ownership. `moveHeroTo` accepts an optional horizontal `offsetX` for cancellation/rearm checks. Neither step drives operating-system input.


A scenario can set `stopOnManualInput: true` to yield when a person presses up or down. The request is cancelled with a recorded reason, the card checklist marks it `MANUAL`, and the runner stops advancing cases while keeping both copies open. It does not suppress the person's input. Completed failed batches also leave their inspection copies open. The runner remains alive until those copies close; after a successful batch it keeps GOG and closes Steam.

Steps that temporarily own a fixture resource can implement `IDisposable`; the runner releases it on completion, failure or cancellation. The challenge rejection fixture uses this to restore only the control it temporarily removed. `enterEncounter` accepts `offsetY` so a fixture can place the knight above a thin platform and let native gravity establish grounded eligibility.

### Spectator and nail contact regression

`scenarios/death-and-spectator/card.json` runs second-player death, loss of the last watchable target, and real nail contact on Gruz Mother in both ownership orders. Supply `-ThirdGame` and `-KeepAll` to `run-card-tests.ps1` to retain the three processes throughout the batch. The third client disconnects before the two-player nail cases.

The spectator cases place living players inside the arena trigger, rather than beside the inactive boss above the ceiling. Both spectators must reveal their cameras and return to the bench; both checks require the native `CameraFade` FSM to reach `Normal`, and screenshots accompany the state assertions. Loss of a target must recover to the bench instead of retaining the death fade indefinitely.

Positive `hitBoss` cases use `HeroController.Attack` and Unity slash contact. Calling `DamageEnemies.DoDamage` directly cannot validate the nail contact path; it remains only in the explicit held-damage probe.


## Voluntary rendezvous regression

`scenarios/rendezvous/card.json` batches Massive Moss Charger and Hornet's refight in two reusable processes. `approachPlayer` first observes two seconds at the distant entrance, then supplies horizontal direction to the native knight movement method. It never writes the knight's position. The step rejects premature arrival, damage before release and horizontal position jumps, and requires the visible fight-start title. The host's initial placement is a fixture; the second player's approach is native movement. `expectWaitPoint` checks the shared tolerance area rather than exact overlap. The Hornet case also requires actual body-contact attempts and nail trigger collisions, unchanged health on the scene host, and restored native damage dispatch after release. These cases validate preparation and damage restoration, not the full encounter lifecycle.

## Spectator shade visibility

`assertShade` accepts `expected=hidden|visible`. It requires a live native `Hollow Shade`, checks all child renderer overrides (including inactive children), and records the Geo pool. The visible check also requires an enabled renderer in the active hierarchy.

The manifest `scenarios/death-and-spectator/shades.json` batches fight-end and local-disconnect cases. Each checks suppression during spectating, then returns to the shade after bench respawn and checks native recovery of the 5,000 Geo pool into the initial 10,000 Geo wallet. Run it with `run-card-tests.ps1` and both game paths after closing user-owned sessions. These scenarios are prepared; their addition alone is not a recorded in-game pass.

## Flight recorder

The development mod installs an **F8** shortcut even when no scenario is running. It calls the production recorder's marker; only the debug mod reads the key. The game continues running while files are captured.

Run `run-card-tests.ps1 -Manifest scenarios/flight-recorder/card.json -GogGame "<GOG executable>" -SteamGame "<Steam executable>" -KeepAll` after the Core, Barrier and Python tool tests. The three paired cases reuse both processes, disable saving and cover a full history, a coordinated mark, a controlled logged exception, scene-host handover, capture isolation between rooms and a new session after reconnecting. The exception is an intentional probe and does not interrupt gameplay. The cases copy their verified files into their output folders; results remain in the card checklist.

`flightRecorder` accepts `kind=ready|remember|newSession|mark|exception|expect|quiet`, optional `peers` (default 2) and optional `reason` (default `Mark`, or `Exception` for the exception probe). It inspects the production JSONL files and requires real HKMP entities, a synchronized clock and a history no longer than 60 seconds. `quiet` verifies that a client in another room receives no capture.

See [the flight tooling README](../tools/flight/README.md) for timeline merging, limits and ZIP packaging. Recorder files never include debug scenarios, credentials or saves.
