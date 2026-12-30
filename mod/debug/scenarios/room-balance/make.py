# Writes the scenarios of the room balance battery: one folder per case, one file per copy of the game.
import json, os
HERE = os.path.dirname(os.path.abspath(__file__))
STATS = "nailDamage=5, health=9, maxHealth=9, maxHealthBase=9"
FLAGS = "giantFlyDefeated, giantBuzzerDefeated, zoteRescuedBuzzer"
SCENES = "Crossroads_04, Fungus1_20_v02"

def step(action, timeout=30, **args): return {"action": action, "args": {k: str(v) for k, v in args.items()}, "timeoutSeconds": timeout}
def signal(name): return step("signal", name=name)
def after(name, timeout=120): return step("waitForSignal", timeout, name=name)
def wait(seconds): return step("wait", seconds=seconds)
def go(scene): return step("goToScene", 60, scene=scene, gate={"Crossroads_04": "right1", "Fungus1_20_v02": "right1", "Town": "bot1", "Crossroads_21": "left1"}[scene])
def gruz(): return step("hitBoss", boss="Giant Fly", fsm="Big Fly Control", readyState="Sleep")
def king(): return step("hitBoss", boss="Giant Buzzer", fsm="Big Buzzer", readyState="Hanging")
def active(fight, value=True): return step("expectFightActive", fight=fight, active=str(value).lower())
def log(text): return step("expectModLog", text=text)
def shot(name): return step("screenshot", name=name)
def measure(enemy, players, swings=4): return [step("recordDamage", enemy=enemy), step("nailSwings", 60, enemy=enemy, count=swings), step("expectBalancedFor", players=players)]
def waiting(fight): return step("expectWaitingAt", fight=fight)
def watching(): return [wait(3), step("assertSpectator", expected="watching")]

NAMES = ["gog", "steam", "third"]
def enter(name, players, by_room):
    start = [step("waitForMenu", 120), step("traceModLog"),
             step("armNextLoad", slot=4, scene="Town", gate="bot1", falseFields=FLAGS, intFields=STATS, forget="Crossroads_04/*")]
    start.append(step("hostServer", 90, slot=4, username="Gog", byRoom=str(by_room).lower()) if name == "gog"
                 else step("joinServer", 120, username=name.capitalize()))
    start += [step("getUp"), step("expectConnected", 90, others=players - 1),
              step("prepareBossWorld", scenes=SCENES, falseFields=FLAGS, intFields=STATS, server=str(name == "gog").lower()),
              step("keepInvincible"), signal(name + "-ready")]
    return start + [after(other + "-ready") for other in NAMES[:players] if other != name]

def case(name, by_room, **copies):
    folder = os.path.join(HERE, name)
    os.makedirs(folder, exist_ok=True)
    for copy, steps in copies.items():
        finish = [signal(copy + "-done")] + [after(other + "-done", 180) for other in copies if other != copy]
        steps = steps if copies_raw(name) else enter(copy, len(copies), by_room) + steps
        with open(os.path.join(folder, copy + ".json"), "w", newline="\n") as out:
            json.dump({"name": f"{name}-{copy}", "steps": steps + finish}, out, indent=1)

def copies_raw(name): return name == "pvp"

# Two players start two bosses at the same moment; a third one then arrives at a fight already running.
case("two-fights", True,
    gog=[go("Crossroads_04"), signal("gog-there"), after("steam-there"), gruz(), active("gruz-mother"), signal("gog-fighting"), after("steam-fighting"),
         *measure("Giant Fly", 1), active("gruz-mother"), shot("gruz"), signal("gog-measured"), after("third-watching"), *measure("Giant Fly", 1),
         signal("gog-again"), after("steam-left"), wait(2), active("gruz-mother"), log("Fight vengefly-king instance")],
    steam=[go("Fungus1_20_v02"), signal("steam-there"), after("gog-there"), king(), active("vengefly-king"), signal("steam-fighting"), after("gog-fighting"),
           *measure("Giant Buzzer", 1), active("vengefly-king"), shot("king"), after("gog-again"), *measure("Giant Buzzer", 1), go("Town"), signal("steam-left")],
    third=[after("gog-measured"), go("Crossroads_04"), *watching(), shot("watching"), signal("third-watching")])

# Each of two fights ends on its own: one is won, and later the only player of the other dies.
case("two-endings", True,
    gog=[go("Crossroads_04"), signal("gog-there"), after("steam-there"), gruz(), active("gruz-mother"), signal("gog-fighting"), after("defeated"),
         step("expectModLog", 40, text="Fight vengefly-king instance 2: active False, victory True"), wait(2), active("gruz-mother"), *measure("Giant Fly", 1),
         step("keepInvincible", value="false"), step("die"), step("expectModLog", text="Fight gruz-mother instance 1: active False, victory False"), signal("ended")],
    steam=[go("Fungus1_20_v02"), signal("steam-there"), after("gog-there"), wait(1), king(), active("vengefly-king"), after("gog-fighting"),
           *measure("Giant Buzzer", 1), step("defeatBoss", 60, boss="Giant Buzzer"), signal("defeated"), active("vengefly-king", False), after("ended")])

