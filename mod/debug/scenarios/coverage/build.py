"""Enemy coverage survey over a sample of rooms that holds every family.

GOG hosts the session and enters each room first, so it is the room's scene host; Steam follows and stands beside
it. After a few seconds, so spawners have made their children, both copies write one line per enemy to
coverage/<scene>-<copy>.jsonl and take a screenshot with the hitbox outlines shown. The first run is the card's
baseline; docs/ferramentas/levantamento-inimigos/comparar_cobertura.py compares it with the game files.

Writes coverage-gog.json, coverage-steam.json and coverage.json (the manifest for run-card-tests.ps1).
"""
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))

# Each room with a door checked in the game files and the families it brings.
ROOMS = [
    ("Crossroads_01", "left1"),       # patrol only (Crawler, Climber); machine variable (Buzzer)
    ("Crossroads_19", "left1"),       # machine variable (Hatcher and its children, placed in the room)
    ("Fungus2_11", "top1"),           # alert range (Mushroom Turret)
    ("Fungus1_22", "left1"),          # alert range (Plant Trap, Moss Walker)
    ("Abyss_20", "top1"),             # alert range (Mawlek Turret)
    ("Fungus1_12", "right1"),         # component (Acid Walker)
    ("Deepnest_East_04", "left1"),    # component (Blow Fly)
    ("Fungus2_14", "right1"),         # machine variable (Gate Mantis, registered through "Mantis")
    ("Crossroads_45", "left1"),       # unregistered (Zombie Myla, present only later in the story)
    ("RestingGrounds_10", "left1"),   # controller run on every copy (Grave Zombie)
    ("Waterways_08", "left1"),        # unregistered chasers (fluke_baby_01 to 03)
    ("Fungus3_26", "left1"),          # spawned: an Ooma leaves its core when it dies
]
# Steps the scene host runs before the survey, so what a room makes during play is there to be surveyed.
BEFORE_SURVEY = {
    "Fungus3_26": [("killEnemies", 30, {"prefix": "Jellyfish", "seconds": 1, "controller": "none", "watched": "none"}),
                   ("wait", None, {"seconds": 3})],
}
SETTLE_SECONDS = 5


def step(action, timeout=None, **args):
    s = {"action": action, "args": {k: str(v) for k, v in args.items()}}
    if timeout:
        s["timeoutSeconds"] = timeout
    return s


gog = [step("resetSession", host="true"), step("waitForMenu"), step("traceScenes"), step("traceModLog"), step("wait", seconds=3),
       step("hostServer", 90, slot=4, username="Gog"), step("getUp"), step("signal", name="cv-hosted"),
       step("waitForSignal", 180, name="cv-joined"), step("expectConnected", 30, others=1), step("showHitboxes")]
steam = [step("resetSession"), step("waitForMenu"), step("traceScenes"), step("traceModLog"), step("waitForSignal", 180, name="cv-hosted"),
         step("joinServer", 90, username="Steam"), step("getUp"), step("signal", name="cv-joined"),
         step("expectConnected", 30, others=1), step("showHitboxes")]

for scene, gate in ROOMS:
    k = f"cv-{scene}"
    go = step("goToScene", 90, scene=scene, gate=gate)
    # GOG enters first and takes the room; Steam follows once GOG is its host.
    gog.extend([go, step("expectSceneHost", 30, value="true"), step("signal", name=f"{k}-host-in"),
                step("waitForSignal", 180, name=f"{k}-guest-in"), step("wait", seconds=SETTLE_SECONDS),
                *[step(action, timeout, **args) for action, timeout, args in BEFORE_SURVEY.get(scene, [])],
                step("surveyCoverage", 30, copy="gog"), step("screenshot", name=f"{scene}-gog"), step("signal", name=f"{k}-surveyed")])
    steam.extend([step("waitForSignal", 180, name=f"{k}-host-in"), go, step("wait", seconds=2), step("joinPeer", 30),
                  step("signal", name=f"{k}-guest-in"), step("waitForSignal", 120, name=f"{k}-surveyed"),
                  step("surveyCoverage", 30, copy="steam"), step("screenshot", name=f"{scene}-steam"), step("signal", name=f"{k}-done")])
    gog.append(step("waitForSignal", 120, name=f"{k}-done"))


def write(name, steps):
    with open(os.path.join(HERE, name), "w", encoding="utf-8", newline="\n") as f:
        json.dump({"name": name[:-5], "allowInvincible": True, "steps": steps}, f, indent=1)


write("coverage-gog.json", gog)
write("coverage-steam.json", steam)
with open(os.path.join(HERE, "coverage.json"), "w", encoding="utf-8", newline="\n") as f:
    json.dump({"card": "coverage", "cases": [{
        "id": "coverage",
        "purpose": "Family, replication and aim of every enemy in a sample of rooms that holds every family",
        "gog": "coverage-gog.json",
        "steam": "coverage-steam.json",
    }]}, f, indent=1)
