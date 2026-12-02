"""Generates the nosk-corridor battery: two copies of the game in Nosk's room and in the rooms of its mimics."""
import json
from pathlib import Path

HERE = Path(__file__).parent
FIGHT = 'nosk'
ROOM, DOOR = 'Deepnest_32', 'left1'
BOSS = 'Mimic Spider'
INTS = 'nailDamage=5, health=9, maxHealth=9, maxHealthBase=9'
START = {'object': 'Gate Closer', 'fsm': 'Close'}
GATES = 'Battle Gate Deepnest, Battle Gate Deepnest (1)'
MIMICS = 'Deepnest_31'
# The boss is fighting once it is no longer the bait nor turning into itself; its attack states pass too quickly to name one.
AWAKE = 'not:Init|Hollow Idle|Trans 1|Trans 2|Trans 3|Trans 4|Trans 5|Roar End|Encountered|Wake|Init R|Init L|GG Pause|GG Activate|Sincroniza Wait Hollow Idle TRANSFORM|Sincroniza Wait Encountered WAKE'
# The fight starts at the first trigger, which shuts only the gate behind it.
FIRST_GATE = 'Battle Gate Deepnest'
CORRIDOR_GATES = 'Battle Gate Deepnest (1), Battle Gate Deepnest (2), Battle Gate Deepnest (3), Battle Gate Deepnest (4)'


def step(action, args=None, **extra):
    s = {'action': action, 'args': {k: str(v) for k, v in (args or {}).items()}}
    s.update(extra)
    return s


def falses(refight):
    # A rematch is the room after the boss was met once: it waits awake in the arena instead of posing as the bait.
    return 'killedMimicSpider' if refight else 'encounteredMimicSpider, killedMimicSpider'


def encountered(refight):
    return [step('setPlayerBool', {'field': 'encounteredMimicSpider', 'value': 'true'}, phase='arrange')] if refight else []


def host_setup(case, refight=False, scene=ROOM, door=DOOR):
    return [
        step('resetSession', {'host': 'true'}),
        step('traceModLog'),
        step('waitForMenu'),
        step('wait', {'seconds': 3}),
        step('armNextLoad', {'slot': 4, 'scene': 'Town', 'gate': 'bot1', 'falseFields': falses(refight), 'intFields': INTS,
                             'forget': f'{ROOM}/*, {MIMICS}/*'}, phase='arrange'),
        step('hostServer', {'slot': 4, 'username': 'Gog'}, phase='arrange', timeoutSeconds=90),
        step('wait', {'seconds': 1}),
        step('signal', {'name': f'{case}-hosted'}),
        step('waitForSignal', {'name': f'{case}-joined'}, timeoutSeconds=90),
        step('expectConnected', {'others': 1}),
        step('prepareBossWorld', {'scenes': f'{ROOM}, {MIMICS}', 'falseFields': falses(refight), 'intFields': INTS, 'server': 'true'},
             phase='arrange', timeoutSeconds=60),
    ] + encountered(refight) + [
        step('expectFightActive', {'fight': FIGHT, 'active': 'false'}),
        step('signal', {'name': f'{case}-clean'}),
        step('goToScene', {'scene': scene, 'gate': door}, phase='arrange', timeoutSeconds=90),
        step('expectSceneHost', {'value': 'true'}),
    ]


def guest_setup(case, refight=False, scene=ROOM, door=DOOR):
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
    ] + encountered(refight) + [
        step('waitForSignal', {'name': f'{case}-g-in'}, timeoutSeconds=150),
        step('goToScene', {'scene': scene, 'gate': door}, phase='arrange', timeoutSeconds=90),
    ]


def enter():
    return [step('enterEncounter', START, phase='arrange'), step('wait', {'seconds': 0.5})]


def started():
    return [
        step('expectFightActive', {'fight': FIGHT, 'active': 'true'}, timeoutSeconds=60),
        step('setPlayerBool', {'field': 'isInvincible', 'value': 'true'}, phase='arrange'),
    ]


