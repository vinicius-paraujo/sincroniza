"""Target policy of ordinary enemies: the target is kept while another player is not clearly nearer, and it
survives a change of scene host.

GOG hosts and takes Crossroads_01; Steam joins. Both knights are invincible. The enemy is the Zombie Runner, which
chases the knight in its target variable.

  1. GOG stands by the runner, which must chase GOG's knight.
  2. Steam stands on GOG's knight. Neither player is clearly nearer, so the runner must keep chasing GOG.
  3. The scene host moves to Steam. Without the previous host's target, Steam would take its own knight, which is
     as near as GOG's; the runner must keep chasing GOG.
  4. GOG walks away. Steam is now clearly nearer, and the runner must switch to Steam's knight.

The same four checks run on two more types of the family, chosen for how they attack: the Spitter (Crossroads_19)
keeps its distance and spits, and the Mosquito (Fungus1_22) flies and charges.

A last case covers the death of the scene host. The server bars a dead host from running rooms and hands the
room over at once, while the dead knight stays in the room; the last target the dead host sent can be its own
knight.

  5. GOG hosts and the runner chases GOG; Steam stands on GOG's knight. GOG dies, and Steam takes the room. Within
     1 s of the take-over the runner must chase Steam's knight, and keep it for 4 s.

Usage: python build.py   (writes the scenario of each case and the manifest enemy-target.json)
"""
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
SCENE, GATE, ENEMY = "Crossroads_01", "left1", "Zombie Runner"
HOLD = 4
# The other player's knight, as Steam's copy names it.
REMOTE_KNIGHT = "Player Prefab"


def step(action, timeout=None, **args):
    s = {"action": action, "args": {k: str(v) for k, v in args.items()}}
    if timeout:
        s["timeoutSeconds"] = timeout
    return s


# The ordinary enemies checked by the first four steps: case id, signal prefix, room, door and object name.
CHASERS = [
    ("enemy-target", "et", SCENE, GATE, ENEMY),
    ("enemy-target-spitter", "es", "Crossroads_19", "left1", "Spitter"),
    ("enemy-target-mosquito", "em", "Fungus1_22", "left1", "Mosquito"),
]


def expect(expected, timeout, enemy=ENEMY):
    return step("expectEnemyTarget", timeout, enemy=enemy, expected=expected, hold=HOLD)


go = step("goToScene", 90, scene=SCENE, gate=GATE)
near = step("moveHeroTo", 30, target=ENEMY, offsetX=3)


def chase_case(p, scene, gate, enemy):
    go = step("goToScene", 90, scene=scene, gate=gate)
    near = step("moveHeroTo", 30, target=enemy, offsetX=3)
    gog = [
        step("resetSession", host="true"), step("waitForMenu"), step("traceModLog"), step("wait", seconds=3),
        step("hostServer", 90, slot=4, username="Gog"), step("getUp"), step("signal", name=f"{p}-hosted"),
        step("waitForSignal", 180, name=f"{p}-joined"), step("expectConnected", 30, others=1), step("showHitboxes"),
        go, step("expectSceneHost", 30, value="true"), step("keepInvincible"), near,
        expect("local", 20, enemy), step("signal", name=f"{p}-host-chased"),
        step("waitForSignal", 180, name=f"{p}-guest-in"),
        # A switch inside the hold restarts it, so the timeout leaves no room for one.
        expect("local", HOLD + 2, enemy), step("screenshot", name="kept-gog"),
        step("forceHandover", seed=1, min=0.2, max=0.3, count=1), step("expectSceneHost", 30, value="false"),
        step("stopHandovers"), step("signal", name=f"{p}-handed-over"),
        step("waitForSignal", 60, name=f"{p}-continued"),
        step("moveHeroTo", 30, target=enemy, offsetX=25), step("signal", name=f"{p}-left"),
        step("waitForSignal", 60, name=f"{p}-switched"), step("keepInvincible", value="false"),
    ]
    steam = [
        step("resetSession"), step("waitForMenu"), step("traceModLog"), step("waitForSignal", 180, name=f"{p}-hosted"),
        step("joinServer", 90, username="Steam"), step("getUp"), step("signal", name=f"{p}-joined"),
        step("expectConnected", 30, others=1), step("showHitboxes"),
        step("waitForSignal", 180, name=f"{p}-host-chased"), go, step("wait", seconds=2), step("joinPeer", 30),
        # Steam stands on GOG's knight, so neither is nearer however the enemy moves between them.
        step("keepInvincible"), step("moveHeroTo", 30, target=REMOTE_KNIGHT), step("signal", name=f"{p}-guest-in"),
        step("waitForSignal", 60, name=f"{p}-handed-over"), step("expectSceneHost", 30, value="true"),
        expect("remote", HOLD + 2, enemy), step("screenshot", name="continued-steam"), step("signal", name=f"{p}-continued"),
        step("waitForSignal", 60, name=f"{p}-left"),
        expect("local", 20, enemy), step("screenshot", name="switched-steam"), step("signal", name=f"{p}-switched"),
        step("keepInvincible", value="false"),
    ]
    return gog, steam


