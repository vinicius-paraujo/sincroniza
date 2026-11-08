# Helper frames

The Helper carries a knight that gave up a fight's wait onto the recorded way out. These are its four flying frames, `fly0000.png` to `fly0003.png`, each an eight-bit RGBA PNG at the game's 64 pixels per unit.

The frames differ in size. `HelperView` places each one by the flyer's own origin, so the body stays still while the wings beat; the origins it holds must change with the frames.

The frames are embedded into `Sincroniza.Client.dll` and are never sent across the network: every game draws a Helper from the points its owner announces.

## Artwork notice

Artwork in this folder is not covered by the source code's GPL-3.0 license. All rights are reserved by the Sincroniza author. Forks and redistributions of the code must remove or replace the artwork.
