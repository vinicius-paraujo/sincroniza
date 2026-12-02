"""Summarises the files the debug mod's round recorder writes during a card run.

Each case of a run leaves one folder per copy under runs/, with network.csv, network-kinds.csv, boss.csv,
boss-states.csv, timeline.csv and view.csv. All copies ran on one machine, so their wall-clock times line up as they are.

Usage: py -3 round.py <card run folder> [--out <markdown file>] [--view-only]
"""
import argparse
import csv
import os
import re
import statistics
from collections import defaultdict
from datetime import datetime

# The send totals of each link count what one side handed to DTLS. On the wire, each datagram also carries the
# DTLS record header and AEAD overhead (13 + 8 + 16 bytes with AES-GCM) and the UDP and IPv4 headers (28 bytes).
WIRE_OVERHEAD = 13 + 8 + 16 + 28

SINCRONIZA_IDS = {
    0: 'Hello', 1: 'PlayerCount', 2: 'BarrierUpdate', 3: 'BarrierStatus', 4: 'BarrierRelease', 5: 'CombatState',
    6: 'FightState', 7: 'FightEnd', 8: 'BenchRest', 9: 'SeatRequest', 10: 'SeatAssigned', 11: 'SeatRelease',
    12: 'WalletHello', 13: 'WalletRequest', 14: 'WalletState', 15: 'EnemyCoinSpawn', 16: 'EnemyCoinCollect',
    17: 'EnemyCoinCollected', 18: 'VisualChoice', 19: 'VisualState', 20: 'FightRoster', 21: 'BarrierCountdown',
    22: 'FlightReport', 23: 'FlightClock', 24: 'FlightCapture', 25: 'Helper', 26: 'FalseSpell', 27: 'MimicRequest',
    28: 'MimicAssign', 29: 'MimicAppear', 30: 'CorridorPass', 31: 'CorridorState', 32: 'BossDeath',
    33: 'VisualStateRequest',
}


def when(text):
    return datetime.strptime(text, '%Y-%m-%dT%H:%M:%S.%fZ').timestamp()


def read(path):
    if not os.path.exists(path):
        return []
    with open(path, encoding='utf-8') as f:
        return list(csv.DictReader(f))


def direction(copy, link):
    """Names the direction of a link's sends: the host's server sends to a player, a client sends to the server."""
    return f'server -> player {link.split(":")[1]}' if link.startswith('server:') else f'{copy} -> server'


def rates(rows, counter):
    """Per-second differences of a running total, per link; a total that drops belongs to a new connection."""
    by_link = defaultdict(list)
    for row in rows:
        if row[counter] != '':
            by_link[row['link']].append((when(row['time']), int(row[counter])))
    result = {}
    for link, samples in by_link.items():
        series = []
        for (t0, v0), (t1, v1) in zip(samples, samples[1:]):
            delta = v1 - v0 if v1 >= v0 else v1
            series.append((t1, delta / max(t1 - t0, 0.5)))
        result[link] = series
    return result


def totals(rows, counters, start=None, end=None):
    """What each link counted between two moments."""
    by_link = defaultdict(list)
    for row in rows:
        t = when(row['time'])
        if (start is None or t >= start) and (end is None or t <= end):
            by_link[row['link']].append(row)
    result = {}
    for link, samples in by_link.items():
        result[link] = {}
        for counter in counters:
            values = [int(r[counter]) for r in samples if r[counter] != '']
            total = 0
            for v0, v1 in zip(values, values[1:]):
                total += v1 - v0 if v1 >= v0 else v1
            result[link][counter] = total
    return result


def kind_name(kind):
    match = re.fullmatch(r'(resend/)?addon(\d+)/(\d+)', kind)
    if match:
        name = SINCRONIZA_IDS.get(int(match.group(3)), match.group(3))
        return f'{match.group(1) or ""}Sincroniza.{name}'
    return kind


