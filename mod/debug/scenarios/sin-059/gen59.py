"""Generates the SIN-059 battery: two copies of the game in Uumuu's room."""
import json
from pathlib import Path

HERE = Path(__file__).parent
FIGHT = 'uumuu'
ROOM, DOOR = 'Fungus3_archive_02', 'top1'
BOSS = 'Mega Jellyfish'
FALSE = 'defeatedMegaJelly, encounteredMegaJelly'
INTS = 'nailDamage=5, health=9, maxHealth=9, maxHealthBase=9'
START = {'object': 'Battle Scene', 'fsm': 'Control'}
GATES = 'Fungus3_archive_02_boss/Battle Gate Archives (2)'
# Wake Pause, Wake Rumble, Burst and Start: the boss refuses every hit while it rises.
INTRO = 7


def step(action, args=None, **extra):
    s = {'action': action, 'args': {k: str(v) for k, v in (args or {}).items()}}
    s.update(extra)
    return s


def host_setup(case, crest=False, fall=False):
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
    ]
    if crest:
        # Defender's Crest: its clouds follow the knight and hurt enemies through the game's extra damage.
        steps += [step('setPlayerBool', {'field': 'gotCharm_10', 'value': 'true'}, phase='arrange'),
                  step('setPlayerBool', {'field': 'equippedCharm_10', 'value': 'true'}, phase='arrange')]
    steps += [
        step('signal', {'name': f'{case}-hosted'}),
        step('waitForSignal', {'name': f'{case}-joined'}, timeoutSeconds=90),
        step('expectConnected', {'others': 1}),
        step('prepareBossWorld', {'scenes': f'{ROOM}, {ROOM}_boss', 'falseFields': FALSE, 'intFields': INTS, 'server': 'true'},
             phase='arrange', timeoutSeconds=60),
        step('expectFightActive', {'fight': FIGHT, 'active': 'false'}),
        step('signal', {'name': f'{case}-clean'}),
        step('goToScene', {'scene': ROOM, 'gate': DOOR}, phase='arrange', timeoutSeconds=90),
        step('expectSceneHost', {'value': 'true'}),
    ] + ([
        # The door is far above the arena; the knight is put over the arrival recorded in the arena editor and lands
        # inside the area that starts the fight on its own.
        step('placeKnight', {'x': 63.29, 'y': 107.5}, phase='arrange'), step('freeKnight'), step('wait', {'seconds': 2}),
    ] if fall else [
        step('enterEncounter', START, phase='arrange'),
        step('wait', {'seconds': 0.5}),
    ]) + [
        step('expectWaitingAt', {'fight': FIGHT}),
    ]
    return steps


def guest_setup(case, fall=False):
    return [
        step('resetSession'),
        step('traceModLog'),
        step('waitForMenu'),
        step('waitForSignal', {'name': f'{case}-hosted'}, timeoutSeconds=90),
        step('joinServer', {'username': 'Steam'}, phase='arrange', timeoutSeconds=90),
        step('wait', {'seconds': 1}),
        step('expectConnected', {'others': 1}),
        step('signal', {'name': f'{case}-joined'}),
        step('waitForSignal', {'name': f'{case}-clean'}, timeoutSeconds=90),
        step('waitForSignal', {'name': f'{case}-g-in'}, timeoutSeconds=150),
        step('goToScene', {'scene': ROOM, 'gate': DOOR}, phase='arrange', timeoutSeconds=90),
    ] + ([ step('placeKnight', {'x': 63.29, 'y': 107.5}, phase='arrange'), step('freeKnight'), step('wait', {'seconds': 2}) ] if fall else [step('enterEncounter', START, phase='arrange')]) + [
        step('expectFightActive', {'fight': FIGHT, 'active': 'true'}, timeoutSeconds=60),
        step('setPlayerBool', {'field': 'isInvincible', 'value': 'true'}, phase='arrange'),
    ]


def host_starts(case):
    return [
        step('signal', {'name': f'{case}-g-in'}),
        step('expectFightActive', {'fight': FIGHT, 'active': 'true'}, timeoutSeconds=60),
        step('setPlayerBool', {'field': 'isInvincible', 'value': 'true'}, phase='arrange'),
    ]


