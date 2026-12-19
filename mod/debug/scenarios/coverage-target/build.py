"""Target policy of the machine variable family, with two players in each room of the coverage sample.

GOG hosts and enters each room first, so it is the room's scene host; Steam follows and stands on the enemy
farthest from GOG, so the two knights split the room. Both knights are invincible.

  1. GOG surveys the room with the target policy: every enemy of the family whose machines run must aim at a knight
     the policy would keep, that is the nearest one or one that no other player is clearly nearer than.
  2. The scene host moves to Steam, which surveys the room again with the same check.

An enemy whose machines are all off has chosen nothing yet and is reported as dormant, not checked. Each survey
reads the room again for a few seconds before it fails, as enemies choose every half second while they move.

Usage: python build.py   (writes coverage-target-gog.json, coverage-target-steam.json and coverage-target.json)
"""
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))

# The rooms of the coverage sample (scenarios/coverage/build.py).
ROOMS = [
    ("Crossroads_01", "left1"), ("Crossroads_19", "left1"), ("Fungus2_11", "top1"), ("Fungus1_22", "left1"),
    ("Abyss_20", "top1"), ("Fungus1_12", "right1"), ("Deepnest_East_04", "left1"), ("Fungus2_14", "right1"),
    ("Crossroads_45", "left1"), ("RestingGrounds_10", "left1"), ("Waterways_08", "left1"), ("Fungus3_26", "left1"),
]
SETTLE_SECONDS = 5
WITHIN = 5


def step(action, timeout=None, **args):
    s = {"action": action, "args": {k: str(v) for k, v in args.items()}}
    if timeout:
        s["timeoutSeconds"] = timeout
    return s


def survey(copy, phase):
    return step("surveyCoverage", WITHIN + 20, copy=copy, phase=phase, policy="true", within=WITHIN)


gog = [step("resetSession", host="true"), step("waitForMenu"), step("traceModLog"), step("wait", seconds=3),
       step("hostServer", 90, slot=4, username="Gog"), step("getUp"), step("signal", name="ct-hosted"),
       step("waitForSignal", 180, name="ct-joined"), step("expectConnected", 30, others=1), step("showHitboxes"),
       step("keepInvincible")]
steam = [step("resetSession"), step("waitForMenu"), step("traceModLog"), step("waitForSignal", 180, name="ct-hosted"),
         step("joinServer", 90, username="Steam"), step("getUp"), step("signal", name="ct-joined"),
         step("expectConnected", 30, others=1), step("showHitboxes"), step("keepInvincible")]

for scene, gate in ROOMS:
    k = f"ct-{scene}"
    go = step("goToScene", 90, scene=scene, gate=gate)
    gog.extend([go, step("expectSceneHost", 30, value="true"), step("signal", name=f"{k}-host-in"),
                step("waitForSignal", 180, name=f"{k}-guest-in"), step("wait", seconds=SETTLE_SECONDS),
                survey("gog", "before"), step("screenshot", name=f"{scene}-before-gog"),
                step("forceHandover", seed=1, min=0.2, max=0.3, count=1), step("expectSceneHost", 30, value="false"),
                step("stopHandovers"), step("signal", name=f"{k}-handed-over"), step("waitForSignal", 120, name=f"{k}-done")])
    steam.extend([step("waitForSignal", 180, name=f"{k}-host-in"), go, step("wait", seconds=2), step("joinPeer", 30),
                  step("moveToFarthestEnemy", 30), step("signal", name=f"{k}-guest-in"),
                  step("waitForSignal", 120, name=f"{k}-handed-over"), step("expectSceneHost", 30, value="true"),
                  step("wait", seconds=2), survey("steam", "after"), step("screenshot", name=f"{scene}-after-steam"),
                  step("signal", name=f"{k}-done")])

gog.append(step("keepInvincible", value="false"))
steam.append(step("keepInvincible", value="false"))


def write(name, steps):
    with open(os.path.join(HERE, name), "w", encoding="utf-8", newline="\n") as f:
        json.dump({"name": name[:-5], "allowInvincible": True, "steps": steps}, f, indent=1)


write("coverage-target-gog.json", gog)
write("coverage-target-steam.json", steam)
with open(os.path.join(HERE, "coverage-target.json"), "w", encoding="utf-8", newline="\n") as f:
    json.dump({"card": "coverage-target", "cases": [{
        "id": "coverage-target",
        "purpose": "Every running enemy of the machine variable family aims as the target policy says, before and after a change of scene host",
        "gog": "coverage-target-gog.json",
        "steam": "coverage-target-steam.json",
    }]}, f, indent=1)