def category(kind):
    if kind.startswith('resend/'):
        return 'resent lost data'
    if 'Sincroniza.' in kind_name(kind):
        return 'Sincroniza messages'
    if kind == 'ReliableEntityUpdate/Data:Body':
        return 'body state'
    if kind == 'ReliableEntityUpdate/Data:Fsm':
        return 'state machine actions'
    if kind.startswith('ReliableEntityUpdate'):
        return 'other reliable entity data'
    if kind == 'EntityUpdate':
        return 'position, velocity and animation'
    if kind in ('SceneHostTransfer', 'HostTransfer'):
        return 'host transfer'
    if kind.startswith('Player'):
        return 'players'
    if kind in ('Slice', 'SliceAck'):
        return 'sliced transfers (save and login)'
    return 'other HKMP data'


def kinds_by_category(rows, start=None, end=None):
    """Bytes per category and direction. A reliable entity update's own total contains its parts, so only the
    part not broken down counts under its own name."""
    last = {}
    first = {}
    for row in rows:
        t = when(row['time'])
        if (start is not None and t < start) or (end is not None and t > end):
            continue
        key = (row['copy'], row['link'], row['kind'])
        first.setdefault(key, int(row['bytes']))
        last[key] = int(row['bytes'])
    raw = defaultdict(int)
    for key, value in last.items():
        raw[key] += max(value - first[key], 0) if start is not None else value
    result = defaultdict(lambda: defaultdict(int))
    for (copy, link, kind), value in raw.items():
        if kind == 'ReliableEntityUpdate':
            value -= sum(v for (c, l, k), v in raw.items() if c == copy and l == link and k.startswith('ReliableEntityUpdate/'))
        result[direction(copy, link)][category(kind)] += value
    return result


def fight_window(timeline):
    start = end = None
    for row in timeline:
        if row['event'] == 'fight' and row['detail'] and start is None:
            start = when(row['time'])
        elif row['event'] == 'fight' and not row['detail'] and start is not None:
            end = when(row['time'])
    return start, end


def burst_seconds(timelines):
    moments = [when(r['time']) for rows in timelines.values() for r in rows if r['event'] == 'scene-host']
    return moments


def divergence(boss_rows):
    """Seconds in which a copy that does not host saw the boss with a different health or state than the host."""
    by_second = defaultdict(dict)
    for row in boss_rows:
        by_second[int(when(row['time']))][row['copy']] = row
    report = defaultdict(lambda: {'seconds': 0, 'hp': 0, 'state': 0, 'position': 0})
    for second, copies in sorted(by_second.items()):
        hosts = [row for row in copies.values() if row['host'] == 'True' and row['active'] == 'True']
        if len(hosts) != 1:
            continue
        host = hosts[0]
        for copy, row in copies.items():
            if row is host or row['active'] != 'True':
                continue
            entry = report[copy]
            entry['seconds'] += 1
            entry['hp'] += row['hp'] != host['hp']
            entry['state'] += row['clip'] != host['clip']
            entry['position'] += abs(float(row['x']) - float(host['x'])) + abs(float(row['y']) - float(host['y'])) > 1.5
    return report


def latencies(state_rows, host_changes):
    """Delay between the host entering a state of the boss's machine and each replica entering the same state.
    Moments near a change of host are left out, since the replica then becomes the host itself."""
    by_copy = defaultdict(list)
    for row in state_rows:
        by_copy[row['copy']].append((when(row['time']), row['clip'], row['host'] == 'True'))
    result = defaultdict(list)
    for copy, entries in by_copy.items():
        for host_copy, host_entries in by_copy.items():
            if host_copy == copy:
                continue
            for t, state, is_host in host_entries:
                if not is_host or any(abs(t - h) < 2 for h in host_changes):
                    continue
                match = next((t1 for t1, s1, h1 in entries if s1 == state and not h1 and t - 0.05 <= t1 <= t + 2), None)
                if match is not None:
                    result[copy].append((match - t) * 1000)
    return result


def describe(values):
    if not values:
        return '-'
    ordered = sorted(values)
    p95 = ordered[min(len(ordered) - 1, int(len(ordered) * 0.95))]
    return f'{statistics.median(ordered):.0f} / {p95:.0f} ms (n={len(ordered)})'


# A covered screen longer than this, outside a death, is what a player would read as a stuck black screen.
DARK_LIMIT = 12.0


