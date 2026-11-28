"""Generates the SIN-116 battery: every beta fight started, waited for, fought and ended under one host.

The battery follows one rule set, kept in the testing document:
  - both knights are invincible from entering the room to the end of the fight;
  - each knight is put on a point declared in the fight's file under fights/, never on one worked out in play;
  - a person fights on the host copy, and the guest stays still inside the arena;
  - every case checks the wait, the release, the area, deaths, the end and the open room on both copies.

Usage:
  py gen116.py survey [fight...]  writes survey.json, a one-copy scenario that measures every fight's room into survey.output/
  py gen116.py points     chooses the points from survey.output/ into fights/, keeping each file's exceptions
  py gen116.py check      checks every file in fights/ against its room and stops on the first mismatch
  py gen116.py [fight...] checks, then writes the cases and card.json
"""
import json
import sys
from pathlib import Path

HERE = Path(__file__).parent
DATA = HERE.parent.parent.parent / 'src' / 'Sincroniza.Client' / 'Bosses' / 'Data'
ROOMS = HERE / 'survey.output'
FIGHTS = HERE / 'fights'
# Out of this card: Nosk and Broken Vessel until their own cards close, and the Deepnest arena for now.
LEFT_OUT = {'nosk', 'broken-vessel', 'deepnest-arena'}
# A fight without a waiting area is started at an object; how close a released knight must be to it.
REACH = {'hit': 10.0, 'dreamNail': 6.0, 'challenge': 6.0}
# How far apart the two knights start, so the guest's arrival is a walk and not a placement inside the host.
APART = 3.0
# Edges of the area are where gates close; a point there could end up on the wrong side.
EDGE = 1.0
# The fight itself is played by a person on the host copy; this is how long the case waits for it to end.
FIGHT_SECONDS = 1800
INTS = 'nailDamage=5, health=9, maxHealth=9, maxHealthBase=9'


def step(action, args=None, **extra):
    s = {'action': action, 'args': {k: str(v) for k, v in (args or {}).items()}}
    s.update(extra)
    return s


def has_area(data):
    return bool((data.get('waitGate') or {}).get('door'))


def fights():
    """Every beta fight: those with a waiting area, and those whose file under fights/ declares an object start."""
    for path in sorted(DATA.glob('*.json')):
        data = json.load(open(path, encoding='utf-8'))
        if data['id'] not in LEFT_OUT and (has_area(data) or 'start' in (load(FIGHTS / f'{data["id"]}.json') or {})):
            yield data


def area_fights():
    return (data for data in fights() if has_area(data))


def declared(data):
    """The fight's file, with the way in decided: walked back along the exit path where it can be, unless the file says no."""
    own = load(FIGHTS / f'{data["id"]}.json') or {}
    if 'start' not in own:
        own['walksBack'] = own.get('walksBack', walks_back(data))
    return own


def door(data):
    """Where a knight enters the fight's room. A boss part that only loads for a knight coming from a given door is
    loaded as if the knight came from it."""
    gate = data['waitGate']
    return {'scene': data['scenes'][0], 'gate': gate['door'], **({'from': gate['from']} if gate.get('from') else {})}


def walks_back(data):
    """True when the recorded exit path can be walked backwards: one way out, made only of walking and jumps."""
    path = (data.get('waitGate') or {}).get('path') or []
    return bool(path) and not any(p.get('dash') or p.get('doubleJump') or p.get('wallJump') for p in path)


def load(path):
    return json.load(open(path, encoding='utf-8')) if path.exists() else None


# Survey -----------------------------------------------------------------------------------------------------------

