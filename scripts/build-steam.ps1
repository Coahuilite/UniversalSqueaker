# Build the unified Release Mod directory and matching ZIPs in one pass.
[CmdletBinding(PositionalBinding = $false)]
param(
    [Parameter(Mandatory)][string]$RimWorld17Dir,
    [string]$OutputRoot = 'dist/delivery',
    [string]$Harmony17ArtifactPath,
    [string]$ProjectRoot = (Split-Path -Parent $PSScriptRoot)
)
$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'pack-dev.ps1') @PSBoundParameters -Release -Zip
exit $LASTEXITCODE