death_gog = [
    step("resetSession", host="true"), step("waitForMenu"), step("traceModLog"), step("wait", seconds=3),
    step("hostServer", 90, slot=4, username="Gog"), step("getUp"), step("signal", name="ed-hosted"),
    step("waitForSignal", 180, name="ed-joined"), step("expectConnected", 30, others=1), step("showHitboxes"),
    go, step("expectSceneHost", 30, value="true"), step("keepInvincible"), near,
    expect("local", 20), step("signal", name="ed-host-chased"),
    step("waitForSignal", 180, name="ed-watching"),
    step("keepInvincible", value="false"), step("die", 30), step("expectSceneHost", 30, value="false"),
    step("waitForSignal", 60, name="ed-checked"),
]
death_steam = [
    step("resetSession"), step("waitForMenu"), step("traceModLog"), step("waitForSignal", 180, name="ed-hosted"),
    step("joinServer", 90, username="Steam"), step("getUp"), step("signal", name="ed-joined"),
    step("expectConnected", 30, others=1), step("showHitboxes"),
    step("waitForSignal", 180, name="ed-host-chased"), go, step("wait", seconds=2), step("joinPeer", 30),
    step("keepInvincible"), step("moveHeroTo", 30, target=REMOTE_KNIGHT),
    # The check starts before the take-over, so it measures the time from the moment Steam hosts the room.
    step("signal", name="ed-watching"),
    step("expectEnemyTarget", 60, enemy=ENEMY, expected="local", hold=HOLD, within=1),
    step("screenshot", name="after-death-steam"), step("signal", name="ed-checked"),
    step("keepInvincible", value="false"),
]


def write(name, steps):
    with open(os.path.join(HERE, name), "w", encoding="utf-8", newline="\n") as f:
        json.dump({"name": name[:-5], "allowInvincible": True, "steps": steps}, f, indent=1)


for case_id, p, scene, gate, enemy in CHASERS:
    case_gog, case_steam = chase_case(p, scene, gate, enemy)
    write(f"{case_id}-gog.json", case_gog)
    write(f"{case_id}-steam.json", case_steam)
write("enemy-target-death-gog.json", death_gog)
write("enemy-target-death-steam.json", death_steam)
with open(os.path.join(HERE, "enemy-target.json"), "w", encoding="utf-8", newline="\n") as f:
    json.dump({"card": "enemy-target", "cases": [*[{
        "id": case_id,
        "purpose": f"{enemy} keeps its target between players at similar distances and after a change of scene host",
        "gog": f"{case_id}-gog.json",
        "steam": f"{case_id}-steam.json",
    } for case_id, _, _, _, enemy in CHASERS], {
        "id": "enemy-target-death",
        "purpose": "An ordinary enemy leaves the target of a scene host that died, as soon as the room is taken over",
        "gog": "enemy-target-death-gog.json",
        "steam": "enemy-target-death-steam.json",
    }]}, f, indent=1)
