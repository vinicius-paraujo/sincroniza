"""Enemies once outside the entity registry, replicated and aiming at the nearest knight, with two players.

The Shrumeling's machine is named apart from the registry's old entry, and the Mossy Vagabond and Entombed Husk had
no entry, so none of them reached the other copies; the Entombed Husk ran on every copy as a controller instead. Each
survey also requires every body of the room's kind to be replicated.

GOG hosts and enters each room first, so it is the room's scene host; Steam follows and stands on the enemy
farthest from GOG, so the two knights split the room. Both knights are invincible.

  1. GOG surveys the room with the target policy: every enemy of the family whose machines run must aim at a knight
     the policy would keep, that is the nearest one or one that no other player is clearly nearer than.
  2. The scene host moves to Steam, which surveys the room again with the same check.

An enemy whose machines are all off has chosen nothing yet and is reported as dormant, not checked. Each survey
reads the room again for a few seconds before it fails, as enemies choose every half second while they move.

Usage: python build.py   (writes registry-target-gog.json, registry-target-steam.json and registry-target.json)
"""
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))

# A room of each kind, with the kind that must be replicated there. The infected Myla only appears in a save past
# the Crystal Heart, so the registry test in the fork covers her instead.
ROOMS = [
    ("Fungus2_05", "right1", "Mushroom Baby"), ("Fungus3_39", "left1", "Moss Knight Fat"),
    ("RestingGrounds_10", "left1", "Grave Zombie"),
]
SETTLE_SECONDS = 5
WITHIN = 5


def step(action, timeout=None, **args):
    s = {"action": action, "args": {k: str(v) for k, v in args.items()}}
    if timeout:
        s["timeoutSeconds"] = timeout
    return s


def survey(copy, phase, kind):
    return step("surveyCoverage", WITHIN + 20, copy=copy, phase=phase, policy="true", within=WITHIN, registered=kind)


gog = [step("resetSession", host="true"), step("waitForMenu"), step("traceModLog"), step("wait", seconds=3),
       step("hostServer", 90, slot=4, username="Gog"), step("getUp"), step("signal", name="rt-hosted"),
       step("waitForSignal", 180, name="rt-joined"), step("expectConnected", 30, others=1), step("showHitboxes"),
       step("keepInvincible")]
steam = [step("resetSession"), step("waitForMenu"), step("traceModLog"), step("waitForSignal", 180, name="rt-hosted"),
         step("joinServer", 90, username="Steam"), step("getUp"), step("signal", name="rt-joined"),
         step("expectConnected", 30, others=1), step("showHitboxes"), step("keepInvincible")]

for scene, gate, kind in ROOMS:
    k = f"rt-{scene}"
    go = step("goToScene", 90, scene=scene, gate=gate)
    gog.extend([go, step("expectSceneHost", 30, value="true"), step("signal", name=f"{k}-host-in"),
                step("waitForSignal", 180, name=f"{k}-guest-in"), step("wait", seconds=SETTLE_SECONDS),
                survey("gog", "before", kind), step("screenshot", name=f"{scene}-before-gog"),
                step("forceHandover", seed=1, min=0.2, max=0.3, count=1), step("expectSceneHost", 30, value="false"),
                step("stopHandovers"), step("signal", name=f"{k}-handed-over"), step("waitForSignal", 120, name=f"{k}-done")])
    steam.extend([step("waitForSignal", 180, name=f"{k}-host-in"), go, step("wait", seconds=2), step("joinPeer", 30),
                  step("moveToFarthestEnemy", 30), step("signal", name=f"{k}-guest-in"),
                  step("waitForSignal", 120, name=f"{k}-handed-over"), step("expectSceneHost", 30, value="true"),
                  step("wait", seconds=2), survey("steam", "after", kind), step("screenshot", name=f"{scene}-after-steam"),
                  step("signal", name=f"{k}-done")])

gog.append(step("keepInvincible", value="false"))
steam.append(step("keepInvincible", value="false"))


def write(name, steps):
    with open(os.path.join(HERE, name), "w", encoding="utf-8", newline="\n") as f:
        json.dump({"name": name[:-5], "allowInvincible": True, "steps": steps}, f, indent=1)


write("registry-target-gog.json", gog)
write("registry-target-steam.json", steam)
with open(os.path.join(HERE, "registry-target.json"), "w", encoding="utf-8", newline="\n") as f:
    json.dump({"card": "registry-target", "cases": [{
        "id": "registry-target",
        "purpose": "Each kind once outside the registry is replicated and aims as the target policy says, before and after a change of scene host",
        "gog": "registry-target-gog.json",
        "steam": "registry-target-steam.json",
    }]}, f, indent=1)
