Sincroniza is a fan project with no affiliation with Team Cherry.
Hollow Knight is a trademark of Team Cherry.

Sincroniza server
=================

This package runs a Sincroniza server without opening the game: the HKMP 3.0.0
server prepared for Sincroniza and the Sincroniza server addon. It is meant for
a machine that stays on, so the group can play without one of them hosting.
It is not an official HKMP release.

Players connect to it with the Sincroniza installer's mod, on the same minor
version as this server, like 1.2.x.

1. Extract the complete package and keep every file together.
2. Open HKMPServer.exe. It listens on port 26950; to use another, start it
   as HKMPServer.exe <port> or change Port in consolesettings.json.
3. Open that port (UDP) on the router or firewall if players connect from
   outside the local network.
4. Type /list in the server window to see who is connected, and /exit to
   stop it.

consolesettings.json comes with Full Synchronisation turned on, which
Sincroniza needs; keep it on. The first start writes serversettings.json and
the other settings files next to HKMPServer.exe.

Windows with .NET Framework 4.7.2 or later is required.
