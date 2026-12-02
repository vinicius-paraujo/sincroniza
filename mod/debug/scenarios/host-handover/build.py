"""Scene host change battery.

GOG hosts the session and enters each room first, so it is the room's scene host; Steam joins it. Three cases:

  ghosts       Queen's Gardens arena, no change of host. Both copies record every entity at the same moments, so a
               replica shown on the guest while the host's original is off or dead stands out (compare.py).
  repeat-stay  Queen's Gardens arena. GOG leaves mid fight and Steam takes the room; GOG comes back and stays as a
               guest, the path where an old host must give its originals back; then Steam leaves and GOG takes the
               room again, and every live enemy is struck with the nail.
  not-started  Fog Canyon arena. Both are in the room before the fight; GOG leaves, so Steam takes the room before
               anything started; GOG comes back and both start the fight, now run by Steam.

Writes handover-gog.json, handover-steam.json and handover.json (the manifest for run-card-tests.ps1).
"""
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
NUMBERS = "nailDamage=5, health=9, maxHealth=9, maxHealthBase=9"
QUEENS = ("Fungus3_10", "bot1")
FOG = ("Fungus3_05", "left1")
FOG_GATES = "Battle Gate Bone, Battle Gate Bone (1)"


def step(action, timeout=None, **args):
    s = {"action": action, "args": {k: str(v) for k, v in args.items()}}
    if timeout:
        s["timeoutSeconds"] = timeout
    return s


def town():
    return step("goToScene", 90, scene="Town", gate="bot1")


def go(room):
    return step("goToScene", 90, scene=room[0], gate=room[1])


gog = [step("resetSession", host="true"), step("waitForMenu"), step("traceDeaths"), step("traceScenes"), step("traceModLog"), step("wait", seconds=3),
       step("hostServer", 90, slot=4, username="Gog"), step("getUp"), step("signal", name="ho-hosted"),
       step("waitForSignal", 180, name="ho-joined"), step("expectConnected", 30, others=1)]
steam = [step("resetSession"), step("waitForMenu"), step("traceDeaths"), step("traceScenes"), step("traceModLog"), step("waitForSignal", 180, name="ho-hosted"),
         step("joinServer", 90, username="Steam"), step("getUp"), step("signal", name="ho-joined"),
         step("expectConnected", 30, others=1)]


def enter_together(k, room, server_scenes):
    """Both prepare the room as on a first visit; GOG enters first and takes it, Steam follows and stands by it."""
    gog.extend([town(), step("prepareBossWorld", 60, scenes=server_scenes, falseFields="", intFields=NUMBERS, server="true"),
                step("signal", name=f"{k}-ready-h"), step("waitForSignal", 180, name=f"{k}-ready-g"),
                go(room), step("expectSceneHost", 30, value="true"), step("signal", name=f"{k}-host-in"),
                step("waitForSignal", 180, name=f"{k}-guest-in")])
    steam.extend([town(), step("prepareBossWorld", 60, scenes=server_scenes, falseFields="", intFields=NUMBERS, server="false"),
                  step("signal", name=f"{k}-ready-g"), step("waitForSignal", 180, name=f"{k}-host-in"),
                  go(room), step("wait", seconds=2), step("joinPeer", 30), step("signal", name=f"{k}-guest-in")])


def start_together(k, touch):
    gog.extend([step("touchStart", 30, **touch), step("signal", name=f"{k}-touched")])
    steam.extend([step("waitForSignal", 60, name=f"{k}-touched"), step("touchStart", 30, **touch)])


def snapshot_both(k, phase, probe=False):
    """Both record every entity within a fraction of a second of each other."""
    gog.extend([step("handoverSnapshot", 30, case=k, phase=phase), step("signal", name=f"{k}-{phase}")])
    steam.extend([step("waitForSignal", 120, name=f"{k}-{phase}"), step("handoverSnapshot", 30, case=k, phase=phase),
                  step("signal", name=f"{k}-{phase}-g")])
    gog.append(step("waitForSignal", 120, name=f"{k}-{phase}-g"))