def start():
    case = 's59-start'
    gog = host_setup(case, fall=True) + [
        # The boss sleeps through the wait, and the knight that gives up is carried along the recorded way out.
        step('expectEncounter', {'object': BOSS, 'fsm': BOSS, 'state': 'Sleep'}, timeoutSeconds=10),
        step('expectWaitPoint'),
        step('screenshot', {'name': f'{case}-waiting'}),
    ] + host_starts(case) + [
        step('expectBattleGates', {'closed': 'true', 'objects': GATES}, timeoutSeconds=20),
        step('wait', {'seconds': INTRO}),
        step('placeForTargeting', {'boss': BOSS, 'offset': 14}, timeoutSeconds=30),
        step('waitForSignal', {'name': f'{case}-s-near'}, timeoutSeconds=60),
        step('assertBossTarget', {'object': BOSS, 'fsm': BOSS, 'state': 'Idle', 'expected': 'remote', 'remoteStatus': 'Alive'},
             timeoutSeconds=40),
        step('screenshot', {'name': f'{case}-fight'}),
        step('freeKnight'),
        step('signal', {'name': f'{case}-ended'}),
    ]
    steam = guest_setup(case, fall=True) + [
        step('wait', {'seconds': INTRO}),
        step('placeForTargeting', {'boss': BOSS, 'offset': 2}, timeoutSeconds=30),
        step('signal', {'name': f'{case}-s-near'}),
        step('waitForSignal', {'name': f'{case}-ended'}, timeoutSeconds=150),
        step('freeKnight'),
    ]
    return case, 'Wait with Uumuu asleep, start for both, gate closed and the boss aiming at the nearest player.', gog, steam


def core():
    case = 's59-core'
    gog = host_setup(case, crest=True) + host_starts(case) + [
        step('recordDamage', {'enemy': BOSS}),
        step('wait', {'seconds': INTRO}),
        # The shell refuses the nail; Quirrel's strike opens it and the nail is divided.
        step('nailSwings', {'enemy': BOSS, 'count': 3, 'shut': 'true'}, phase='act', timeoutSeconds=60),
        step('nailSwings', {'enemy': BOSS, 'count': 4}, phase='act', timeoutSeconds=120),
        step('signal', {'name': f'{case}-host-done'}),
        step('waitForSignal', {'name': f'{case}-guest-done'}, timeoutSeconds=240),
        step('stayBeside', {'enemy': BOSS, 'seconds': 4, 'gap': -3}, phase='act', timeoutSeconds=20),
        step('expectDamageShare', {'players': 2, 'kinds': 'nail-local, nail-remote, extra', 'refused': 'nail-local, nail-remote'}),
        step('screenshot', {'name': f'{case}-end'}),
        step('freeKnight'),
        step('signal', {'name': f'{case}-ended'}),
    ]
    steam = guest_setup(case) + [
        step('waitForSignal', {'name': f'{case}-host-done'}, timeoutSeconds=240),
        # The other player's swings land on its copy and HKMP replays them on the room host's boss.
        step('nailSwings', {'enemy': BOSS, 'count': 2, 'shut': 'true'}, phase='act', timeoutSeconds=60),
        step('nailSwings', {'enemy': BOSS, 'count': 3}, phase='act', timeoutSeconds=120),
        step('signal', {'name': f'{case}-guest-done'}),
        step('freeKnight'),
        step('waitForSignal', {'name': f'{case}-ended'}, timeoutSeconds=120),
    ]
    return case, 'Real nail hits refused by the shell and divided once Quirrel opens it, from both players, and divided charm extra damage.', gog, steam


