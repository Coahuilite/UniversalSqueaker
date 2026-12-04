param(
    [string]$ProjectRoot = (Split-Path -Parent $PSScriptRoot),
    # A dev rehearsal is a folder you drop into Mods/, not an archive. FL→US round 2 S2: the one zip this
    # script used to produce was also the one a human was told to handle, and it was built from the
    # CONTENTS of the stage dir, so unzipping into Mods/ scattered a loose LoadFolders.xml. The engine can
    # still write a correctly shaped archive when someone asks for one; nothing on this path asks.
    [string]$FerriteLibArtifactPath,
    [switch]$Zip,
    # Optional fixed delivery; omitted preserves the existing dist/dev and build slots.
    [string]$OutputRoot,
    [string]$FerriteLib17ArtifactPath,
    [string]$RimWorld17Dir,
    [string]$Harmony17ArtifactPath
)

if ($PSVersionTable.PSVersion.Major -lt 7) { throw 'Use pwsh 7+.' }
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Resolve-NormalizedPath {
    param([Parameter(Mandatory = $true)][string]$Path)

    return [System.IO.Path]::GetFullPath($Path)
}

$root = Resolve-NormalizedPath -Path $ProjectRoot
if (!$FerriteLibArtifactPath) {
    if ($FerriteLib17ArtifactPath) { throw 'The legacy dual carrier route requires its explicit RW1.6 carrier.' }
    $degraded = @{ ProjectRoot = $root; RimWorld17Dir = $RimWorld17Dir; Harmony17ArtifactPath = $Harmony17ArtifactPath; Zip = $Zip }
    if ($OutputRoot) { $degraded.OutputRoot = $OutputRoot }
    & (Join-Path $PSScriptRoot 'pack-degraded.ps1') @degraded
    return
}
$carrierDll = & (Join-Path $PSScriptRoot 'resolve-carrier.ps1') -ProjectRoot $root -Configuration Dev -FerriteLibArtifactPath $FerriteLibArtifactPath
$carrier17 = if ($FerriteLib17ArtifactPath) {
    & (Join-Path $PSScriptRoot 'resolve-carrier.ps1') -ProjectRoot $root -Configuration Dev -RimWorld17 -FerriteLibArtifactPath $FerriteLib17ArtifactPath
} else { $null }
if ($carrier17 -and $Harmony17ArtifactPath -and -not (Test-Path -LiteralPath $Harmony17ArtifactPath -PathType Leaf)) {
    throw 'The explicitly selected Harmony17ArtifactPath is not a file.'
}
$projectFile = Join-Path $root 'Source\UniversalSqueaker\UniversalSqueaker.csproj'
$devDir = if ($OutputRoot) { [IO.Path]::GetFullPath($OutputRoot, $root) } else { Join-Path $root 'dist/dev' }
$stageDir = Join-Path $devDir 'UniversalSqueaker'
Import-Module (Join-Path $PSScriptRoot 'UsRetirement.psm1')
Assert-UsPlainPath $devDir
$versionLabel = (& (Join-Path $PSScriptRoot 'resolve-carrier.ps1') -ProjectRoot $root -Configuration Dev -BuildIdentity).Version
$shortCommit = ((& git -C $root rev-parse --short HEAD) -join '').Trim()
if ($LASTEXITCODE -ne 0 -or $shortCommit -notmatch '^[0-9a-f]+$') { throw 'Cannot read the dev package commit.' }
$statusOutput = @(& git -C $root status --porcelain --untracked-files=normal)
if ($LASTEXITCODE -ne 0) { throw 'Cannot read Git working tree status.' }
$dirtySuffix = if ($statusOutput.Count -gt 0) { '-dirty' } else { '' }
$archiveName = "UniversalSqueaker-dev-v$versionLabel-$shortCommit$dirtySuffix"
$buildArguments = @()
if ($OutputRoot) {
    $distPrefix = [IO.Path]::GetFullPath((Join-Path $root 'dist')) + [IO.Path]::DirectorySeparatorChar
    if (-not $devDir.StartsWith($distPrefix, [StringComparison]::OrdinalIgnoreCase)) { throw 'OutputRoot must be under this repository dist.' }
    $outputs = @($stageDir, (Join-Path $devDir 'build'), (Join-Path $devDir 'obj'), (Join-Path $devDir '.staging-UniversalSqueaker'))
    if ($carrier17) { $outputs += Join-Path $devDir 'obj17' }
    if ($Zip) { $outputs += Join-Path $devDir "$archiveName.zip" }
    foreach ($output in $outputs) {
        Assert-UsPlainPath $output
        if (Test-Path -LiteralPath $output) { throw "Choose a fresh OutputRoot; output already exists: $output" }
    }
    $buildArguments = @("-p:BaseIntermediateOutputPath=$devDir/obj/", "-p:OutputPath=$devDir/build/")
}

# Build Dev into its own directory, against precisely the selected read-only carrier.
& dotnet build $projectFile -c Dev --no-incremental "-p:FerriteLibArtifactPath=$carrierDll" @buildArguments --nologo -v minimal
if ($LASTEXITCODE -ne 0) { throw 'Dev build failed.' }
$payload17 = $null
if ($carrier17) {
    $arguments17 = @()
    if ($OutputRoot) { $arguments17 = @("-p:BaseIntermediateOutputPath=$devDir/obj17/", "-p:OutputPath=$devDir/build/RimWorld17/") }
    & dotnet build $projectFile -c Dev --no-incremental "-p:FerriteLibArtifactPath=$carrier17" -p:UsRimWorldTarget=RimWorld17 "-p:RimWorld17Dir=$RimWorld17Dir" "-p:Harmony17ArtifactPath=$Harmony17ArtifactPath" @arguments17 --nologo -v minimal
    if ($LASTEXITCODE -ne 0) { throw 'Native1.7 Dev build failed.' }
    $payload17 = if ($OutputRoot) { Join-Path $devDir 'build/RimWorld17/UniversalSqueaker.dll' }
        else { Join-Path $root 'dist/build/Dev/RimWorld17/UniversalSqueaker.dll' }
}

# Named splatting, never positional: with @array the first element binds as the first PARAMETER, which is
# how a stage directory once ended up inside -BuildFlavor and ValidateSet did the shouting.
$stageArgs = @{
    ProjectRoot  = $root
    StageDir     = $stageDir
    VersionLabel = $versionLabel
    BuildFlavor  = 'dev'
    FerriteLibArtifactPath = $carrierDll
    CommitLabel  = "$shortCommit$dirtySuffix"
}
if ($carrier17) { $stageArgs.FerriteLib17ArtifactPath = $carrier17; $stageArgs.RimWorld17PayloadDllPath = $payload17 }
if ($Zip) { $stageArgs['CreateZip'] = $true; $stageArgs['ArchiveName'] = $archiveName }
if ($OutputRoot) { $stageArgs.PayloadDllPath = Join-Path $devDir 'build/UniversalSqueaker.dll' }

& (Join-Path $PSScriptRoot 'stage-package.ps1') @stageArgs

# Explicit output roots leave unrelated files alone. Preserve old default-slot markers.
if (-not $OutputRoot) {
    foreach ($marker in Get-ChildItem -LiteralPath $devDir -File -Filter 'UniversalSqueaker-dev-v*.txt') {
        Move-UsRetiredItem $root $marker.FullName 'Retain superseded dev identity marker'
    }
}
$fileCount = (Get-ChildItem -LiteralPath $stageDir -Recurse -File | Measure-Object).Count
Write-Host "[pack-dev] dev rehearsal -> $stageDir ($fileCount files)"
