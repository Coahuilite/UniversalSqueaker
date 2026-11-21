param(
    [string]$ProjectRoot = (Split-Path -Parent $PSScriptRoot),
    [string]$FerriteLibArtifactPath,
    [string]$Configuration = 'Release',
    [switch]$RimWorld17,
    [switch]$BuildIdentity,
    [switch]$PackageIdentity,
    [string]$PayloadDllPath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath($ProjectRoot)
if ($BuildIdentity -and $PackageIdentity) {
    throw 'Choose either -BuildIdentity or -PackageIdentity.'
}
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

function New-Identity([string]$Version, [string]$VersionPrefix, [string]$ApiMinimum, [string]$ApiExclusiveMaximum) {
    $minimum = [Version]::Parse($ApiMinimum)
    $maximum = [Version]::Parse($ApiExclusiveMaximum)
    if ($Version -notmatch '^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$' -or
        $Version -cne $VersionPrefix -or $minimum -ge $maximum) {
        throw 'The US version must be numeric and equal to VersionPrefix, and its carrier range must be ordered.'
    }
    [pscustomobject]@{ Version = $Version; ApiMinimum = $minimum; ApiExclusiveMaximum = $maximum }
}

if ($BuildIdentity) {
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
    return (New-Identity $properties.Version $properties.VersionPrefix $properties.UsCarrierApiMinimum $properties.UsCarrierApiExclusiveMaximum)
}
$selected = [IO.Path]::GetFullPath($FerriteLibArtifactPath, $root)
if (-not (Test-Path -LiteralPath $selected -PathType Leaf)) {
    throw "Selected FerriteLib artifact is missing: $selected. The FerriteLib payload is staged by its own owner (the carrier repository); select the DLL from the paired package or from an explicit FL build output."
}

# The file-only selector predates US build identity; ProjectRoot is just the path base.
# Pre-stamp payloads had this same fixed runtime range.
$minimum = [Version]'0.9.0'
$maximum = [Version]'0.10.0'
if ($PackageIdentity) {
    if ([string]::IsNullOrWhiteSpace($PayloadDllPath)) { throw '-PackageIdentity requires a prebuilt -PayloadDllPath.' }
    $payload = [IO.Path]::GetFullPath($PayloadDllPath, $root)
    if (-not (Test-Path -LiteralPath $payload -PathType Leaf)) { throw "Missing packaging input: $payload" }
    # The product emits AssemblyVersion as the evaluated VersionPrefix plus a revision of zero.
    $payloadVersion = [Reflection.AssemblyName]::GetAssemblyName($payload).Version.ToString(3)
    $stamp = Join-Path $PSScriptRoot 'read-assembly-stamp.ps1'
    $lower = & $stamp -Path $payload -MetadataKey 'UniversalSqueaker.CarrierApiMinimum'
    $upper = & $stamp -Path $payload -MetadataKey 'UniversalSqueaker.CarrierApiExclusiveMaximum'
    $stamped = -not ([string]::IsNullOrEmpty($lower) -and [string]::IsNullOrEmpty($upper))
    # Use the build's evaluated values, not its property syntax. A partial/malformed stamp is an error.
    if ($stamped) {
        $package = New-Identity $payloadVersion $payloadVersion $lower $upper
        $minimum = $package.ApiMinimum
        $maximum = $package.ApiExclusiveMaximum
    } else {
        $package = New-Identity $payloadVersion $payloadVersion $minimum.ToString() $maximum.ToString()
    }
}

$identity = [Diagnostics.FileVersionInfo]::GetVersionInfo($selected).ProductVersion
$version = $null
if (-not [Version]::TryParse(($identity -replace '[-+].*$', ''), [ref]$version) -or
    $version -lt $minimum -or $version -ge $maximum) {
    throw "Selected carrier '$identity' is outside US's [$minimum,$maximum) consumer range. Supply the fixed package for the selected target; no fallback is used."
}
if ($PackageIdentity) {
    $package | Add-Member NoteProperty CarrierPath $selected
    $package | Add-Member NoteProperty RangeStamped $stamped
    return $package
}
return $selected
