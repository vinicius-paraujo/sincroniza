"""Common enemies under changes of scene host: one room per kind of enemy whose initialization depends on where its
body is.

GOG runs the server and hosts the room first; Steam joins. Both knights stand in the room, invincible, and GOG's
stands within reach of one enemy so it wakes and attacks, while the others of its kind stay as the room left them.

  control-N   the room keeps its first host; the scene host keeps its survey as the room's control
  rapid-N     bursts of five changes of host 0.2 to 0.5 s apart, then 4 s of quiet, for 60 s

After the changes stop, both copies survey the enemies of the kind for 20 s and compare: one active object per
entity, the same bodies, scales, loose parts and number of enemies on both copies, the entities and parts the
control had, and the states required of the kind. A real nail strike must then take health.

Usage: python build.py [control|rapid|pilot|<kind>]   (writes the scenario pairs and <batch>.json)
"""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
REFERENCE = os.path.join(HERE, "reference")

# kinds: names of the enemy objects, without the room's numbering.
# parts: loose parts drawn on every copy; logic: parts only the running original uses.
# near: the enemy GOG's knight stands by; strike: the enemy struck at the end (None for one without health).
# require: states each copy pair must see after the changes, filled from the controls.
ROOMS = [
    {"id": "turret", "scene": "Abyss_20", "gate": "top1", "kinds": ["Mawlek Turret", "Mawlek Turret Ceiling"],
     "near": "Mawlek Turret (1)", "strike": "Mawlek Turret (1)",
     "require": ["Mawlek Turret=Fire Left|Mawlek Turret=Fire Right"]},
    # The turrets take their cover and the ground under them out of the body when they start. One fires at a
    # knight between 4 and 12 away and hides from a closer one, invincible, so no nail strike reaches it.
    {"id": "gulka", "scene": "Fungus1_12", "gate": "right1", "kinds": ["Plant Turret", "Plant Turret Right"],
     "parts": ["Cover", "Under"], "near": "Plant Turret Right", "offsetX": 7, "strike": None,
     "require": ["Plant Turret=Fire"]},
    # A balloon hides until a knight enters its spawn range, 4.8 wide on each side, and waits while one stands in
    # its saver, 3.45 around it; GOG's knight stands between the two by the lowest balloon.
    {"id": "balloon", "scene": "Abyss_19", "gate": "right1", "kinds": ["Parasite Balloon"],
     "near": "Parasite Balloon (1)", "offsetX": 4.2, "strike": "Parasite Balloon (1)",
     "require": ["Control=Chase - In Sight"]},
    # The chargers take their attack range and the grass that shows it out of the body when they start. They are
    # not struck: the strike waits for a state read on the copy's own machine, which on a replica does not follow
    # the host, so it never fires once GOG stops being host. The Greenpath Hornet who runs through the room is left
    # behind, as after her first sighting.
    {"id": "moss", "scene": "Fungus1_10", "gate": "left1", "kinds": ["Moss Charger"], "parts": ["Range Grass"],
     "logic": ["Attack Range"], "near": "Moss Charger (1)", "offsetX": -3, "strike": None,
     "intFields": "hornetGreenpath=4",
     "require": ["Mossy Control=Emerge", "Mossy Control=Charge", "Mossy Control=Submerge"]},
    # The Soul Twister aims its teleport from a point it leaves at the room's origin; a range it takes out of its body
    # on its first frame tells it whether a knight is still around.
    {"id": "mage", "scene": "Ruins1_25", "gate": "left2", "kinds": ["Mage"], "logic": ["Zero Point", "Roam Range"],
     "near": "Mage", "offsetX": 3, "strike": "Mage", "require": ["Mage=Tele Line", "Mage=Fire"]},
    # Enemies driven by components that hold to the surface they stand on.
    {"id": "tiktik", "scene": "Crossroads_03", "gate": "left2", "kinds": ["Climber"], "strike": "Climber 1",
     "require": ["Body=Moving"]},
    {"id": "ambloom", "scene": "Fungus2_11", "gate": "top1", "kinds": ["Fung Crawler"], "strike": "Fung Crawler",
     "require": ["Body=Moving", "Body=Turn"]},
    {"id": "creeper", "scene": "Abyss_12", "gate": "right1", "kinds": ["Abyss Crawler"], "strike": "Abyss Crawler",
     "require": ["Body=Moving", "Body=Turn"]},
    # Garpedes have no health; they are judged by their burrowing alone.
    {"id": "garpede", "scene": "Deepnest_44", "gate": "top1", "kinds": ["Big Centipede"], "strike": None,
     "require": ["Body=Hidden", "Body=Shown", "Body=Moving"]},
]