def view_section(copies):
    """Lays out what each copy showed, second by second, and flags long dark spells."""
    views = {c: read(os.path.join(f, 'view.csv')) for c, f in copies.items()}
    if not any(views.values()):
        return []
    lines = ['\n#### View: verdict\n']
    for copy, rows in sorted(views.items()):
        timeline = read(os.path.join(copies[copy], 'timeline.csv'))
        # Each case ends by tearing the session down, which darkens the screen on purpose; the end state itself is
        # judged by the scenario's own bench or free check, so only finished spells count here.
        spells = [float(r['detail']) for r in timeline if r['event'] == 'dark-end']
        longest = max(spells, default=0.0)
        long_spells = [v for v in spells if v > DARK_LIMIT]
        lines.append(f'- {copy}: {len(spells)} dark spells, longest {longest:.1f} s'
                     + (f'. FINDINGS: {len(long_spells)} longer than {DARK_LIMIT:.0f} s' if long_spells else '. No findings.'))

    lines.append('\n#### View: second by second (scene / spectator phase / watched / fade / input)\n')
    names = sorted(views)
    lines.append('| Time (UTC) | ' + ' | '.join(names) + ' |')
    lines.append('|---|' + '---|' * len(names))
    by_second = defaultdict(dict)
    for copy, rows in views.items():
        for r in rows:
            by_second[r['time'][11:19]][copy] = (f'{r["scene"]} / {r["phase"]} / {r["watched"] or "-"} / {r["fade"]}'
                                                 f'{" " + r["dark_s"] + "s" if r["dark_s"] != "0.0" else ""} / '
                                                 f'{"input" if r["input"] == "True" else "no input"}')
    previous = None
    for second in sorted(by_second):
        cells = tuple(by_second[second].get(n, '') for n in names)
        # Unchanged seconds say nothing new; only the moments something moved are kept.
        if cells == previous:
            continue
        previous = cells
        lines.append(f'| {second} | ' + ' | '.join(cells) + ' |')
    return lines