def survey(only=()):
    steps = [step('resetSession'), step('waitForMenu'), step('loadSave', {'slot': 4}, timeoutSeconds=120), step('getUp', timeoutSeconds=60)]
    for data in area_fights():
        if only and data['id'] not in only:
            continue
        gate, own = data['waitGate'], load(FIGHTS / f'{data["id"]}.json') or {}
        # A start woken by a trigger the fight's data does not name, and a room slow to show its area, are declared
        # in the fight's file.
        found = {'fight': data['id'], **({'trigger': own['trigger']} if own.get('trigger') else {})}
        steps += [
            step('prepareBossWorld', {'scenes': ', '.join(data['scenes']), 'falseFields': ', '.join(gate.get('falseFields', [])),
                                      'intFields': INTS, 'server': 'false'}, timeoutSeconds=60),
            step('goToScene', door(data), timeoutSeconds=90),
            step('wait', {'seconds': 2}),
        ]
        # The arena of some rooms only loads once the knight reaches it, so the survey walks in as a player would.
        if walks_back(data):
            steps.append(step('walkReversePath', {'fight': data['id'], 'until': 'area'}, timeoutSeconds=120))
        steps.append(step('surveyFight', found, timeoutSeconds=30))
    (HERE / 'survey.json').write_text(json.dumps({'name': 's116-survey', 'allowInvincible': True, 'steps': steps}, indent=1), encoding='utf-8')
    print(f'survey.json: {len(steps)} steps')


# Points -----------------------------------------------------------------------------------------------------------

def inside(area, p, edge=0.0):
    return area['left'] + edge <= p['x'] <= area['right'] - edge and area['bottom'] <= p['y'] <= area['top']


def in_trigger(t, p):
    # The knight stands with its centre above the trigger's floor, so the trigger is reached from its bottom up.
    return t['left'] <= p['x'] <= t['right'] and t['bottom'] - 1.0 <= p['y'] <= t['top']


def choose(room):
    area = room['area']
    floors = [f for f in room['floors'] if inside(area, f, EDGE)]
    starts = [f for f in floors if any(in_trigger(t, f) for t in room['triggers'])] if room['triggers'] else floors
    if not starts:
        return None, 'no floor inside the start trigger and the area'
    centre = room['triggers'][0] if room['triggers'] else area
    cx, cy = (centre['left'] + centre['right']) / 2, (centre['bottom'] + centre['top']) / 2
    first = min(starts, key=lambda f: (f['x'] - cx) ** 2 + (f['y'] - cy) ** 2)
    # The guest starts on the host's floor where it can, at a walking distance from it.
    rest = [f for f in floors if abs(f['x'] - first['x']) >= APART]
    if not rest:
        return None, 'no second floor spot in the area'
    second = min(rest, key=lambda f: 3 * abs(f['y'] - first['y']) + abs(abs(f['x'] - first['x']) - APART))
    return {'first': rnd(first), 'second': rnd(second)}, None


def rnd(p):
    return {'x': round(p['x'], 2), 'y': round(p['y'], 2)}


def points():
    FIGHTS.mkdir(exist_ok=True)
    for data in area_fights():
        room = load(ROOMS / f'room-{data["id"]}.json')
        if room is None:
            print(f'{data["id"]}: no survey')
            continue
        chosen, why = choose(room)
        if chosen is None:
            print(f'{data["id"]}: {why}')
            continue
        path = FIGHTS / f'{data["id"]}.json'
        own = load(path) or {}
        own.update(chosen)
        path.write_text(json.dumps(own, indent=1), encoding='utf-8')
        print(f'{data["id"]}: first {chosen["first"]}, second {chosen["second"]}')


# Check ------------------------------------------------------------------------------------------------------------

def start_problems(declared):
    start = declared.get('start') or {}
    out = [] if declared.get('door') else ['no entry door']
    if start.get('kind') not in REACH:
        out.append(f'unknown start kind {start.get("kind")}')
    needed = {'hit': ('boss', 'fsm', 'readyState'), 'dreamNail': ('object',), 'challenge': ('object', 'fsm')}.get(start.get('kind'), ())
    out += [f'start has no {key}' for key in needed if not start.get(key)]
    return out


