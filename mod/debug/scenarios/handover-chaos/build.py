"""Handover chaos battery: how often a fight stops making progress after changes of scene host.

GOG runs the server and hosts the room first. Both copies record every change of scene host and whether the bodies
they run keep making progress (watchHandovers). Steam fights the boss with aimed native nail swings until the fight
ends, as does GOG, while both knights stay invincible so the fight lasts as long as the boss does.

  control-N   the room keeps its first host for the whole fight, to calibrate how long each state lasts
  chaos-N     the server moves the role between the two copies at seeded random instants of 1.5 to 4.5 s
  rapid-N     bursts of five changes 0.2 to 0.5 s apart, then 4 s of quiet so the boss can finish its moves; they start
              once the boss has emerged, and the case fails unless the boss went through its attacks
  state-N     the server moves the role when the boss holds one of the given states (directed handovers)

Usage: python build.py [pilot|pilot-rerun|fix-check]   (writes the scenario pairs and <batch>.json for run-card-tests.ps1)
"""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))

# Massive Moss Charger: it burrows, leaps at the knights and burrows again; a handover in any of those moments can
# leave it stuck, which makes it the pilot.
MOSS = {
    "id": "moss",
    "fight": "massive-moss-charger",
    "boss": "Mega Moss Charger",
    "fsm": "Mossy Control",
    # The native sensor that wakes the boss; standing in it is how a player enters the encounter.
    "sensor": ("Wake Range", "FSM"),
    "scene": "Fungus1_29",
    "gate": "right1",
    "scenes": "Fungus1_29, Fungus1_29_boss",
    "falseFields": "megaMossChargerDefeated, megaMossChargerEncountered",
    # Low damage keeps the fight long enough for many changes of host.
    "intFields": "nailDamage=1, health=9, maxHealth=9, maxHealthBase=9",
    "forget": "Fungus1_29/*, Fungus1_29_boss/*",
    # The pilot's first failure: a change of host in the last frames of a dive left the boss hidden for good.
    "directed": "Submerge 4",
    # The state after it first rises out of the ground, and the moves a fighting Moss Charger goes through.
    "emerged": "Emerge",
    "attacks": "Mossy Control=Emerge, Mossy Control=Charge, Mossy Control=Leap Start",
}

# Gruz Mother: she wakes when hit, and her body switches hitboxes such as the Hero Damager on and off by state,
# which only the body state carries to a new host.
GRUZ = {
    "id": "gruz",
    "fight": "gruz-mother",
    "boss": "Giant Fly",
    "fsm": "Big Fly Control",
    "wake": "Sleep",
    "scene": "Crossroads_04",
    "gate": "left1",
    "scenes": "Crossroads_04",
    "falseFields": "giantFlyDefeated",
    "intFields": "nailDamage=1, health=9, maxHealth=9, maxHealthBase=9",
    "forget": "Crossroads_04/*",
    # Placing the knight next to the sleeping boss lands it inside the terrain; the room entrance is used instead.
    "anchor": False,
    # Her corpse bursts into seven young, "Fly" to "Fly 6", and the arena ends only once they are dead too.
    "young": "Fly",
}

# Hornet (Greenpath), in her refight: she wakes when a knight comes close, without the first encounter's dialogue.
# Her needle is an entity of its own, thrown and pulled back; she waits for it to return, so a change of host
# during a throw tells whether the two change hands together.
HORNET = {
    "id": "hornet",
    "fight": "hornet-1",
    "boss": "Hornet Boss 1",
    "fsm": "Control",
    "approach": -4,
    "scene": "Fungus1_04",
    "gate": "right1",
    "scenes": "Fungus1_04, Fungus1_04_boss",
    "falseFields": "hornet1Defeated",
    "intFields": "nailDamage=1, health=9, maxHealth=9, maxHealthBase=9, hornetGreenpath=4",
    "forget": "Fungus1_04/*, Fungus1_04_boss/*",
    "anchor": False,
    # The states of a throw: the needle flies out and Hornet waits for it to come back.
    "directed": "Throw, Thrown",
}

