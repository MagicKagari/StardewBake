# Detailed test plan

Most testers only need the [short guide](TESTING.md). This page is for careful comparisons.

Start with a smoke test. Only proceed to timing after the save, graphics and logs look correct. [Recorded results](VALIDATION.md) cover one large pack and a small synthetic farm. The checklist below is for subsequent tests.

## 1. Prepare an isolated profile

- Use a disposable Windows account or VM with its own game data directory. Keep cloud saves disconnected from the test profile. A copied game folder alone can still see your live saves.
- Copy the game, SMAPI, mods, preferences and one test save. Avoid links to live folders. Verify the active SMAPI mods path, the test account's `%APPDATA%\StardewValley\Saves` and the farm list before choosing a slot. Stop if the profile shows any live farms.
- Keep an untouched copy of the test inputs. Record the exact game build, SMAPI version, locale, mod counts, season, hardware and storage. Use the same copies for both sides of a comparison.
- Open the [installation instructions](../README.md) and check the folder layout. Do not install source code or developer tools in `Mods`.

## 2. Smoke test

| Step | What to do | Expected result |
| --- | --- | --- |
| Baseline | Launch without StardewBake. Load the test farm. Keep the log and screenshots of maps, portraits and UI. | Record any pre-existing warnings and the first safe stopping point. |
| Default | Install the ZIP. Set `LogStats` to `true` and restart. | SMAPI lists StardewBake once. Look for `PNG reuse active`. |
| Load | Select the same farm. Inspect `PNG phase=` lines and compare the same scenes. | Ordinary supported loads report `startup`, `pre`, `world` and `post`. No new image corruption, missing edits or errors. Zero hits can be valid. |
| Reload | On a disposable farm without a blocking scene, return to title and reload in the same process. | New load phases start. There is no second startup phase. No stale sprites or disposed textures. |
| Small cache | Set `EnableStartup` to `false` and `CacheSizeMiB` to `1`. Restart. | Startup caching stays off. Each reported `peakBytes` is at most 1,048,576. |
| Off | Set `Enabled` to `false` and restart. | `Disabled by config. No patches installed.` No StardewBake phase summaries. |
| Remove | Close the game, move the folder out of `Mods` and relaunch. | StardewBake is absent. The original pack still loads. |

If a cutscene requires a story decision, stop at its first responsive prompt. Use a different disposable farm for movement, return-to-title and overnight tests. Never save progress to a live profile.

## 3. Compare loading times

1. Use two fresh, otherwise identical copies. **A** has no StardewBake. **B** has the distributed ZIP with default settings. For a separate off-switch comparison, keep it installed and change only `Enabled`.
2. Use the same launcher, resolution, language, graphics settings, save, power mode and background load. Record cold starts separately from warm starts. Exclude build, file-copy and profile preparation time.
3. Run at least three launches per condition in alternating order. For example, use `A B B A B A`. Restore the same input copy before every run. Keep all measurements and flag interrupted runs with reasons.
4. Use the same timing method in both conditions. Video or a stopwatch can measure visible endpoints. Record `playingGameMode` only if an independent trace provides a timestamp on the same clock. Leave unobserved fields blank. The shipped mod has no input automation or timing probe.
5. Compare the median and range for each interval. Keep pixel readbacks, CPU profiling and verbose logging out of timing runs. A large hit count alone cannot establish a speedup.

| Timestamp | Definition |
| --- | --- |
| Launch | Start of the SMAPI process |
| Title | Title buttons first accept input |
| Selection | The chosen save slot accepts activation |
| Playing | The game enters `playingGameMode`, if independently instrumented |
| Prompt | First story prompt that can receive input |
| Control | Player can move with no event, menu or fade blocking input |

Calculate elapsed times from the same starting clock. Report launch → title, selection → playing, playing → control and launch → control whenever measured. If a prompt blocks movement, report prompt times separately and leave control blank. Total elapsed time includes the save menu.

## 4. What still needs coverage

| Priority | Test | Pass condition |
| --- | --- | --- |
| First | Small, medium and large packs, with and without Content Patcher or the supported PyTK Lite build | Document timing variance and overhead. Compare maps, tile sheets, cursors and portraits in matching scenes. |
| First | Switch between two disposable farms, change language and change a seasonal patch condition | Each load reflects the current farm and patch state. No edits leak across loads. |
| First | Compare repeated loads with recolors, overlays and multiple edits of the same tilesheet | Identical edit order and output dimensions. Compare pixel hashes where instrumentation is available. |
| Next | Run for multiple in-game days and cross a season boundary on a separate scratch farm | Day changes, exits and reloads work. Check memory trends at the same point after each load. |
| Next | Test an unrecognized build, an incompatible decoder patch, a missing file and malformed settings | The original loader remains usable. Capture the fallback message or original file error. Do not bypass compatibility checks. |
| Later | Multiplayer and split-screen with disposable profiles | Check that raw reuse is bypassed when multiplayer is detected. Multiplayer support remains unverified. |

Use the [runtime tests](BUILDING.md) for synthetic file changes, damaged inputs, mutable pixel arrays and hook conflicts. Avoid changing installed mod files to manufacture a failure.

## 5. Report a problem

If something looks wrong, stop before saving, disable StardewBake, restart and repeat from the untouched copy. Keep the failing and baseline logs private. Remove paths, account names, save names and identifiers before sharing an excerpt.

```text
Beta tag and ZIP SHA-256
Game build, SMAPI version and Windows version
CPU, RAM, GPU and storage
Locale, season, code mod and content pack counts
Relevant mods and versions
StardewBake settings and activation or fallback line
Exact steps and first observable difference
Result with Enabled=false and after removal
Per-run timestamps, timing method and endpoint
Phase counters and any new warnings or errors
```
