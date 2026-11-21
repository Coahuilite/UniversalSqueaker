param(
    [string]$ProjectRoot = (Split-Path -Parent $PSScriptRoot),
    [string]$FerriteLibArtifactPath,
    [string]$Configuration = 'Release',
    [switch]$RimWorld17,
    [switch]$BuildIdentity
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath($ProjectRoot)
if (-not $BuildIdentity -and [string]::IsNullOrWhiteSpace($FerriteLibArtifactPath)) {
    # NO default carrier, on purpose (maintainer ruling 2026-09-24: local testing uses Dev packages only).
    # The old default resolved the repository-root Release carrier - the WRONG artifact for a Dev rehearsal,
    # and one that ordinary FL builds no longer refresh - so a silent selection was worse than a refusal.
    $message = @'
No FerriteLib carrier selected. Pass -FerriteLibArtifactPath <path to FerriteLib.UiKit.dll>.
  There is deliberately no default: the old one resolved the repository-root Release carrier, which is the
  wrong artifact for a Dev rehearsal and is no longer refreshed by ordinary FL builds.
  Select the DLL from the fixed FL 0.9 net472 package delivered by the carrier owner:
      pwsh -NoProfile -File scripts/verify-local.ps1 -FerriteLibArtifactPath <carrier> -DevelopmentCarrier
      pwsh -NoProfile -File scripts/build-dev.ps1 -FerriteLibArtifactPath <carrier>
  Selecting a carrier is read-only: this repository never rebuilds the FerriteLib payload.
'@
    throw $message
}

# Query the same evaluated project used by the compiler. This does not restore or build it.
$projectFile = Join-Path $root 'Source/UniversalSqueaker/UniversalSqueaker.csproj'
$target = if ($RimWorld17) { 'RimWorld17' } else { '' }
$previousNoLogo = $env:DOTNET_NOLOGO
try {
    $env:DOTNET_NOLOGO = '1'
    $evaluated = @(& dotnet msbuild $projectFile -nologo -v:q "-p:Configuration=$Configuration" "-p:UsRimWorldTarget=$target" -getProperty:Version,VersionPrefix,UsCarrierApiMinimum,UsCarrierApiExclusiveMaximum)
    if ($LASTEXITCODE -ne 0) { throw "Cannot evaluate US build identity (MSBuild exit $LASTEXITCODE)." }
} finally { $env:DOTNET_NOLOGO = $previousNoLogo }
$properties = ($evaluated -join [Environment]::NewLine | ConvertFrom-Json).Properties
$minimum = [Version]::Parse($properties.UsCarrierApiMinimum)
$maximum = [Version]::Parse($properties.UsCarrierApiExclusiveMaximum)
if ($properties.Version -notmatch '^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$' -or
    $properties.Version -cne $properties.VersionPrefix -or $minimum -ge $maximum) {
    throw 'The evaluated US version must be numeric and equal to VersionPrefix, and its carrier range must be ordered.'
}
if ($BuildIdentity) {
    return [pscustomobject]@{ Version = $properties.Version; ApiMinimum = $minimum; ApiExclusiveMaximum = $maximum }
}
$selected = [IO.Path]::GetFullPath($FerriteLibArtifactPath, $root)
if (-not (Test-Path -LiteralPath $selected -PathType Leaf)) {
    throw "Selected FerriteLib artifact is missing: $selected. The FerriteLib payload is staged by its own owner (the carrier repository); select the DLL from the paired package or from an explicit FL build output."
}
$identity = [Diagnostics.FileVersionInfo]::GetVersionInfo($selected).ProductVersion
$version = $null
if (-not [Version]::TryParse(($identity -replace '[-+].*$', ''), [ref]$version) -or
    $version -lt $minimum -or $version -ge $maximum) {
    throw "Selected carrier '$identity' is outside US's [$minimum,$maximum) consumer range. Supply the fixed package for the selected target; no fallback is used."
}
return $selected
