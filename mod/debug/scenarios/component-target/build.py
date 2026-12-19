"""Enemies that read the knight outside their machines, seen by a player who is not the scene host.

GOG hosts and enters each room first, so it is the room's scene host, and stays at the door. Steam follows. Both
knights are invincible.

  1. Walker (Zombie Runner, Crossroads_01): Steam stands 3 units behind the walking husk, inside its range and in
     sight. The husk must turn to face Steam within 3 s on GOG's copy.
  2. Camera distance (Gruzzer, Crossroads_25): the Gruzzer waits in Initialise until a camera comes near, and GOG's
     door is about 60 units away. With Steam beside it, it must leave Initialise within 5 s.

Usage: python build.py   (writes component-target-gog.json, component-target-steam.json and component-target.json)
"""
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))


def step(action, timeout=None, **args):
    s = {"action": action, "args": {k: str(v) for k, v in args.items()}}
    if timeout:
        s["timeoutSeconds"] = timeout
    return s


gog = [step("resetSession", host="true"), step("waitForMenu"), step("traceModLog"), step("wait", seconds=3),
       step("hostServer", 90, slot=4, username="Gog"), step("getUp"), step("signal", name="ct-hosted"),
       step("waitForSignal", 180, name="ct-joined"), step("expectConnected", 30, others=1), step("showHitboxes"),
       step("keepInvincible"),
       # Walker
       step("goToScene", 90, scene="Crossroads_01", gate="left1"), step("expectSceneHost", 30, value="true"),
       step("wait", seconds=2), step("signal", name="ct-walker-in"), step("waitForSignal", 180, name="ct-walker-behind"),
       step("expectWalkerFacesRemote", 3, walker="Zombie Runner"), step("screenshot", name="walker-turned-gog"),
       step("signal", name="ct-walker-done"),
       # Camera distance
       step("goToScene", 90, scene="Crossroads_25", gate="left1"), step("expectSceneHost", 30, value="true"),
       step("wait", seconds=2), step("expectFsmState", 10, object="Fly", fsm="Bouncer Control", states="off, Initialise"),
       step("signal", name="ct-camera-in"), step("waitForSignal", 180, name="ct-camera-near"),
       step("expectFsmLeaves", 5, object="Fly", fsm="Bouncer Control", states="off, Initialise"),
       step("screenshot", name="gruzzer-woken-gog"), step("signal", name="ct-camera-done"),
       step("keepInvincible", value="false")]
steam = [step("resetSession"), step("waitForMenu"), step("traceModLog"), step("waitForSignal", 180, name="ct-hosted"),
         step("joinServer", 90, username="Steam"), step("getUp"), step("signal", name="ct-joined"),
         step("expectConnected", 30, others=1), step("showHitboxes"), step("keepInvincible"),
         step("waitForSignal", 180, name="ct-walker-in"), step("goToScene", 90, scene="Crossroads_01", gate="left1"),
         step("wait", seconds=2), step("moveBehindWalker", 30, walker="Zombie Runner", distance=3),
         step("signal", name="ct-walker-behind"), step("waitForSignal", 60, name="ct-walker-done"),
         step("waitForSignal", 180, name="ct-camera-in"), step("goToScene", 90, scene="Crossroads_25", gate="left1"),
         step("wait", seconds=2), step("moveHeroTo", 30, target="Fly", offsetX=2), step("signal", name="ct-camera-near"),
         step("waitForSignal", 60, name="ct-camera-done"), step("keepInvincible", value="false")]


def write(name, steps):
    with open(os.path.join(HERE, name), "w", encoding="utf-8", newline="\n") as f:
        json.dump({"name": name[:-5], "allowInvincible": True, "steps": steps}, f, indent=1)


write("component-target-gog.json", gog)
write("component-target-steam.json", steam)
with open(os.path.join(HERE, "component-target.json"), "w", encoding="utf-8", newline="\n") as f:
    json.dump({"card": "component-target", "cases": [{
        "id": "component-target",
        "purpose": "A walker turns to and a camera-woken enemy wakes for a player who is not the scene host",
        "gog": "component-target-gog.json",
        "steam": "component-target-steam.json",
    }]}, f, indent=1)
