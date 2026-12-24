# Validation record for 0.4.0 beta

Measured on 2026-12-21 and 2026-12-23 using Windows x64, Stardew Valley 1.6.15 build 24356, SMAPI 4.5.2, Content Patcher 2.9.1 and PyTK Lite 1.24.0. The save was on Spring 1, using Simplified Chinese.

## Repeated comparison

Measured on 2026-12-23 on the same machine, with the same pack, save and 0.4.0 DLL. Sixteen timed launches covered four settings in four rounds. Each setting ran once per round and once in every position, and followed each other setting once. The only difference was `config.json`. The baseline here is StardewBake installed with `Enabled=false`.

Each cell is the median in seconds, with the range of four launches in parentheses.

| Interval | Disabled | 64 MiB (default) | 128 MiB | 256 MiB |
| --- | ---: | ---: | ---: | ---: |
| Launch → interactive title | 158.53 (155.18–158.99) | 142.88 (140.90–144.90) | 142.81 (140.27–146.12) | 144.09 (143.36–145.69) |
| Selection → playing mode | 135.23 (128.34–137.52) | 64.76 (64.49–66.11) | 64.63 (59.23–65.37) | 64.21 (60.67–66.10) |
| Playing mode → responsive prompt | 44.56 (42.41–45.24) | 40.18 (39.27–40.79) | 40.01 (39.56–40.95) | 40.58 (40.13–41.21) |
| **Launch → responsive prompt** | 340.97 (328.29–343.72) | 250.41 (248.07–253.08) | 251.10 (241.47–252.55) | 251.50 (247.02–254.87) |

With the default settings, the median launch to first prompt was 26.6% shorter and save selection to playing mode was 52.1% shorter.

The next table pairs launches within each round. Negative values mean that the first setting was faster from launch to the responsive prompt.

| Pair | Faster rounds | Median difference | Range |
| --- | ---: | ---: | ---: |
| 64 MiB vs. disabled | 4 of 4 | −88.67 s | −95.56 to −79.09 s |
| 128 MiB vs. disabled | 4 of 4 | −88.83 s | −102.26 to −77.82 s |
| 256 MiB vs. disabled | 4 of 4 | −87.39 s | −96.71 to −77.60 s |
| 128 MiB vs. 64 MiB | 2 of 4 | −0.04 s | −10.15 to +4.48 s |
| 256 MiB vs. 64 MiB | 2 of 4 | +0.36 s | −4.60 to +6.81 s |

**The default stays at 64 MiB.** The rule set before the timed runs was to raise it only if a larger cache won all four rounds with a median gain of at least three seconds. Neither did. Larger limits avoided a few hundred more decodes without a measurable time saving.

| Limit | Hits per launch | Evictions | Peak retained pixels during world construction |
| --- | ---: | ---: | ---: |
| 64 MiB | 6,766 | 414 | 64.00 MiB |
| 128 MiB | 7,177 | 69 | 128.00 MiB |
| 256 MiB | 7,219 | 0 | 164.74 MiB |

- Every launch passed the same workload, error, map-edit and save-integrity checks. Phase counters were identical across the four rounds of each setting.
- Each launch used a fresh game copy. These are not cold-disk timings. One uncounted launch came first.
- **Fresh copies inflate the absolute times.** Opening newly copied files was much slower than opening them again, which is consistent with on-access virus scanning (Windows Defender was active). Every setting was affected in the same way. A later single launch with default settings, after every file in the copy had been read once, reached the prompt in 183.86 s. No launch with StardewBake disabled was measured under those conditions, so the saving there is unknown.
- Testing paused after the sixth launch. The seventh was stopped early and rerun later the same day.
- Background CPU use varied and was higher on average in the disabled group. One 64 MiB run and one 256 MiB run had more background load per second than any disabled run, with no visible slowdown.
- The harness sets `DOTNET_TieredCompilation=0` for all settings. Absolute times can differ from a normal launch.
- Pixel hashes were not captured again. The DLL is the one checked below.

[rounds.csv](evidence/rounds.csv) lists every launch. [cache-sizes.csv](evidence/cache-sizes.csv) lists the counters by limit and phase.

## Original scope and method

The rest of this page records the first measurements from 2026-12-21.

The original workload consisted of 144 code mods and 629 content packs. Each trial used a separate game copy and the same copied save and preferences. An external timing probe selected the test slot and stopped at the first responsive story prompt. This probe is excluded from the mod ZIP.

