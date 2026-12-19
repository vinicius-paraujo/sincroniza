"""The Flukemarm's flies, replicated and aiming at the nearest knight, before and after a host change.

The flies wait in the room as spawners and the Flukemarm sends them out during the fight, which is in the boss
catalog: both knights challenge it, the fight starts once both are in, and after a while each copy surveys the room
with the target policy, GOG as the scene host and then Steam once the role has moved to it.

Usage: python flukemarm.py   (writes flukemarm-gog.json, flukemarm-steam.json and flukemarm.json)
"""
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
SCENES = "Waterways_12, Waterways_12_boss"
FALSE = "flukeMotherDefeated, flukeMotherEncountered, killedFlukeMother"
INTS = "nailDamage=5, health=9, maxHealth=9, maxHealthBase=9"
KINDS = "Fluke Fly Spawner"
FIGHT_SECONDS = 15
WITHIN = 5


def step(action, timeout=None, **args):
    s = {"action": action, "args": {k: str(v) for k, v in args.items()}}
    if timeout:
        s["timeoutSeconds"] = timeout
    return s


def survey(copy, phase):
    return step("surveyCoverage", WITHIN + 20, copy=copy, phase=phase, policy="true", within=WITHIN, registered=KINDS)


challenge = [step("goToScene", 90, scene="Waterways_12", gate="right1"), step("keepInvincible"), step("regressionDialogue"),
             step("hitBoss", boss="Fluke Mother", fsm="Fluke Mother", readyState="Idle|Play Idle")]
gog = [step("resetSession", host="true"), step("waitForMenu"), step("traceModLog"), step("hostServer", 240, slot=4, username="Gog"),
       step("signal", name="fm-hosted"), step("waitForSignal", 240, name="fm-joined"), step("expectConnected", others=1),
       step("getUp", 60), step("prepareBossWorld", 60, scenes=SCENES, falseFields=FALSE, intFields=INTS, server="true"),
       step("signal", name="fm-prepared"), step("waitForSignal", 240, name="fm-steam-prepared"), *challenge,
       step("wait", seconds=1), step("expectWaitingAt", fight="flukemarm"), step("signal", name="fm-waiting"),
       step("expectFightActive", 180, fight="flukemarm", active="true"), step("showHitboxes"),
       step("wait", seconds=FIGHT_SECONDS), survey("gog", "before"), step("screenshot", name="flukemarm-before-gog"),
       step("forceHandover", seed=1, min=0.2, max=0.3, count=1), step("expectSceneHost", 30, value="false"),
       step("stopHandovers"), step("signal", name="fm-handed-over"), step("waitForSignal", 120, name="fm-done"),
       step("keepInvincible", value="false")]
steam = [step("resetSession"), step("waitForMenu"), step("traceModLog"), step("waitForSignal", 240, name="fm-hosted"),
         step("joinServer", 240, username="Steam"), step("signal", name="fm-joined"), step("expectConnected", others=1),
         step("getUp", 60), step("prepareBossWorld", 60, scenes=SCENES, falseFields=FALSE, intFields=INTS, server="true"),
         step("signal", name="fm-steam-prepared"), step("waitForSignal", 240, name="fm-prepared"),
         step("waitForSignal", 360, name="fm-waiting"), *challenge,
         step("expectFightActive", 180, fight="flukemarm", active="true"), step("showHitboxes"),
         step("waitForSignal", 180, name="fm-handed-over"), step("expectSceneHost", 30, value="true"),
         step("wait", seconds=2), survey("steam", "after"), step("screenshot", name="flukemarm-after-steam"),
         step("signal", name="fm-done"), step("keepInvincible", value="false")]


def write(name, steps):
    with open(os.path.join(HERE, name), "w", encoding="utf-8", newline="\n") as f:
        json.dump({"name": name[:-5], "allowInvincible": True, "steps": steps}, f, indent=1)


write("flukemarm-gog.json", gog)
write("flukemarm-steam.json", steam)
with open(os.path.join(HERE, "flukemarm.json"), "w", encoding="utf-8", newline="\n") as f:
    json.dump({"card": "spawn-target-flukemarm", "cases": [{
        "id": "flukemarm",
        "purpose": "The Flukemarm's flies are replicated and aim as the target policy says, before and after a change of scene host",
        "gog": "flukemarm-gog.json",
        "steam": "flukemarm-steam.json",
    }]}, f, indent=1)
