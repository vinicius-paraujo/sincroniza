Sincroniza is a fan project with no affiliation with Team Cherry.
Hollow Knight is a trademark of Team Cherry.

Sincroniza installer
===================

This package installs the Sincroniza mod, the HKMP 3.0.0 build prepared for
Sincroniza, and the official Modding API 77 when needed. It enables Full
Synchronisation in HKMP. The HKMP build includes fixes and shared progress
rules maintained by the Sincroniza project; it is not an official HKMP release.

Keep Sincroniza.exe, its libraries and the payload folder together. Extract
the complete package before running it. Replacing a payload file with another
build causes verification to fail, even if the version number is the same.

1. Close Hollow Knight, Scarab and Lumafly.
2. Open Sincroniza.exe.
3. Check the game folder. Steam is detected automatically; other copies can
   be selected manually.
4. Review the planned changes and click Install, or Update when Sincroniza
   is already present.

Windows 10 or 11 and Hollow Knight 1.5.78.11833 are required. The installer
explains how to select this game version on Steam. Microsoft Store and Xbox
copies are not supported.

The management screen shows the installed components and lets you change
the HKMP options, including PvP. PvP is off when no choice has been saved.
An existing choice is preserved on installation and reinstallation.

Other mods, skins and player settings are kept. Existing HKMP files can be
backed up before replacement. If installation fails, changed files are
restored. The installation log is saved as Sincroniza.log in the game folder.

The executable is not signed yet. Windows SmartScreen may show a warning.

HKMP is licensed under LGPL-2.1; its upstream source is available at
https://github.com/Extremelyd1/HKMP. BouncyCastle and Mono.Cecil use the MIT
license. The Cinzel and Cormorant Garamond fonts use the SIL Open Font License 1.1.
License texts are in the licencas folder.