def won():
    return [
        step('expectFightActive', {'fight': FIGHT, 'active': 'false'}, timeoutSeconds=60),
        step('expectPlayerBool', {'field': 'killedMimicSpider', 'value': 'true'}, timeoutSeconds=30),
        step('expectBattleGates', {'closed': 'false', 'objects': GATES}, timeoutSeconds=30),
    ]


def first():
    case = 's104-first'
    gog = host_setup(case) + enter() + [
        # The first trigger holds the knight; the boss still poses as the bait and the gate behind stays open.
        step('expectWaitingAt', {'fight': FIGHT}),
        step('expectEncounter', {'object': BOSS, 'fsm': BOSS, 'state': 'Hollow Idle'}, timeoutSeconds=10),
        step('expectBattleGates', {'closed': 'false', 'objects': GATES}),
        step('screenshot', {'name': f'{case}-waiting'}),
        # Giving up takes the knight back to the door and ends its wait.
        step('leaveEncounterWait', timeoutSeconds=20),
        step('expectWaitingAt', {'fight': ''}),
        step('screenshot', {'name': f'{case}-gave-up'}),
    ] + enter() + [
        step('expectWaitingAt', {'fight': FIGHT}),
        step('signal', {'name': f'{case}-g-in'}),
        # The other player arrives and the countdown starts; it stops only if someone disconnects, and the room waits again.
        step('expectCountdown', {'number': 3}, timeoutSeconds=90),
        step('waitForSignal', {'name': f'{case}-s-gone'}, timeoutSeconds=30),
        step('wait', {'seconds': 5}),
        step('expectWaitingAt', {'fight': FIGHT}),
        step('expectFightActive', {'fight': FIGHT, 'active': 'false'}),
        step('expectBattleGates', {'closed': 'false', 'objects': GATES}),
        step('screenshot', {'name': f'{case}-countdown-stopped'}),
        step('signal', {'name': f'{case}-g-again'}),
        step('expectCountdown', {'number': 3}, timeoutSeconds=120),
    ] + started() + [
        step('expectBattleGates', {'closed': 'true', 'objects': FIRST_GATE}, timeoutSeconds=20),
        step('expectEncounter', {'object': BOSS, 'fsm': BOSS, 'state': 'Hollow Idle'}),
        # Walking up to the bait sets the boss off; its shell opens only once it has roared.
        step('moveHeroTo', {'target': 'Knight Idle'}),
        step('expectEncounter', {'object': BOSS, 'fsm': BOSS, 'state': AWAKE}, timeoutSeconds=40),
        step('screenshot', {'name': f'{case}-fight'}),
        step('defeatBoss', {'boss': BOSS}, phase='act', timeoutSeconds=30),
    ] + won() + [
        step('screenshot', {'name': f'{case}-won'}),
        step('freeKnight'),
        step('signal', {'name': f'{case}-ended'}),
    ]
    steam = guest_setup(case) + enter() + [
        step('expectWaitingAt', {'fight': FIGHT}),
        step('expectCountdown', {'number': 3}, timeoutSeconds=30),
        step('disconnect', phase='act'),
        step('signal', {'name': f'{case}-s-gone'}),
        step('waitForSignal', {'name': f'{case}-g-again'}, timeoutSeconds=60),
        step('joinServer', {'username': 'Steam'}, phase='arrange', timeoutSeconds=90),
        step('expectConnected', {'others': 1}),
        step('goToScene', {'scene': ROOM, 'gate': DOOR}, phase='arrange', timeoutSeconds=90),
    ] + enter() + [
        step('expectWaitingAt', {'fight': FIGHT}),
    ] + started() + [
        step('waitForSignal', {'name': f'{case}-ended'}, timeoutSeconds=200),
    ] + won() + [step('freeKnight')]
    return case, ('First encounter: the wait at the first trigger, giving up, a disconnection stopping the countdown, the start '
                  'for both, the boss setting off at the bait and the win for both.'), gog, steam