def done(k):
    gog.extend([step("signal", name=f"{k}-done"), town()])
    steam.extend([step("waitForSignal", 900, name=f"{k}-done"), town()])


import sys
ONLY = sys.argv[1] if len(sys.argv) > 1 else None

# Ghosts: what the guest shows against what the host runs, through the waves, with no change of host.
if ONLY in (None, "ghosts"):
    k = "ghosts"
    enter_together(k, QUEENS, "Fungus3_10")
    start_together(k, {"how": "area", "target": "Battle Scene"})
    for i in range(24):
        gog.append(step("wait", seconds=3))
        snapshot_both(k, f"t{i:02d}")
    done(k)

# Repeated changes with the old host staying in the room.
if ONLY in (None, "repeat-stay"):
    k = "repeat-stay"
    enter_together(k, QUEENS, "Fungus3_10")
    start_together(k, {"how": "area", "target": "Battle Scene"})
    gog.append(step("wait", seconds=14))
    snapshot_both(k, "before")
    # 1. GOG leaves: Steam takes the room.
    gog.extend([town(), step("signal", name=f"{k}-gog-out")])
    steam.extend([step("waitForSignal", 120, name=f"{k}-gog-out"), step("expectSceneHost", 60, value="true"),
                  step("wait", seconds=3), step("handoverSnapshot", 30, case=k, phase="steam-host"),
                  step("signal", name=f"{k}-steam-host")])
    # 2. GOG comes back and stays as a guest; nothing it runs may still show as an original.
    gog.extend([step("waitForSignal", 120, name=f"{k}-steam-host"), go(QUEENS), step("wait", seconds=2), step("joinPeer", 30),
                step("expectSceneHost", 30, value="false"), step("wait", seconds=3)])
    snapshot_both(k, "gog-back-as-guest")
    gog.append(step("wait", seconds=6))
    snapshot_both(k, "gog-guest-later")
    # 3. Steam leaves: GOG takes the room again and strikes every live enemy.
    steam.extend([town(), step("signal", name=f"{k}-steam-out")])
    # Recorded right away and each second, so the moment the room's registry changes is caught.
    gog.extend([step("waitForSignal", 120, name=f"{k}-steam-out"), step("handoverSnapshot", 30, case=k, phase="gog-host-0s"),
                step("wait", seconds=1), step("handoverSnapshot", 30, case=k, phase="gog-host-1s"),
                step("expectSceneHost", 60, value="true"), step("wait", seconds=2),
                step("handoverSnapshot", 30, case=k, phase="gog-host-again"), step("nailProbe", 240, case=k, phase="gog-host-again"),
                step("wait", seconds=4), step("handoverSnapshot", 30, case=k, phase="gog-host-later")])
    done(k)

# The host leaves before the fight starts; the new host runs it from the start.
if ONLY in (None, "not-started"):
    k = "not-started"
    enter_together(k, FOG, "Fungus3_05")
    snapshot_both(k, "before")
    gog.extend([town(), step("signal", name=f"{k}-gog-out")])
    steam.extend([step("waitForSignal", 120, name=f"{k}-gog-out"), step("expectSceneHost", 60, value="true"),
                  step("handoverSnapshot", 30, case=k, phase="steam-host"), step("signal", name=f"{k}-steam-host")])
    gog.extend([step("waitForSignal", 120, name=f"{k}-steam-host"), go(FOG), step("wait", seconds=2), step("joinPeer", 30),
                step("expectSceneHost", 30, value="false")])
    # Steam starts first, now as the host, and waits; GOG walks in and the countdown starts the fight.
    touch = {"how": "area", "target": "Battle Scene", "gates": FOG_GATES}
    steam.extend([step("touchStart", 30, **touch), step("signal", name=f"{k}-steam-touched")])
    gog.extend([step("waitForSignal", 60, name=f"{k}-steam-touched"), step("touchStart", 30, **touch), step("signal", name=f"{k}-touched")])
    steam.extend([step("waitForSignal", 60, name=f"{k}-touched"), step("wait", seconds=6),
                  step("expectFightActive", 30, fight="fog-canyon-arena", active="true"),
                  step("wait", seconds=8), step("handoverSnapshot", 30, case=k, phase="steam-running"),
                  step("nailProbe", 240, case=k, phase="steam-running"), step("wait", seconds=4),
                  step("handoverSnapshot", 30, case=k, phase="steam-later"), step("signal", name=f"{k}-done")])
    gog.extend([step("waitForSignal", 900, name=f"{k}-done"), step("handoverSnapshot", 30, case=k, phase="gog-guest"), town()])
    steam.append(town())

