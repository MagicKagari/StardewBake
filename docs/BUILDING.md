# Build and test from a clean checkout

Players can use the [prebuilt ZIP](https://github.com/MagicKagari/StardewBake/releases/tag/v0.5.0-alpha.2). These steps are for contributors. Run commands from the repository root.

## Verify the test build without installing the game

Use Python 3.10 or newer. The scripts use only the standard library.

```powershell
python -B -m unittest discover -s tests -v
Get-FileHash -Algorithm SHA256 .\releases\StardewBake-0.5.0-alpha.2-win-x64.zip
```

The checks cover the contents of both tracked ZIPs, manifest, default settings, installation and removal in a temporary folder, the original and repeated timing calculations, pixel sequence digests and cache bounds. They validate recorded data. They do not launch the game or produce new measurements.

## Compile the mod

Use Windows x64, PowerShell, Python 3.10+, a .NET SDK with the .NET 6 targeting packs and an isolated game folder containing SMAPI 4.4.0 or later. The project targets `net6.0`. The reference build used SDK 10.0.100 with .NET 6.0.36 targeting packs and Python 3.14.5. No NuGet packages or third-party DLLs are distributed with the source. The wrapper uses a local package source.

```powershell
$game = 'D:\Fixture\Stardew Valley'
.\build.ps1 -GamePath $game
```

Replace the example with a local copy. The script resolves game, SMAPI, MonoGame and Harmony references from `GamePath`, builds Release and packages the DLL, manifest, default configuration and [MIT license](../LICENSE). There is no deployment step. By default, `dotnet` and `python` come from PATH. Use `-DotNet` and `-Python` for other executable paths.

| Output | Purpose |
| --- | --- |
| `artifacts/StardewBake/` | Ready-to-copy mod folder |
| `artifacts/StardewBake-0.5.0-alpha.2-win-x64.zip` | Locally built distribution |
| `artifacts/StardewBake-0.5.0-alpha.2-win-x64.zip.sha256` | Digest of that build |
| `artifacts/tests/` | Local test binaries and game references. Keep private. |

The tracked ZIPs in `releases/` stay unchanged. Compare builds with the commands below. Different SDK or compression versions can change bytes. Investigate a difference before using an artifact as a reproduction of this test build.

```powershell
Get-FileHash .\artifacts\StardewBake-0.5.0-alpha.2-win-x64.zip
Get-FileHash .\artifacts\StardewBake\StardewBake.dll
```

## Exercise the loader

The runtime checks also need the .NET 6 runtime, the x64 SkiaSharp binaries from the game and SMAPI's `smapi-internal` folder. Start with the base SMAPI test.

```powershell
.\build.ps1 -GamePath $game -Test
```

For the additional PyTK Lite 1.24.0 check, supply its DLL from the same test copy. This runs the base checks first, then repeats them with the real PyTK Lite postfix in a separate process.

```powershell
$py = Get-ChildItem -LiteralPath "$game\Mods" -Recurse -Filter PyTKLite.dll |
    Select-Object -First 1 -ExpandProperty FullName
if (-not $py) { throw 'PyTK Lite is missing from this fixture.' }
.\build.ps1 -GamePath $game -Test -PyTKLite $py
```

Each run checks the built DLL's metadata and exercises the same linked source against SMAPI's decoder. It generates synthetic PNGs under `artifacts/`, verifies isolated arrays, transparent pixels, same-size replacements, missing and corrupt files, cache eviction, lifecycle cleanup and incompatible Harmony hooks. It does not select a farm or start a game process.

The checks also edit copies of SMAPI in memory to confirm that an unrelated change is accepted and a changed decoder is not. They print the decoder's fingerprint. If a future SMAPI release changes it, review what changed in `LoadRawImageData` and `RawTextureData` and pass every check against that release before updating the known value in `DecoderCode.cs`.

A full play session requires separate [in-game testing](BENCHMARKING.md). The original private game, saves, automatic selection tool, raw logs and profiling harness are excluded.

## Source map

| File | Responsibility |
| --- | --- |
| [ModEntry.cs](../src/StardewBake/ModEntry.cs) | SMAPI entry point, settings, title detection and cleanup events |
| [PngReuse.cs](../src/StardewBake/PngReuse.cs) | Assembly checks, Harmony hooks, load phases, source verification and fallback |
| [DecoderCode.cs](../src/StardewBake/DecoderCode.cs) | Recognizes SMAPI's decoder by its compiled code |
| [PixelCache.cs](../src/StardewBake/PixelCache.cs) | Pixel ownership, byte budget, bounded frequency and recency eviction |
| [package.py](../tools/package.py) | Version checks, packaging allowlist and checksum generation |
| [Run.cs](../tests/Runtime/Run.cs) | Decoder and runtime regression tests |
| [test_beta.py](../tests/test_beta.py) | Tracked ZIP and recorded evidence checks |
