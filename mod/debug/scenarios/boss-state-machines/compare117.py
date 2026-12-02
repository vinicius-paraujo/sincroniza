"""Compares each boss-handover case with the single-host reference in reference.json.

For every fight and seed it reads both copies' records and writes the fight's length beside the reference, the
changes of host made, whether both copies hosted, and the required boss states that never showed. A copy records a
boss's states only while it hosts, so the fight is the union of both copies' records.

Usage: py -I compare117.py <battery folder> [<battery folder>...]   (writes boss-handover-comparison.json beside this file)
"""
import json
import re
import sys
from pathlib import Path

HERE = Path(__file__).parent
REFERENCE = json.loads((HERE / 'reference.json').read_text(encoding='utf-8'))
# A fight longer than this many times its reference is looked into as a possible fault.
SLOWER = 3.0


def states(run):
    """Every (object / machine, state) a copy entered, with the object's instance number dropped."""
    seen = set()
    path = run / 'events.txt'
    if not path.exists():
        return seen
    for line in path.read_text(encoding='utf-8', errors='replace').splitlines():
        parts = line.split('\t')
        if len(parts) > 5 and parts[1] == 'state':
            seen.add((f'{re.sub(r"(\(Clone\))?#-?\d+$", "", parts[2])} / {parts[3]}', parts[4]))
    return seen


def length(run):
    report = run / 'report.txt'
    found = re.search(r'ended after ([\d,]+) s', report.read_text(encoding='utf-8', errors='replace')) if report.exists() else None
    return float(found.group(1).replace(',', '.')) if found else None


def handovers(run):
    path = run / 'handovers.txt'
    lines = path.read_text(encoding='utf-8').splitlines() if path.exists() else []
    moves = [line.split('\t') for line in lines if '\thandover\t' in line]
    return len(moves), {move[4][3:] for move in moves if len(move) > 4}


def compare(batteries):
    out = {}
    for battery in batteries:
        results = json.loads((battery / 'results.json').read_text(encoding='utf-8-sig'))
        for result in results if isinstance(results, list) else [results]:
            key = result['Case']
            fight, seed = re.match(r'(.+)-s(\d)$', key).groups()
            gog, steam = battery / 'runs' / f'{key}-gog', battery / 'runs' / f'{key}-steam'
            seen = states(gog) | states(steam)
            reference = REFERENCE[fight]
            missing = {machine: [s for s in wanted if (machine, s) not in seen] for machine, wanted in reference['required'].items()}
            seconds = length(gog)
            moves, hosts = handovers(gog)
            out[key] = {
                'battery': battery.name, 'result': result['Result'], 'seconds': seconds, 'reference': reference['seconds'],
                'slow': seconds is not None and seconds > SLOWER * reference['seconds'],
                'handovers': moves, 'bothHosted': len(hosts) >= 2,
                'missing': {machine: lost for machine, lost in missing.items() if lost},
            }
    return out


if __name__ == '__main__':
    found = compare([Path(arg) for arg in sys.argv[1:]])
    (HERE / 'boss-handover-comparison.json').write_text(json.dumps(found, indent=1, ensure_ascii=False), encoding='utf-8')
    for key, row in found.items():
        lost = sum(len(states) for states in row['missing'].values())
        print(f"{key}: {row['result']}, {row['seconds']} s (reference {row['reference']}), {row['handovers']} changes, "
              f"both hosted {row['bothHosted']}, {lost} required states missing{', SLOW' if row['slow'] else ''}")
