# Fight start checks

Run `dotnet test tests/Sincroniza.Barrier.Tests` from `mod/`, with the local HKMP reference configured. These tests link the production retention and freeze sources against deterministic scene, physics and PlayMaker doubles. They exercise early retention, release, rearm, copied callbacks, new FSM instances, independent bodies, global events and physics restoration. They do not execute Unity.

`ArrivalTests` exercises the production server service and the real HKMP packet encoding through interface proxies. It checks late room queries, room isolation, cancellation, room departure and a reduced player count. It establishes service decisions, not network delivery or native entity behavior.

The local game-file audit in the internal workspace independently checks the native wake chains. The in-game pair then runs native hits, proximity sensors, controller triggers and conversation states with actual HKMP entities. See `debug/run-boss-waits.ps1` and the debug README for that final layer.
