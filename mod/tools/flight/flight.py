"""Merge bounded Sincroniza flight captures and package the most recent sessions (Python 3.9+)."""
import argparse
import csv
import hashlib
import itertools
import json
import math
from pathlib import Path
import zipfile

MAX_FILE = 24 * 1024 * 1024
MAX_PACKAGE = 256 * 1024 * 1024


def discover(inputs):
    result = set()
    for value in inputs:
        path = Path(value)
        if path.is_file() and path.name.endswith('.flight.jsonl'):
            result.add(path.resolve())
        elif path.is_dir():
            result.update(p.resolve() for p in path.rglob('*.flight.jsonl') if p.is_file())
        else:
            raise ValueError(f'No recorder file or directory: {path}')
    return sorted(result)


def read(path):
    if path.stat().st_size > MAX_FILE:
        raise ValueError(f'Capture exceeds the file budget: {path.name}')
    with path.open(encoding='utf-8-sig') as stream:
        header = json.loads(next(stream))
        if header.get('schema') != 1 or header.get('kind') != 'capture':
            raise ValueError(f'Unsupported capture: {path.name}')
        for key in ('session', 'incident', 'copy'):
            if len(header[key]) != 32 or any(c not in '0123456789abcdef' for c in header[key]):
                raise ValueError(f'Invalid {key}: {path.name}')
        frames = [json.loads(line) for line in stream if line.strip()]
    if len(frames) > 301 or any(f.get('kind') != 'sample' for f in frames):
        raise ValueError(f'Invalid sample history: {path.name}')
    return header, frames


def compare(frames, distance=3.0):
    """Return observations, not automatic bug verdicts: replicas deliberately have different FSM/health state."""
    bins = {}
    for frame in frames:
        time = frame.get('time')
        if time is None or not math.isfinite(time):
            continue
        key = (frame['session'], frame['scene'], round(time * 5))
        bins.setdefault(key, {})[frame['copy']] = frame
    findings = []
    for (session, scene, bucket), copies in sorted(bins.items()):
        for left, right in itertools.combinations(copies.values(), 2):
            uncertainty = (left.get('uncertainty') or 0) + (right.get('uncertainty') or 0)
            if uncertainty > .5:
                continue
            base = dict(session=session, scene=scene, time=bucket / 5, copies=[left['copy'], right['copy']])
            if left['isHost'] and right['isHost']:
                findings.append(dict(base, kind='multiple-host-claims'))
            a = {e['id']: e for e in left.get('entities') or []}
            b = {e['id']: e for e in right.get('entities') or []}
            for entity_id in a.keys() & b.keys():
                first, second = a[entity_id], b[entity_id]
                if first['type'] != second['type']:
                    findings.append(dict(base, kind='entity-type-mismatch', entity=entity_id))
                    continue
                one = first.get('host' if left['isHost'] else 'replica')
                two = second.get('host' if right['isHost'] else 'replica')
                if not one or not two or not one['active'] or not two['active']:
                    continue
                separation = math.hypot(one['x'] - two['x'], one['y'] - two['y'])
                # Allow both sampling skew and measured clock uncertainty at the bodies' recorded speed.
                speed = max(math.hypot(one.get('vx', 0), one.get('vy', 0)), math.hypot(two.get('vx', 0), two.get('vy', 0)))
                allowed = distance + speed * (.2 + uncertainty)
                if separation > allowed:
                    findings.append(dict(base, kind='position-difference', entity=entity_id, distance=round(separation, 3)))
    return findings


def timeline(inputs, output):
    paths = discover(inputs)
    if not paths:
        raise ValueError('No captures found.')
    headers, samples, unique = [], [], set()
    for path in paths:
        header, frames = read(path)
        headers.append(header)
        for frame in frames:
            key = (header['session'], header['copy'], frame['localTime'])
            if key in unique:
                continue
            unique.add(key)
            samples.append(dict(frame, session=header['session'], copy=header['copy'], player=header['player']))
    samples.sort(key=lambda f: (f['session'], f['time'] if f.get('time') is not None else float('inf'), f['copy'], f['localTime']))
    incidents = []
    for (session, incident), group in itertools.groupby(sorted(headers, key=lambda h: (h['session'], h['incident'])), key=lambda h: (h['session'], h['incident'])):
        group = list(group)
        expected = set(itertools.chain.from_iterable(h.get('peers', []) for h in group))
        present = {h['player'] for h in group}
        incidents.append(dict(session=session, incident=incident, expected=sorted(expected), present=sorted(present), missing=sorted(expected - present)))
    report = dict(schema=1, captures=len(headers), samples=len(samples), incidents=incidents,
                  unsynchronized=sum(f.get('time') is None for f in samples),
                  observations=compare(samples),
                  interpretation='Observations need investigation. Host and replica FSMs, colliders and health may differ by design; missing captures are not proof of a gameplay fault.')
    output = Path(output); output.mkdir(parents=True, exist_ok=True)
    with (output / 'timeline.jsonl').open('w', encoding='utf-8') as stream:
        for frame in samples:
            stream.write(json.dumps(frame, ensure_ascii=False) + '\n')
    with (output / 'timeline.csv').open('w', newline='', encoding='utf-8') as stream:
        fields = ['session', 'time', 'uncertainty', 'copy', 'player', 'scene', 'isHost', 'entityCount', 'truncated']
        writer = csv.DictWriter(stream, fields, extrasaction='ignore'); writer.writeheader(); writer.writerows(samples)
    (output / 'report.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
    return report


def pack(inputs, output, sessions=3):
    if sessions < 1:
        raise ValueError('Session count must be positive.')
    entries = [(p, read(p)[0]) for p in discover(inputs)]
    recent = {}
    for path, header in entries:
        recent[header['session']] = max(recent.get(header['session'], ''), header['capturedUtc'])
    selected = set(sorted(recent, key=recent.get, reverse=True)[:sessions])
    entries = [(p, h) for p, h in entries if h['session'] in selected]
    if not entries:
        raise ValueError('No captures found.')
    if sum(p.stat().st_size for p, _ in entries) > MAX_PACKAGE:
        raise ValueError('Selected sessions exceed 256 MiB. Select fewer sessions.')
    output = Path(output); output.parent.mkdir(parents=True, exist_ok=True)
    manifest, names = [], set()
    with zipfile.ZipFile(output, 'w', zipfile.ZIP_DEFLATED) as archive:
        for path, header in entries:
            name = f"{header['session']}/{header['incident']}-{header['copy']}.flight.jsonl"
            if name in names:
                continue
            names.add(name)
            data = path.read_bytes(); archive.writestr(name, data)
            manifest.append(dict(file=name, sha256=hashlib.sha256(data).hexdigest(), bytes=len(data)))
        archive.writestr('manifest.json', json.dumps(dict(schema=1, files=manifest), indent=2))
    return manifest


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest='command', required=True)
    for name in ('timeline', 'pack'):
        command = commands.add_parser(name)
        command.add_argument('inputs', nargs='+', help='Recorder folders or .flight.jsonl files from all participating copies')
        command.add_argument('--out', required=True)
        if name == 'pack':
            command.add_argument('--sessions', type=int, default=3)
    args = parser.parse_args()
    try:
        result = timeline(args.inputs, args.out) if args.command == 'timeline' else pack(args.inputs, args.out, args.sessions)
        print(json.dumps(result if args.command == 'pack' else {k: result[k] for k in ('captures', 'samples', 'incidents')}, indent=2))
    except (ValueError, OSError, KeyError, StopIteration) as error:
        parser.exit(1, f'Flight analysis failed: {error}\n')


if __name__ == '__main__':
    main()
