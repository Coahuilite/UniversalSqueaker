param(
    [string]$ProjectRoot = (Split-Path -Parent $PSScriptRoot),
    [string]$FerriteLibArtifactPath,
    [string]$PayloadDllPath,
    [switch]$SkipVerify,
    [switch]$RequireReleaseMetadata,
    [switch]$RimWorld17
)

if ($PSVersionTable.PSVersion.Major -lt 7) { throw 'Use pwsh 7+.' }
Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$root = [System.IO.Path]::GetFullPath($ProjectRoot)
# Select an explicit carrier for the requested target; never infer a sibling package.
if ($RimWorld17 -and -not $SkipVerify) { throw 'The full verify-local entry is RW1.6 only. For an RW1.7 payload select -SkipVerify.' }
$identityReader = Join-Path $PSScriptRoot 'resolve-carrier.ps1'
$aboutFile = Join-Path $root 'About\About.xml'
$versionedDir = Join-Path $root '1.6'
$payloadDll = if ([string]::IsNullOrWhiteSpace($PayloadDllPath)) {
    if ($RimWorld17) { Join-Path $root 'dist/build/Release/RimWorld17/UniversalSqueaker.dll' }
    else { Join-Path $root 'dist/build/Release/UniversalSqueaker.dll' }
} elseif ([IO.Path]::IsPathRooted($PayloadDllPath)) { [IO.Path]::GetFullPath($PayloadDllPath) }
else { [IO.Path]::GetFullPath((Join-Path $root $PayloadDllPath)) }
$payloadExists = Test-Path -LiteralPath $payloadDll -PathType Leaf
$packageIdentity = if ($payloadExists) {
    & $identityReader -ProjectRoot $root -PackageIdentity -PayloadDllPath $payloadDll -FerriteLibArtifactPath $FerriteLibArtifactPath
}
$FerriteLibArtifactPath = if ($payloadExists) { $packageIdentity.CarrierPath }
    else { & $identityReader -ProjectRoot $root -FerriteLibArtifactPath $FerriteLibArtifactPath }
$buildIdentity = if (-not $SkipVerify) { & $identityReader -ProjectRoot $root -BuildIdentity }
    else { $packageIdentity }
$assembliesDir = Split-Path -Parent $payloadDll
$failures = @()

function Assert-Check {
    param([string]$Name, [bool]$Condition, [string]$Detail = '')
    if ($Condition) {
        Write-Host "[ok] $Name"
    } else {
        Write-Host "[FAIL] $Name $Detail"
        $script:failures += $Name
    }
}

# A. Version and identity
$version = if ($null -ne $buildIdentity) { $buildIdentity.Version } else { '' }
Assert-Check 'US Version present' (-not [string]::IsNullOrWhiteSpace($version))

$aboutXml = [xml](Get-Content -LiteralPath $aboutFile -Raw)
$modVersionNode = $aboutXml.SelectSingleNode('/ModMetaData/modVersion')
$modVersion = if ($null -ne $modVersionNode) { $modVersionNode.InnerText.Trim() } else { '' }
Assert-Check 'About.xml <modVersion> present' (-not [string]::IsNullOrWhiteSpace($modVersion))
Assert-Check 'About.xml <modVersion> matches US Version' ($version -eq $modVersion) "($modVersion vs $version)"

$packageIdNode = $aboutXml.SelectSingleNode('/ModMetaData/packageId')
$packageId = if ($null -ne $packageIdNode) { $packageIdNode.InnerText.Trim() } else { '' }
Assert-Check 'packageId is coahuilite.universalsqueaker' ($packageId -eq 'coahuilite.universalsqueaker') "($packageId)"

# The other half of the carrier boundary: US ships no FerriteLib payload, so it must name the carrier
# as a dependency or the mod fails to load with no explanation. RimWorld's modDependencies cannot
# carry a version (ModRequirement parses only packageId/alternativePackageIds/displayName), so the
# API-range assert is in code - GameBootstrap calls FerriteLibVersion.Require.
function Test-PackageIdList([string]$xpath) {
    $nodes = @($aboutXml.SelectNodes($xpath))
    foreach ($node in $nodes) {
        if ($node.InnerText.Trim() -eq 'coahuilite.ferritelib') { return $true }
    }
    return $false
}
Assert-Check 'About.xml declares coahuilite.ferritelib as a prerequisite' (Test-PackageIdList '/ModMetaData/modDependencies/li/packageId')
Assert-Check 'About.xml loads after coahuilite.ferritelib' (Test-PackageIdList '/ModMetaData/loadAfter/li')

Assert-Check 'LICENSE present at repo root and MPL-2.0' (
    (Test-Path -LiteralPath (Join-Path $root 'LICENSE') -PathType Leaf) -and
    ((Get-Content -LiteralPath (Join-Path $root 'LICENSE') -Raw) -match 'Mozilla Public License Version 2\.0'))
