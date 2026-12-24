# Disk cache prototype (0.5.0-alpha.2)

Off by default and not released. Set `BakeImages` to `true` in `config.json`, or use Generic Mod Config Menu, and restart.

The first launch decodes PNG files with SMAPI's own decoder and stores the pixels in this mod's `cache` folder.
Later launches read them back. Only decoded source pixels are stored, never Content Patcher results, settings or saves.
It is active during startup, save loading and overnight, from the end of a day until the next one has started.
It is never active while you play or in multiplayer.

## When an image is decoded again

- Its size or modified date changed, or the nearest `manifest.json` above it changed (a mod update).
- Its stored pixels fail their checksum.
- The game, SMAPI or SkiaSharp build changed, or the index is damaged. This starts the whole cache over.

A file replaced by one with the same size and date, without a manifest change, is not noticed.
Rebuild the cache in that case: tick the option in the settings menu, enter `stardewbake_rebuild` in the SMAPI
console, or delete the `cache` folder while the game is closed.

If the cache cannot be opened or written, the session continues with the 0.4.0 memory cache.
Baking stops when less than 2 GiB of disk space is free. SSE 4.2 is required.

## Game and SMAPI versions

The game and MonoGame builds must match exactly, as in 0.4.0: Stardew Valley 1.6.15 build 24356.

Since 0.5.0-alpha.2, SMAPI is recognized by the compiled code of its PNG decoder instead of its build. This covers
`LoadRawImageData` and the constructor and properties of its result. A SMAPI update that leaves them alone keeps working
without a new release of this mod. Any difference in that code skips the optimization, logs a warning and leaves loading
to SMAPI. The first launch after a SMAPI update still starts the disk cache over.

The compiled decoder is identical in SMAPI 4.4.0 and 4.5.2, which were both tested. 4.4.0 is the oldest version allowed.
The source of the decoder is also unchanged in 4.5.0 and 4.5.1, but those builds were not tested.

## Measurements

These were taken with 0.5.0-alpha.1.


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

One launch right after a Windows restart, with the disk cache and nothing in the Windows file cache, took 201.9 seconds:
123.4 to the title, 53.5 for save loading and 22.5 after loading. Nearly all of the extra time was before the title.
The other modes were not measured after a restart, so this does not show how much the disk cache saves in that case.

Not measured: hard disks and other PCs.

## Correctness

- Every one of the 12,692 stored images matched SMAPI's decoder pixel for pixel, for both the first and the rebuilt cache.
- 74 finished textures, after all mods' edits, matched a launch with the mod disabled.
- All four seasons were applied in game through Content Patcher's day update, followed by reloading 12 maps.
  All 233 resulting textures matched a launch with the mod disabled.
- Loading never changed the save copy.

## Nights

An isolated copy of one save slept through four season changes and one plain night per launch. Seconds from going to bed
until every mod had handled the new day, mean (range). Mod disabled: three launches. The others: two launches each.
Raw data: [night-timings.csv](evidence/night-timings.csv).

| Night into | Mod disabled | First time with the cache | Images already cached |
|---|---:|---:|---:|
| Summer 1 | 28.9 (27.2–31.7) | 14.4 (14.2–14.6) | 13.4 (13.3–13.6) |
| Fall 1 | 30.7 (29.0–33.7) | 16.4 (15.1–17.7) | 13.9 (13.5–14.3) |
| Winter 1 | 20.0 (19.5–20.9) | 17.0 (15.5–18.4) | 13.4 (12.5–14.3) |
| Spring 1 | 39.9 (37.4–41.7) | 29.9 (29.8–30.1) | 28.4 (27.7–29.2) |
| Spring 2 | 10.3 (10.1–10.6) | 12.3 (10.4–14.2) | 10.0 (10.0–10.0) |

Plain nights load about 20 images and gain nothing. The night into spring keeps about 21 seconds of other morning work.
Clicking through shipping and level-up menus is not included. This save shipped nothing.

- 350 textures compared over six mornings were identical in all seven launches.
- All 13,240 stored images matched SMAPI's decoder after these nights.
- The written saves are not identical, with or without the cache, because the game and many mods place weeds, grass, forage
  and items at random. Fixing the game's random seed did not remove this, since some mods use their own. Of 88 per-map
  counts that varied between launches, 2 split exactly by cache use, where about 5 would by chance. One of them was
  traced to a random wool spawn that also appeared, or was missing, in the other group's previous night.
- One of the four launches with the cache had 9 extra pieces of furniture from one mod. They were placed on the loading day,
  before any night, by a routine that uses the game's random numbers. A launch with identical settings did not have them.
- Loading a save written with the cache was not tested separately.

An earlier test forced the season update without sleeping. Baking all 23,145 PNG files in advance grew the cache from 852 to
1,475 MiB and saved only about half a second per season, so images are stored only when they are first used.