SURVEY_SECONDS = 20
BURST_SECONDS = 60


def step(action, timeout=None, phase=None, **args):
    s = {"action": action, "args": {k: str(v) for k, v in args.items()}}
    if timeout:
        s["timeoutSeconds"] = timeout
    if phase:
        s["phase"] = phase
    return s


def joined(names):
    return ", ".join(names)


def survey(room, k, side, control):
    parts = room.get("parts", []) + room.get("logic", [])
    args = {"kinds": joined(room["kinds"]), "parts": joined(parts), "seconds": SURVEY_SECONDS, "name": f"{k}-{side}"}
    if control:
        args["reference"] = os.path.join(REFERENCE, room["id"] + ".json")
    other = "steam" if side == "gog" else "gog"
    compare = {"mine": f"{k}-{side}", "theirs": f"{k}-{other}", "parts": joined(room.get("parts", [])),
               "logicParts": joined(room.get("logic", [])), "require": joined(room.get("require", [])), "tolerance": 1}
    # The control is the reference itself; only the cases with changes of host are judged against it.
    if not control:
        compare["reference"] = os.path.join(REFERENCE, room["id"] + ".json")
    return [step("surveyEnemies", SURVEY_SECONDS + 30, **args), step("compareEnemies", 60, **compare)]


def strike(room):
    if room["strike"] is None:
        return []
    name = room["strike"]
    ready = {"ready": room["strikeReady"]} if "strikeReady" in room else {}
    return [step("recordEnemy", 30, enemy=name), step("nailStrike", 30, "act", enemy=name, **ready),
            step("expectEnemy", 15, enemy=name, kind="lower")]


def case(room, kind, n, seed=None):
    k = f"{room['id']}-{kind}-{n}"
    sig = lambda name: f"{k}-{name}"
    control = kind == "control"
    arm = {"slot": 4, "scene": "Town", "gate": "bot1"}
    if "intFields" in room:
        arm["intFields"] = room["intFields"]
    go = step("goToScene", 90, "arrange", scene=room["scene"], gate=room["gate"])
    watch = step("watchHandovers", bosses=room["strike"] or room.get("near") or room["kinds"][0])
    near = [step("moveHeroTo", 30, "arrange", target=room["near"], offsetX=room.get("offsetX", 0))] if "near" in room else []
    burst = [] if control else [step("forceHandover", seed=seed, min=0.2, max=0.5, burst=5, pause=4)]
    gog = [
        step("resetSession", host="true"), step("waitForMenu"), step("wait", seconds=3),
        step("armNextLoad", phase="arrange", **arm),
        step("hostServer", 90, "arrange", slot=4, username="Gog"), step("getUp", phase="arrange"), step("wait", seconds=1),
        step("signal", name=sig("hosted")), step("waitForSignal", 180, name=sig("joined")), step("expectConnected", others=1),
        watch, go, step("expectSceneHost", 90, value="true"), step("keepInvincible", phase="arrange"),
    ] + near + [
        step("signal", name=sig("in")), step("waitForSignal", 180, name=sig("guest-in")),
    ] + burst + [
        step("wait", BURST_SECONDS + 30, "act", seconds=BURST_SECONDS),
        step("stopHandovers"), step("signal", name=sig("stopped")),
    ] + survey(room, k, "gog", control) + strike(room) + [
        step("keepInvincible", value="false"), step("handoverVerdict"), step("waitForSignal", 120, name=sig("done")),
    ]
    steam = [
        step("resetSession"), step("waitForMenu"), step("waitForSignal", 90, name=sig("hosted")),
        step("joinServer", 90, "arrange", username="Steam"), step("wait", seconds=1),
        step("expectConnected", others=1), step("signal", name=sig("joined")),
        watch, step("waitForSignal", 180, name=sig("in")),
        # With handovers the guest also hosts the room, and enemies attack the host's own knight: the guest stands
        # where the host does, or an enemy that attacks only nearby knights would idle whenever the guest hosts.
        go, step("keepInvincible", phase="arrange"),
    ] + ([] if control else near) + [
        step("wait", seconds=2), step("signal", name=sig("guest-in")),
        step("waitForSignal", BURST_SECONDS + 120, name=sig("stopped")),
    ] + survey(room, k, "steam", control) + [
        # Waits while GOG strikes, so the room keeps both knights until the case ends.
        step("wait", seconds=20),
        step("keepInvincible", value="false"), step("handoverVerdict"), step("signal", name=sig("done")),
    ]
    for side, steps in (("gog", gog), ("steam", steam)):
        with open(os.path.join(HERE, f"{k}-{side}.json"), "w", encoding="utf-8") as out:
            json.dump({"name": f"{k}-{side}", "allowInvincible": True, "steps": steps}, out, indent=1)
    return {"id": k, "gog": f"{k}-gog.json", "steam": f"{k}-steam.json"}