def refight():
    case = 's104-refight'
    gog = host_setup(case, refight=True) + enter() + [
        step('expectWaitingAt', {'fight': FIGHT}),
        step('signal', {'name': f'{case}-g-in'}),
        step('expectCountdown', {'number': 3}, timeoutSeconds=90),
    ] + started() + [
        step('expectBattleGates', {'closed': 'true', 'objects': FIRST_GATE}, timeoutSeconds=20),
        # Met once already, the boss wakes in the arena instead of posing as the bait.
        step('moveHeroTo', {'target': BOSS, 'offsetX': -8}),
        step('expectEncounter', {'object': BOSS, 'fsm': BOSS, 'state': AWAKE}, timeoutSeconds=40),
        step('screenshot', {'name': f'{case}-fight'}),
        step('defeatBoss', {'boss': BOSS}, phase='act', timeoutSeconds=30),
    ] + won() + [
        step('freeKnight'),
        step('signal', {'name': f'{case}-ended'}),
    ]
    steam = guest_setup(case, refight=True) + enter() + started() + [
        step('waitForSignal', {'name': f'{case}-ended'}, timeoutSeconds=200),
    ] + won() + [step('freeKnight')]
    return case, 'Rematch: the same wait at the first trigger, the boss awake in the arena and the win for both.', gog, steam


def damage():
    case = 's104-damage'
    gog = host_setup(case) + enter() + [
        step('signal', {'name': f'{case}-g-in'}),
    ] + started() + [
        step('moveHeroTo', {'target': 'Knight Idle'}),
        step('expectEncounter', {'object': BOSS, 'fsm': BOSS, 'state': AWAKE}, timeoutSeconds=40),
        step('signal', {'name': f'{case}-awake'}),
        step('recordDamage', {'enemy': BOSS}),
        step('nailSwings', {'enemy': BOSS, 'count': 4}, phase='act', timeoutSeconds=120),
        step('signal', {'name': f'{case}-host-done'}),
        step('waitForSignal', {'name': f'{case}-guest-done'}, timeoutSeconds=240),
        step('expectDamageShare', {'players': 2, 'kinds': 'nail-local, nail-remote'}),
        step('freeKnight'),
        step('signal', {'name': f'{case}-ended'}),
    ]
    steam = guest_setup(case) + enter() + started() + [
        step('waitForSignal', {'name': f'{case}-host-done'}, timeoutSeconds=240),
        step('nailSwings', {'enemy': BOSS, 'count': 3}, phase='act', timeoutSeconds=120),
        step('signal', {'name': f'{case}-guest-done'}),
        step('freeKnight'),
        step('waitForSignal', {'name': f'{case}-ended'}, timeoutSeconds=120),
    ]
    return case, 'Real nail hits from both players on the awake boss are divided by the factor.', gog, steam


def roar_handover():
    case = 's104-roar-handover'
    gog = host_setup(case) + enter() + [
        step('signal', {'name': f'{case}-g-in'}),
    ] + started() + [
        step('moveHeroTo', {'target': 'Knight Idle'}),
        step('expectEncounter', {'object': BOSS, 'fsm': BOSS, 'state': 'Trans 1'}, timeoutSeconds=20),
        # The room host dies while the boss is still turning from the bait into itself.
        step('die', phase='act'),
        step('assertSpectator', {'expected': 'watching'}, timeoutSeconds=40),
        step('signal', {'name': f'{case}-watching'}),
        step('assertSpectator', {'expected': 'bench'}, timeoutSeconds=300),
        step('expectFightActive', {'fight': FIGHT, 'active': 'false'}),
        step('expectPlayerBool', {'field': 'killedMimicSpider', 'value': 'true'}, timeoutSeconds=30),
    ]
    steam = guest_setup(case) + enter() + started() + [
        step('waitForSignal', {'name': f'{case}-watching'}, timeoutSeconds=120),
        step('expectSceneHost', {'value': 'true'}, timeoutSeconds=30),
        # The new host carries the transformation on and the shell opens only once the boss has roared.
        step('expectEncounter', {'object': BOSS, 'fsm': BOSS, 'state': AWAKE}, timeoutSeconds=40),
        step('recordDamage', {'enemy': BOSS}),
        step('nailSwings', {'enemy': BOSS, 'count': 3}, phase='act', timeoutSeconds=150),
        step('expectDamageShare', {'players': 2, 'kinds': 'nail-local'}),
        step('screenshot', {'name': f'{case}-new-host'}),
        step('defeatBoss', {'boss': BOSS}, phase='act', timeoutSeconds=30),
    ] + won() + [
        step('screenshot', {'name': f'{case}-won'}),
        step('freeKnight'),
    ]
    return case, ('The room host dies during the transformation; the other player takes the room over, the boss finishes '
                  'roaring, takes divided damage and the fight ends for both.'), gog, steam


