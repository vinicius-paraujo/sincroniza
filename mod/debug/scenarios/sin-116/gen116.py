"""Generates the SIN-116 battery: every beta fight started, waited for, fought and ended under one host.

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
  py -I gen116.py [fight...]  writes the cases and card.json, or card-rerun.json for the fights named
"""
import json
import sys
from pathlib import Path

HERE = Path(__file__).parent
DATA = HERE.parent.parent.parent / 'src' / 'Sincroniza.Client' / 'Bosses' / 'Data'
FIGHTS = HERE / 'fights'
# Out of this card: Nosk until SIN-104 closes, and the Deepnest arena for now.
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


def case(data, own):
    fight = data['id']
    sig = lambda name: f's116-{fight}-{name}'
    gate = data.get('waitGate') or {}
    if 'start' in own:
        near = own['start'].get('boss') or own['start']['object']
        area = step('expectInFightArea', {'fight': fight, 'near': near, 'within': own.get('within', REACH[own['start']['kind']])})
        gates = []
    else:
        area = step('expectInFightArea', {'fight': fight})
        gates = own.get('openGates', gate.get('gates') or [])
    released = [step('expectFightActive', {'fight': fight, 'active': 'true'}, timeoutSeconds=180), area,
                 step('regressionFight', {'fight': fight, 'limit': FIGHT_LIMIT, 'bosses': ', '.join(data.get('bosses', []))}, timeoutSeconds=FIGHT_LIMIT + 60)]
    ended = [step('expectBattleGates', {'closed': 'false', 'objects': ', '.join(gates)}, timeoutSeconds=60)] if gates else []
    ended.append(step('expectNoDeath'))
    home = [step('goToScene', {'scene': 'Town', 'gate': 'left1'}, timeoutSeconds=90)]

    gog = connection(fight, 'gog') + [step('getUp', timeoutSeconds=60)] + prepare(data, own) + [
        step('signal', {'name': sig('prepared')}), step('waitForSignal', {'name': sig('steam-prepared')}, timeoutSeconds=240)] + \
        enter(data, own) + arrive(fight, own, True) + [
        step('wait', {'seconds': 1}),
        step('expectWaitingAt', {'fight': fight}),
        step('signal', {'name': sig('waiting')})] + released + ended + [step('signal', {'name': sig('ended')})] + home
    steam = connection(fight, 'steam') + [step('getUp', timeoutSeconds=60)] + prepare(data, own) + [
        step('signal', {'name': sig('steam-prepared')}), step('waitForSignal', {'name': sig('prepared')}, timeoutSeconds=240),
        step('waitForSignal', {'name': sig('waiting')}, timeoutSeconds=360)] + enter(data, own) + arrive(fight, own, False) + \
        released + ended + [step('waitForSignal', {'name': sig('ended')}, timeoutSeconds=120)] + home
    return gog, steam


def generate(only):
    for old in HERE.glob('*.json'):
        old.unlink()
    cases = []
    for data, own in fights():
        if only and data['id'] not in only:
            continue
        gog, steam = case(data, own)
        for side, steps in (('gog', gog), ('steam', steam)):
            (HERE / f'{data["id"]}-{side}.json').write_text(json.dumps({'name': f's116-{data["id"]}-{side}',
                # Sincroniza's own wait and the battery keep the knight invincible on purpose.
                'allowInvincible': True, 'steps': steps}, indent=1), encoding='utf-8')
        cases.append({'id': data['id'], 'purpose': 'Start, wait, fight and end under one host, recording the boss states.',
                      'gog': f'{data["id"]}-gog.json', 'steam': f'{data["id"]}-steam.json'})
    name = 'card-rerun.json' if only else 'card.json'
    (HERE / name).write_text(json.dumps({'card': 'SIN-116', 'cases': cases}, indent=1), encoding='utf-8')
    print(f'{name}: {len(cases)} fights')


if __name__ == '__main__':
    generate(set(sys.argv[1:]))