# The old host stays in the room: Steam, the room's host, stops answering, the server gives the room to GOG, and
# Steam carries on in the arena as a guest. Leaving and coming back would make it a spectator instead, and dying
# sends it to its bench, so going silent is the one way an old host stays. GOG runs the server and cannot be the
# one that goes silent, so here Steam enters first and is the room's host.
if ONLY in (None, "silence-stay"):
    k = "silence-stay"
    numbers = step("prepareBossWorld", 60, scenes="Fungus3_10", falseFields="", intFields=NUMBERS, server="true")
    gog.extend([town(), numbers, step("signal", name=f"{k}-ready-h"), step("waitForSignal", 180, name=f"{k}-steam-in"),
                go(QUEENS), step("wait", seconds=2), step("joinPeer", 30), step("expectSceneHost", 30, value="false"),
                step("signal", name=f"{k}-gog-in")])
    steam.extend([town(), step("prepareBossWorld", 60, scenes="Fungus3_10", falseFields="", intFields=NUMBERS, server="false"),
                  step("waitForSignal", 180, name=f"{k}-ready-h"), go(QUEENS), step("expectSceneHost", 30, value="true"),
                  step("signal", name=f"{k}-steam-in"), step("waitForSignal", 180, name=f"{k}-gog-in"),
                  step("touchStart", 30, how="area", target="Battle Scene"), step("signal", name=f"{k}-touched")])
    gog.extend([step("waitForSignal", 60, name=f"{k}-touched"), step("touchStart", 30, how="area", target="Battle Scene")])
    steam.extend([step("wait", seconds=14), step("handoverSnapshot", 30, case=k, phase="before"), step("signal", name=f"{k}-before"),
                  step("silenceConnection", 30, seconds=6.5), step("expectSceneHost", 60, value="false"), step("wait", seconds=1),
                  step("handoverSnapshot", 30, case=k, phase="after-0s"), step("signal", name=f"{k}-after-0s")])
    gog.extend([step("waitForSignal", 120, name=f"{k}-before"), step("handoverSnapshot", 30, case=k, phase="before"),
                step("expectSceneHost", 60, value="true"), step("waitForSignal", 120, name=f"{k}-after-0s"),
                step("handoverSnapshot", 30, case=k, phase="after-0s"), step("wait", seconds=6),
                step("handoverSnapshot", 30, case=k, phase="after-6s"), step("signal", name=f"{k}-after-6s")])
    steam.extend([step("waitForSignal", 120, name=f"{k}-after-6s"), step("handoverSnapshot", 30, case=k, phase="after-6s"),
                  step("signal", name=f"{k}-after-6s-g")])
    gog.extend([step("waitForSignal", 120, name=f"{k}-after-6s-g"), step("nailProbe", 240, case=k, phase="new-host"),
                step("wait", seconds=4), step("handoverSnapshot", 30, case=k, phase="after-probe"), step("signal", name=f"{k}-after-probe")])
    steam.extend([step("waitForSignal", 300, name=f"{k}-after-probe"), step("handoverSnapshot", 30, case=k, phase="after-probe"),
                  step("signal", name=f"{k}-done")])
    gog.extend([step("waitForSignal", 120, name=f"{k}-done"), town()])
    steam.append(town())

