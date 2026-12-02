"""Generates the soul-master battery: two copies of the game in the Soul Master's room."""
import json
from pathlib import Path

HERE = Path(__file__).parent
FIGHT = 'soul-master'
ROOM, DOOR = 'Ruins1_24', 'right1'
INTS = 'nailDamage=5, health=9, maxHealth=9, maxHealthBase=9, quakeLevel=0'
FALSE = 'mageLordDefeated, mageLordEncountered, mageLordEncountered_2'
START = {'object': 'Start Range', 'fsm': 'FSM'}
GATES = 'Ruins1_24/Battle Gate, Ruins1_24/Battle Gate (1)'
FIRST, SECOND = 'Mage Lord', 'Mage Lord Phase2'
SPELL = {'object': 'Quake Fake', 'fsm': 'Quake Fake', 'event': 'GOT'}
SPELL_SHOWN = {'object': 'Quake Fake', 'fsm': 'Quake Fake', 'state': 'Idle'}
# The first form's death is a run of shorter and shorter teleports before the false spell shows up.
SPELL_SHOWS = 90
# Long enough for the cutscene, the broken floor and the fall.
FALL = 14


def step(action, args=None, **extra):
    s = {'action': action, 'args': {k: str(v) for k, v in (args or {}).items()}}
    s.update(extra)
    return s


def host_setup(case, encountered=False):
    steps = [
        step('resetSession', {'host': 'true'}),
        step('traceModLog'),
        step('waitForMenu'),
        step('wait', {'seconds': 3}),
        step('armNextLoad', {'slot': 4, 'scene': 'Town', 'gate': 'bot1', 'falseFields': FALSE, 'intFields': INTS,
                             'forget': f'{ROOM}/*, {ROOM}_boss/*'}, phase='arrange'),
        step('hostServer', {'slot': 4, 'username': 'Gog'}, phase='arrange', timeoutSeconds=90),
        step('getUp', phase='arrange'),
        step('wait', {'seconds': 1}),
        step('signal', {'name': f'{case}-hosted'}),
        step('waitForSignal', {'name': f'{case}-joined'}, timeoutSeconds=90),
        step('expectConnected', {'others': 1}),
        step('prepareBossWorld', {'scenes': f'{ROOM}, {ROOM}_boss', 'falseFields': FALSE, 'intFields': INTS, 'server': 'true'},
             phase='arrange', timeoutSeconds=60),
    ]
    if encountered:
        steps.append(step('setPlayerBool', {'field': 'mageLordEncountered', 'value': 'true'}, phase='arrange'))
    steps += [
        step('expectFightActive', {'fight': FIGHT, 'active': 'false'}),
        step('signal', {'name': f'{case}-clean'}),
        step('goToScene', {'scene': ROOM, 'gate': DOOR}, phase='arrange', timeoutSeconds=90),
        step('expectSceneHost', {'value': 'true'}),
        step('enterEncounter', START, phase='arrange'),
        step('wait', {'seconds': 0.5}),
        step('expectWaitingAt', {'fight': FIGHT}),
    ]
    return steps


def guest_setup(case, encountered=False):
    steps = [
        step('resetSession'),
        step('traceModLog'),
        step('waitForMenu'),
        step('waitForSignal', {'name': f'{case}-hosted'}, timeoutSeconds=90),
        step('joinServer', {'username': 'Steam'}, phase='arrange', timeoutSeconds=90),
        step('wait', {'seconds': 1}),
        step('expectConnected', {'others': 1}),
        step('signal', {'name': f'{case}-joined'}),
        step('waitForSignal', {'name': f'{case}-clean'}, timeoutSeconds=90),
    ]
    if encountered:
        steps.append(step('setPlayerBool', {'field': 'mageLordEncountered', 'value': 'true'}, phase='arrange'))
    steps += [
        step('waitForSignal', {'name': f'{case}-g-in'}, timeoutSeconds=120),
        step('goToScene', {'scene': ROOM, 'gate': DOOR}, phase='arrange', timeoutSeconds=90),
        step('enterEncounter', START, phase='arrange'),
        step('expectFightActive', {'fight': FIGHT, 'active': 'true'}, timeoutSeconds=60),
        step('freeKnight'),
        step('screenshot', {'name': f'{case}-steam-started'}),
    ]
    return steps


def host_starts(case):
    return [
        step('screenshot', {'name': f'{case}-waiting'}),
        step('signal', {'name': f'{case}-g-in'}),
        step('expectFightActive', {'fight': FIGHT, 'active': 'true'}, timeoutSeconds=60),
        step('freeKnight'),
    ]


def first_form_dies(case):
    return [
        step('wait', {'seconds': 6}),
        step('defeatBoss', {'boss': FIRST}, phase='act', timeoutSeconds=30),
        step('expectFightActive', {'fight': FIGHT, 'active': 'true'}),
        step('expectEncounter', SPELL_SHOWN, timeoutSeconds=SPELL_SHOWS),
        step('screenshot', {'name': f'{case}-spell-shown'}),
        step('signal', {'name': f'{case}-spell-shown'}),
    ]


