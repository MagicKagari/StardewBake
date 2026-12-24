# Disk cache prototype (0.5.0-alpha.1)

Off by default and not released. Set `BakeImages` to `true` in `config.json`, or use Generic Mod Config Menu, and restart.

The first launch decodes PNG files with SMAPI's own decoder and stores the pixels in this mod's `cache` folder.
Later launches read them back. Only decoded source pixels are stored, never Content Patcher results, settings or saves.
As in 0.4.0, this is active only during startup and save loading.

## When an image is decoded again

- Its size or modified date changed, or the nearest `manifest.json` above it changed (a mod update).
- Its stored pixels fail their checksum.
- The game, SMAPI or SkiaSharp build changed, or the index is damaged. This starts the whole cache over.

A file replaced by one with the same size and date, without a manifest change, is not noticed.
Rebuild the cache in that case: tick the option in the settings menu, enter `stardewbake_rebuild` in the SMAPI
console, or delete the `cache` folder while the game is closed.

If the cache cannot be opened or written, the session continues with the 0.4.0 memory cache.
Baking stops when less than 2 GiB of disk space is free. SSE 4.2 is required.

## Measurements

One PC, 144 code mods and 629 content packs, one save. Three launches per mode in a balanced order, using the same
game copy with its files already opened once. Seconds, median (range). Raw data: [bake-timings.csv](evidence/bake-timings.csv).

| Mode | Launch to first story prompt | Launch to title | Save loading | After loading |
|---|---:|---:|---:|---:|
| Mod disabled | 273.7 (256.6–275.9) | 102.2 | 128.5 | 39.5 |
| Memory cache (0.4.0 behaviour) | 176.4 (175.4–180.4) | 86.7 | 55.3 | 32.4 |
| Disk cache | 152.8 (152.4–153.8) | 78.2 | 51.6 | 21.0 |

The disk cache was faster than the memory cache in every round, by 22.6 to 26.6 seconds.
The two launches that created the cache took 188.2 and 190.4 seconds. The cache used 852 MiB for 12,692 images.

One earlier disabled launch (262.8 s) was discarded because the test script misread an expected log line. It was run again.

Not measured: a first launch after a reboot, when nothing is in the Windows file cache, hard disks, and other PCs.

## Correctness

- Every one of the 12,692 stored images matched SMAPI's decoder pixel for pixel, for both the first and the rebuilt cache.
- 74 finished textures, after all mods' edits, matched a launch with the mod disabled.
- All four seasons were applied in game through Content Patcher's day update, followed by reloading 12 maps.
  All 233 resulting textures matched a launch with the mod disabled.
- The game process never changed the save copy.

## Season changes

The cache is inactive during play, so it does not speed these up yet. With the mod disabled, the four season updates took
9.4 to 23.9 seconds each, of which PNG decoding was 6.2 to 20.7 seconds. This was a forced update, not a real night.
