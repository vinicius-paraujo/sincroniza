"""Compares what the scene host runs with what the other copy shows, phase by phase, from a battery run.

Usage: python compare.py <run folder under logs/cards>

For each entity recorded by both copies in the same phase:
  GHOST    the guest shows the replica while the host's original is off, hidden or dead
  MISSING  the host runs a live original while the guest's replica is off
  DOUBLE   one copy shows both the original and the replica (an old host that kept its original)
  ORPHAN   a copy that runs the original still shows a replica
"""
import collections
import os
import sys


def rows(path):
    if not os.path.exists(path):
        return []
    out = []
    for line in open(path, encoding="utf-8", errors="replace"):
        cells = line.rstrip("\n").split("\t")
        # The arena controller has no replica by design: the guest holds an empty stand-in beside the original.
        if len(cells) < 18 or cells[5] == "BattleScene":
            continue
        out.append({
            "time": cells[0], "case": cells[1], "phase": cells[2], "role": cells[3], "id": cells[4], "type": cells[5],
            "runs": cells[6], "original": cells[7], "original_on": cells[8], "replica": cells[9], "replica_on": cells[10],
            "at": cells[11], "health": cells[12], "machines": cells[13], "orphan": cells[16], "both": cells[17],
            "carried": len(cells) > 18 and cells[18] == "CARRIED",
        })
    return out


def main(run):
    copies = {}
    for side in ("gog", "steam"):
        found = [os.path.join(root, f) for root, _, files in os.walk(os.path.join(run, "runs")) for f in files
                 if f == "handover.tsv" and side in root]
        copies[side] = [r for path in found for r in rows(path)]
    by_phase = collections.defaultdict(dict)
    for side, records in copies.items():
        for r in records:
            by_phase[(r["case"], r["phase"])].setdefault(side, {})[r["id"]] = r
    findings = collections.Counter()
    for (case, phase), sides in sorted(by_phase.items()):
        lines = []
        for side, records in sides.items():
            for r in records.values():
                if r["both"]:
                    lines.append(f"DOUBLE  {side} {r['id']} {r['original']} at {r['at']} {r['health']}")
                if r["orphan"]:
                    lines.append(f"ORPHAN  {side} {r['id']} {r['replica']} at {r['at']}")
        if len(sides) == 2:
            host_side = next((s for s, rs in sides.items() if any(r["role"] == "host" for r in rs.values())), None)
            if host_side:
                guest_side = "steam" if host_side == "gog" else "gog"
                for eid, h in sides[host_side].items():
                    g = sides[guest_side].get(eid)
                    if g is None or g["runs"] != "replica":
                        continue
                    # A body still inside the summon that brings it is hidden on purpose on every copy.
                    host_live = h["original_on"] == "on" and "dead" not in h["health"] and not h["carried"]
                    shown = g["replica_on"] == "on"
                    if shown and not host_live:
                        lines.append(f"GHOST   {guest_side} {eid} {g['replica']} at {g['at']} | host {h['original']} {h['original_on']} {h['health']} at {h['at']}")
                    if host_live and not shown:
                        lines.append(f"MISSING {guest_side} {eid} {g['replica']} {g['replica_on']} | host {h['original']} at {h['at']} {h['health']}")
        if lines:
            print(f"== {case} {phase} ({', '.join(sorted(sides))})")
            for line in lines:
                print("  " + line)
                findings[line.split()[0]] += 1
    print("Totals:", dict(findings) or "nothing found")


if __name__ == "__main__":
    main(sys.argv[1])
