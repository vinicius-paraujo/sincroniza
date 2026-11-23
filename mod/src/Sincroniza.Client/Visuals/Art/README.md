# Knight looks

The first two custom looks are Silly Knight (`bobao`, network ID 1) and Patriot Knight (`patriot`, network ID 2). ID 0 always uses the game's own Knight. IDs must stay the same across builds and must never depend on folder order.

The bundled sheets and portraits use this layout:

```text
bobao/Knight.png      4096 x 4096
bobao/Sprint.png       512 x 1024
patriot/Knight.png    4096 x 4096
patriot/Sprint.png     512 x 1024
bobao/Preview.png     upright frontal portrait
patriot/Preview.png   upright frontal portrait
default/Preview.png   upright frontal portrait of the default Knight
```

Each sheet must be an eight-bit RGBA PNG. Keep the native atlas layout, including every frame's location and orientation. Do not resize, trim, rotate, mirror or repack the final atlas. The runtime retains the game's UVs, vertices, pivots, animation timing and colliders. Temporary guides, partial studies and source artwork do not belong in this folder. Each bundled look covers 570 distinct poses across the two atlases.

Both sheets of a look are embedded into `Sincroniza.Client.dll` when present. The installer already ships and verifies that DLL, so a matching rebuild includes the art without a separate payload path. Only the exact filenames above are embedded. A missing sheet is a build error; malformed or incorrectly sized sheets are rejected at runtime, keeping that look unavailable. The standard look remains available without any image files.

The pause menu shows available looks with a static frontal preview, a selection and explicit confirmation. Previewing does not apply a look. Confirmation applies it locally, sends its fixed ID through the addon channel and stores the preference in the Modding API's global settings, which are saved when the game exits normally. Texts come from the client's English and Brazilian Portuguese resources. Navigation, submission, cancellation and binding icons use the game's native menu actions for both keyboard and controller.

Other players load the same ID from their own installed build. Images are never sent across the network. A missing or invalid local pair falls back to the default Knight. Scene changes and reconnection preserve the choice; the server sends existing choices to newly connected players. Collections outside Knight and Sprint, such as the Shape of Unn, retain their original textures.

`Preview.png` is a separate high resolution RGBA image of the upright, front-facing character. It retains its aspect ratio and transparency. Preview reconstruction or upscaling happens before the build, never during play. The portraits are 536 x 1008 pixels for Patriot Knight and 632 x 1032 for Silly Knight, whose pose includes the lollipop. The default portrait is the game's first Turn frame enlarged with Real-ESRGAN by `skins/preview.py`, the same process the Skin Pack uses. Walking animations are not used. Each body owns its skin materials; source materials and collision geometry are unchanged.

The development scenarios cover menu navigation, exclusive pause cursors, full body clips, native flash blocks, remote appearance, room reentry, reconnection and returning to the default look. See the development mod's README for the automated workflow.

For a development build, `-p:SincronizaVisualArt="<test art folder>"` selects a separate folder with the same `bobao/` and `patriot/` layout. This allows partial deliveries to be tested without adding them to the release artwork folder. Every build that uses that override is a test build; rebuild without it for the release. Do not publish its client library or package as a final art delivery.

## Artwork notice

Artwork in this folder is not covered by the source code's GPL-3.0 license. All rights are reserved by the Sincroniza author. Forks and redistributions of the code must remove or replace the artwork. The game's default sheets are never included; only the default portrait is.
