"""Generates the boss-state-machines battery: every beta fight started, waited for, fought and ended under one host.

The battery follows one rule set, kept in the testing document:
  - the battery is the card's own and takes no step, case or scenario from another battery;
  - both knights are invincible from entering the room to the end of the fight;
  - each knight is teleported to where the game starts the fight, read from the room's own colliders;
  - the fight is fought with native nail swings at the save's normal damage, only at enemies a player could reach,
    and ends on the game's own path;
  - every case records the states of the fight's bosses and of its end machine on both copies;
  - every case checks the wait, the release, the area, deaths, the end, the open room and the record.

A fight's file under fights/ only declares what the fight needs beyond the common, such as the save fields that
open its encounter; it never declares a point.

Usage:
  py -I gen116.py [fight...]           writes the boss-state-machines cases and card.json, or card-rerun.json for the fights named
  py -I gen116.py handover [fight...]  writes the boss-handover cases into handover/: each fight with seeds 1 and 2, its host
                                       moved in bursts while it is fought
"""
import json
import sys
from pathlib import Path

HERE = Path(__file__).parent
DATA = HERE.parent.parent.parent / 'src' / 'Sincroniza.Client' / 'Bosses' / 'Data'
FIGHTS = HERE / 'fights'
# Out of this card: Nosk until nosk-corridor closes, and the Deepnest arena for now.
LEFT_OUT = {'nosk', 'broken-vessel', 'deepnest-arena'}
# A fight without a waiting area is started at an entity; how close a released knight must be to it.
REACH = {'hit': 10.0, 'dreamNail': 6.0, 'challenge': 6.0}
# The longest a fight fought at normal damage may take before it counts as not ending.
FIGHT_LIMIT = 900
# The normal nail and health of a save at this point of the game.
INTS = 'nailDamage=5, health=9, maxHealth=9, maxHealthBase=9'


def step(action, args=None, **extra):
    s = {'action': action, 'args': {k: str(v) for k, v in (args or {}).items()}}
    s.update(extra)
    return s


def load(path):
    return json.load(open(path, encoding='utf-8')) if path.exists() else None


def fights():
    """Every beta fight: those with a waiting area, and those whose file declares a start at an entity."""
    for path in sorted(DATA.glob('*.json')):
        data = json.load(open(path, encoding='utf-8'))
        own = load(FIGHTS / f'{data["id"]}.json') or {}
        if data['id'] not in LEFT_OUT and ((data.get('waitGate') or {}).get('door') or 'start' in own):
            yield data, own


def traced(data):
    """The names whose state machines are recorded: the fight's bosses and the object that ends it."""
    names = list(data.get('bosses', []))
    end = (data.get('end') or {}).get('object')
    if end and end not in names:
        names.append(end)
    return ', '.join(names)


def connection(key, side):
    if side == 'gog':
        return [step('resetSession', {'host': 'true'}), step('waitForMenu'),
                step('hostServer', {'slot': 4, 'username': 'Gog'}, timeoutSeconds=240),
                step('signal', {'name': f's116-{key}-hosted'}),
                step('waitForSignal', {'name': f's116-{key}-joined'}, timeoutSeconds=240),
                step('expectConnected', {'others': 1})]
    return [step('resetSession'), step('waitForMenu'),
            step('waitForSignal', {'name': f's116-{key}-hosted'}, timeoutSeconds=240),
            step('joinServer', {'username': 'Steam'}, timeoutSeconds=240),
            step('signal', {'name': f's116-{key}-joined'}),
            step('expectConnected', {'others': 1})]


def prepare(data, own):
    gate = data.get('waitGate') or {}
    steps = [step('prepareBossWorld', {'scenes': ', '.join(data['scenes']),
                                       'falseFields': ', '.join(gate.get('falseFields', []) + own.get('falseFields', [])),
                                       'intFields': ', '.join(x for x in (INTS, own.get('intFields')) if x), 'server': 'true'},
                  timeoutSeconds=60)]
    steps += [step('setPlayerBool', {'field': field, 'value': 'true'}) for field in own.get('trueFields', [])]
    return steps


def enter(data, own):
    gate = data.get('waitGate') or {}
    if 'start' in own:
        where = {'scene': data['scenes'][0], 'gate': own['door']}
    else:
        where = {'scene': data['scenes'][0], 'gate': gate['door'], **({'from': gate['from']} if gate.get('from') else {})}
    # Text the game shows, before or after a fight, is read as a player reads it, on every copy.
    return [step('goToScene', where, timeoutSeconds=90), step('keepInvincible'), step('regressionDialogue'),
            step('traceEvents', {'names': traced(data)})]


def start_action(start):
    """The native action a player takes at the entity that starts the fight, which also counts that player as arrived."""
    kind = start['kind']
    if kind == 'hit':
        return [step('hitBoss', {'boss': start['boss'], 'fsm': start['fsm'], 'readyState': start['readyState']}, timeoutSeconds=60)]
    if kind == 'dreamNail':
        return [step('placeNear', {'object': start['object']}, timeoutSeconds=60),
                step('dreamNailBoss', {'object': start['object']}, timeoutSeconds=30)]
    return [step('placeNear', {'object': start['object']}, timeoutSeconds=60),
            step('enterEncounter', {'object': start['object'], 'fsm': start['fsm'], 'offsetY': 2}, timeoutSeconds=30),
            step('challengeBoss', {'reject': 'false'}, timeoutSeconds=60)]