| Run | Code mods including instrumentation | Content packs | Purpose |
| --- | ---: | ---: | --- |
| `stock` | 145 | 629 | Unmodified pack plus the timing probe |
| `audit` | 147 | 629 | StardewBake, timing probe and pixel readbacks |
| `on` | 146 | 629 | StardewBake and the same timing probe |

The trials matched on 165 original binaries, original mod IDs, save contents, preferences and the sequence of outdoor tile edits. Each run retained the existing 439 missing-image messages and two Galaxy initialization or login errors. No additional error-level entries were recorded. Message counts were used for consistency checks only.

## Original timing pair

Each column below represents **one** timed launch. There was no randomized order or control for OS file caching. The observed differences cannot predict results on other installations. The audit run took 256.07 seconds and was excluded from the comparison.

| Interval | Stock | Beta | Time saved |
| --- | ---: | ---: | ---: |
| Launch → interactive title | 162.02 s | 144.92 s | 17.10 s |
| Title → save selection | 2.36 s | 2.41 s | −0.05 s |
| Selection → playing mode | 130.60 s | 64.24 s | 66.35 s |
| Playing mode → responsive prompt | 44.19 s | 40.30 s | 3.89 s |
| **Launch → responsive prompt** | **339.16 s** | **251.87 s** | **87.29 s** |

Save selection to playing mode took 50.81% less time in this pair. The complete measured interval took 25.74% less time. Both free-movement intervals remain unmeasured on this save. No story choices were made.

[markers.csv](evidence/markers.csv) contains monotonic elapsed microseconds. Subtract the start marker from the end marker within the same run, divide by 1,000,000, then round. The `save_begin` to `save_end` and `day_begin` to `day_end` intervals are already inside the measured total.

## Cache behavior

| Phase | Tracked paths | Requests | Hits | Peak retained pixels |
| --- | ---: | ---: | ---: | ---: |
| Startup through interactive title | 832 | 1,422 | 482 | 63.96 MiB |
| Loading mode before world construction | 58 | 414 | 286 | 63.99 MiB |
| `Game1.loadForNewGame` | 740 | 11,344 | 5,877 | 64.00 MiB |
| Playing mode through late `DayStarted` | 77 | 200 | 121 | 63.85 MiB |

[cache.csv](evidence/cache.csv) contains the identical counters from the audit and timed beta trials. The 6,766 hits avoided raw decodes. Each hit still involved a file read, SHA-256 check and pixel copy. Paths may recur in different phases. The budget covers retained pixel arrays only.

The cache tracks up to 4,096 paths per phase. Eligible decoded arrays are 4 KiB to 8 MiB and must fit within the active budget. The cache prefers frequently reused entries, breaking ties by recency. It clears on normal phase transitions and has a ten-minute guard checked on SMAPI's one-second updates. A detected multiplayer context, unknown decoder hook or unexpected raw layout can end reuse.

## Correctness checks

The outdoor tile sheet still received 34 rounds of eight Content Patcher edits. The audit captured texture dimensions and SHA-256 at the same late edit priority as an earlier reference run that used the original decoder. All 74 observations agreed in per-asset order. This comparison covers only the five sampled assets.

| Asset | Matching observations |
| --- | ---: |
| `Maps/spring_outdoorsTileSheet` | 34 / 34 |
| `Maps/spring_town` | 24 / 24 |
| `Maps/spring_z_extras` | 5 / 5 |
| `LooseSprites/Cursors` | 9 / 9 |
| `LooseSprites/Cursors_1_6` | 2 / 2 |

[pixels.csv](evidence/pixels.csv) contains dimensions and paired hashes, with no image data. Run [the offline checks](BUILDING.md) to compare them again.

Separately, a synthetic farm without a blocking story scene completed two loads per configuration in one process, returning to title between loads. After each load the player was controllable for 180 consecutive frames with no active cache. Each test requested two synthetic one-MiB images twice and changed the first returned array before requesting it again.

| Configuration | Retained immediately after requests | Observation |
| --- | ---: | --- |
| Default | 2 MiB | Both images hit on repeat. Each reload began cold. |
| `Enabled=false` | 0 | No StardewBake Harmony patches or cache windows. |
| Startup off, 1 MiB limit | 1 MiB | One hit and one eviction on each load. |

The next tests should cover additional mod packs, low-reuse overhead, changed seasons, long play sessions and multiplayer fallback. See the [detailed test plan](BENCHMARKING.md).