def mimics():
    case = 's104-mimics'
    # Both knights stand in the room of three mimics; each game logs the player its mimics pose as.
    gog = host_setup(case, scene=MIMICS, door='right2') + [
        step('signal', {'name': f'{case}-g-in'}),
        step('waitForSignal', {'name': f'{case}-s-here'}, timeoutSeconds=120),
        step('wait', {'seconds': 2}),
        step('screenshot', {'name': f'{case}-dressed'}),
        # Set off here, the mimic goes in the other game as well.
        step('enterEncounter', {'object': 'Mimic Spider Fake2', 'fsm': 'Control'}, phase='act'),
        step('expectEncounter', {'object': 'Mimic Spider Fake2', 'fsm': 'Control', 'state': 'Disappear'}, timeoutSeconds=10),
        step('signal', {'name': f'{case}-g-fake2'}),
        step('waitForSignal', {'name': f'{case}-s-fake3'}, timeoutSeconds=60),
        step('expectEncounter', {'object': 'Mimic Spider Fake3', 'fsm': 'Control', 'state': 'Run'}, timeoutSeconds=10),
        step('screenshot', {'name': f'{case}-followed'}),
        step('signal', {'name': f'{case}-ended'}),
    ]
    steam = guest_setup(case, scene=MIMICS, door='right2') + [
        step('signal', {'name': f'{case}-s-here'}),
        step('wait', {'seconds': 2}),
        step('screenshot', {'name': f'{case}-dressed'}),
        step('waitForSignal', {'name': f'{case}-g-fake2'}, timeoutSeconds=90),
        step('expectEncounter', {'object': 'Mimic Spider Fake2', 'fsm': 'Control', 'state': 'Disappear'}, timeoutSeconds=10),
        step('enterEncounter', {'object': 'Mimic Spider Fake3', 'fsm': 'Control'}, phase='act'),
        step('expectEncounter', {'object': 'Mimic Spider Fake3', 'fsm': 'Control', 'state': 'Run'}, timeoutSeconds=10),
        step('signal', {'name': f'{case}-s-fake3'}),
        step('waitForSignal', {'name': f'{case}-ended'}, timeoutSeconds=60),
    ]
    return case, ('Mimics pose as the same drawn player in both games, and one set off in either game goes in the other '
                  'as well.'), gog, steam