def summarise_case(case_dirs, view_only=False):
    copies = {copy: folder for copy, folder in case_dirs.items()}
    network = {c: read(os.path.join(f, 'network.csv')) for c, f in copies.items()}
    kinds = [r for c, f in copies.items() for r in read(os.path.join(f, 'network-kinds.csv'))]
    boss = [r for c, f in copies.items() for r in read(os.path.join(f, 'boss.csv'))]
    states = [r for c, f in copies.items() for r in read(os.path.join(f, 'boss-states.csv'))]
    timelines = {c: read(os.path.join(f, 'timeline.csv')) for c, f in copies.items()}
    fight = fight_window(timelines.get('gog', []))
    host_changes = burst_seconds(timelines)
    lines = view_section(copies)
    if view_only:
        lines += timeline_section(timelines)
        return '\n'.join(lines)

    lines.append('#### Bandwidth per copy and direction (bytes per second handed to DTLS; add about 65 bytes per datagram for the wire)\n')
    lines.append('| Copy | Direction | Phase | Sent, mean | Sent, peak | Received, mean | Received, peak | Datagrams sent/s |')
    lines.append('|---|---|---|---|---|---|---|---|')
    for copy, rows in network.items():
        sent, received, datagrams = rates(rows, 'BytesSent'), rates(rows, 'BytesReceived'), rates(rows, 'DatagramsSent')
        for link in sorted(sent):
            phases = {'outside the fight': lambda t: not (fight[0] and fight[0] <= t <= (fight[1] or 1e12)),
                      'fight': lambda t: bool(fight[0] and fight[0] <= t <= (fight[1] or 1e12)),
                      'host change bursts': lambda t: any(abs(t - h) <= 1.5 for h in host_changes)}
            for phase, inside in phases.items():
                s = [v for t, v in sent[link] if inside(t)]
                r = [v for t, v in received.get(link, []) if inside(t)]
                d = [v for t, v in datagrams.get(link, []) if inside(t)]
                if not s:
                    continue
                lines.append(f'| {copy} | {direction(copy, link)} | {phase} | {statistics.mean(s):.0f} | {max(s):.0f} | '
                             f'{statistics.mean(r) if r else 0:.0f} | {max(r) if r else 0:.0f} | {statistics.mean(d) if d else 0:.1f} |')

    lines.append('\n#### Bytes per kind of message over the whole case\n')
    by_category = kinds_by_category(kinds)
    names = sorted({name for values in by_category.values() for name in values})
    lines.append('| Direction | ' + ' | '.join(names) + ' |')
    lines.append('|---|' + '---|' * len(names))
    for sense, values in sorted(by_category.items()):
        lines.append(f'| {sense} | ' + ' | '.join(str(values.get(n, 0)) for n in names) + ' |')

    counters = ['PacketsSent', 'PacketsReceived', 'PacketsLost', 'ReliablePacketsLost', 'LostPacketsConfirmedLate',
                'ResentData', 'ResentDataDropped', 'DuplicatePackets', 'LatePackets', 'FragmentedPacketsSent',
                'FragmentsSent', 'FragmentedPacketsReassembled', 'FragmentedPacketsExpired', 'FragmentedPacketsEvicted']
    lines.append('\n#### Delivery, loss and fragmentation over the whole case\n')
    lines.append('| Copy | Direction | ' + ' | '.join(counters) + ' | Last RTT |')
    lines.append('|---|---|' + '---|' * (len(counters) + 1))
    for copy, rows in network.items():
        rtt = {r['link']: r['rtt'] for r in rows}
        for link, values in sorted(totals(rows, counters).items()):
            lines.append(f'| {copy} | {direction(copy, link)} | ' + ' | '.join(str(values[c]) for c in counters) + f' | {rtt.get(link)} ms |')

    # These two are current sizes, not running totals: a peak that keeps rising across a case means a list grows.
    sizes = ['PendingResends', 'UnconfirmedPackets']
    lines.append('\n#### Data waiting for confirmation (peak / last, in packets)\n')
    lines.append('| Copy | Direction | ' + ' | '.join(sizes) + ' |')
    lines.append('|---|---|' + '---|' * len(sizes))
    for copy, rows in network.items():
        for link in sorted({r['link'] for r in rows}):
            values = [r for r in rows if r['link'] == link and r.get(sizes[0])]
            if not values:
                continue
            cells = [f'{max(int(r[name]) for r in values)} / {values[-1][name]}' for name in sizes]
            lines.append(f'| {copy} | {direction(copy, link)} | ' + ' | '.join(cells) + ' |')

    lines.append('\n#### Boss: seconds in which a replica differed from the host\n')
    lines.append('| Copy | Seconds compared | Health | Animation clip | Position (> 1.5) |')
    lines.append('|---|---|---|---|---|')
    for copy, entry in sorted(divergence(boss).items()):
        lines.append(f'| {copy} | {entry["seconds"]} | {entry["hp"]} | {entry["state"]} | {entry["position"]} |')

    lines.append('\n#### Delay from the host to the replica (starting the same animation clip; median / p95)\n')
    for copy, values in sorted(latencies(states, host_changes).items()):
        lines.append(f'- {copy}: {describe(values)}')

    lines += timeline_section(timelines)
    return '\n'.join(lines)


def timeline_section(timelines):
    lines = ['\n#### Timeline\n', '| Time (UTC) | Copy | Event | Detail |', '|---|---|---|---|']
    merged = sorted((r for rows in timelines.values() for r in rows if r['event'] != 'recording'), key=lambda r: r['time'])
    for row in merged:
        lines.append(f'| {row["time"][11:23]} | {row["copy"]} | {row["event"]} | {row["detail"]} |')
    return lines


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('run')
    parser.add_argument('--out')
    # Spectator runs are judged by what each copy showed; the network tables only add length there.
    parser.add_argument('--view-only', action='store_true')
    args = parser.parse_args()
    runs = os.path.join(args.run, 'runs')
    cases = defaultdict(dict)
    for name in sorted(os.listdir(runs)):
        match = re.fullmatch(r'(.+)-(gog|steam|third)', name)
        if match and os.path.isdir(os.path.join(runs, name)):
            cases[match.group(1)][match.group(2)] = os.path.join(runs, name)
    text = '\n\n'.join(f'### Case {case}\n\n' + summarise_case(dirs, args.view_only) for case, dirs in cases.items())
    if args.out:
        with open(args.out, 'w', encoding='utf-8') as f:
            f.write(text + '\n')
    else:
        print(text)


if __name__ == '__main__':
    main()