# A fight that moves on: enemies die and waves follow, first under Steam and then, after Steam goes silent in the
# middle of it, under GOG. Both copies record every entity at the same moments throughout, so a replica left
# showing after its enemy died stands out, and GOG strikes the enemies it took over while they are fighting.
if ONLY in (None, "waves"):
    k = "waves"
    gog.extend([town(), step("prepareBossWorld", 60, scenes="Fungus3_10", falseFields="", intFields=NUMBERS, server="true"),
                step("signal", name=f"{k}-ready-h"), step("waitForSignal", 180, name=f"{k}-steam-in"),
                go(QUEENS), step("wait", seconds=2), step("joinPeer", 30), step("expectSceneHost", 30, value="false"),
                step("signal", name=f"{k}-gog-in")])
    steam.extend([town(), step("prepareBossWorld", 60, scenes="Fungus3_10", falseFields="", intFields=NUMBERS, server="false"),
                  step("waitForSignal", 180, name=f"{k}-ready-h"), go(QUEENS), step("expectSceneHost", 30, value="true"),
                  step("signal", name=f"{k}-steam-in"), step("waitForSignal", 180, name=f"{k}-gog-in"),
                  step("touchStart", 30, how="area", target="Battle Scene"), step("signal", name=f"{k}-touched")])
    gog.extend([step("waitForSignal", 60, name=f"{k}-touched"), step("touchStart", 30, how="area", target="Battle Scene")])
    steam.append(step("wait", seconds=10))

    def round_under(killer, other, phase):
        # The host kills for a few seconds, then both record within a fraction of a second of each other.
        killer.extend([step("killEnemies", 30, prefix="*", seconds=3, controller="Battle Scene", watched="Mantis Heavy Flyer", onlyFighting="true"),
                       step("handoverSnapshot", 30, case=k, phase=phase), step("signal", name=f"{k}-{phase}")])
        other.extend([step("waitForSignal", 120, name=f"{k}-{phase}"), step("handoverSnapshot", 30, case=k, phase=phase),
                      step("signal", name=f"{k}-{phase}-g")])
        killer.append(step("waitForSignal", 120, name=f"{k}-{phase}-g"))

    # Three rounds bring the arena to its middle waves, so the change of host happens with enemies still fighting.
    for i in range(3):
        round_under(steam, gog, f"steam-{i}")
    steam.extend([step("silenceConnection", 30, seconds=6.5), step("expectSceneHost", 60, value="false"), step("signal", name=f"{k}-silent")])
    gog.extend([step("waitForSignal", 120, name=f"{k}-silent"), step("expectSceneHost", 60, value="true"), step("wait", seconds=1),
                step("handoverSnapshot", 30, case=k, phase="taken"), step("nailProbe", 240, case=k, phase="taken"),
                step("signal", name=f"{k}-taken")])
    steam.extend([step("waitForSignal", 300, name=f"{k}-taken"), step("handoverSnapshot", 30, case=k, phase="taken")])
    for i in range(8):
        round_under(gog, steam, f"gog-{i}")
    gog.extend([step("signal", name=f"{k}-done"), town()])
    steam.extend([step("waitForSignal", 300, name=f"{k}-done"), town()])

suffix = f"-{ONLY}" if ONLY else ""
for name, steps in (("handover-gog", gog), ("handover-steam", steam)):
    json.dump({"name": name + suffix, "allowInvincible": True, "steps": steps}, open(os.path.join(HERE, name + suffix + ".json"), "w", encoding="utf-8"), indent=1)
json.dump({"card": "host-handover", "cases": [{"id": "handover" + suffix, "purpose": ONLY or "Ghosts, repeated changes with the old host staying, and a change before the fight",
           "gog": f"handover-gog{suffix}.json", "steam": f"handover-steam{suffix}.json"}]}, open(os.path.join(HERE, f"handover{suffix}.json"), "w", encoding="utf-8"), indent=1)
print(len(gog), "gog steps;", len(steam), "steam steps")
