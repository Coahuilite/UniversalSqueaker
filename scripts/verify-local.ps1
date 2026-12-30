# Keep this root marker for source-based checks. Node owns the gate list and receipts.
[CmdletBinding(PositionalBinding = $false)]
param(
    [string]$ProjectRoot = (Split-Path -Parent $PSScriptRoot),
    [switch]$PackDev,
    [switch]$Zip,
    [switch]$Release,
    [switch]$Steam,
    [switch]$NoRestore,
    [string]$LogDirectory,
    [string]$TaskTempDir,
    [string]$OutputRoot,
    [string]$FrameworkVersion,
    [string]$RimWorld17Dir,
    [string]$Harmony17ArtifactPath,
    [string]$IcesparRoot,
    [string]$Domain,
    [int]$Concurrency = 0,
    [switch]$ListDomains
)

if ($PSVersionTable.PSVersion.Major -lt 7) { throw 'Use pwsh 7+.' }
$ErrorActionPreference = 'Stop'
$node = Get-Command node -CommandType Application -TotalCount 1
$nodeArgs = @((Join-Path $PSScriptRoot 'verify-local.mjs'), ('--project-root=' + [IO.Path]::GetFullPath($ProjectRoot)))
if ($PackDev) { $nodeArgs += '--pack-dev' }
if ($Zip) { $nodeArgs += '--zip' }
if ($Release -or $Steam) { $nodeArgs += '--release' }
if ($NoRestore) { $nodeArgs += '--no-restore' }
if ($LogDirectory) { $nodeArgs += '--log-directory=' + $LogDirectory }
if ($TaskTempDir) { $nodeArgs += '--task-temp-dir=' + $TaskTempDir }
if ($OutputRoot) { $nodeArgs += '--output-root=' + $OutputRoot }
if ($FrameworkVersion) { $nodeArgs += '--framework-version=' + $FrameworkVersion }
if ($RimWorld17Dir) { $nodeArgs += '--rimworld17-dir=' + $RimWorld17Dir }
if ($Harmony17ArtifactPath) { $nodeArgs += '--harmony17-artifact-path=' + $Harmony17ArtifactPath }
if ($IcesparRoot) { $nodeArgs += '--icespar-root=' + $IcesparRoot }
if ($Domain) { $nodeArgs += '--domain=' + $Domain }
if ($Concurrency -gt 0) { $nodeArgs += '--concurrency=' + $Concurrency }
if ($ListDomains) { $nodeArgs += '--list-domains' }
$PSNativeCommandUseErrorActionPreference = $false
& $node.Source @nodeArgs
exit $LASTEXITCODE