FIGHT_SECONDS = 420
# A boss reported without progress that stays so this much longer has failed for good; waiting longer only costs time.
STOP_AFTER = 20


def step(action, timeout=None, phase=None, **args):
    s = {"action": action, "args": {k: str(v) for k, v in args.items()}}
    if timeout:
        s["timeoutSeconds"] = timeout
    if phase:
        s["phase"] = phase
    return s


def enter(fight, first):
    """How a player enters the encounter: standing in its sensor, or hitting a boss that wakes when hit."""
    if "approach" in fight:
        walk = step("moveHeroTo", 60, "act", target=fight["boss"], offsetX=fight["approach"])
        if not first:
            return [walk]
        # A knight waiting in an area keeps moving, so only the wait itself is checked, as for a sensor.
        return [walk, step("wait", seconds=1), step("expectWaitingAt", 30, fight=fight["fight"])]
    if "sensor" in fight:
        return [step("enterEncounter", 30, "act", object=fight["sensor"][0], fsm=fight["sensor"][1]),
                step("wait", seconds=1), step("expectWaitingAt", 30, fight=fight["fight"])]
    # The second knight is placed where the first one struck, which is where it arrives at the one waiting; its
    # slash at the held boss deals no damage. The boss runs on the other copy, so no wake state is checked here.
    hit = step("hitBoss", 30, "act", boss=fight["boss"], fsm=fight["fsm"], readyState=fight["wake"] if first else "*")
    if not first:
        return [hit]
    return [hit, step("expectFightWait", 30, fight=fight["fight"], boss=fight["boss"], fsm=fight["fsm"], kind="waiting")]


def young(fight):
    """The enemies a boss leaves behind that its arena counts, killed after it."""
    if "young" not in fight:
        return []
    return [step("aimedNail", FIGHT_SECONDS, "act", boss=fight["young"], every="true")]


def verdict(fight, kind):
    return step("handoverVerdict", require=fight["attacks"]) if kind == "rapid" else step("handoverVerdict")


