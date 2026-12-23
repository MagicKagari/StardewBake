# StardewBake

**0.4.0 beta · Windows x64 · Single-player**

StardewBake speeds up startup and save loading when several mods ask SMAPI to decode the same PNG again and again. It keeps raw pixels in memory for a short time. Each caller gets a fresh copy, so Content Patcher can still apply edits for the current season, location and save.

[**Download the standalone mod**](releases/StardewBake-0.4.0-win-x64.zip) · [SHA-256](releases/StardewBake-0.4.0-win-x64.zip.sha256) · [Test guide](docs/TESTING.md) · [Benchmark evidence](docs/VALIDATION.md)

## Before you install

This beta targets **Stardew Valley 1.6.15 build 24356 and SMAPI 4.5.2** on 64-bit Windows. It checks the exact game, SMAPI and MonoGame assemblies because it uses private loading methods. A different build with the same version number may skip the optimization.

SMAPI is the only mod loader you need. Content Patcher and PyTK Lite are optional. No Python, SDK, separate launcher, image conversion or changes to other mods are needed to play.

Use a separate test profile and a copy of your save. The mod does not isolate saves. A second game folder can still share the same Windows save directory.

## Install in three steps

1. Close the game. Open [StardewBake-0.4.0-win-x64.zip](releases/StardewBake-0.4.0-win-x64.zip) from `releases/`.
2. Copy the single `StardewBake` folder inside the ZIP into your test game's `Mods` folder. The manifest should be one folder below `Mods`. Keep the rest of the repository outside the game.
3. Start the game through SMAPI as usual. Choose a save yourself.

```text
Mods/
└── StardewBake/
    ├── StardewBake.dll
    ├── manifest.json
    ├── config.json
    └── LICENSE
```

Look for this line in the SMAPI log with the default settings.

```text
[StardewBake] PNG reuse active. CacheSizeMiB=64 EnableStartup=True
```

This confirms the hooks loaded. To check whether your pack benefits, enable `LogStats`, restart, then look for `PNG phase=world` and its `hits` count. A hit saves one decode. Actual time saved depends on the images and storage speed.

## What changes during loading

1. **First request.** For an eligible PNG in the active mods directory, StardewBake hashes the file and lets SMAPI decode it. It keeps a private copy of the raw pixels before the supported PyTK Lite postprocessor runs.
2. **Repeat request.** StardewBake reads and hashes the file again. On a match, it returns a new raw image object with its own pixel array. Changed bytes trigger a fresh decode, even if the file size and timestamp stayed the same.
3. **Normal editing.** Content Patcher still evaluates and applies its edits. The game and other mods keep control of GPU uploads and texture lifetimes.
4. **Cleanup.** Startup, load preparation, world initialization and the first day’s initialization each have a separate cache. StardewBake drops the last cache at the end of `DayStarted`. It also clears on return to title or saving.

The cache only handles main-thread raw PNG requests. Direct texture loads and background requests pass through. There is no disk cache. StardewBake can create its own missing `config.json` and writes diagnostics via SMAPI. It never rewrites other mods' images, DLLs or configuration, and it does not choose dialogue, save a game or exit the process.

## Settings and removal

Edit `Mods/StardewBake/config.json` while the game is closed. Restart after changing settings.

| Setting | Default | Effect |
| --- | --- | --- |
| `Enabled` | `true` | Set to `false` to prevent all StardewBake hooks from installing. |
| `EnableStartup` | `true` | Set to `false` to optimize save loading only. |
| `CacheSizeMiB` | `64` | Retained pixel budget per active phase. Accepts integers from 1 to 256. Temporary copies and GPU memory are separate. |
| `LogStats` | `false` | Set to `true` to show phase summaries at Info level. Otherwise they are logged at Trace level. |

**Disable** by setting `Enabled` to `false` and restarting. The log should say `Disabled by config. No patches installed.`

**Uninstall** by closing the game and moving `Mods/StardewBake` out of `Mods`. No migration or image restoration is needed.

If you see `Skipped PNG reuse` or `PNG reuse disabled`, search the log for `StardewBake`. Check the build, cache size and competing decoder hooks. The mod falls back to SMAPI when it cannot reuse pixels safely. Original missing-file and invalid-image errors can still appear.

## What we measured

One Windows installation with **144 code mods and 629 content packs**, using the same copied save for each run. Values are medians of four launches per setting, run in a balanced order.

| Interval | StardewBake disabled | Enabled, default settings |
| --- | ---: | ---: |
| Launch to interactive title | 158.53 s | 142.88 s |
| Save selection to `playingGameMode` | 135.23 s | 64.76 s |
| `playingGameMode` to first responsive prompt | 44.56 s | 40.18 s |
| **Launch to first responsive prompt** | **340.97 s** | **250.41 s** |

The default settings were faster in all four rounds, by 79 to 96 seconds. Raising `CacheSizeMiB` to 128 or 256 gave no measurable benefit on this pack. Each launch used a fresh game copy, which makes these absolute times longer than repeated launches of an existing installation. See the [validation notes](docs/VALIDATION.md).

The total includes the time spent listing and selecting a save. A story prompt blocked free movement, so the run ended there. The default settings reused **6,766 decodes** per launch. In a separate pixel check, all **74 sampled texture outputs** matched the reference. Packs with few repeated PNGs may see little benefit or a slowdown from hashing.

## For testers and contributors

- [Test the beta](docs/TESTING.md) covers a safe smoke test, repeat loads, performance comparisons, pending compatibility work and a report template.
- [Read the evidence](docs/VALIDATION.md) for measurement boundaries, raw timing markers, per-phase counters and pixel hashes.
- [Build and test locally](docs/BUILDING.md) to produce your own ZIP from this checkout. The mod source lives in [src/StardewBake](src/StardewBake).

The Git tag `v0.4.0-beta` preserves the original test snapshot. The ZIP on `main` adds the license to the same tested DLL, manifest and default settings.

## License

StardewBake is available under the [MIT License](LICENSE). Keep the copyright and license notice with copies of the software. The standalone ZIP includes the same notice.

Stardew Valley, SMAPI and third-party mods remain subject to their respective licenses.
