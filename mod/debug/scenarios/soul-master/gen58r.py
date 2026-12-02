"""Generates a repeated three-copy start of the Soul Master fight, to catch a release that one game never applies."""
import json
from gen58h import HERE, FIGHT, host_setup, guest_setup, step

ROUNDS = 8

cases = []
for n in range(1, ROUNDS + 1):
    case = f's58r-{n}'
    started = [step('screenshot', {'name': f'{case}-started'})]
    gog = host_setup(case) + started
    steam = guest_setup(case, 'Steam', f'{case}-hosted') + started
    third = guest_setup(case, 'Third', f'{case}-steam-joined') + started
    entry = {'id': case, 'purpose': 'Three players start the fight together.'}
    for side, steps in (('gog', gog), ('steam', steam), ('third', third)):
        (HERE / f'{case}-{side}.json').write_text(json.dumps({'name': f'{case}-{side}', 'allowInvincible': True, 'steps': steps},
                                                             indent=1, ensure_ascii=False), encoding='utf-8')
        entry[side] = f'{case}-{side}.json'
    cases.append(entry)
(HERE / '2026-11-09-starts.json').write_text(json.dumps({'card': 'soul-master', 'cases': cases}, indent=1), encoding='utf-8')
print(len(cases), 'cases')