def corridor():
    case = 's104-corridor'
    # Real walking: the host runs ahead to the bait while the other player stays at the start. No gate may shut
    # and the boss must keep still until both have walked the whole way in.
    gog = host_setup(case) + enter() + [
        step('signal', {'name': f'{case}-g-in'}),
    ] + started() + [
        step('walk', {'direction': 'right', 'seconds': 10, 'through': 'true'}, phase='act'),
        step('expectHeroNear', {'x': 92, 'y': 4.4, 'tolerance': 10}),
        step('expectBattleGates', {'closed': 'false', 'objects': CORRIDOR_GATES}),
        step('expectEncounter', {'object': BOSS, 'fsm': BOSS, 'state': 'Sincroniza Wait Hollow Idle TRANSFORM'}, timeoutSeconds=10),
        step('screenshot', {'name': f'{case}-ahead'}),
        step('signal', {'name': f'{case}-g-ahead'}),
        step('waitForSignal', {'name': f'{case}-s-in'}, timeoutSeconds=60),
        step('expectBattleGates', {'closed': 'true', 'objects': CORRIDOR_GATES}, timeoutSeconds=10),
        step('expectEncounter', {'object': BOSS, 'fsm': BOSS, 'state': AWAKE}, timeoutSeconds=30),
        step('screenshot', {'name': f'{case}-awake'}),
        step('signal', {'name': f'{case}-ended'}),
    ]
    steam = guest_setup(case) + enter() + started() + [
        step('waitForSignal', {'name': f'{case}-g-ahead'}, timeoutSeconds=60),
        step('expectHeroNear', {'x': 29, 'y': 4.4, 'tolerance': 2}),
        step('walk', {'direction': 'right', 'seconds': 7, 'through': 'true'}, phase='act'),
        step('expectHeroNear', {'x': 80, 'y': 4.4, 'tolerance': 9}),
        step('screenshot', {'name': f'{case}-in'}),
        step('signal', {'name': f'{case}-s-in'}),
        step('waitForSignal', {'name': f'{case}-ended'}, timeoutSeconds=60),
        step('screenshot', {'name': f'{case}-awake'}),
    ]
    return case, ('Walking: one player runs ahead to the bait and the other stays behind; no gate shuts and the boss keeps '
                  'still until both are in, then the gates shut and the boss sets off.'), gog, steam


def trace():
    case = 's104-trace'
    # Both walk the corridor together, wait in front of Nosk and fight standing still; the host writes where the
    # boss is, how fast it moves and what it touches, to find what stops a charge.
    walk = [step('walk', {'direction': 'right', 'seconds': 3, 'through': 'true'}, phase='act') for _ in range(9)]
    gog = host_setup(case) + [step('signal', {'name': f'{case}-g-in'})] + walk + [
        step('expectFightActive', {'fight': FIGHT, 'active': 'true'}, timeoutSeconds=60),
        step('setPlayerBool', {'field': 'isInvincible', 'value': 'true'}, phase='arrange'),
        # Where both stood on the step when the boss froze in the manual test.
        step('placeKnight', {'x': 92.3, 'y': 7.4}, phase='arrange'),
        step('traceBoss', {'boss': BOSS, 'fsm': BOSS, 'seconds': 120}, timeoutSeconds=150),
        step('signal', {'name': f'{case}-ended'}),
    ]
    steam = guest_setup(case) + walk + [
        step('expectFightActive', {'fight': FIGHT, 'active': 'true'}, timeoutSeconds=60),
        step('setPlayerBool', {'field': 'isInvincible', 'value': 'true'}, phase='arrange'),
        step('placeKnight', {'x': 91.1, 'y': 7.4}, phase='arrange'),
        step('waitForSignal', {'name': f'{case}-ended'}, timeoutSeconds=200),
    ]
    return case, 'Trace of Nosk through a fight, with what its body touches, to find what stops a charge.', gog, steam


cases = []
for build in (trace, corridor, first, refight, damage, roar_handover):
    case, purpose, gog, steam = build()
    for side, steps in (('gog', gog), ('steam', steam)):
        (HERE / f'{case}-{side}.json').write_text(json.dumps({'name': f'{case}-{side}', 'allowInvincible': True, 'steps': steps},
                                                             indent=1, ensure_ascii=False), encoding='utf-8')
    cases.append({'id': case, 'purpose': purpose, 'gog': f'{case}-gog.json', 'steam': f'{case}-steam.json'})
(HERE / '2026-11-10.json').write_text(json.dumps({'card': 'nosk-corridor', 'cases': cases}, indent=1), encoding='utf-8')
print(len(cases), 'cases')