def handover():
    case = 's59-handover'
    gog = host_setup(case) + host_starts(case) + [
        step('wait', {'seconds': INTRO + 2}),
        step('die', phase='act'),
        step('assertSpectator', {'expected': 'watching'}, timeoutSeconds=40),
        step('screenshot', {'name': f'{case}-watching'}),
        step('signal', {'name': f'{case}-watching'}),
        step('assertSpectator', {'expected': 'bench'}, timeoutSeconds=300),
        step('expectFightActive', {'fight': FIGHT, 'active': 'false'}),
        step('expectPlayerBool', {'field': 'defeatedMegaJelly', 'value': 'true'}, timeoutSeconds=30),
    ]
    steam = guest_setup(case) + [
        step('waitForSignal', {'name': f'{case}-watching'}, timeoutSeconds=120),
        # The host died watching; this copy takes the room over, and Quirrel must still open the shell here.
        step('expectSceneHost', {'value': 'true'}, timeoutSeconds=30),
        step('recordDamage', {'enemy': BOSS}),
        step('nailSwings', {'enemy': BOSS, 'count': 2, 'shut': 'true'}, phase='act', timeoutSeconds=60),
        step('nailSwings', {'enemy': BOSS, 'count': 3}, phase='act', timeoutSeconds=150),
        step('expectDamageShare', {'players': 2, 'kinds': 'nail-local', 'refused': 'nail-local'}),
        step('screenshot', {'name': f'{case}-new-host'}),
        step('defeatBoss', {'boss': BOSS}, phase='act', timeoutSeconds=30),
        step('expectFightActive', {'fight': FIGHT, 'active': 'false'}, timeoutSeconds=60),
        step('expectPlayerBool', {'field': 'defeatedMegaJelly', 'value': 'true'}, timeoutSeconds=30),
        step('expectBattleGates', {'closed': 'false', 'objects': GATES}, timeoutSeconds=30),
        step('screenshot', {'name': f'{case}-won'}),
        step('freeKnight'),
    ]
    return case, 'The host dies; the other player takes the room over, Quirrel still opens the shell, the damage stays divided and the fight ends for both.', gog, steam


def burst():
    case = 's59-burst'
    # The other player enters first and holds the room; it goes silent as the fight is released, so the room
    # passes to the server's player about five seconds later, while Uumuu is rising out of the water.
    gog = [
        step('resetSession', {'host': 'true'}), step('traceModLog'), step('waitForMenu'), step('wait', {'seconds': 3}),
        step('armNextLoad', {'slot': 4, 'scene': 'Town', 'gate': 'bot1', 'falseFields': FALSE, 'intFields': INTS,
                             'forget': f'{ROOM}/*, {ROOM}_boss/*'}, phase='arrange'),
        step('hostServer', {'slot': 4, 'username': 'Gog'}, phase='arrange', timeoutSeconds=90),
        step('getUp', phase='arrange'), step('wait', {'seconds': 1}),
        step('signal', {'name': f'{case}-hosted'}),
        step('waitForSignal', {'name': f'{case}-joined'}, timeoutSeconds=90),
        step('expectConnected', {'others': 1}),
        step('prepareBossWorld', {'scenes': f'{ROOM}, {ROOM}_boss', 'falseFields': FALSE, 'intFields': INTS, 'server': 'true'},
             phase='arrange', timeoutSeconds=60),
        step('expectFightActive', {'fight': FIGHT, 'active': 'false'}),
        step('signal', {'name': f'{case}-clean'}),
        step('waitForSignal', {'name': f'{case}-s-in'}, timeoutSeconds=150),
        step('goToScene', {'scene': ROOM, 'gate': DOOR}, phase='arrange', timeoutSeconds=90),
        step('placeKnight', {'x': 63.29, 'y': 107.5}, phase='arrange'), step('freeKnight'), step('wait', {'seconds': 2}),
        step('expectSceneHost', {'value': 'false'}),
        step('expectFightActive', {'fight': FIGHT, 'active': 'true'}, timeoutSeconds=60),
        step('setPlayerBool', {'field': 'isInvincible', 'value': 'true'}, phase='arrange'),
        # From the release, through the handover about five seconds later, to the first moments as the new host.
        step('traceColliders', {'enemy': BOSS, 'seconds': 12}),
        step('expectSceneHost', {'value': 'true'}, timeoutSeconds=30),
        step('recordEnemy', {'enemy': BOSS}),
        step('screenshot', {'name': f'{case}-taken-over'}),
        step('recordDamage', {'enemy': BOSS}),
        step('nailSwings', {'enemy': BOSS, 'count': 2, 'shut': 'true'}, phase='act', timeoutSeconds=60),
        step('nailSwings', {'enemy': BOSS, 'count': 3}, phase='act', timeoutSeconds=150),
        step('expectDamageShare', {'players': 2, 'kinds': 'nail-local', 'refused': 'nail-local'}),
        step('recordEnemy', {'enemy': BOSS}),
        step('defeatBoss', {'boss': BOSS}, phase='act', timeoutSeconds=30),
        step('expectFightActive', {'fight': FIGHT, 'active': 'false'}, timeoutSeconds=60),
        step('expectPlayerBool', {'field': 'defeatedMegaJelly', 'value': 'true'}, timeoutSeconds=30),
        step('expectBattleGates', {'closed': 'false', 'objects': GATES}, timeoutSeconds=30),
        step('screenshot', {'name': f'{case}-won'}),
        step('freeKnight'),
        step('signal', {'name': f'{case}-ended'}),
    ]
    steam = [
        step('resetSession'), step('traceModLog'), step('waitForMenu'),
        step('waitForSignal', {'name': f'{case}-hosted'}, timeoutSeconds=90),
        step('joinServer', {'username': 'Steam'}, phase='arrange', timeoutSeconds=90),
        step('wait', {'seconds': 1}), step('expectConnected', {'others': 1}),
        step('signal', {'name': f'{case}-joined'}),
        step('waitForSignal', {'name': f'{case}-clean'}, timeoutSeconds=90),
        step('goToScene', {'scene': ROOM, 'gate': DOOR}, phase='arrange', timeoutSeconds=90),
        step('placeKnight', {'x': 63.29, 'y': 107.5}, phase='arrange'), step('freeKnight'), step('wait', {'seconds': 2}),
        step('expectSceneHost', {'value': 'true'}),
        step('expectWaitingAt', {'fight': FIGHT}),
        step('signal', {'name': f'{case}-s-in'}),
        step('expectFightActive', {'fight': FIGHT, 'active': 'true'}, timeoutSeconds=90),
        step('setPlayerBool', {'field': 'isInvincible', 'value': 'true'}, phase='arrange'),
        step('silenceConnection', {'seconds': 6.5, 'allowDrop': 'true'}, phase='act', timeoutSeconds=30),
        step('expectSceneHost', {'value': 'false'}, timeoutSeconds=30),
        step('waitForSignal', {'name': f'{case}-ended'}, timeoutSeconds=300),
        step('expectFightActive', {'fight': FIGHT, 'active': 'false'}, timeoutSeconds=30),
    ]
    return case, 'The room host goes silent as the fight starts; the room passes on while Uumuu rises, and the new host still hurts it in the windows Quirrel opens and wins.', gog, steam


