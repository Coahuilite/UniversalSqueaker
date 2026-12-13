# Compatibility entry point. Node owns package selection, build, preflight and staging.
param(
    [string]$ProjectRoot = (Split-Path -Parent $PSScriptRoot),
    [string]$FerriteLibArtifactPath,
    [switch]$Zip,
    [string]$OutputRoot,
    [string]$FerriteLib17ArtifactPath,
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
if ($FerriteLibArtifactPath) { $nodeArgs += '--ferritelib-artifact-path=' + $FerriteLibArtifactPath }
if ($FerriteLib17ArtifactPath) { $nodeArgs += '--ferritelib17-artifact-path=' + $FerriteLib17ArtifactPath }
if ($OutputRoot) { $nodeArgs += '--output-root=' + $OutputRoot }
if ($RimWorld17Dir) { $nodeArgs += '--rimworld17-dir=' + $RimWorld17Dir }
if ($Harmony17ArtifactPath) { $nodeArgs += '--harmony17-artifact-path=' + $Harmony17ArtifactPath }
if ($IcesparRoot) { $nodeArgs += '--icespar-root=' + $IcesparRoot }
if ($Zip) { $nodeArgs += '--zip' }
$PSNativeCommandUseErrorActionPreference = $false
& $node.Source @nodeArgs
exit $LASTEXITCODE
