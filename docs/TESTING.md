# How to test

[简体中文](TESTING.zh-CN.md)

Playing normally is already a useful test. Timing is optional.

## Before you start

1. Close the game and copy `%APPDATA%\StardewValley\Saves` somewhere safe.
2. [Install the test build](../README.md#install) and [turn on the disk cache](../README.md#turn-on-the-disk-cache).
3. Start the game once to build the cache, then close it.

## Play

Use your own mods and play as usual. These situations are the most useful:

- Restart the game a few times.
- Sleep through a season change.
- Add, remove or update a mod, or edit one of its images, then restart and check that the new images show up.

Watch for wrong, missing or outdated images, new errors in the SMAPI log, crashes and stutter.

If something looks wrong, set `Enabled` to `false`, restart and look again. A problem that stays has another cause.

## Measure the time (optional)

Use a stopwatch from starting SMAPI until you can move your character, or until the first dialogue appears. Load the same save every time.

1. Start the game once without timing it, so that Windows has already read the files.
2. Time one launch with `Enabled` set to `false` and one with it set to `true`.
3. Repeat step 2 if you have the patience. One launch of each can mislead.

For a stricter comparison, see the [detailed test plan](BENCHMARKING.md).

## Report

[Open a test report](https://github.com/MagicKagari/StardewBake/issues/new/choose), also if everything worked. "No problems, 20 seconds faster" and "no difference" both help.

Only paste the log lines that mention StardewBake. A full SMAPI log can contain your Windows user name and lists all your mods. Please don't upload game files, saves or other people's mods.