def second_form_dies(case):
    return [
        step('defeatBoss', {'boss': SECOND}, phase='act', timeoutSeconds=30),
        step('expectFightActive', {'fight': FIGHT, 'active': 'false'}, timeoutSeconds=60),
        step('screenshot', {'name': f'{case}-end'}),
        step('signal', {'name': f'{case}-ended'}),
    ]


def start():
    case = 's58-start'
    gog = host_setup(case) + [
        step('expectWaitPoint'),
        # The boss is held asleep while the others are on their way.
        step('expectEncounter', {'object': FIRST, 'fsm': FIRST, 'state': 'waiting'}, timeoutSeconds=10),
    ] + host_starts(case) + [
        step('expectBattleGates', {'closed': 'true', 'objects': GATES}, timeoutSeconds=20),
        # With the other player beside the boss and the host away, it goes for the nearest one.
        step('placeForTargeting', {'boss': FIRST, 'offset': 14}, timeoutSeconds=30),
        step('waitForSignal', {'name': f'{case}-s-near'}, timeoutSeconds=60),
        step('assertBossTarget', {'object': FIRST, 'fsm': FIRST, 'state': 'Idle', 'expected': 'remote', 'remoteStatus': 'Alive'},
             timeoutSeconds=40),
        step('freeKnight'),
        step('signal', {'name': f'{case}-ended'}),
    ]
    steam = guest_setup(case) + [
        step('placeForTargeting', {'boss': FIRST, 'offset': 2}, timeoutSeconds=30),
        step('signal', {'name': f'{case}-s-near'}),
        step('waitForSignal', {'name': f'{case}-ended'}, timeoutSeconds=120),
        step('freeKnight'),
    ]
    return case, 'Wait held with the boss asleep, start for both, gates closed and the boss aiming at the nearest player.', gog, steam


def guest_takes():
    case = 's58-guest-takes'
    gog = host_setup(case) + host_starts(case) + first_form_dies(case) + [
        step('waitForSignal', {'name': f'{case}-taken'}, timeoutSeconds=60),
        step('wait', {'seconds': FALL}),
        step('screenshot', {'name': f'{case}-gog-fallen'}),
    ] + second_form_dies(case)
    steam = guest_setup(case) + [
        step('waitForSignal', {'name': f'{case}-spell-shown'}, timeoutSeconds=120),
        step('expectEncounter', SPELL_SHOWN, timeoutSeconds=SPELL_SHOWS),
        # The player who does not host the room takes the false spell.
        step('fightFsm', SPELL, phase='act', timeoutSeconds=20),
        step('signal', {'name': f'{case}-taken'}),
        step('wait', {'seconds': FALL}),
        step('screenshot', {'name': f'{case}-steam-fallen'}),
        step('waitForSignal', {'name': f'{case}-ended'}, timeoutSeconds=120),
        step('expectFightActive', {'fight': FIGHT, 'active': 'false'}, timeoutSeconds=30),
    ]
    return case, 'The player who does not host the room takes the false spell; both fall and the second form fights.', gog, steam


def host_takes():
    case = 's58-host-takes'
    gog = host_setup(case) + host_starts(case) + first_form_dies(case) + [
        step('fightFsm', SPELL, phase='act', timeoutSeconds=20),
        step('wait', {'seconds': FALL}),
        step('screenshot', {'name': f'{case}-gog-fallen'}),
        step('signal', {'name': f'{case}-fallen'}),
    ] + second_form_dies(case)
    steam = guest_setup(case) + [
        step('waitForSignal', {'name': f'{case}-fallen'}, timeoutSeconds=150),
        step('screenshot', {'name': f'{case}-steam-fallen'}),
        step('waitForSignal', {'name': f'{case}-ended'}, timeoutSeconds=120),
        step('expectFightActive', {'fight': FIGHT, 'active': 'false'}, timeoutSeconds=30),
    ]
    return case, 'The room host takes the false spell; the other knight takes its own and both fall.', gog, steam


def death_in_second_form():
    case = 's58-spectator'
    gog = host_setup(case) + host_starts(case) + first_form_dies(case) + [
        step('fightFsm', SPELL, phase='act', timeoutSeconds=20),
        step('wait', {'seconds': FALL}),
        step('signal', {'name': f'{case}-fallen'}),
        step('waitForSignal', {'name': f'{case}-watching'}, timeoutSeconds=120),
    ] + second_form_dies(case)
    steam = guest_setup(case) + [
        step('waitForSignal', {'name': f'{case}-fallen'}, timeoutSeconds=150),
        step('die', phase='act'),
        step('assertSpectator', {'expected': 'watching'}, timeoutSeconds=40),
        step('screenshot', {'name': f'{case}-watching'}),
        step('signal', {'name': f'{case}-watching'}),
        step('assertSpectator', {'expected': 'bench'}, timeoutSeconds=180),
        step('expectFightActive', {'fight': FIGHT, 'active': 'false'}),
    ]
    return case, 'A knight dies in the second form, watches the other and goes to the bench at the end.', gog, steam


