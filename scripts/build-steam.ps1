# Build both ZIPs and the standalone Steam upload source in one Release pass.
[CmdletBinding(PositionalBinding = $false)]
param(
    [Parameter(Mandatory)][string]$RimWorld17Dir,
    [string]$OutputRoot = 'dist/delivery',
    [string]$Harmony17ArtifactPath,
    [string]$ProjectRoot = (Split-Path -Parent $PSScriptRoot)
)
$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'pack-dev.ps1') @PSBoundParameters -Steam -Zip
exit $LASTEXITCODE
