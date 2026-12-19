"""Inventory of the enemies that appear during play, with two players: which of them HKMP tracks.

Some enemies are not in the room when it loads: a mother's young, a summoner's flies, the worms a Flukeman's corpse
lets out. Each room here holds one such source. Both knights enter, GOG as the scene host stands by the source,
and each copy records every body with health that appears while it watches. Where the young come out of a death,
the scene host then kills the sources and both copies watch again.

Every survey succeeds: the run only records what appeared and whether it was tracked, so that the fix covers what
the game actually spawns rather than a list written from memory.

Usage: python build.py   (writes spawn-inventory-gog.json, spawn-inventory-steam.json and spawn-inventory.json)
"""
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))

# Scene, gate, the source the scene host stands by, and the prefix of the sources killed afterwards, if any.
ROOMS = [
    ("Crossroads_19", "left1", "Hatcher", None),
    ("Deepnest_26", "left1", "Centipede Hatcher", None),
    ("Hive_01", "left1", "Hiveling Spawner", None),
    ("Waterways_08", "left1", "Flukeman", "Flukeman"),
    ("Fungus3_01", "left1", "Jellyfish", "Jellyfish"),
    ("Ruins1_31b", "right2", "Mage Balloon Spawner", None),
]
WATCH = 15
AFTER_KILL = 10


def step(action, timeout=None, **args):
    s = {"action": action, "args": {k: str(v) for k, v in args.items()}}
    if timeout:
        s["timeoutSeconds"] = timeout
    return s


gog = [step("resetSession", host="true"), step("waitForMenu"), step("traceModLog"), step("wait", seconds=3),
       step("hostServer", 90, slot=4, username="Gog"), step("getUp"), step("signal", name="si-hosted"),
       step("waitForSignal", 180, name="si-joined"), step("expectConnected", 30, others=1), step("keepInvincible")]
steam = [step("resetSession"), step("waitForMenu"), step("traceModLog"), step("waitForSignal", 180, name="si-hosted"),
         step("joinServer", 90, username="Steam"), step("getUp"), step("signal", name="si-joined"),
         step("expectConnected", 30, others=1), step("keepInvincible")]

for scene, gate, source, kill in ROOMS:
    k = f"si-{scene}"
    go = step("goToScene", 90, scene=scene, gate=gate)
    gog.extend([go, step("expectSceneHost", 30, value="true"), step("signal", name=f"{k}-host-in"),
                step("waitForSignal", 180, name=f"{k}-guest-in"), step("placeNear", 60, object=source), step("traceFsmStates", objects=source),
                step("signal", name=f"{k}-watch"), step("surveySpawns", WATCH + 30, copy="gog", seconds=WATCH)])
    steam.extend([step("waitForSignal", 240, name=f"{k}-host-in"), go, step("wait", seconds=2), step("joinPeer", 30),
                  step("signal", name=f"{k}-guest-in"), step("waitForSignal", 120, name=f"{k}-watch"),
                  step("surveySpawns", WATCH + 30, copy="steam", seconds=WATCH)])
    if kill:
        gog.extend([step("markSpawnBaseline"), step("signal", name=f"{k}-kill"), step("killEnemies", 20, prefix=kill, seconds=3, controller="none", watched="none"),
                    step("surveySpawns", AFTER_KILL + 30, copy="gog-after-kill", seconds=AFTER_KILL)])
        steam.extend([step("markSpawnBaseline"), step("waitForSignal", 120, name=f"{k}-kill"),
                      step("surveySpawns", AFTER_KILL + 30, copy="steam-after-kill", seconds=AFTER_KILL + 3)])
    gog.extend([step("signal", name=f"{k}-done-gog"), step("waitForSignal", 120, name=f"{k}-done")])
    steam.extend([step("signal", name=f"{k}-done"), step("waitForSignal", 120, name=f"{k}-done-gog")])

gog.append(step("keepInvincible", value="false"))
steam.append(step("keepInvincible", value="false"))


def write(name, steps):
    with open(os.path.join(HERE, name), "w", encoding="utf-8", newline="\n") as f:
        json.dump({"name": name[:-5], "allowInvincible": True, "steps": steps}, f, indent=1)


write("spawn-inventory-gog.json", gog)
write("spawn-inventory-steam.json", steam)
with open(os.path.join(HERE, "spawn-inventory.json"), "w", encoding="utf-8", newline="\n") as f:
    json.dump({"card": "spawn-inventory", "cases": [{
        "id": "spawn-inventory",
        "purpose": "Record every enemy that appears during play in rooms with a source of young, and whether HKMP tracks it",
        "gog": "spawn-inventory-gog.json",
        "steam": "spawn-inventory-steam.json",
    }]}, f, indent=1)
