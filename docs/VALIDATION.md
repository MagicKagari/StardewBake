# Validation record for 0.4.0 beta

Measured on 2026-12-21 using Windows x64, Stardew Valley 1.6.15 build 24356, SMAPI 4.5.2, Content Patcher 2.9.1 and PyTK Lite 1.24.0. The save was on Spring 1, using Simplified Chinese.

## Scope and method

The original workload consisted of 144 code mods and 629 content packs. Each trial used a separate game copy and the same copied save and preferences. An external timing probe selected the test slot and stopped at the first responsive story prompt. This probe is excluded from the mod ZIP.

| Run | Code mods including instrumentation | Content packs | Purpose |
| --- | ---: | ---: | --- |
| `stock` | 145 | 629 | Unmodified pack plus the timing probe |
| `audit` | 147 | 629 | StardewBake, timing probe and pixel readbacks |
| `on` | 146 | 629 | StardewBake and the same timing probe |

The trials matched on 165 original binaries, original mod IDs, save contents, preferences and the sequence of outdoor tile edits. Each run retained the existing 439 missing-image messages and two Galaxy initialization or login errors. No additional error-level entries were recorded. Message counts were used for consistency checks only.

## Timing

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

The next tests should cover additional mod packs, low-reuse overhead, changed seasons, long play sessions and multiplayer fallback. See the [test plan](TESTING.md).