if ($RequireReleaseMetadata) {
    $descNode = $aboutXml.SelectSingleNode('/ModMetaData/description')
    $desc = if ($null -ne $descNode) { $descNode.InnerText.Trim() } else { '' }
    Assert-Check 'release description is not placeholder' ($desc -notmatch 'Placeholder|TODO') "($desc)"

    # Version-axis lock (the lib MEMORY 0.1.0/0.2.0 drift lesson; see MEMORY.md "First cloud
    # upload: durable decisions"). The US Version == About.xml <modVersion> agreement is
    # already asserted above (section A); here we
    # add two release-only facts: the version has no -dev suffix, and startup uses the range
    # embedded by this build. Staging separately checks the actual carrier's compiler receipt.
    Assert-Check 'release modVersion carries no -dev suffix' ($modVersion -notmatch '-dev') "($modVersion)"

    $bootstrap = Get-Content -LiteralPath (Join-Path $root 'Source\UniversalSqueaker\Game\GameBootstrap.cs') -Raw
    $startupUsesRange = if ($payloadExists -and $packageIdentity.RangeStamped) {
        $bootstrap -match 'FerriteLibVersion.Require\(UsBuildIdentity.CarrierApiMinimum, UsBuildIdentity.CarrierApiExclusiveMaximum,'
    } elseif ($payloadExists) {
        # The old payload format is valid with the original fixed-range startup contract.
        $bootstrap -match 'FerriteLibVersion.Require\(new Version\(0, 9, 0\), new Version\(0, 10, 0\)'
    } else { $false }
    Assert-Check 'GameBootstrap enforces the configured carrier API range' (
        $startupUsesRange -and $packageIdentity.ApiMinimum -eq $buildIdentity.ApiMinimum -and
        $packageIdentity.ApiExclusiveMaximum -eq $buildIdentity.ApiExclusiveMaximum)
}

# C. Assemblies
Assert-Check 'UniversalSqueaker.dll exists' $payloadExists
# Inverted since FerriteLib became its own prerequisite mod: coahuilite.ferritelib is the single
# carrier, and a second copy would bind by load order through RimWorld's global AssemblyResolve with
# no other detector for whichever copy lost.
Assert-Check 'no FerriteLib.UiKit.dll in the US package (single carrier)' (-not (Test-Path -LiteralPath (Join-Path $assembliesDir 'FerriteLib.UiKit.dll') -PathType Leaf))

# Build debris does not enter a package by construction any more (stage-package excludes *.pdb and
# *.gitkeep on the copy and then asserts the closed set), so a pdb at the payload path is not a pre-pack
# blocker. What this script still checks is the repo, which no longer has a strip step to hide behind.

# D. Content red lines
Assert-Check 'no Extras directory' (-not (Test-Path -LiteralPath (Join-Path $root 'Extras') -PathType Container))
Assert-Check 'no 1.6/Sounds directory' (-not (Test-Path -LiteralPath (Join-Path $versionedDir 'Sounds') -PathType Container))
Assert-Check 'no PublishedFileId.txt' (-not (Test-Path -LiteralPath (Join-Path $root 'About\PublishedFileId.txt') -PathType Leaf))

# E. Privacy / neutrality quick scans (text files only; binary DLLs are not scanned)
$privacyPattern = '([A-Za-z]:\\)|(\\\\)|(api[_-]?key)|(secret)|(password)|(PublishedFileId)|((^|[^A-Za-z])token([^A-Za-z]|$))'
$privacyHits = Get-ChildItem -LiteralPath (Join-Path $root 'About'), (Join-Path $root '1.6') -Recurse -File -ErrorAction SilentlyContinue |
    Where-Object { $_.Name -match '\.(xml|txt|json|yml|yaml)$' } |
    Select-String -Pattern $privacyPattern -CaseSensitive:$false
Assert-Check 'no obvious privacy/credential strings in staged roots' (@($privacyHits).Count -eq 0)

$squeakyHits = Get-ChildItem -LiteralPath (Join-Path $root 'Source') -Recurse -File -Filter *.cs -ErrorAction SilentlyContinue |
    Select-String -Pattern 'SqueakyRatkin' -CaseSensitive
Assert-Check 'no SqueakyRatkin type references in Source' (@($squeakyHits).Count -eq 0)

# F. Optional full verify
if (-not $SkipVerify) {
    Write-Host '[run] verify-local.ps1 ...'
    & (Join-Path $PSScriptRoot 'verify-local.ps1') -ProjectRoot $root -FerriteLibArtifactPath $FerriteLibArtifactPath
    if ($LASTEXITCODE -ne 0) { $failures += 'verify-local.ps1' }
}

if ($failures.Count -gt 0) {
    Write-Host ''
    Write-Host "[pack-readiness] FAIL: $($failures.Count) check(s) failed:"
    $failures | ForEach-Object { Write-Host "  - $_" }
    exit 1
}

Write-Host ''
Write-Host '[pack-readiness] all checks passed.'
