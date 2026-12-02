"""Generates the short soul-master host-change battery: three copies of the game in the Soul Master's room."""
import json
from pathlib import Path

HERE = Path(__file__).parent
FIGHT = 'soul-master'
ROOM, DOOR = 'Ruins1_24', 'right1'
INTS = 'nailDamage=5, health=9, maxHealth=9, maxHealthBase=9, quakeLevel=0'
FALSE = 'mageLordDefeated, mageLordEncountered, mageLordEncountered_2'
START = {'object': 'Start Range', 'fsm': 'FSM'}
FIRST, SECOND = 'Mage Lord', 'Mage Lord Phase2'
SPELL = {'object': 'Quake Fake', 'fsm': 'Quake Fake', 'event': 'GOT'}
SPELL_SHOWN = {'object': 'Quake Fake', 'fsm': 'Quake Fake', 'state': 'Idle'}
SPELL_SHOWS = 90
FALL = 14


def step(action, args=None, **extra):
    s = {'action': action, 'args': {k: str(v) for k, v in (args or {}).items()}}
    s.update(extra)
    return s


def host_setup(case):
    return [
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
        step('waitForSignal', {'name': f'{case}-third-joined'}, timeoutSeconds=120),
        step('expectConnected', {'others': 2}),
        step('prepareBossWorld', {'scenes': f'{ROOM}, {ROOM}_boss', 'falseFields': FALSE, 'intFields': INTS, 'server': 'true'},
             phase='arrange', timeoutSeconds=60),
        step('expectFightActive', {'fight': FIGHT, 'active': 'false'}),
        step('signal', {'name': f'{case}-clean'}),
        step('goToScene', {'scene': ROOM, 'gate': DOOR}, phase='arrange', timeoutSeconds=90),
        step('expectSceneHost', {'value': 'true'}),
        step('enterEncounter', START, phase='arrange'),
        step('wait', {'seconds': 0.5}),
        step('expectWaitingAt', {'fight': FIGHT}),
        step('signal', {'name': f'{case}-g-in'}),
        step('expectFightActive', {'fight': FIGHT, 'active': 'true'}, timeoutSeconds=90),
        step('freeKnight'),
    ]


def guest_setup(case, name, after):
    return [
        step('resetSession'),
        step('traceModLog'),
        step('waitForMenu'),
        step('waitForSignal', {'name': after}, timeoutSeconds=120),
        step('joinServer', {'username': name}, phase='arrange', timeoutSeconds=90),
        step('wait', {'seconds': 1}),
        step('signal', {'name': f'{case}-{name.lower()}-joined'}),
        step('waitForSignal', {'name': f'{case}-clean'}, timeoutSeconds=120),
        step('waitForSignal', {'name': f'{case}-g-in'}, timeoutSeconds=150),
        step('goToScene', {'scene': ROOM, 'gate': DOOR}, phase='arrange', timeoutSeconds=90),
        step('enterEncounter', START, phase='arrange'),
        step('expectFightActive', {'fight': FIGHT, 'active': 'true'}, timeoutSeconds=90),
        step('freeKnight'),
    ]


