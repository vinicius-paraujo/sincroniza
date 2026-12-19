"""Exploratory run of the Hollow Knight and the Radiance with two players, and a late arrival in the boss room.

Neither fight is in the boss catalog, so nothing holds the fight until every player is in. GOG hosts, enters the
room first and starts the fight as its scene host; Steam arrives a while later, as a player would. Both knights are
invincible, so the fight keeps running while it is observed.

  1. GOG enters, the fight starts, and after a while Steam enters.
  2. Each copy surveys the room and takes a screenshot; the survey records what every enemy aims at.
  3. The scene host moves to Steam, which surveys the room again.

Each survey checks the target policy: the boss must aim at the nearest knight, or at one no other player is clearly
nearer than.

Usage: python build.py   (writes final-bosses-gog.json, final-bosses-steam.json and final-bosses.json)
"""
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))

# Scene, how it is entered, the bosses whose states are traced, and the seconds the fight runs before the second
# player arrives. The Radiance's dream is entered as the game does it, through the Hollow Knight's room: loading the
# dream directly skips the fade and the wake-up it sets off, and leaves a black screen and a sleeping boss.
ROOMS = [
    ("Room_Final_Boss_Core", [("walk", 15, {"direction": "right", "seconds": 5, "through": "true"})], [("goToScene", 90, {"scene": "Room_Final_Boss_Core", "gate": "left1"})], "Hollow Knight Boss,Boss Control", 12),
    # The Radiance appears once the knight accepts the challenge at the prompt, as pressing up there does.
    ("Dream_Final_Boss", [("placeNear", 30, {"object": "Challenge Prompt Radiant"}),
                          ("driveFsm", 30, {"object": "Challenge Prompt Radiant", "fsm": "Challenge Start", "state": "Can Talk?"})],
                         [("driveFsm", 30, {"object": "Dream Enter", "fsm": "Control", "state": "Take Control",
                                       "variables": "To Scene=Dream_Final_Boss;Return Scene=Room_Final_Boss_Core"}),
                          ("wait", None, {"seconds": 8})], "Radiance,Absolute Radiance,Boss Control", 20),
]


def step(action, timeout=None, **args):
    s = {"action": action, "args": {k: str(v) for k, v in args.items()}}
    if timeout:
        s["timeoutSeconds"] = timeout
    return s


def survey(copy, phase):
    return step("surveyCoverage", 40, copy=copy, phase=phase, policy="true", within=5)


gog = [step("resetSession", host="true"), step("waitForMenu"), step("traceModLog"), step("traceScreen"), step("wait", seconds=3),
       step("hostServer", 90, slot=4, username="Gog"), step("getUp"), step("signal", name="fb-hosted"),
       step("waitForSignal", 180, name="fb-joined"), step("expectConnected", 30, others=1), step("showHitboxes"),
       step("keepInvincible"),
       # The fight in the Hollow Knight's room starts as a revisit once the chains are broken.
       step("setPlayerBool", field="unchainedHollowKnight", value="true")]
steam = [step("resetSession"), step("waitForMenu"), step("traceModLog"), step("traceScreen"), step("waitForSignal", 180, name="fb-hosted"),
         step("joinServer", 90, username="Steam"), step("getUp"), step("signal", name="fb-joined"),
         step("expectConnected", 30, others=1), step("showHitboxes"), step("keepInvincible"),
         step("setPlayerBool", field="unchainedHollowKnight", value="true")]

for scene, start, entry, bosses, head_start in ROOMS:
    k = f"fb-{scene}"
    go = [step(action, timeout, **args) for action, timeout, args in entry]
    trace = step("traceFsmStates", objects=bosses)
    gog.extend([*go, trace, step("expectSceneHost", 30, value="true"),
                # The scene host starts the fight: the Hollow Knight's revisit wakes when the knight reaches the
                # middle of the arena.
                *[step(action, timeout, **args) for action, timeout, args in start],
                step("wait", seconds=head_start), step("screenshot", name=f"{scene}-alone-gog"),
                step("signal", name=f"{k}-host-in"), step("waitForSignal", 180, name=f"{k}-guest-in"),
                step("wait", seconds=4), survey("gog", "before"), step("screenshot", name=f"{scene}-both-gog"),
                step("forceHandover", seed=1, min=0.2, max=0.3, count=1), step("expectSceneHost", 30, value="false"),
                step("stopHandovers"), step("signal", name=f"{k}-handed-over"),
                step("waitForSignal", 120, name=f"{k}-done"), step("screenshot", name=f"{scene}-end-gog")])
    steam.extend([step("waitForSignal", 240, name=f"{k}-host-in"), *go, trace, step("screenshot", name=f"{scene}-arrival-steam"),
                  # In the dream the knight arrives on the arena's edge, and walking would drop it into the void below.
                  *([step("walk", 10, direction="right", seconds=2, through="true")] if scene == "Room_Final_Boss_Core" else []),
                  step("signal", name=f"{k}-guest-in"),
                  *[x for i in range(1, 5) for x in (step("wait", seconds=1), step("screenshot", name=f"{scene}-late-{i}-steam"))], step("screenshot", name=f"{scene}-both-steam"),
                  step("waitForSignal", 120, name=f"{k}-handed-over"), step("expectSceneHost", 30, value="true"),
                  step("wait", seconds=4), survey("steam", "after"), step("screenshot", name=f"{scene}-after-steam"),
                  step("signal", name=f"{k}-done")])

gog.append(step("keepInvincible", value="false"))
steam.append(step("keepInvincible", value="false"))


def write(name, steps):
    with open(os.path.join(HERE, name), "w", encoding="utf-8", newline="\n") as f:
        json.dump({"name": name[:-5], "allowInvincible": True, "steps": steps}, f, indent=1)


write("final-bosses-gog.json", gog)
write("final-bosses-steam.json", steam)
with open(os.path.join(HERE, "final-bosses.json"), "w", encoding="utf-8", newline="\n") as f:
    json.dump({"card": "final-bosses", "cases": [{
        "id": "final-bosses",
        "purpose": "Observe the Hollow Knight and the Radiance with a player arriving after the fight starts, before and after a change of scene host",
        "gog": "final-bosses-gog.json",
        "steam": "final-bosses-steam.json",
    }]}, f, indent=1)
