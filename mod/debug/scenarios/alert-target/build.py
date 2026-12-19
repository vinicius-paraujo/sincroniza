"""Alert ranges seen by a player who is not the scene host, one enemy per way of reading the range.

GOG hosts and enters each room first, so it is the room's scene host, and stays at the door, out of the enemy's
range and sight. Steam follows and stands by the enemy. Both knights are invincible.

  1. Before Steam comes near, the enemy sleeps in its resting state on GOG's copy.
  2. With only Steam in range, the enemy must leave its resting state within 5 s.
  3. An enemy that aims through a target variable must then chase Steam's knight on GOG's copy, and keep it 4 s.
  4. The scene host moves to Steam, still in range. The enemy must keep chasing Steam's knight on Steam's copy.

Turrets aim at no knight, so only their waking is checked.

Usage: python build.py   (writes alert-target-gog.json, alert-target-steam.json and alert-target.json)
"""
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
HOLD = 4
WAKE_SECONDS = 5

# Room, door, enemy object, machine, resting states, whether it aims through the target variable, and how the
# machine reads the range.
ENEMIES = [
    ("Crossroads_01", "left1", "Zombie Runner", "Zombie Swipe", "Ready", True),        # CheckAlertRange + GetCanSeeHero
    ("Crossroads_19", "left1", "Spitter", "spitter", "Idle", True),                    # CheckAlertRangeByName + CheckCanSeeHero
    ("Fungus1_22", "left1", "Mosquito", "Mozzie", "Idle", True),                       # CheckAlertRange + CheckCanSeeHero
    ("Fungus1_10", "left1", "Moss Charger", "Mossy Control", "Hidden", True),          # CheckAlertRange alone
    ("Fungus2_11", "top1", "Mushroom Turret", "Shroom Turret", "Dormant", False),      # trigger child sending HERO ENTER
    ("Abyss_20", "top1", "Mawlek Turret Ceiling", "Mawlek Turret", "Idle", False),     # trigger child sending HERO ENTER
]


def step(action, timeout=None, **args):
    s = {"action": action, "args": {k: str(v) for k, v in args.items()}}
    if timeout:
        s["timeoutSeconds"] = timeout
    return s


gog = [step("resetSession", host="true"), step("waitForMenu"), step("traceModLog"), step("wait", seconds=3),
       step("hostServer", 90, slot=4, username="Gog"), step("getUp"), step("signal", name="at-hosted"),
       step("waitForSignal", 180, name="at-joined"), step("expectConnected", 30, others=1), step("showHitboxes"),
       step("keepInvincible")]
steam = [step("resetSession"), step("waitForMenu"), step("traceModLog"), step("waitForSignal", 180, name="at-hosted"),
         step("joinServer", 90, username="Steam"), step("getUp"), step("signal", name="at-joined"),
         step("expectConnected", 30, others=1), step("showHitboxes"), step("keepInvincible")]

for scene, gate, enemy, fsm, resting, aims in ENEMIES:
    k = f"at-{scene}"
    go = step("goToScene", 90, scene=scene, gate=gate)
    gog.extend([go, step("expectSceneHost", 30, value="true"), step("wait", seconds=2),
                step("expectFsmState", 10, object=enemy, fsm=fsm, states=resting), step("signal", name=f"{k}-host-in"),
                step("waitForSignal", 180, name=f"{k}-near"),
                step("expectFsmLeaves", WAKE_SECONDS, object=enemy, fsm=fsm, states=resting),
                step("screenshot", name=f"{scene}-woken-gog")])
    if aims:
        gog.append(step("expectEnemyTarget", HOLD + 6, enemy=enemy, expected="remote", hold=HOLD))
    gog.extend([step("forceHandover", seed=1, min=0.2, max=0.3, count=1), step("expectSceneHost", 30, value="false"),
                step("stopHandovers"), step("signal", name=f"{k}-handed-over"), step("waitForSignal", 120, name=f"{k}-done")])
    steam.extend([step("waitForSignal", 180, name=f"{k}-host-in"), go, step("wait", seconds=2),
                  step("moveHeroTo", 30, target=enemy, offsetX=2), step("signal", name=f"{k}-near"),
                  step("waitForSignal", 120, name=f"{k}-handed-over"), step("expectSceneHost", 30, value="true")])
    if aims:
        steam.append(step("expectEnemyTarget", HOLD + 6, enemy=enemy, expected="local", hold=HOLD))
    steam.extend([step("screenshot", name=f"{scene}-after-steam"), step("signal", name=f"{k}-done")])

gog.append(step("keepInvincible", value="false"))
steam.append(step("keepInvincible", value="false"))


def write(name, steps):
    with open(os.path.join(HERE, name), "w", encoding="utf-8", newline="\n") as f:
        json.dump({"name": name[:-5], "allowInvincible": True, "steps": steps}, f, indent=1)


write("alert-target-gog.json", gog)
write("alert-target-steam.json", steam)
with open(os.path.join(HERE, "alert-target.json"), "w", encoding="utf-8", newline="\n") as f:
    json.dump({"card": "alert-target", "cases": [{
        "id": "alert-target",
        "purpose": "An enemy woken by a player who is not the scene host chases that player, also after a change of scene host",
        "gog": "alert-target-gog.json",
        "steam": "alert-target-steam.json",
    }]}, f, indent=1)