def host_dies_first_form():
    case = 's58h-first'
    gog = host_setup(case) + [
        step('wait', {'seconds': 4}),
        step('die', phase='act'),
        step('assertSpectator', {'expected': 'watching'}, timeoutSeconds=40),
        step('signal', {'name': f'{case}-watching'}),
        step('assertSpectator', {'expected': 'bench'}, timeoutSeconds=300),
        step('expectFightActive', {'fight': FIGHT, 'active': 'false'}),
    ]
    steam = guest_setup(case, 'Steam', f'{case}-hosted') + [
        step('waitForSignal', {'name': f'{case}-watching'}, timeoutSeconds=120),
        # The host died watching; the next player takes the room over and carries the fight on.
        step('expectSceneHost', {'value': 'true'}, timeoutSeconds=30),
        step('wait', {'seconds': 3}),
        step('defeatBoss', {'boss': FIRST}, phase='act', timeoutSeconds=30),
        step('expectEncounter', SPELL_SHOWN, timeoutSeconds=SPELL_SHOWS),
        # The new host takes the false spell; the third player follows it from the announcement.
        step('fightFsm', SPELL, phase='act', timeoutSeconds=20),
        step('signal', {'name': f'{case}-taken'}),
        step('wait', {'seconds': FALL}),
        step('screenshot', {'name': f'{case}-steam-fallen'}),
        step('defeatBoss', {'boss': SECOND}, phase='act', timeoutSeconds=30),
        step('expectFightActive', {'fight': FIGHT, 'active': 'false'}, timeoutSeconds=60),
        step('signal', {'name': f'{case}-ended'}),
    ]
    third = guest_setup(case, 'Third', f'{case}-steam-joined') + [
        step('waitForSignal', {'name': f'{case}-taken'}, timeoutSeconds=240),
        step('wait', {'seconds': FALL}),
        step('screenshot', {'name': f'{case}-third-fallen'}),
        step('waitForSignal', {'name': f'{case}-ended'}, timeoutSeconds=120),
        step('expectFightActive', {'fight': FIGHT, 'active': 'false'}, timeoutSeconds=30),
    ]
    return case, 'The host dies in the first form; the room changes hands and the other two fall and end the fight.', gog, steam, third


def host_dies_second_form():
    case = 's58h-second'
    gog = host_setup(case) + [
        step('wait', {'seconds': 4}),
        step('defeatBoss', {'boss': FIRST}, phase='act', timeoutSeconds=30),
        step('expectEncounter', SPELL_SHOWN, timeoutSeconds=SPELL_SHOWS),
        step('fightFsm', SPELL, phase='act', timeoutSeconds=20),
        step('wait', {'seconds': FALL}),
        step('screenshot', {'name': f'{case}-gog-fallen'}),
        step('signal', {'name': f'{case}-fallen'}),
        # The host dies in the second form, below the broken floor.
        step('die', phase='act'),
        step('assertSpectator', {'expected': 'watching'}, timeoutSeconds=40),
        step('signal', {'name': f'{case}-watching'}),
        step('assertSpectator', {'expected': 'bench'}, timeoutSeconds=240),
        step('expectFightActive', {'fight': FIGHT, 'active': 'false'}),
    ]
    steam = guest_setup(case, 'Steam', f'{case}-hosted') + [
        step('waitForSignal', {'name': f'{case}-fallen'}, timeoutSeconds=200),
        step('screenshot', {'name': f'{case}-steam-fallen'}),
        step('waitForSignal', {'name': f'{case}-watching'}, timeoutSeconds=120),
        step('expectSceneHost', {'value': 'true'}, timeoutSeconds=30),
        step('wait', {'seconds': 3}),
        step('defeatBoss', {'boss': SECOND}, phase='act', timeoutSeconds=30),
        step('expectFightActive', {'fight': FIGHT, 'active': 'false'}, timeoutSeconds=60),
        step('signal', {'name': f'{case}-ended'}),
    ]
    third = guest_setup(case, 'Third', f'{case}-steam-joined') + [
        step('waitForSignal', {'name': f'{case}-fallen'}, timeoutSeconds=200),
        step('screenshot', {'name': f'{case}-third-fallen'}),
        step('waitForSignal', {'name': f'{case}-ended'}, timeoutSeconds=200),
        step('expectFightActive', {'fight': FIGHT, 'active': 'false'}, timeoutSeconds=30),
    ]
    return case, 'All three fall; the host dies in the second form and the new host ends the fight.', gog, steam, third


if __name__ == '__main__':
    cases = []
    for build in (host_dies_first_form, host_dies_second_form):
        case, purpose, gog, steam, third = build()
        entry = {'id': case, 'purpose': purpose}
        for side, steps in (('gog', gog), ('steam', steam), ('third', third)):
            (HERE / f'{case}-{side}.json').write_text(json.dumps({'name': f'{case}-{side}', 'allowInvincible': True, 'steps': steps},
                                                                 indent=1, ensure_ascii=False), encoding='utf-8')
            entry[side] = f'{case}-{side}.json'
        cases.append(entry)
    (HERE / '2026-11-09-hosts.json').write_text(json.dumps({'card': 'soul-master', 'cases': cases}, indent=1), encoding='utf-8')
    print(len(cases), 'cases')