def case(fight, kind, n, seed=None):
    k = f"{fight['id']}-{kind}-{n}"
    sig = lambda name: f"{k}-{name}"
    gog = [
        step("resetSession", host="true"), step("waitForMenu"), step("wait", seconds=3),
        step("armNextLoad", phase="arrange", slot=4, scene="Town", gate="bot1", falseFields=fight["falseFields"],
             intFields=fight["intFields"], forget=fight["forget"]),
        step("hostServer", 90, "arrange", slot=4, username="Gog"), step("getUp", phase="arrange"), step("wait", seconds=1),
        step("signal", name=sig("hosted")), step("waitForSignal", 180, name=sig("joined")), step("expectConnected", others=1),
        step("prepareBossWorld", 60, "arrange", scenes=fight["scenes"], falseFields=fight["falseFields"],
             intFields=fight["intFields"], server="true"),
        step("expectFightActive", fight=fight["fight"], active="false"), step("signal", name=sig("clean")),
        step("traceDeaths"), step("watchHandovers", bosses=fight.get("watch", fight["boss"]), stopAfter=STOP_AFTER),
        # The fight starts the current way: each player enters the encounter and waits; the second one starts it.
        step("goToScene", 90, "arrange", scene=fight["scene"], gate=fight["gate"], **({"anchor": fight["boss"]} if fight.get("anchor", True) else {})),
        step("expectSceneHost", 90, value="true"),
    ] + enter(fight, first=True) + [
        step("signal", name=sig("held")),
        step("waitForSignal", 180, name=sig("guest-in")),
        step("expectFightActive", 60, fight=fight["fight"], active="true"),
        step("keepInvincible", phase="arrange"),
    ]
    if kind == "chaos":
        gog.append(step("forceHandover", seed=seed, min=1.5, max=4.5))
    elif kind == "rapid":
        gog.append(step("forceHandover", seed=seed, min=0.2, max=0.5, burst=5, pause=4, object=fight["boss"], fsm=fight["fsm"],
                        startAfter=fight["emerged"]))
    elif kind == "state":
        gog.append(step("forceHandover", seed=seed, object=fight["boss"], fsm=fight["fsm"], states=fight["directed"]))
    # Both knights fight, so whichever copy runs the boss has its own knight near enough to draw it out.
    gog += [
        step("aimedNail", FIGHT_SECONDS, "act", boss=fight["boss"]),
    ] + young(fight) + [
        step("expectFightActive", 60, fight=fight["fight"], active="false"),
        step("stopHandovers"), step("keepInvincible", value="false"), step("wait", seconds=3), verdict(fight, kind),
        step("waitForSignal", 60, name=sig("done")),
    ]
    steam = [
        step("resetSession"), step("waitForMenu"), step("waitForSignal", 90, name=sig("hosted")),
        # The fresh test save starts in a room without a bench, so the guest has nothing to get up from.
        step("joinServer", 90, "arrange", username="Steam"), step("wait", seconds=1),
        step("expectConnected", others=1), step("signal", name=sig("joined")),
        step("expectFightActive", fight=fight["fight"], active="false"), step("waitForSignal", 90, name=sig("clean")),
        step("traceDeaths"), step("watchHandovers", bosses=fight.get("watch", fight["boss"]), stopAfter=STOP_AFTER),
        step("waitForSignal", 180, name=sig("held")),
        step("goToScene", 90, "arrange", scene=fight["scene"], gate=fight["gate"], **({"anchor": fight["boss"]} if fight.get("anchor", True) else {})),
        step("wait", seconds=1),
    ] + enter(fight, first=False) + [
        step("signal", name=sig("guest-in")),
        step("expectFightActive", 60, fight=fight["fight"], active="true"),
        step("keepInvincible", phase="arrange"),
        step("aimedNail", FIGHT_SECONDS, "act", boss=fight["boss"]),
    ] + young(fight) + [
        step("expectFightActive", 60, fight=fight["fight"], active="false"),
        step("keepInvincible", value="false"), step("wait", seconds=3), verdict(fight, kind), step("signal", name=sig("done")),
    ]
    for side, steps in (("gog", gog), ("steam", steam)):
        with open(os.path.join(HERE, f"{k}-{side}.json"), "w", encoding="utf-8") as out:
            json.dump({"name": f"{k}-{side}", "allowInvincible": True, "steps": steps}, out, indent=1)
    return {"id": k, "gog": f"{k}-gog.json", "steam": f"{k}-steam.json"}


# Mawlek Turret: its initialization pre-spawns a shot from the global pool, which a new host cannot repeat without
# data; the turrets must keep firing at the knights while the room changes hands.
TURRET = {"id": "turret", "scene": "Abyss_20", "gate": "top1", "anchor": "Mawlek Turret (1)",
          "fires": "Mawlek Turret=Fire Left|Mawlek Turret=Fire Right"}


def turret_case(n, seed):
    k = f"turret-rapid-{n}"
    sig = lambda name: f"{k}-{name}"
    go = step("goToScene", 90, "arrange", scene=TURRET["scene"], gate=TURRET["gate"], anchor=TURRET["anchor"])
    gog = [
        step("resetSession", host="true"), step("waitForMenu"), step("wait", seconds=3),
        step("armNextLoad", phase="arrange", slot=4, scene="Town", gate="bot1"),
        step("hostServer", 90, "arrange", slot=4, username="Gog"), step("getUp", phase="arrange"), step("wait", seconds=1),
        step("signal", name=sig("hosted")), step("waitForSignal", 180, name=sig("joined")), step("expectConnected", others=1),
        step("watchHandovers", bosses=TURRET["anchor"]),
        go, step("expectSceneHost", 90, value="true"), step("keepInvincible", phase="arrange"),
        step("signal", name=sig("in")), step("waitForSignal", 180, name=sig("guest-in")),
        step("forceHandover", seed=seed, min=0.2, max=0.5, burst=5, pause=4),
        step("wait", 90, "act", seconds=60),
        step("stopHandovers"), step("keepInvincible", value="false"), step("wait", seconds=2),
        step("handoverVerdict", require=TURRET["fires"]), step("waitForSignal", 60, name=sig("done")),
    ]
    steam = [
        step("resetSession"), step("waitForMenu"), step("waitForSignal", 90, name=sig("hosted")),
        step("joinServer", 90, "arrange", username="Steam"), step("wait", seconds=1),
        step("expectConnected", others=1), step("signal", name=sig("joined")),
        step("watchHandovers", bosses=TURRET["anchor"]), step("waitForSignal", 180, name=sig("in")),
        go, step("keepInvincible", phase="arrange"), step("wait", seconds=2), step("signal", name=sig("guest-in")),
        step("wait", 90, "act", seconds=62),
        step("keepInvincible", value="false"), step("wait", seconds=2),
        step("handoverVerdict", require=TURRET["fires"]), step("signal", name=sig("done")),
    ]
    for side, steps in (("gog", gog), ("steam", steam)):
        with open(os.path.join(HERE, f"{k}-{side}.json"), "w", encoding="utf-8") as out:
            json.dump({"name": f"{k}-{side}", "allowInvincible": True, "steps": steps}, out, indent=1)
    return {"id": k, "gog": f"{k}-gog.json", "steam": f"{k}-steam.json"}


