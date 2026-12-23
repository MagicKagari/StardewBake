# Compile against an existing SMAPI copy. No install target and no game launch.
[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$GamePath,
    [switch]$Test,
    [string]$PyTKLite,
    [string]$DotNet = 'dotnet',
    [string]$Python = 'python'
)
$ErrorActionPreference = 'Stop'
$game = (Resolve-Path -LiteralPath $GamePath).ProviderPath.TrimEnd('\','/')
foreach ($ref in 'StardewModdingAPI.dll','Stardew Valley.dll','StardewValley.GameData.dll',
    'MonoGame.Framework.dll','smapi-internal/SMAPI.Toolkit.CoreInterfaces.dll','smapi-internal/0Harmony.dll') {
    if (-not (Test-Path -LiteralPath (Join-Path $game $ref) -PathType Leaf)) {
        throw "GamePath must point to a separate SMAPI game copy. Missing $ref"
    }
}
if ($PyTKLite) {
    $py = (Resolve-Path -LiteralPath $PyTKLite).ProviderPath
    if (-not $py.StartsWith($game + '\',[StringComparison]::OrdinalIgnoreCase) -or
        (Split-Path -Leaf $py) -ne 'PyTKLite.dll') {
        throw 'Supply PyTKLite.dll from this test game copy.'
    }
    $Test = $true
}
$output = Join-Path $PSScriptRoot 'artifacts'
$feed = Join-Path $output 'local-feed'
New-Item -ItemType Directory -Force -Path $feed | Out-Null
# There are no PackageReferences. Use the installed .NET 6 targeting packs.
$flags = @('-c','Release',"-p:GamePath=$game",'-p:UseSharedCompilation=false',
    "-p:RestoreSources=$feed",'-p:NuGetAudit=false')
Push-Location -LiteralPath $PSScriptRoot
try {
    & $DotNet build src/StardewBake/StardewBake.csproj @flags
    if ($LASTEXITCODE -ne 0) { throw 'Mod build failed. Check the .NET 6 targeting packs.' }
    & $Python -B tools/package.py
    if ($LASTEXITCODE -ne 0) { throw 'Package verification failed.' }
    if ($Test) {
        $testDir = Join-Path $output 'tests'
        & $DotNet build tests/Runtime/Tests.csproj @flags -o $testDir
        if ($LASTEXITCODE -ne 0) { throw 'Test build failed.' }
        $oldTemp, $oldTmp, $oldTier = $env:TEMP, $env:TMP, $env:DOTNET_TieredCompilation
        try {
            $env:TEMP = $output
            $env:TMP = $output
            $env:DOTNET_TieredCompilation = '0'
            $runner = Join-Path $testDir 'Tests.dll'
            $dll = Join-Path $output 'StardewBake/StardewBake.dll'
            & $DotNet $runner $dll
            if ($LASTEXITCODE -ne 0) { throw 'SMAPI runtime checks failed.' }
            if ($PyTKLite) {
                & $DotNet $runner $dll $py
                if ($LASTEXITCODE -ne 0) { throw 'PyTK Lite runtime checks failed.' }
            }
        } finally {
            $env:TEMP, $env:TMP, $env:DOTNET_TieredCompilation = $oldTemp, $oldTmp, $oldTier
        }
    }
} finally {
    Pop-Location
}