def quirrel():
    case = 's59-quirrel'
    # Both knights stay on the arrival platform, unhurt, while Quirrel comes and strikes at least twice; each game
    # writes what it draws of him, so the guest's view can be compared with the host's and with the recordings.
    trace = step('traceDrawing', {'names': 'Quirrel Land, Quirrel Slash, White Flash, Strike Nail', 'seconds': 50}, timeoutSeconds=70)
    gog = host_setup(case, fall=True) + host_starts(case) + [
        trace,
        step('signal', {'name': f'{case}-ended'}),
    ]
    steam = guest_setup(case, fall=True) + [
        trace,
        step('waitForSignal', {'name': f'{case}-ended'}, timeoutSeconds=120),
    ]
    return case, 'What each game draws of Quirrel in his visits, with the guest that does not run the boss.', gog, steam


cases = []
for build in (start, core, handover, burst, quirrel):
    case, purpose, gog, steam = build()
    for side, steps in (('gog', gog), ('steam', steam)):
        (HERE / f'{case}-{side}.json').write_text(json.dumps({'name': f'{case}-{side}', 'allowInvincible': True, 'steps': steps},
                                                             indent=1, ensure_ascii=False), encoding='utf-8')
    cases.append({'id': case, 'purpose': purpose, 'gog': f'{case}-gog.json', 'steam': f'{case}-steam.json'})
(HERE / '2026-11-10.json').write_text(json.dumps({'card': 'SIN-059', 'cases': cases}, indent=1), encoding='utf-8')
print(len(cases), 'cases')

retry = {'card': 'SIN-059', 'cases': [c for c in cases if c['id'] in ('s59-quirrel',)]}
(HERE / '2026-11-10-retry.json').write_text(json.dumps(retry, indent=1), encoding='utf-8')
