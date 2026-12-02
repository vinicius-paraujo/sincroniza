# Flight recorder

With the development mod installed, the mod keeps up to 60 seconds of entity observations in memory. Without it nothing is sampled, so players who don't debug pay no frame time for it; their copy still reports its room role, which the server uses to detect two scene hosts. It samples at 5 Hz, using HKMP entity IDs and recording both the native and replica body: position, velocity, health, activity, animation, colliders, damage components, FSM states and relevant target positions. It never changes those bodies.

Collection starts with the game and a soft orange rim, like the spectator's, stays on screen while it runs. **F6** pauses or resumes it; pausing discards the memory. **F8** marks a problem. Pressing it asks the server for a coordinated capture from the players currently in the same room. Unity exceptions/assertions and HKMP errors also trigger captures. Persistent overlapping scene-host claims (at least two seconds, with fresh reports) and non-finite entity positions trigger diagnostic captures. These detectors do not cover every possible gameplay fault; F8 covers symptoms that cannot be inferred safely.

Captures are written beneath `Mods/Sincroniza/flight/<session>/`. Each `.flight.jsonl` starts with metadata and contains the sampled frames. Session, incident, copy and numeric player IDs let files from different machines be joined without relying on usernames. No save files, credentials, addresses, arbitrary logs or raw exception messages are included. A server-coordinated incident lists the expected participants so analysis can identify missing files.

The server supplies a session ID and a monotonic clock reference. A periodic round-trip measurement estimates the offset and uncertainty. Samples without a reference remain explicitly unsynchronized. Reconnection clears the previous history. The server uses its own room membership to select recipients; clients cannot request captures for another room.

Limits: 301 samples, 8 Mi UTF-16 characters of buffered JSON (about 16 MiB of character data), 256 entities per sample and 16 entries per component list. Captures report truncation and removed samples. The client writes asynchronously, one file at a time; requests are bounded and rate-limited. Each copy retains at most 32 recorder files and 128 MiB of recorder data. A 10-second server-wide capture interval prevents repeated marks/errors from flooding the disk. A locally observed exception can additionally save a local fallback before the coordinated capture arrives.

## Analyze captures

Use Python 3.9 or newer. Collect the recorder folders from each participating machine first; the gameplay connection carries coordination packets, not the capture files.

```text
python flight.py timeline <first-flight-folder> <second-flight-folder> --out <analysis-folder>
python flight.py pack <first-flight-folder> <second-flight-folder> --sessions 3 --out <report.zip>
```

`timeline` writes `timeline.csv`, the full `timeline.jsonl`, and `report.json`. It merges duplicate history, keeps different sessions apart, lists missing participants and flags simultaneous host claims, entity-type mismatches and position differences beyond the sampling/clock tolerance. These are observations to investigate, not proof of a defect. Native health, disabled FSMs and replica colliders can legitimately differ, so the tool does not use equality of those fields as a correctness test. Very uncertain clocks are excluded from cross-copy comparison.

`pack` includes only recorder files for the latest selected sessions plus a SHA-256 manifest; it never sweeps ordinary mod logs or save files. The uncompressed input budget is 256 MiB. The ZIP is local; nothing is uploaded.

## Verification

```text
python -m unittest discover -s . -v
```

Core tests cover expiry, memory/disk bounds, clock alignment and host claims. Server tests exercise room isolation, shared incident IDs, stale-session rejection, throttling and the real HKMP packet serializer. The debug manifest `../../debug/scenarios/flight-recorder/card.json` checks coordinated marking, a 60-second history, a controlled exception, room departure/handover and reconnection in two reusable game processes. It calls the same marker method as F8; it does not synthesize keyboard input.