def problems(fight, declared, room):
    if 'start' in declared:
        return start_problems(declared)
    if declared.get('walksBack'):
        return []
    if room is None:
        return ['no survey of the room']
    out, area, floors = [], room['area'], room['floors']
    for who in ('first', 'second'):
        p = declared.get(who)
        if p is None:
            out.append(f'no {who} point')
            continue
        if not inside(area, p):
            out.append(f'{who} point outside the area')
        if not any(abs(f['x'] - p['x']) <= 0.3 and abs(f['y'] - p['y']) <= 0.3 for f in floors):
            out.append(f'{who} point has no floor below it')
    p = declared.get('first')
    if p and room['triggers'] and not any(in_trigger(t, p) for t in room['triggers']):
        out.append('first point outside the start trigger')
    return out


def check(only=()):
    bad = 0
    for data in fights():
        if only and data['id'] not in only:
            continue
        found = problems(data['id'], declared(data), load(ROOMS / f'room-{data["id"]}.json'))
        for p in found:
            print(f'{data["id"]}: {p}')
        bad += bool(found)
    return bad == 0


# Cases ------------------------------------------------------------------------------------------------------------

def connection(fight, side):
    if side == 'gog':
        return [step('resetSession', {'host': 'true'}), step('waitForMenu'),
                step('hostServer', {'slot': 4, 'username': 'Gog'}, timeoutSeconds=240),
                step('signal', {'name': f's116-{fight}-hosted'}),
                step('waitForSignal', {'name': f's116-{fight}-joined'}, timeoutSeconds=240),
                step('expectConnected', {'others': 1})]
    return [step('resetSession'), step('waitForMenu'),
            step('waitForSignal', {'name': f's116-{fight}-hosted'}, timeoutSeconds=240),
            step('joinServer', {'username': 'Steam'}, timeoutSeconds=240),
            step('signal', {'name': f's116-{fight}-joined'}),
            step('expectConnected', {'others': 1})]


def case(data, own):
    if 'start' in own:
        return object_case(data, own)
    fight, gate = data['id'], data['waitGate']
    sig = lambda name: f's116-{fight}-{name}'
    prepare = step('prepareBossWorld', {'scenes': ', '.join(data['scenes']), 'falseFields': ', '.join(gate.get('falseFields', []) + own.get('falseFields', [])),
                                        'intFields': ', '.join(x for x in (INTS, own.get('intFields')) if x), 'server': 'true'}, timeoutSeconds=60)
    enter = [step('goToScene', door(data), timeoutSeconds=90),
             step('keepInvincible')]
    # A fight under investigation can trace the camera and the events of the objects its file names.
    if own.get('trace'):
        enter += [step('traceCamera'), step('traceEvents', {'names': ', '.join(own['trace'])})]
    # An encounter that talks before fighting shows its text on every copy, and each copy reads it to the end
    # before the fight counts as active.
    released = [step('advanceDialogue', own['dialogue'], timeoutSeconds=120)] if own.get('dialogue') else []
    released += [step('expectFightActive', {'fight': fight, 'active': 'true'}, timeoutSeconds=180),
                 step('expectInFightArea', {'fight': fight})]
    # Some gates that bound the waiting area stay shut after the fight in the game itself, such as a floor that
    # starts closed; the fight's file then names the ones its end opens.
    gates = own.get('openGates', gate.get('gates') or [])
    ended = [step('expectFightActive', {'fight': fight, 'active': 'false'}, timeoutSeconds=60)]
    # A room closed by battle gates opens them at the end; a room without them has nothing to open.
    if gates:
        ended.append(step('expectBattleGates', {'closed': 'false', 'objects': ', '.join(gates)}, timeoutSeconds=60))
    ended.append(step('expectNoDeath'))
    home = [step('goToScene', {'scene': 'Town', 'gate': 'left1'}, timeoutSeconds=90)]

    gog = connection(fight, 'gog') + [step('getUp', timeoutSeconds=60), prepare,
        step('signal', {'name': sig('prepared')}), step('waitForSignal', {'name': sig('steam-prepared')}, timeoutSeconds=240)] + enter + \
        arrive(fight, own, 'first') + [
        step('wait', {'seconds': 1}),
        step('expectWaitingAt', {'fight': fight}),
        step('signal', {'name': sig('waiting')})] + released + [
        step('expectFightActive', {'fight': fight, 'active': 'false'}, timeoutSeconds=FIGHT_SECONDS)] + ended + [step('signal', {'name': sig('ended')})] + home
    steam = connection(fight, 'steam') + [step('getUp', timeoutSeconds=60), prepare,
        step('signal', {'name': sig('steam-prepared')}), step('waitForSignal', {'name': sig('prepared')}, timeoutSeconds=240),
        step('waitForSignal', {'name': sig('waiting')}, timeoutSeconds=360)] + enter + arrive(fight, own, 'second') + released + [
        step('waitForSignal', {'name': sig('ended')}, timeoutSeconds=FIGHT_SECONDS + 60)] + ended + home
    return gog, steam


