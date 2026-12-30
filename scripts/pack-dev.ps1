# PowerShell 7 entry point for the native Mod and embeddable framework.
# Omit -IcesparRoot for the native window. Passing it opts into the development sidebar.
[CmdletBinding(PositionalBinding = $false)]
param(
    [string]$ProjectRoot = (Split-Path -Parent $PSScriptRoot),
    [switch]$Zip,
    [switch]$Release,
    [switch]$Steam,
    [string]$OutputRoot,
    [string]$FrameworkVersion,
    [string]$RimWorld17Dir,
    [string]$Harmony17ArtifactPath,
    [string]$IcesparRoot
)

if ($PSVersionTable.PSVersion.Major -lt 7) { throw 'Use pwsh 7+.' }
$ErrorActionPreference = 'Stop'
$node = Get-Command node -CommandType Application -TotalCount 1 -ErrorAction SilentlyContinue
if (!$node) {
    [Console]::Error.WriteLine('pack-dev: Node.js 20+ is required; node was not found on PATH.')
    exit 1
}

$nodeArgs = @((Join-Path $PSScriptRoot 'pack-dev.mjs'), ('--project-root=' + [IO.Path]::GetFullPath($ProjectRoot)))
if ($OutputRoot) { $nodeArgs += '--output-root=' + $OutputRoot }
if ($FrameworkVersion) { $nodeArgs += '--framework-version=' + $FrameworkVersion }
if ($RimWorld17Dir) { $nodeArgs += '--rimworld17-dir=' + $RimWorld17Dir }
if ($Harmony17ArtifactPath) { $nodeArgs += '--harmony17-artifact-path=' + $Harmony17ArtifactPath }
if ($IcesparRoot) { $nodeArgs += '--icespar-root=' + $IcesparRoot }
if ($Zip) { $nodeArgs += '--zip' }
if ($Release -or $Steam) { $nodeArgs += '--release' }
$PSNativeCommandUseErrorActionPreference = $false
& $node.Source @nodeArgs
exit $LASTEXITCODE