def host_watches():
    case = 's58-host-watches'
    gog = host_setup(case) + host_starts(case) + [
        step('wait', {'seconds': 4}),
        step('die', phase='act'),
        step('assertSpectator', {'expected': 'watching'}, timeoutSeconds=40),
        step('signal', {'name': f'{case}-watching'}),
        step('assertSpectator', {'expected': 'bench'}, timeoutSeconds=240),
        step('expectFightActive', {'fight': FIGHT, 'active': 'false'}),
    ]
    steam = guest_setup(case) + [
        step('waitForSignal', {'name': f'{case}-watching'}, timeoutSeconds=120),
        # The host died watching; this copy takes the room over and carries the fight on.
        step('expectSceneHost', {'value': 'true'}, timeoutSeconds=30),
        step('wait', {'seconds': 3}),
        step('defeatBoss', {'boss': FIRST}, phase='act', timeoutSeconds=30),
        step('expectEncounter', SPELL_SHOWN, timeoutSeconds=SPELL_SHOWS),
        step('fightFsm', SPELL, phase='act', timeoutSeconds=20),
        step('wait', {'seconds': FALL}),
        step('screenshot', {'name': f'{case}-steam-fallen'}),
        step('defeatBoss', {'boss': SECOND}, phase='act', timeoutSeconds=30),
        step('expectFightActive', {'fight': FIGHT, 'active': 'false'}, timeoutSeconds=60),
    ]
    return case, 'The first host dies in the first form; the other takes the room over, falls and ends the fight.', gog, steam


def end():
    case = 's58-end'
    real = {'object': 'Quake Item', 'fsm': 'Quake', 'event': 'GOT'}
    gog = host_setup(case) + host_starts(case) + first_form_dies(case) + [
        step('fightFsm', SPELL, phase='act', timeoutSeconds=20),
        step('wait', {'seconds': FALL}),
    ] + second_form_dies(case) + [
        step('expectPlayerBool', {'field': 'mageLordDefeated', 'value': 'true'}, timeoutSeconds=20),
        step('wait', {'seconds': 10}),
        # The real spell taken by one knight is the group's.
        step('fightFsm', real, phase='act', timeoutSeconds=30),
        step('expectPlayerInt', {'field': 'quakeLevel', 'value': 1}, timeoutSeconds=30),
        step('screenshot', {'name': f'{case}-spell'}),
        step('signal', {'name': f'{case}-spell'}),
    ]
    steam = guest_setup(case) + [
        step('waitForSignal', {'name': f'{case}-ended'}, timeoutSeconds=200),
        step('expectPlayerBool', {'field': 'mageLordDefeated', 'value': 'true'}, timeoutSeconds=30),
        step('waitForSignal', {'name': f'{case}-spell'}, timeoutSeconds=120),
        step('expectPlayerInt', {'field': 'quakeLevel', 'value': 1}, timeoutSeconds=30),
    ]
    return case, 'Victory marks the boss defeated for both, and the real spell taken by one is shared.', gog, steam


def refight():
    case = 's58-refight'
    gog = host_setup(case, encountered=True) + [
        step('expectEncounter', {'object': FIRST, 'fsm': FIRST, 'state': 'waiting'}, timeoutSeconds=10),
    ] + host_starts(case) + [
        step('expectBattleGates', {'closed': 'true', 'objects': GATES}, timeoutSeconds=20),
        step('signal', {'name': f'{case}-ended'}),
    ]
    steam = guest_setup(case, encountered=True) + [
        step('waitForSignal', {'name': f'{case}-ended'}, timeoutSeconds=120),
    ]
    return case, 'A boss already met skips its introduction and the wait still holds the start.', gog, steam


cases = []
for build in (start, guest_takes, host_takes, death_in_second_form, host_watches, end, refight):
    case, purpose, gog, steam = build()
    for side, steps in (('gog', gog), ('steam', steam)):
        (HERE / f'{case}-{side}.json').write_text(json.dumps({'name': f'{case}-{side}', 'allowInvincible': True, 'steps': steps},
                                                             indent=1, ensure_ascii=False), encoding='utf-8')
    cases.append({'id': case, 'purpose': purpose, 'gog': f'{case}-gog.json', 'steam': f'{case}-steam.json'})
(HERE / '2026-11-09.json').write_text(json.dumps({'card': 'soul-master', 'cases': cases}, indent=1), encoding='utf-8')
print(len(cases), 'cases')
