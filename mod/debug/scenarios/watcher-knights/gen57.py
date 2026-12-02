"""Generates the watcher-knights battery: two copies of the game in the Watcher Knights arena."""
import json
from pathlib import Path

HERE = Path(__file__).parent
FIGHT = 'watcher-knights'
ROOM, DOOR = 'Ruins2_03', 'bot1'
INTS = 'nailDamage=5, health=9, maxHealth=9, maxHealthBase=9, screamLevel=0'
FALSE = 'killedBlackKnight, watcherChandelier'
ARENA = {'object': 'Battle Control', 'fsm': 'Battle Control'}
GATES = 'Ruins2_03_boss/Battle Gate, Ruins2_03_boss/Battle Gate (1)'


def step(action, args=None, **extra):
    s = {'action': action, 'args': {k: str(v) for k, v in (args or {}).items()}}
    s.update(extra)
    return s


def host_setup(case):
    return [
        step('resetSession', {'host': 'true'}),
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
        step('expectFightActive', {'fight': FIGHT, 'active': 'false'}),
        step('signal', {'name': f'{case}-clean'}),
        step('goToScene', {'scene': ROOM, 'gate': DOOR, 'from': 'top1'}, phase='arrange', timeoutSeconds=90),
        step('expectSceneHost', {'value': 'true'}),
        step('enterEncounter', dict(ARENA, offsetY='-0.4'), phase='arrange'),
        step('wait', {'seconds': 0.5}),
        step('expectWaitingAt', {'fight': FIGHT}),
    ]


def guest_setup(case):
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
        step('waitForSignal', {'name': f'{case}-g-in'}, timeoutSeconds=120),
        step('goToScene', {'scene': ROOM, 'gate': DOOR, 'from': 'top1'}, phase='arrange', timeoutSeconds=90),
        step('enterEncounter', dict(ARENA, offsetY='-0.4'), phase='arrange'),
        step('expectFightActive', {'fight': FIGHT, 'active': 'true'}, timeoutSeconds=60),
        step('screenshot', {'name': f'{case}-steam-started'}),
    ]


def base():
    case = 's57-watchers'
    gog = host_setup(case) + [
        step('expectWaitPoint'),
        # A knight resting in the arena cannot be hurt while the start is held.
        step('hitBoss', {'boss': 'Black Knight 1', 'held': 'true', 'fsm': 'Black Knight', 'readyState': 'Rest'}, timeoutSeconds=30),
        step('screenshot', {'name': f'{case}-waiting'}),
        step('signal', {'name': f'{case}-g-in'}),
        step('expectFightActive', {'fight': FIGHT, 'active': 'true'}, timeoutSeconds=60),
        step('expectBattleGates', {'closed': 'true', 'objects': GATES}, timeoutSeconds=15),
        # With the other player beside the first knight and the host away, the knight goes for the nearest one.
        step('placeForTargeting', {'boss': 'Black Knight 1', 'offset': 14}, timeoutSeconds=30),
        step('waitForSignal', {'name': f'{case}-s-near'}, timeoutSeconds=60),
        step('assertBossTarget', {'object': 'Black Knight 1', 'fsm': 'Black Knight', 'state': 'Idle', 'expected': 'remote', 'remoteStatus': 'Alive'},
             timeoutSeconds=30),
        step('freeKnight'),
        # The first knights fall to the host; the arena must go on to the next ones.
        step('killEnemies', {'prefix': 'Black Knight', 'seconds': 6, 'controller': 'Battle Control', 'watched': 'Black Knight 2'},
             phase='act', timeoutSeconds=40),
        step('expectFightActive', {'fight': FIGHT, 'active': 'true'}),
        step('die', phase='act'),
        step('assertSpectator', {'expected': 'watching'}, timeoutSeconds=40),
        step('screenshot', {'name': f'{case}-watching'}),
        step('signal', {'name': f'{case}-watching'}),
        step('assertSpectator', {'expected': 'bench'}, timeoutSeconds=180),
        step('expectFightActive', {'fight': FIGHT, 'active': 'false'}),
    ]
    steam = guest_setup(case) + [
        step('placeForTargeting', {'boss': 'Black Knight 1', 'offset': 2}, timeoutSeconds=30),
        step('signal', {'name': f'{case}-s-near'}),
        step('waitForSignal', {'name': f'{case}-watching'}, timeoutSeconds=180),
        step('freeKnight'),
        # The host died in the middle of the sequence: this copy takes the arena over and brings it to its end.
        step('expectSceneHost', {'value': 'true'}, timeoutSeconds=30),
        step('defeatEncounter', dict(ARENA, end='End', everyEnemy='true'), phase='act', timeoutSeconds=180),
        step('expectEncounter', dict(ARENA, state='End'), timeoutSeconds=30),
        step('expectFightActive', {'fight': FIGHT, 'active': 'false'}, timeoutSeconds=30),
        step('expectBattleGates', {'closed': 'false', 'objects': GATES}, timeoutSeconds=15),
        step('screenshot', {'name': f'{case}-end'}),
    ]
    return case, 'Start, wait with the knights protected, sequence, host death mid-sequence, spectator and end at End.', gog, steam


def chandelier():
    case = 's57-chandelier'
    hit = step('fightFsm', {'object': 'chandelier', 'fsm': 'Control', 'event': 'HIT'})
    gog = host_setup(case) + [
        hit, step('wait', {'seconds': 0.3}), hit, step('wait', {'seconds': 0.3}), hit,
        # Struck while the others are still on their way, the chandelier stays where it hangs.
        step('expectEncounter', {'object': 'chandelier', 'fsm': 'Control', 'state': 'Idle'}, timeoutSeconds=5),
        step('signal', {'name': f'{case}-g-in'}),
        step('expectFightActive', {'fight': FIGHT, 'active': 'true'}, timeoutSeconds=60),
        step('wait', {'seconds': 2}),
    ]
    for _ in range(12):
        gog += [hit, step('wait', {'seconds': 0.4})]
    gog += [
        # Once the fight has begun it falls as in the game.
        step('expectEncounter', {'object': 'chandelier', 'fsm': 'Control', 'state': 'Slam'}, timeoutSeconds=20),
        step('screenshot', {'name': f'{case}-fallen'}),
        step('defeatEncounter', dict(ARENA, end='End', everyEnemy='true'), phase='act', timeoutSeconds=180),
        step('expectFightActive', {'fight': FIGHT, 'active': 'false'}, timeoutSeconds=30),
        step('signal', {'name': f'{case}-ended'}),
    ]
    steam = guest_setup(case) + [
        step('waitForSignal', {'name': f'{case}-ended'}, timeoutSeconds=240),
        step('expectFightActive', {'fight': FIGHT, 'active': 'false'}, timeoutSeconds=30),
    ]
    return case, 'The chandelier ignores hits during the wait and falls once the fight has begun.', gog, steam


cases = []
for build in (base, chandelier):
    case, purpose, gog, steam = build()
    for side, steps in (('gog', gog), ('steam', steam)):
        (HERE / f'{case}-{side}.json').write_text(json.dumps({'name': f'{case}-{side}', 'allowInvincible': True, 'steps': steps},
                                                             indent=1, ensure_ascii=False), encoding='utf-8')
    cases.append({'id': case, 'purpose': purpose, 'gog': f'{case}-gog.json', 'steam': f'{case}-steam.json'})
(HERE / '2026-11-09.json').write_text(json.dumps({'card': 'watcher-knights', 'cases': cases}, indent=1), encoding='utf-8')
print(len(cases), 'cases')