def arrive(fight, own, first):
    """How each knight reaches the start: the native action at the entity, or a teleport to the trigger or the area."""
    if 'start' in own:
        return start_action(own['start'])
    args = {'fight': fight, 'role': 'start' if first else 'area', **({'trigger': own['trigger']} if own.get('trigger') else {})}
    return [step('regressionPlace', args, timeoutSeconds=30)]


def case(data, own, seed=None):
    """One fight's pair of scenarios; with a seed, the boss-handover variant, whose host moves in bursts while it is fought."""
    fight = data['id']
    key = fight if seed is None else f'{fight}-s{seed}'
    sig = lambda name: f's116-{key}-{name}'
    gate = data.get('waitGate') or {}
    if 'start' in own:
        near = own['start'].get('boss') or own['start']['object']
        area = step('expectInFightArea', {'fight': fight, 'near': near, 'within': own.get('within', REACH[own['start']['kind']])})
        gates = []
    else:
        area = step('expectInFightArea', {'fight': fight})
        gates = own.get('openGates', gate.get('gates') or [])
    released = [step('expectFightActive', {'fight': fight, 'active': 'true'}, timeoutSeconds=180), area]
    # The copy that runs the server moves the host; the fight goes on on whichever copy hosts at the moment.
    moved = [step('regressionHandover', {'fight': fight, 'seed': seed})] if seed is not None else []
    fight_args = {'fight': fight, 'limit': FIGHT_LIMIT, 'bosses': ', '.join(data.get('bosses', []))}
    # Items the fight waits for the knight to take between phases, such as Soul Master's false spell.
    if own.get('pickups'):
        fight_args['pickups'] = ', '.join(own['pickups'])
    fought = [step('regressionFight', fight_args, timeoutSeconds=FIGHT_LIMIT + 60)]
    ended = [step('expectBattleGates', {'closed': 'false', 'objects': ', '.join(gates)}, timeoutSeconds=60)] if gates else []
    ended.append(step('expectNoDeath'))
    home = [step('goToScene', {'scene': 'Town', 'gate': 'left1'}, timeoutSeconds=90)]

    gog = connection(key, 'gog') + [step('getUp', timeoutSeconds=60)] + prepare(data, own) + [
        step('signal', {'name': sig('prepared')}), step('waitForSignal', {'name': sig('steam-prepared')}, timeoutSeconds=240)] + \
        enter(data, own) + arrive(fight, own, True) + [
        step('wait', {'seconds': 1}),
        step('expectWaitingAt', {'fight': fight}),
        step('signal', {'name': sig('waiting')})] + released + moved + fought + ended + [step('signal', {'name': sig('ended')})] + home
    steam = connection(key, 'steam') + [step('getUp', timeoutSeconds=60)] + prepare(data, own) + [
        step('signal', {'name': sig('steam-prepared')}), step('waitForSignal', {'name': sig('prepared')}, timeoutSeconds=240),
        step('waitForSignal', {'name': sig('waiting')}, timeoutSeconds=360)] + enter(data, own) + arrive(fight, own, False) + \
        released + fought + ended + [step('waitForSignal', {'name': sig('ended')}, timeoutSeconds=120)] + home
    return gog, steam


def generate(only, seeds=None):
    """Writes the boss-state-machines cases, or with seeds the boss-handover ones into handover/, one per fight and seed."""
    folder = HERE if seeds is None else HERE / 'handover'
    folder.mkdir(exist_ok=True)
    for old in folder.glob('*.json'):
        old.unlink()
    cases = []
    for data, own in fights():
        if only and data['id'] not in only:
            continue
        for seed in seeds or [None]:
            key = data['id'] if seed is None else f'{data["id"]}-s{seed}'
            gog, steam = case(data, own, seed)
            for side, steps in (('gog', gog), ('steam', steam)):
                (folder / f'{key}-{side}.json').write_text(json.dumps({'name': f's116-{key}-{side}',
                    # Sincroniza's own wait and the battery keep the knight invincible on purpose.
                    'allowInvincible': True, 'steps': steps}, indent=1), encoding='utf-8')
            purpose = 'Start, wait, fight and end under one host, recording the boss states.' if seed is None                 else f'Start, wait, fight and end while the host moves in bursts, seed {seed}.'
            cases.append({'id': key, 'purpose': purpose, 'gog': f'{key}-gog.json', 'steam': f'{key}-steam.json'})
    name = 'card-rerun.json' if only else 'card.json'
    (folder / name).write_text(json.dumps({'card': 'boss-state-machines' if seeds is None else 'boss-handover', 'cases': cases}, indent=1), encoding='utf-8')
    print(f'{folder.name}/{name}: {len(cases)} cases')


if __name__ == '__main__':
    args = sys.argv[1:]
    if args[:1] == ['handover']:
        generate(set(args[1:]), seeds=[1, 2])
    else:
        generate(set(args))