def arrive(fight, own, who):
    """How a knight reaches the wait: walked in from the door along the exit path backwards, or put on a declared point."""
    if own.get('walksBack'):
        return [step('walkReversePath', {'fight': fight}, timeoutSeconds=120)]
    placed = [step('placeAt', own[who], timeoutSeconds=30)]
    # The guest walks from its point to the host until the wait counts it, as a player arriving does.
    return placed if who == 'first' else placed + [step('walk', {'direction': 'player', 'seconds': 20}, timeoutSeconds=30)]


def start_action(start):
    """The native action a player takes to start the fight, which also counts that player as arrived."""
    kind = start['kind']
    if kind == 'hit':
        # Put straight beside the boss and struck, as a player reaching it would.
        return [step('hitBoss', {'boss': start['boss'], 'fsm': start['fsm'], 'readyState': start['readyState']}, timeoutSeconds=60)]
    if kind == 'dreamNail':
        return [step('placeNear', {'object': start['object']}, timeoutSeconds=60),
                step('dreamNailBoss', {'object': start['object']}, timeoutSeconds=30)]
    return [step('placeNear', {'object': start['object']}, timeoutSeconds=60),
            step('enterEncounter', {'object': start['object'], 'fsm': start['fsm'], 'offsetY': 2}, timeoutSeconds=30),
            step('challengeBoss', {'reject': 'false'}, timeoutSeconds=60)]


def object_case(data, own):
    """A fight without a waiting area: each player arrives by taking the native start action at its object."""
    fight, start = data['id'], own['start']
    sig = lambda name: f's116-{fight}-{name}'
    prepare = step('prepareBossWorld', {'scenes': ', '.join(data['scenes']), 'falseFields': ', '.join(own.get('falseFields', [])),
                                        'intFields': ', '.join(x for x in (INTS, own.get('intFields')) if x), 'server': 'true'}, timeoutSeconds=60)
    enter = [step('goToScene', {'scene': data['scenes'][0], 'gate': own['door']}, timeoutSeconds=90), step('keepInvincible')]
    near = start.get('boss') or start['object']
    released = [step('expectFightActive', {'fight': fight, 'active': 'true'}, timeoutSeconds=180),
                step('expectInFightArea', {'fight': fight, 'near': near, 'within': own.get('within', REACH[start['kind']])})]
    ended = [step('expectFightActive', {'fight': fight, 'active': 'false'}, timeoutSeconds=60), step('expectNoDeath')]
    home = [step('goToScene', {'scene': 'Town', 'gate': 'left1'}, timeoutSeconds=90)]
    gog = connection(fight, 'gog') + [step('getUp', timeoutSeconds=60), prepare,
        step('signal', {'name': sig('prepared')}), step('waitForSignal', {'name': sig('steam-prepared')}, timeoutSeconds=240)] + enter +         start_action(start) + [
        step('wait', {'seconds': 1}),
        step('expectWaitingAt', {'fight': fight}),
        step('signal', {'name': sig('waiting')})] + released + [
        step('expectFightActive', {'fight': fight, 'active': 'false'}, timeoutSeconds=FIGHT_SECONDS)] + ended + [step('signal', {'name': sig('ended')})] + home
    steam = connection(fight, 'steam') + [step('getUp', timeoutSeconds=60), prepare,
        step('signal', {'name': sig('steam-prepared')}), step('waitForSignal', {'name': sig('prepared')}, timeoutSeconds=240),
        step('waitForSignal', {'name': sig('waiting')}, timeoutSeconds=360)] + enter + start_action(start) + released + [
        step('waitForSignal', {'name': sig('ended')}, timeoutSeconds=FIGHT_SECONDS + 60)] + ended + home
    return gog, steam