MANUAL_SECONDS = 600


def manual(room, seed=1):
    """The room under bursts of handovers for ten minutes, with GOG's knight left to the player."""
    k = f"{room['id']}-manual-{seed}"
    sig = lambda name: f"{k}-{name}"
    arm = {"slot": 4, "scene": "Town", "gate": "bot1"}
    if "intFields" in room:
        arm["intFields"] = room["intFields"]
    go = step("goToScene", 90, "arrange", scene=room["scene"], gate=room["gate"])
    watch = step("watchHandovers", bosses=room["strike"] or room.get("near") or room["kinds"][0])
    near = [step("moveHeroTo", 30, "arrange", target=room["near"], offsetX=room.get("offsetX", 0))] if "near" in room else []
    gog = [
        step("resetSession", host="true"), step("waitForMenu"), step("wait", seconds=3),
        step("armNextLoad", phase="arrange", **arm),
        step("hostServer", 90, "arrange", slot=4, username="Gog"), step("getUp", phase="arrange"), step("wait", seconds=1),
        step("signal", name=sig("hosted")), step("waitForSignal", 180, name=sig("joined")), step("expectConnected", others=1),
        watch, go, step("expectSceneHost", 90, value="true"), step("keepInvincible", phase="arrange"),
    ] + near + [
        step("freeKnight"), step("signal", name=sig("in")), step("waitForSignal", 180, name=sig("guest-in")),
        step("forceHandover", seed=seed, min=0.2, max=0.5, burst=5, pause=4),
        # The player strikes and watches the room meanwhile; closing the game ends the case.
        step("wait", MANUAL_SECONDS + 30, "act", seconds=MANUAL_SECONDS),
        step("stopHandovers"), step("signal", name=sig("stopped")),
        step("keepInvincible", value="false"), step("handoverVerdict"), step("waitForSignal", 120, name=sig("done")),
    ]
    steam = [
        step("resetSession"), step("waitForMenu"), step("waitForSignal", 90, name=sig("hosted")),
        step("joinServer", 90, "arrange", username="Steam"), step("wait", seconds=1),
        step("expectConnected", others=1), step("signal", name=sig("joined")),
        watch, step("waitForSignal", 180, name=sig("in")),
        go, step("keepInvincible", phase="arrange"),
    ] + near + [
        step("wait", seconds=2), step("signal", name=sig("guest-in")),
        step("waitForSignal", MANUAL_SECONDS + 120, name=sig("stopped")),
        step("keepInvincible", value="false"), step("handoverVerdict"), step("signal", name=sig("done")),
    ]
    for side, steps in (("gog", gog), ("steam", steam)):
        with open(os.path.join(HERE, f"{k}-{side}.json"), "w", encoding="utf-8") as out:
            json.dump({"name": f"{k}-{side}", "allowInvincible": True, "steps": steps}, out, indent=1)
    return {"id": k, "gog": f"{k}-gog.json", "steam": f"{k}-steam.json"}