# Someone enters the room during the countdown: it is cancelled, that player is waited for, and the fight counts three to the end.
case("countdown-joined", True,
    gog=[after("third-out"), go("Crossroads_04"), signal("gog-there"), after("steam-there"), gruz(), signal("gog-hit"), log("Fight gruz-mother: the countdown was cancelled"),
         log("Fight gruz-mother: 2 of 3 waiting"), wait(4), waiting("gruz-mother"), active("gruz-mother", False), shot("two-of-three"), signal("cancelled"),
         active("gruz-mother"), log("balanced for 3"), *measure("Giant Fly", 3), signal("measured"), after("third-gone"), wait(2), active("gruz-mother"), *measure("Giant Fly", 3)],
    steam=[after("gog-there"), go("Crossroads_04"), signal("steam-there"), after("gog-hit"), gruz(), step("expectCountdown", number="3"), signal("counting"),
           after("cancelled"), active("gruz-mother")],
    third=[go("Crossroads_04"), go("Town"), signal("third-out"), after("counting"), go("Crossroads_04"), after("cancelled"), gruz(), active("gruz-mother"),
           after("measured"), step("disconnect"), signal("third-gone")])

# The player who was being waited for leaves the room: the fight starts for the two who stayed, and neither its return nor a disconnection changes the number.
case("waited-for-left", True,
    gog=[go("Crossroads_04"), signal("gog-there"), after("steam-there"), after("third-there"), gruz(), after("steam-hit"), log("Fight gruz-mother: 2 of 3 waiting"),
         wait(4), waiting("gruz-mother"), active("gruz-mother", False), signal("held"), active("gruz-mother"), log("balanced for 2"), *measure("Giant Fly", 2), signal("measured"),
         after("third-watching"), *measure("Giant Fly", 2), signal("again"), after("steam-gone"), wait(2), active("gruz-mother"), *measure("Giant Fly", 2)],
    steam=[after("gog-there"), go("Crossroads_04"), signal("steam-there"), after("third-there"), gruz(), signal("steam-hit"), after("held"), active("gruz-mother"),
           after("again"), step("disconnect"), signal("steam-gone")],
    third=[after("gog-there"), go("Crossroads_04"), signal("third-there"), after("held"), go("Town"), after("measured"), go("Crossroads_04"), *watching(), signal("third-watching")])

# Global: a fight waits for everyone connected, wherever they are, and counts all of them to the end.
case("global", False,
    gog=[go("Crossroads_04"), signal("gog-there"), after("steam-there"), gruz(), signal("gog-hit"), after("steam-hit"), log("Fight gruz-mother: 1 of 3 waiting"),
         log("Fight vengefly-king: 1 of 3 waiting"), wait(4), waiting("gruz-mother"), active("gruz-mother", False), shot("waiting"), signal("held"),
         active("gruz-mother"), log("balanced for 3"), *measure("Giant Fly", 3), signal("measured"), after("third-gone"), wait(2), active("gruz-mother"), *measure("Giant Fly", 3)],
    steam=[go("Fungus1_20_v02"), signal("steam-there"), after("gog-there"), king(), signal("steam-hit"), after("held"), waiting("vengefly-king"), active("vengefly-king", False),
           go("Crossroads_04"), gruz(), active("gruz-mother")],
    third=[after("held"), go("Crossroads_04"), gruz(), active("gruz-mother"), after("measured"), step("disconnect"), signal("third-gone")])

# Outside fights an elite enemy counts whoever is in the room at that moment, or everyone connected in Global.
case("elite-room", True,
    gog=[go("Crossroads_21"), *measure("Zombie Guard", 1), signal("alone"), after("steam-in"), *measure("Zombie Guard", 2), signal("together"), after("steam-out"), *measure("Zombie Guard", 1)],
    steam=[after("alone"), go("Crossroads_21"), wait(1), signal("steam-in"), after("together"), go("Town"), wait(1), signal("steam-out")])
case("elite-global", False,
    gog=[go("Crossroads_21"), *measure("Zombie Guard", 2)],
    steam=[wait(1)])

# PvP pressed in the menu, on and then off, hosting twice without closing the game.
def host(number, room, pvp):
    return [step("previewMultiplayerMenu", state="open"), wait(3), step("previewMultiplayerMenu", state="host"), step("chooseHosting", byRoom=room, pvp=pvp), shot(f"choice-{number}"),
            step("armNextLoad", slot=4, scene="Town", gate="bot1", intFields=STATS), step("hostServer", 90, slot=4, username="Gog", keepChoices="true"),
            step("getUp"), step("expectConnected", 120, others=1), after(f"steam-placed-{number}"), wait(1), signal(f"strike-{number}"), step("strikePlayer", 40, seconds=6), signal(f"struck-{number}"), after(f"checked-{number}")]
def join(number, hurt):
    return [step("armNextLoad", slot=4, scene="Town", gate="bot1", intFields=STATS), step("joinServer", 120, username="Steam"), step("getUp"), step("expectConnected", 90, others=1), go("Town"),
            signal(f"steam-placed-{number}"), after(f"strike-{number}"), step("expectHurt", hurt=hurt, seconds=7), after(f"struck-{number}"), signal(f"checked-{number}")]
case("pvp", True,
    gog=[step("waitForMenu", 120), step("traceModLog"), *host(1, "true", "true"), after("steam-menu"), step("resetSession", 60, host="true"), wait(2), signal("closed"), *host(2, "false", "false")],
    steam=[step("waitForMenu", 120), step("traceModLog"), *join(1, "true"), step("resetSession", 60), signal("steam-menu"), after("closed"), *join(2, "false")])
