"""Hitbox colours across a scene host change.

GOG hosts the session and enters the Queen's Gardens arena first, so it is the room's scene host; Steam joins it.
With the fight running, both show the outlines: GOG must draw every enemy in the host colour and Steam every enemy
as a replica. GOG leaves and Steam takes the room, so Steam's colours swap to the host's. GOG comes back as a guest
and its colours swap to replicas. No copy may show an enemy with no driver or shown twice at any point. Each check
is followed by a screenshot for the visual review.

Writes hitboxes-gog.json, hitboxes-steam.json and hitboxes.json (the manifest for run-card-tests.ps1).
"""
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
NUMBERS = "nailDamage=5, health=9, maxHealth=9, maxHealthBase=9"
QUEENS = ("Fungus3_10", "bot1")


def step(action, timeout=None, **args):
    s = {"action": action, "args": {k: str(v) for k, v in args.items()}}
    if timeout:
        s["timeoutSeconds"] = timeout
    return s


def town():
    return step("goToScene", 90, scene="Town", gate="bot1")


def go(room):
    return step("goToScene", 90, scene=room[0], gate=room[1])


def check(host, name):
    return [step("expectHitboxes", 30, host="true" if host else "false"), step("screenshot", name=name)]


gog = [step("resetSession", host="true"), step("waitForMenu"), step("traceScenes"), step("traceModLog"), step("wait", seconds=3),
       step("hostServer", 90, slot=4, username="Gog"), step("getUp"), step("signal", name="hb-hosted"),
       step("waitForSignal", 180, name="hb-joined"), step("expectConnected", 30, others=1), step("showHitboxes")]
steam = [step("resetSession"), step("waitForMenu"), step("traceScenes"), step("traceModLog"), step("waitForSignal", 180, name="hb-hosted"),
         step("joinServer", 90, username="Steam"), step("getUp"), step("signal", name="hb-joined"),
         step("expectConnected", 30, others=1), step("showHitboxes")]

# Both enter as on a first visit; GOG first, so it takes the room.
gog.extend([town(), step("prepareBossWorld", 60, scenes="Fungus3_10", falseFields="", intFields=NUMBERS, server="true"),
            step("signal", name="hb-ready-h"), step("waitForSignal", 180, name="hb-ready-g"),
            go(QUEENS), step("expectSceneHost", 30, value="true"), step("signal", name="hb-host-in"),
            step("waitForSignal", 180, name="hb-guest-in")])
steam.extend([town(), step("prepareBossWorld", 60, scenes="Fungus3_10", falseFields="", intFields=NUMBERS, server="false"),
              step("signal", name="hb-ready-g"), step("waitForSignal", 180, name="hb-host-in"),
              go(QUEENS), step("wait", seconds=2), step("joinPeer", 30), step("signal", name="hb-guest-in")])

# The fight starts, so the room has enemies to colour.
touch = {"how": "area", "target": "Battle Scene"}
gog.extend([step("touchStart", 30, **touch), step("signal", name="hb-touched")])
steam.extend([step("waitForSignal", 60, name="hb-touched"), step("touchStart", 30, **touch)])

# 1. GOG is the scene host.
gog.extend([step("wait", seconds=10), *check(True, "gog-host"), step("signal", name="hb-first")])
steam.extend([step("waitForSignal", 120, name="hb-first"), *check(False, "steam-guest"), step("signal", name="hb-first-g")])

# 2. GOG leaves: Steam takes the room and its colours swap to the host's.
gog.extend([step("waitForSignal", 120, name="hb-first-g"), town(), step("signal", name="hb-gog-out")])
steam.extend([step("waitForSignal", 120, name="hb-gog-out"), step("expectSceneHost", 60, value="true"),
              *check(True, "steam-host"), step("signal", name="hb-steam-host")])

# 3. GOG comes back as a guest: its colours swap to replicas, and Steam stays the host.
gog.extend([step("waitForSignal", 120, name="hb-steam-host"), go(QUEENS), step("wait", seconds=2), step("joinPeer", 30),
            step("expectSceneHost", 30, value="false"), *check(False, "gog-guest"), step("signal", name="hb-back")])
steam.extend([step("waitForSignal", 120, name="hb-back"), *check(True, "steam-host-again"), step("signal", name="hb-done")])
gog.extend([step("waitForSignal", 120, name="hb-done"), town()])
steam.append(town())


def write(name, steps):
    with open(os.path.join(HERE, name), "w", encoding="utf-8", newline="\n") as f:
        json.dump({"name": name[:-5], "allowInvincible": True, "steps": steps}, f, indent=1)


write("hitboxes-gog.json", gog)
write("hitboxes-steam.json", steam)
with open(os.path.join(HERE, "hitboxes.json"), "w", encoding="utf-8", newline="\n") as f:
    json.dump({"card": "hitboxes", "cases": [{
        "id": "hitboxes",
        "purpose": "Hitbox colours follow the scene host through a host change",
        "gog": "hitboxes-gog.json",
        "steam": "hitboxes-steam.json",
    }]}, f, indent=1)
