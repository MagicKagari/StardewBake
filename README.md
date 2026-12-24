# StardewBake

**0.5.0-alpha.2 test build · Windows x64 · Single-player** · [简体中文](README.zh-CN.md)

StardewBake shortens startup and save loading for Stardew Valley with large mod collections. Mods ask SMAPI to decode the same PNG files again and again. StardewBake keeps the decoded pixels and hands out copies, first in memory and optionally on disk, so that later launches skip most of the decoding.

[**Download the test build**](https://github.com/MagicKagari/StardewBake/releases/tag/v0.5.0-alpha.2) · [How to test](docs/TESTING.md) · [Report a result](https://github.com/MagicKagari/StardewBake/issues/new/choose)

> This is an early test build. Back up your saves before you try it.

## Requirements

- 64-bit Windows and single-player. In multiplayer and split-screen the mod steps aside.
- Stardew Valley **1.6.15 build 24356**. The game files of the Steam release match the tested build. GOG and Xbox app copies have not been checked.
- SMAPI **4.4.0 or later**. 4.4.0 and 4.5.2 were tested.

On an unsupported version the mod logs a warning and does nothing. The game then loads as it would without it.

## Install

1. Close the game and copy `%APPDATA%\StardewValley\Saves` somewhere safe.
2. Copy the `StardewBake` folder from the ZIP into the game's `Mods` folder. Coming from an earlier build? Delete its old `StardewBake` folder first and never keep two copies.
3. Start the game through SMAPI. The log should contain `[StardewBake] PNG reuse active.`

## Turn on the disk cache

The memory cache is on by default. **The disk cache is experimental and off by default.** To turn it on, do one of these and restart the game:

- In [Generic Mod Config Menu](https://www.nexusmods.com/stardewvalley/mods/5098), tick **Keep decoded images on disk**.
- With the game closed, set `"BakeImages": true` in `Mods/StardewBake/config.json`.

The next launch builds the cache, so judge the speed from the launch after that. The cache lives in `Mods/StardewBake/cache` and can use about as much space as your mods' PNG files. It used 852 MiB in the test below. See [how the disk cache works](docs/BAKE.md).

## What we measured

One PC, one save, **144 code mods and 629 content packs**. Median of three launches per mode with 0.5.0-alpha.1:

| Mode | Launch to first story prompt |
| --- | ---: |
| StardewBake disabled | 273.7 s |
| Memory cache (default) | 176.4 s |
| Disk cache | 152.8 s |

The launches that built the disk cache took 188 and 190 seconds. Smaller mod collections were not measured and may gain little or nothing. An [earlier test of 0.4.0](docs/VALIDATION.md) with freshly copied game files went from 340.97 to 250.41 seconds.

## Settings

Edit `Mods/StardewBake/config.json` while the game is closed, or use Generic Mod Config Menu for the switches. Changes apply after a restart.

| Setting | Default | Effect |
| --- | --- | --- |
| `Enabled` | `true` | `false` turns the whole mod off. |
| `EnableStartup` | `true` | `false` speeds up save loading only. |
| `BakeImages` | `false` | `true` keeps decoded images on disk and also speeds up nights. |
| `RebuildBakedImagesAtNextLaunch` | `false` | `true` rebuilds the disk cache once. |
| `CacheSizeMiB` | `64` | Memory cache limit per loading phase, 1 to 256. |
| `LogStats` | `false` | `true` shows cache statistics in the SMAPI console. |

**Uninstall** by closing the game and deleting `Mods/StardewBake`. It never changes saves, other mods or their images.

## Problems

- **An image looks outdated.** Enter `stardewbake_rebuild` in the SMAPI console and restart, or delete the `cache` folder while the game is closed.
- **The log says `Skipped PNG reuse`.** The game or SMAPI version is not supported. Please report which one you have.
- **The log says `PNG reuse disabled`.** Another mod changes the same loading code, or something unexpected happened. Please report the lines that mention StardewBake.

## For contributors

- [Build and test from source](docs/BUILDING.md)
- [Disk cache design and measurements](docs/BAKE.md)
- [0.4.0 validation record](docs/VALIDATION.md) and [detailed test plan](docs/BENCHMARKING.md)

## License

[MIT](LICENSE). Stardew Valley, SMAPI and other mods remain subject to their own licenses. This is an unofficial fan project.