def frames():
    """Frame rate of the scene host in the Tiktiks' room and in another, offline and then with Steam in the room."""
    k = "frames-1"
    sig = lambda name: f"{k}-{name}"
    rooms = [("Crossroads_03", "left2"), ("Fungus2_11", "top1")]
    measure = lambda: [s for scene, gate in rooms for s in (step("goToScene", 90, "arrange", scene=scene, gate=gate),
                                                            step("wait", seconds=3), step("measureFrames", 30, seconds=15))]
    gog = [
        step("resetSession", host="true"), step("waitForMenu"), step("wait", seconds=3),
        step("armNextLoad", phase="arrange", slot=4, scene="Town", gate="bot1"), step("loadSave", 90, "arrange", slot=4),
        step("getUp", phase="arrange"),
    ] + measure() + [
        step("resetSession", host="true"), step("waitForMenu"), step("wait", seconds=3),
        step("armNextLoad", phase="arrange", slot=4, scene="Town", gate="bot1"),
        step("hostServer", 90, "arrange", slot=4, username="Gog"), step("getUp", phase="arrange"),
        step("signal", name=sig("hosted")), step("waitForSignal", 180, name=sig("joined")),
    ] + [x for scene, gate in rooms for x in (
        step("goToScene", 90, "arrange", scene=scene, gate=gate), step("signal", name=sig(scene)),
        step("wait", seconds=5), step("measureFrames", 30, seconds=15), step("waitForSignal", 60, name=sig(scene + "-done")))]
    steam = [
        step("resetSession"), step("waitForMenu"), step("waitForSignal", 400, name=sig("hosted")),
        step("joinServer", 90, "arrange", username="Steam"), step("wait", seconds=1), step("signal", name=sig("joined")),
    ] + [x for scene, gate in rooms for x in (
        step("waitForSignal", 120, name=sig(scene)), step("goToScene", 90, "arrange", scene=scene, gate=gate),
        step("measureFrames", 30, seconds=15), step("signal", name=sig(scene + "-done")))]
    for side, steps in (("gog", gog), ("steam", steam)):
        with open(os.path.join(HERE, f"{k}-{side}.json"), "w", encoding="utf-8") as out:
            json.dump({"name": f"{k}-{side}", "steps": steps}, out, indent=1)
    return {"id": k, "gog": f"{k}-gog.json", "steam": f"{k}-steam.json"}


def main():
    batch = sys.argv[1] if len(sys.argv) > 1 else "control"
    by_id = {room["id"]: room for room in ROOMS}
    batches = {
        "control": lambda: [case(room, "control", 1) for room in ROOMS],
        "rapid": lambda: [c for room in ROOMS for c in (case(room, "rapid", 1, seed=1), case(room, "rapid", 2, seed=2))],
        # The kinds the reading of the code expects to fail, before any change to HKMP.
        "frames": lambda: [frames()],
        "manual": lambda: [manual(by_id["moss"])],
        "pilot": lambda: [case(by_id[i], "rapid", 1, seed=1) for i in ("tiktik", "creeper", "gulka", "mage")],
    }
    for room in ROOMS:
        batches[room["id"]] = lambda room=room: [case(room, "control", 1), case(room, "rapid", 1, seed=1),
                                                 case(room, "rapid", 2, seed=2)]
    if batch not in batches:
        raise SystemExit(f"Unknown batch {batch}")
    os.makedirs(REFERENCE, exist_ok=True)
    cases = batches[batch]()
    with open(os.path.join(HERE, f"{batch}.json"), "w", encoding="utf-8") as out:
        json.dump({"card": "enemies-under-handover-" + batch.upper(), "cases": cases}, out, indent=1)
    print(len(cases), "cases:", ", ".join(c["id"] for c in cases))


if __name__ == "__main__":
    main()