def main():
    batch = sys.argv[1] if len(sys.argv) > 1 else "pilot"
    batches = {
        "pilot": lambda: [case(MOSS, "control", 1), case(MOSS, "control", 2), case(MOSS, "chaos", 1, seed=1),
                          case(MOSS, "state", 1, seed=1)],
        # The directed case, which the pilot could not start, and a second random seed.
        "pilot-rerun": lambda: [case(MOSS, "state", 1, seed=1), case(MOSS, "chaos", 2, seed=2)],
        # After the one-time initialization fix: the seeds that stuck, the directed case and a control.
        # The body state: the Moss's gravity and physics across leaps and dives, and Gruz Mother's hitboxes.
        "body-state": lambda: [case(MOSS, "chaos", 1, seed=1), case(MOSS, "state", 1, seed=1),
                               case(GRUZ, "chaos", 1, seed=1), case(GRUZ, "chaos", 2, seed=2)],
        # Gruz Mother alone, once her scenario could start.
        "body-state-gruz": lambda: [case(GRUZ, "chaos", 1, seed=1), case(GRUZ, "chaos", 2, seed=2)],
        # Gruz Mother's death across a change of host: the arena's count of enemies left and her corpse.
        "gruz-death-trace": lambda: [case(dict(GRUZ, watch="Giant Fly, Battle Scene"), "chaos", 1, seed=1),
                                     case(dict(GRUZ, watch="Giant Fly, Battle Scene"), "chaos", 2, seed=2)],
        # Hornet and her needle: random changes of host and changes during a throw.
        # One directed case that also follows the needle, state by state, on both copies.
        "hornet-needle-trace": lambda: [case(dict(HORNET, watch="Hornet Boss 1, Needle"), "state", 1, seed=1)],
        "hornet-needle": lambda: [case(HORNET, "chaos", 1, seed=1), case(HORNET, "chaos", 2, seed=2),
                                  case(HORNET, "state", 1, seed=1)],
        # Several changes of host a second until the fight ends.
        # Mawlek Turrets keep firing through the same bursts of changes of host.
        "turret": lambda: [turret_case(1, 1)],
        "rapid": lambda: [case(MOSS, "rapid", 1, seed=1), case(MOSS, "rapid", 2, seed=2)],
        "fix-check": lambda: [case(MOSS, "chaos", 1, seed=1), case(MOSS, "chaos", 2, seed=2), case(MOSS, "state", 1, seed=1),
                              case(MOSS, "control", 1)],
    }
    if batch not in batches:
        raise SystemExit(f"Unknown batch {batch}")
    cases = batches[batch]()
    with open(os.path.join(HERE, f"{batch}.json"), "w", encoding="utf-8") as out:
        json.dump({"card": "HANDOVER-" + batch.upper(), "cases": cases}, out, indent=1)
    print(len(cases), "cases:", ", ".join(c["id"] for c in cases))


if __name__ == "__main__":
    main()
