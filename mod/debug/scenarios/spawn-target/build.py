"""Enemies that appear during play, replicated and aiming at the nearest knight, before and after a host change.

The inventory found what each room lets out: a mother's young, flown out of the Aspid Mother or born of the
Centipede Hatcher, and what a death lets out, the halves of a Flukeman and an Ooma's young. Each survey requires
every body of those kinds to be replicated and to aim as the target policy says.

GOG hosts, enters each room first and stands by the source; Steam follows and stands on the enemy farthest from
GOG, so the two knights split the room. Both knights are invincible.

  1. Where the young come out of a death, the scene host kills the sources.
  2. After the young have had time to come out, GOG surveys the room with the target policy.
  3. The scene host moves to Steam, which surveys the room again with the same check.

Usage: python build.py   (writes spawn-target-gog.json, spawn-target-steam.json and spawn-target.json)
"""
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))

# Scene, gate, the source the scene host stands by, the prefix of the sources killed, if any, and the kinds that
# must be replicated. The kill is brief so that the halves a Flukeman leaves, named after it, stay alive.
ROOMS = [
    ("Crossroads_19", "left1", "Hatcher", None, "Hatcher Baby Spawner"),
    ("Deepnest_26", "left1", "Centipede Hatcher", None, "Baby Centipede Spawner"),
    ("Waterways_08", "left1", "Flukeman", "Flukeman", "Flukeman Top,Flukeman Bot"),
    ("Fungus3_01", "left1", "Jellyfish", "Jellyfish", "Lil Jellyfish"),
]
BROOD_SECONDS = 8
WITHIN = 5


def step(action, timeout=None, **args):
    s = {"action": action, "args": {k: str(v) for k, v in args.items()}}
    if timeout:
        s["timeoutSeconds"] = timeout
    return s


def survey(copy, phase, kinds):
    return step("surveyCoverage", WITHIN + 20, copy=copy, phase=phase, policy="true", within=WITHIN, registered=kinds)


gog = [step("resetSession", host="true"), step("waitForMenu"), step("traceModLog"), step("wait", seconds=3),
       step("hostServer", 90, slot=4, username="Gog"), step("getUp"), step("signal", name="st-hosted"),
       step("waitForSignal", 180, name="st-joined"), step("expectConnected", 30, others=1), step("showHitboxes"),
       step("keepInvincible")]
steam = [step("resetSession"), step("waitForMenu"), step("traceModLog"), step("waitForSignal", 180, name="st-hosted"),
         step("joinServer", 90, username="Steam"), step("getUp"), step("signal", name="st-joined"),
         step("expectConnected", 30, others=1), step("showHitboxes"), step("keepInvincible")]

for scene, gate, source, kill, kinds in ROOMS:
    k = f"st-{scene}"
    go = step("goToScene", 90, scene=scene, gate=gate)
    gog.extend([go, step("expectSceneHost", 30, value="true"), step("placeNear", 60, object=source),
                step("signal", name=f"{k}-host-in"), step("waitForSignal", 180, name=f"{k}-guest-in")])
    if kill:
        gog.append(step("killEnemies", 20, prefix=kill, seconds=0.2, controller="none", watched="none"))
    gog.extend([step("wait", seconds=BROOD_SECONDS), survey("gog", "before", kinds),
                step("screenshot", name=f"{scene}-before-gog"),
                step("forceHandover", seed=1, min=0.2, max=0.3, count=1), step("expectSceneHost", 30, value="false"),
                step("stopHandovers"), step("signal", name=f"{k}-handed-over"), step("waitForSignal", 120, name=f"{k}-done")])
    steam.extend([step("waitForSignal", 180, name=f"{k}-host-in"), go, step("wait", seconds=2), step("joinPeer", 30),
                  step("moveToFarthestEnemy", 30), step("signal", name=f"{k}-guest-in"),
                  step("waitForSignal", 120, name=f"{k}-handed-over"), step("expectSceneHost", 30, value="true"),
                  step("wait", seconds=2), survey("steam", "after", kinds), step("screenshot", name=f"{scene}-after-steam"),
                  step("signal", name=f"{k}-done")])

gog.append(step("keepInvincible", value="false"))
steam.append(step("keepInvincible", value="false"))


def write(name, steps):
    with open(os.path.join(HERE, name), "w", encoding="utf-8", newline="\n") as f:
        json.dump({"name": name[:-5], "allowInvincible": True, "steps": steps}, f, indent=1)


write("spawn-target-gog.json", gog)
write("spawn-target-steam.json", steam)
with open(os.path.join(HERE, "spawn-target.json"), "w", encoding="utf-8", newline="\n") as f:
    json.dump({"card": "spawn-target", "cases": [{
        "id": "spawn-target",
        "purpose": "Enemies that appear during play are replicated and aim as the target policy says, before and after a change of scene host",
        "gog": "spawn-target-gog.json",
        "steam": "spawn-target-steam.json",
    }]}, f, indent=1)
