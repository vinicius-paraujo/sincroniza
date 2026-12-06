# Knight looks

The mod embeds only the portrait of the game's own Knight, `default/Preview.png`, shown in the visuals menu. Every other skin comes from the skins site catalog. A skin is downloaded when someone wears it or browses it, and kept in the `SkinCache` folder next to the mod.

## The catalog

Each skin is a numbered catalog entry with one to twelve variants. A player wears the pair of skin number and variant number; the pair 0/0 is the game's Knight. A variant has three images:

```text
Knight.png    4096 x 4096
Sprint.png     512 x 1024
Preview.png   upright frontal portrait
```

Each sheet must be an eight-bit RGBA PNG in the game's atlas layout. A downloaded file is kept only when its SHA-256 matches the catalog's. A skin is applied only when all three images are in the cache. A sheet that fails to decode leaves that player with the default Knight.

The catalog is read when the game starts and when the visuals menu opens. When the site does not answer, the saved catalog is used and only skins already downloaded can be chosen. When the site no longer lists a skin, its files leave the cache, and a player who wore it goes back to the default Knight.

## Network

Only the pair travels across the network; images never do. Each copy downloads the images from the site by itself.

## Artwork notice

The default portrait in this folder is not covered by the source code's GPL-3.0 license. All rights are reserved by the Sincroniza author. Forks and redistributions of the code must remove or replace it. The game's default sheets are never included; only the default portrait is.