def manual_case(data, own):
    """A fight the player plays by hand: each copy is prepared and taken to the room, and the case only follows
    the fight from its start to its end, then moves on to the next."""
    fight = data['id']
    sig = lambda name: f's116-{fight}-{name}'
    gate = data.get('waitGate') or {}
    falses = gate.get('falseFields', []) + own.get('falseFields', [])
    prepare = step('prepareBossWorld', {'scenes': ', '.join(data['scenes']), 'falseFields': ', '.join(falses),
                                        'intFields': ', '.join(x for x in (INTS, own.get('intFields')) if x), 'server': 'true'}, timeoutSeconds=60)
    where = {'scene': data['scenes'][0], 'gate': own['door']} if 'start' in own else door(data)
    enter = [step('goToScene', where, timeoutSeconds=90), step('keepInvincible')]
    fought = [step('expectFightActive', {'fight': fight, 'active': 'true'}, timeoutSeconds=FIGHT_SECONDS),
              step('expectFightActive', {'fight': fight, 'active': 'false'}, timeoutSeconds=FIGHT_SECONDS)]
    gates = [] if 'start' in own else own.get('openGates', gate.get('gates') or [])
    ended = [step('expectBattleGates', {'closed': 'false', 'objects': ', '.join(gates)}, timeoutSeconds=60)] if gates else []
    ended.append(step('expectNoDeath'))
    home = [step('goToScene', {'scene': 'Town', 'gate': 'left1'}, timeoutSeconds=90)]
    gog = connection(fight, 'gog') + [step('getUp', timeoutSeconds=60), prepare, step('signal', {'name': sig('prepared')}),
        step('waitForSignal', {'name': sig('steam-prepared')}, timeoutSeconds=240)] + enter + fought + ended +         [step('signal', {'name': sig('ended')})] + home
    steam = connection(fight, 'steam') + [step('getUp', timeoutSeconds=60), prepare, step('signal', {'name': sig('steam-prepared')}),
        step('waitForSignal', {'name': sig('prepared')}, timeoutSeconds=240)] + enter + fought + ended +         [step('waitForSignal', {'name': sig('ended')}, timeoutSeconds=FIGHT_SECONDS)] + home
    return gog, steam


def generate(only, manual=False):
    if not manual and not check(only):
        sys.exit('fights/ does not match the rooms; nothing written')
    cases = []
    for data in fights():
        if only and data['id'] not in only:
            continue
        own = declared(data)
        gog, steam = (manual_case if manual else case)(data, own)
        kind = 'manual-' if manual else ''
        for side, steps in (('gog', gog), ('steam', steam)):
            (HERE / f'{data["id"]}-{kind}{side}.json').write_text(json.dumps({'name': f's116-{data["id"]}-{side}',
                # Sincroniza's own wait and the battery keep the knight invincible on purpose.
                'allowInvincible': True, 'steps': steps}, indent=1), encoding='utf-8')
        cases.append({'id': data['id'], 'purpose': 'Start, wait, fight and end under one host.',
                      'gog': f'{data["id"]}-{kind}gog.json', 'steam': f'{data["id"]}-{kind}steam.json'})
    name = 'card-manual.json' if manual else 'card.json' if not only else 'card-rerun.json'
    (HERE / name).write_text(json.dumps({'card': 'SIN-116', 'cases': cases}, indent=1), encoding='utf-8')
    print(f'{name}: {len(cases)} fights')


if __name__ == '__main__':
    args = sys.argv[1:]
    if args[:1] == ['survey']:
        survey(set(args[1:]))
    elif args[:1] == ['points']:
        points()
    elif args[:1] == ['check']:
        sys.exit(0 if check() else 1)
    elif args[:1] == ['manual']:
        generate(set(args[1:]), manual=True)
    else:
        generate(set(args))
