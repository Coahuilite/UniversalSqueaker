# The one staging engine behind every US channel (dev rehearsal, GitHub release asset). Thin packers
# own flavor identity; everything that decides what a package IS lives here.
#
# Order is load-bearing: prove the inputs before retiring anything, prove the result after the last write.
# An assertion that runs against a tree that is still about to be rewritten proves nothing about what
# ships.
#
# Measure configuration and compiler-reference identity even though build directories are isolated.
param(
    [string]$ProjectRoot = (Split-Path -Parent $PSScriptRoot),
    [Parameter(Mandatory = $true)][string]$StageDir,
    [Parameter(Mandatory = $true)][string]$VersionLabel,
    [ValidateSet('dev', 'release')][string]$BuildFlavor = 'dev',
    [string]$CommitLabel = 'unknown',
    [string]$FerriteLibArtifactPath,
    # Optional isolated build input. Existing channel callers retain their original default.
    [string]$PayloadDllPath,
    # The release channel publishes to strangers: its payload must not carry a dev suffix, its base
    # version must equal the label on the box, and it must have linked a Release carrier. The dev
    # rehearsal skips this - by definition it is an unnamed build.
    [switch]$RequireReleaseIdentity,
    # Only the release channel archives. A dev rehearsal is a folder, and FL→US round 2 S2 measured that
    # the dev archive was also shaped wrong; the shape is the engine's problem now (see the writer), so
    # the switch exists but no dev path asks for it.
    [switch]$CreateZip,
    # Archive file name without extension. The release asset name is a reconciliation target (exactly
    # `UniversalSqueaker-<tag>.zip`), so the caller that knows the tag says the name. The default keeps
    # the historical label form.
    [string]$ArchiveName,
    # Opt into the complete dual-target package. Omission keeps the original1.6-only caller.
    [string]$FerriteLib17ArtifactPath,
    [string]$RimWorld17PayloadDllPath,
    # Explicit single-target delivery; existing one-carrier and dual callers are unchanged.
    [switch]$RimWorld17Only
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Resolve-NormalizedPath([string]$Path) { [System.IO.Path]::GetFullPath($Path) }

$root = Resolve-NormalizedPath $ProjectRoot
$projectFile = Join-Path $root 'Source\UniversalSqueaker\UniversalSqueaker.csproj'
$configuration = if ($BuildFlavor -eq 'dev') { 'Dev' } else { 'Release' }
$payloadDll = if ([string]::IsNullOrWhiteSpace($PayloadDllPath)) {
    Join-Path $root "dist\build\$configuration\UniversalSqueaker.dll"
} elseif ([IO.Path]::IsPathRooted($PayloadDllPath)) {
    Resolve-NormalizedPath $PayloadDllPath
} else { Resolve-NormalizedPath (Join-Path $root $PayloadDllPath) }

$pairs = @()
$identityReader = Join-Path $PSScriptRoot 'resolve-carrier.ps1'
if (-not $RimWorld17Only) {
    $pairIdentity = & $identityReader -ProjectRoot $root -PackageIdentity -PayloadDllPath $payloadDll -FerriteLibArtifactPath $FerriteLibArtifactPath
    $pairs += [pscustomobject]@{ Version='1.6'; Framework='.NETFramework,Version=v4.7.2'; Payload=$payloadDll; Carrier=$pairIdentity.CarrierPath; ProductVersion=$pairIdentity.Version }
}
if ($FerriteLib17ArtifactPath) {
    $payload17 = if ($RimWorld17PayloadDllPath) { [IO.Path]::GetFullPath($RimWorld17PayloadDllPath, $root) }
        else { Join-Path $root "dist/build/$configuration/RimWorld17/UniversalSqueaker.dll" }
    $pairIdentity = & $identityReader -ProjectRoot $root -PackageIdentity -PayloadDllPath $payload17 -FerriteLibArtifactPath $FerriteLib17ArtifactPath
    $pairs += [pscustomobject]@{ Version='1.7'; Framework='.NETCoreApp,Version=v10.0'; Payload=$payload17; Carrier=$pairIdentity.CarrierPath; ProductVersion=$pairIdentity.Version }
} elseif ($RimWorld17Only -or $RimWorld17PayloadDllPath) { throw 'RimWorld17Only and RimWorld17PayloadDllPath require the matching FerriteLib17ArtifactPath.' }
$aboutXml = Join-Path $root 'About\About.xml'
$loadFolders = Join-Path $root 'LoadFolders.xml'
$license = Join-Path $root 'LICENSE'
$contentRoot = Join-Path $root '1.6'
# -StageDir is a repository-relative path by contract: the packers (dev and release) pass
# 'dist/<channel>/UniversalSqueaker'. Resolve it against $root, never against the process's
# current directory - [IO.Path]::GetFullPath follows the .NET cwd, which PowerShell's location
# (Push-Location/Set-Location) does not update, so a relative path used to land the staged
# folder AND the archive outside the repository whenever the caller's cwd was not the root.
# Measured 2026-09-15: invoking the release sequence from a clone wrote dist/ into the
# session root instead of the clone. An absolute path is still honoured as given.
$deliveryDir = if ([System.IO.Path]::IsPathRooted($StageDir)) { Resolve-NormalizedPath $StageDir } else { Resolve-NormalizedPath (Join-Path $root $StageDir) }
# Candidate-then-commit (2026-09-22, adopted from the demo's packer, which has always worked this way):
# every copy and every assertion below runs against a SCRATCH tree, and the delivered folder is replaced
# only once they have all passed. A refused pack therefore leaves the previous package byte-identical
# instead of a half-written one - the folder a player reads is always a validated package.
$stageDir = Join-Path (Split-Path -Parent $deliveryDir) ('.staging-' + (Split-Path -Leaf $deliveryDir))

# What a staged US package always contains, and what it must never contain anywhere. Named rather than
# filtered: an empty filtered enumeration lets a check pass vacuously, which is the bug class both
# repositories have been burned by.
$stableFiles = @(
    'About/About.xml',
    'LoadFolders.xml',
    'LICENSE',
    'version.txt'
) + @($pairs | ForEach-Object { "$($_.Version)/Assemblies/UniversalSqueaker.dll" })
$forbiddenNames = @('*.pdb', '*.gitkeep', 'codemap.md', 'PublishedFileId.txt')
$forbiddenDirs = @('Extras') + @($pairs | ForEach-Object { "$($_.Version)/Sounds" })
# Build debris that is legitimately in the repo and illegitimately in a package: excluded on the way in,
# asserted absent on the way out.
$copyExclude = @('*.pdb', '*.gitkeep')

# --- inputs, before anything is retired -----------------------------------------------------------
foreach ($required in (@($projectFile, $aboutXml, $loadFolders, $license) + @($pairs | ForEach-Object { $_.Payload; $_.Carrier }))) {
    if (-not (Test-Path -LiteralPath $required -PathType Leaf)) {
        throw "Missing packaging input: $required"
    }
}
# US red lines, checked where they can still be fixed. Extras and audio are content red lines; the
# carrier copy is an identity red line - coahuilite.ferritelib is the single carrier, and a second copy
# binds by load order through RimWorld's global AssemblyResolve with no detector for the loser.
if (Test-Path -LiteralPath (Join-Path $root 'Extras') -PathType Container) { throw "US must not ship Extras content packs: $root\Extras" }
if (Test-Path -LiteralPath (Join-Path $contentRoot 'Sounds') -PathType Container) { throw "US must not ship built-in audio: $contentRoot\Sounds" }
if (Test-Path -LiteralPath (Join-Path $root '1.6\Assemblies\FerriteLib.UiKit.dll') -PathType Leaf) {
    throw "US must not ship the FerriteLib payload; coahuilite.ferritelib is the single carrier: $root\1.6\Assemblies\FerriteLib.UiKit.dll"
}

# Version discipline: the staged About.xml must carry exactly the label on the box. US records the full
# release-axis label in About (the rc suffix lives in the tag and the artifact name only, never in
# About - same discipline as the carrier).
[xml]$aboutXmlDoc = Get-Content -LiteralPath $aboutXml -Raw
foreach ($pair in $pairs) {
    if ($VersionLabel.Trim() -cne $pair.ProductVersion) {
        throw "Package label ($VersionLabel) must match the RW$($pair.Version) payload version ($($pair.ProductVersion))."
    }
}
$modVersionNode = $aboutXmlDoc.SelectSingleNode('/ModMetaData/modVersion')
if ($null -eq $modVersionNode -or [string]::IsNullOrWhiteSpace($modVersionNode.InnerText)) {
    throw 'About.xml is missing <modVersion>; the product version source must stay in sync.'
}
if ($modVersionNode.InnerText.Trim() -ne $VersionLabel.Trim()) {
    throw "About.xml <modVersion> ($($modVersionNode.InnerText.Trim())) does not match package label ($VersionLabel). Synchronize About.xml with Directory.Build.props."
}

# --- measure, do not trust the caller's word ------------------------------------------------------
# MSBuild stamps AssemblyConfigurationAttribute from $(Configuration), so the assembly itself records
# which channel produced it. The reader is shared with the carrier gate (see
# scripts/read-assembly-stamp.ps1 for the child-process and MetadataReader reasoning).
function Get-AssemblyConfiguration {
    param([Parameter(Mandatory = $true)][string]$Path)
    return (@(& (Join-Path $PSScriptRoot 'read-assembly-stamp.ps1') -Path $Path) -join '')
}

function Get-AssemblyInformationalVersion([string]$Path) {
    return [System.Diagnostics.FileVersionInfo]::GetVersionInfo($Path).ProductVersion
}

function Measure-Pair($Pair) {
    $payloadDll = $Pair.Payload
    $carrierDll = $Pair.Carrier
    $stamp = Get-AssemblyConfiguration -Path $payloadDll
    $expectedStamp = if ($BuildFlavor -eq 'dev') { 'Dev' } else { 'Release' }
    if ($stamp -ne $expectedStamp) {
        throw "Channel '$BuildFlavor' requires a $expectedStamp-configured payload, but $payloadDll reports '$stamp'."
    }
    foreach ($assembly in @($payloadDll, $carrierDll)) {
        $framework = & (Join-Path $PSScriptRoot 'read-assembly-stamp.ps1') -Path $assembly -AttributeName 'TargetFrameworkAttribute'
        if ($framework -ne $Pair.Framework) { throw "RW$($Pair.Version) requires $($Pair.Framework), not '$framework': $assembly" }
    }
    $carrierHash = (Get-FileHash -LiteralPath $carrierDll -Algorithm SHA256).Hash
    $compiledHash = & (Join-Path $PSScriptRoot 'read-assembly-stamp.ps1') -Path $payloadDll -MetadataKey 'FerriteLib.SHA256'
    if ($compiledHash -ne $carrierHash) {
        throw "Selected carrier does not match the compiler reference: compiled=$compiledHash selected=$carrierHash. Rebuild against the selected artifact."
    }
    $carrierStamp = Get-AssemblyConfiguration -Path $carrierDll
    $carrierInfo = Get-AssemblyInformationalVersion -Path $carrierDll
    if ($RequireReleaseIdentity) {
        if ($carrierStamp -ne 'Release') { throw "The release channel requires a Release FerriteLib carrier, not '$carrierStamp'." }
        $informational = Get-AssemblyInformationalVersion -Path $payloadDll
        if ([string]::IsNullOrWhiteSpace($informational)) { throw 'The payload carries no ProductVersion; it cannot be attributed to a source commit.' }
        if ($informational -match '-dev') { throw "Payload identity is '$informational'; a published asset must not carry the dev suffix." }
        $infoBase = $informational -replace '[-+].*$', ''
        $releaseBase = ($VersionLabel -replace '^v', '') -replace '[-+].*$', ''
        if ($infoBase -ne $releaseBase) { throw "Payload identity '$informational' does not match package label '$VersionLabel'." }
    }
    $Pair | Add-Member NoteProperty PayloadHash (Get-FileHash -LiteralPath $payloadDll).Hash
    $Pair | Add-Member NoteProperty CarrierHash $carrierHash
    $Pair | Add-Member NoteProperty CarrierStamp $carrierStamp
    $Pair | Add-Member NoteProperty CarrierInfo $carrierInfo
}
foreach ($pair in $pairs) { Measure-Pair $pair }
# Keep the original version.txt identity fields for existing one-target consumers.
$stamp = Get-AssemblyConfiguration -Path $pairs[0].Payload
$carrierStamp = $pairs[0].CarrierStamp
$carrierInfo = $pairs[0].CarrierInfo
$carrierHash = $pairs[0].CarrierHash
$distPrefix = [IO.Path]::GetFullPath((Join-Path $root 'dist')) + [IO.Path]::DirectorySeparatorChar
if (-not $deliveryDir.StartsWith($distPrefix, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'StageDir must be a child of this repository''s dist directory.'
}

function Move-RetiredPackageItem([string]$Path, [string]$Reason) {
    if (-not (Test-Path -LiteralPath $Path)) { return }
    $source = [IO.Path]::GetFullPath($Path)
    if (-not $source.StartsWith($distPrefix, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Package retirement escaped dist: $source"
    }
    $retireRoot = if ($env:US_RETIRE_ROOT) { [IO.Path]::GetFullPath($env:US_RETIRE_ROOT, $root) }
        else { Join-Path $root 'dist/.retired-packages' }
    if ([IO.Path]::GetPathRoot($retireRoot) -ine [IO.Path]::GetPathRoot($source)) {
        throw "Package retirement must stay on the source volume: $source -> $retireRoot"
    }
    $slot = Join-Path $retireRoot ([guid]::NewGuid().ToString('N'))
    $destination = Join-Path $slot 'payload'
    $null = New-Item -ItemType Directory -Path $slot
    $manifest = Join-Path $slot 'RESTORE-MANIFEST.json'
    [ordered]@{ originalPath=$source; retiredPath=$destination; reason=$Reason; recordedAt=[DateTimeOffset]::UtcNow.ToString('o') } |
        ConvertTo-Json | Set-Content -LiteralPath $manifest -Encoding utf8
    Move-Item -LiteralPath $source -Destination $destination
    Write-Host "[stage-package] retained $source -> $destination ($manifest)"
}

# --- stage from scratch ---------------------------------------------------------------------------
Move-RetiredPackageItem $stageDir 'Replace an earlier staging candidate'
foreach ($pair in $pairs) { $null = New-Item -ItemType Directory -Path (Join-Path $stageDir "$($pair.Version)/Assemblies") -Force }
$null = New-Item -ItemType Directory -Path (Join-Path $stageDir 'About') -Force

# About.xml is copied as ONE file, never as the About directory (S3). A locally generated
# About/PublishedFileId.txt is Workshop identity; copying the directory let it ride into any package
# from any channel and a strip step cleaned up afterwards. Construction beats cleanup: there is now no
# path by which it can enter.
Copy-Item -LiteralPath $aboutXml -Destination (Join-Path $stageDir 'About\About.xml') -Force
# A legacy1.6 caller keeps its original honest single-target metadata, not an empty1.7 promise.
[xml]$loadDoc = Get-Content -LiteralPath $loadFolders -Raw
$versions = @($pairs.Version)
foreach ($node in @($aboutXmlDoc.SelectNodes('/ModMetaData/supportedVersions/li'))) {
    if ($node.InnerText -notin $versions) { $null = $node.ParentNode.RemoveChild($node) }
}
foreach ($node in @($loadDoc.loadFolders.ChildNodes)) {
    if ($node.Name -notin @($versions | ForEach-Object { 'v' + $_ })) { $null = $node.ParentNode.RemoveChild($node) }
}
foreach ($version in $versions) {
    if ($null -eq $aboutXmlDoc.SelectSingleNode("/ModMetaData/supportedVersions/li[text()='$version']")) { throw "About.xml does not support selected RW$version." }
    $folders = @($loadDoc.SelectNodes("/loadFolders/v$version/li") | ForEach-Object InnerText)
    if (($folders -join ',') -ne "/,$version") { throw "LoadFolders must select only root and real$version payload." }
}
$aboutXmlDoc.Save((Join-Path $stageDir 'About/About.xml'))
$loadDoc.Save((Join-Path $stageDir 'LoadFolders.xml'))
# MPL-2.0 section 3.2: a distributed Executable Form must say how to obtain the Source Code Form, so the
# licence text travels inside the package instead of living only in the repository.
Copy-Item -LiteralPath $license -Destination (Join-Path $stageDir 'LICENSE') -Force
foreach ($pair in $pairs) { Copy-Item -LiteralPath $pair.Payload -Destination (Join-Path $stageDir "$($pair.Version)/Assemblies/UniversalSqueaker.dll") -Force }

# The content root (`1.6/`) is legitimately open - Languages today, Defs/Patches whenever a package
# needs them - so it is not allowlisted. Build debris is excluded on the way in and the assertion below
# proves the exclusion held. Paths are taken relative to the content root and rooted back under the
# stage dir's own `1.6/`; skipping that second step spreads the content root over the package root, and
# the closed set below is what catches it.
foreach ($source in @(Get-ChildItem -LiteralPath $contentRoot -Recurse -File)) {
    # Assemblies come only from the selected build. A legacy root DLL must not overwrite that copy.
    $relativeContent = $source.FullName.Substring($contentRoot.Length + 1)
    if ($relativeContent -match '^Assemblies[\\/]') { continue }
    $skip = $false
    foreach ($pattern in $copyExclude) {
        if ($source.Name -like $pattern) { $skip = $true; break }
    }
    if ($skip) { continue }
    $rel = $source.FullName.Substring($contentRoot.Length + 1)
    foreach ($pair in $pairs) {
        $target = Join-Path (Join-Path $stageDir $pair.Version) $rel
        $parent = Split-Path -Parent $target
        if (-not (Test-Path -LiteralPath $parent -PathType Container)) {
            $null = New-Item -ItemType Directory -Path $parent -Force
        }
        Copy-Item -LiteralPath $source.FullName -Destination $target -Force
    }
}

# Package identity, written after the last structural copy so nothing can filter it out. It answers "how
# fresh is this folder and which carrier does it need" without opening a DLL.
$sourceUrl = if ($env:GITHUB_REPOSITORY) { "$($env:GITHUB_SERVER_URL)/$env:GITHUB_REPOSITORY" } else { 'https://github.com/Coahuilite/UniversalSqueaker' }
[System.IO.File]::WriteAllText(
    (Join-Path $stageDir 'version.txt'),
    "UniversalSqueaker $VersionLabel`r`nbuild=$BuildFlavor`r`ncommit=$CommitLabel`r`ncarrier=$carrierStamp $carrierInfo`r`ncarrier-sha256=$carrierHash`r`nsource $sourceUrl`r`n")

foreach ($pair in $pairs) {
    Add-Content -LiteralPath (Join-Path $stageDir 'version.txt') -Value "rw$($pair.Version)-carrier=$($pair.CarrierStamp) $($pair.CarrierInfo)`nrw$($pair.Version)-carrier-sha256=$($pair.CarrierHash)"
}

# --- assertions on the finished tree --------------------------------------------------------------
foreach ($pair in $pairs) {
    if ((Get-FileHash -LiteralPath (Join-Path $stageDir "$($pair.Version)/Assemblies/UniversalSqueaker.dll")).Hash -ne $pair.PayloadHash) {
        throw 'Staged payload differs from the selected build input.'
    }
    if ((Get-FileHash -LiteralPath $pair.Carrier).Hash -ne $pair.CarrierHash) {
        throw 'Selected carrier changed while staging. Rebuild and pack against a stable artifact.'
    }
}
foreach ($directory in $forbiddenDirs) {
    if (Test-Path -LiteralPath (Join-Path $stageDir $directory)) {
        throw "Staged package carries content US must never ship: $(Join-Path $stageDir $directory)"
    }
}

$stagedFiles = @(Get-ChildItem -LiteralPath $stageDir -Recurse -File | ForEach-Object {
    $_.FullName.Substring($stageDir.Length + 1).Replace('\', '/').ToLowerInvariant()
})

foreach ($required in $stableFiles) {
    if ($stagedFiles -notcontains $required.ToLowerInvariant()) {
        throw "Staged package is missing $required."
    }
}

# Closed set where the surface is stable, named sweep where it is open. The package root and `About/`
# are enumerated exactly, so anything else at those levels is an intruder; inside `1.6/` only the named
# debris is refused, because that is the one place a mod legitimately grows.
$allowed = @($stableFiles | ForEach-Object { $_.ToLowerInvariant() })
$intruders = @()
foreach ($file in $stagedFiles) {
    if ($allowed -contains $file) { continue }
    if (-not @($pairs | Where-Object { $file.StartsWith($_.Version + '/') }).Count) { $intruders += $file; continue }
    $name = Split-Path -Leaf $file
    foreach ($pattern in $forbiddenNames) {
        if ($name -like $pattern) { $intruders += $file; break }
    }
}
if ($intruders.Count -gt 0) {
    throw "Staged package carries files it must not: $($intruders -join ', ')"
}

$assemblyCount = @($stagedFiles | Where-Object { $_ -like '*.dll' }).Count
if ($assemblyCount -ne $pairs.Count) {
    throw "The payload must be exactly one assembly per target ($($pairs.Count)); found $assemblyCount."
}

# --- commit: every assertion above passed, so replace the delivered folder now ---------------------
Move-RetiredPackageItem $deliveryDir 'Replace a previously delivered package after candidate validation'
Move-Item -LiteralPath $stageDir -Destination $deliveryDir
$stageDir = $deliveryDir
Write-Host "[stage-package] delivered $deliveryDir"

Write-Host "[stage-package] flavor=$BuildFlavor measured=$stamp label=$VersionLabel commit=$CommitLabel carrier=$carrierStamp $carrierInfo"
Write-Host "[stage-package] staged $($stagedFiles.Count) files -> $stageDir"

# --- optional archive, deterministic by construction ----------------------------------------------
# FL→US round 2 S4: two writers made two names, and Compress-Archive stamps entries from the staged
# files' mtimes - which staging itself rewrites - so two packs of one commit hashed differently over
# identical content. A digest nobody else can reproduce is a receipt, not a check. Pinning the file
# mtimes first does not fix it either (NTFS re-dirties a directory during the compressor's own walk),
# so the timestamps go into the archive directly: names normalised to `/`, sorted, every entry stamped
# with the commit's author date, and rooted at exactly one top-level mod folder - the shape that tells a
# player to unzip into Mods/ and get a valid mod directory. US's release job used to work around the old
# shape inline; that workaround is gone because the producer no longer needs it.
if ($CreateZip) {
    $commitDate = [DateTimeOffset]::Parse((& git -C $root log -1 --format=%aI)).ToUniversalTime()
    $name = if ([string]::IsNullOrWhiteSpace($ArchiveName)) { "UniversalSqueaker-$BuildFlavor-v$VersionLabel-$CommitLabel" } else { $ArchiveName }
    $zipPath = Join-Path (Split-Path -Parent $stageDir) "$name.zip"
    Move-RetiredPackageItem $zipPath 'Replace the existing package archive'

    $top = Split-Path -Leaf $stageDir
    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [System.IO.Compression.ZipFile]::Open($zipPath, [System.IO.Compression.ZipArchiveMode]::Create)
    try {
        $entries = @(Get-ChildItem -LiteralPath $stageDir -Recurse -Force | ForEach-Object {
            $rel = $_.FullName.Substring($stageDir.Length + 1).Replace('\', '/')
            if ($_.PSIsContainer) { "$rel/" } else { $rel }
        } | Sort-Object)
        foreach ($rel in $entries) {
            $entry = $archive.CreateEntry("$top/$rel", [System.IO.Compression.CompressionLevel]::Optimal)
            $entry.LastWriteTime = $commitDate
            if ($rel.EndsWith('/')) { continue }
            $in = [System.IO.File]::OpenRead((Join-Path $stageDir ($rel.Replace('/', '\'))))
            $out = $entry.Open()
            try { $in.CopyTo($out) } finally { $out.Dispose(); $in.Dispose() }
        }
        # The root entry, last, and stamped like everything else: an unstamped entry defaults to "now",
        # which is precisely the wall clock that made two packs of one commit hash differently.
        $rootEntry = $archive.CreateEntry("$top/", [System.IO.Compression.CompressionLevel]::NoCompression)
        $rootEntry.LastWriteTime = $commitDate
    } finally { $archive.Dispose() }

    $hash = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash
    Write-Host "[stage-package] asset  -> $zipPath"
    Write-Host "[stage-package] sha256 -> $hash"
    Write-Host ("[stage-package] bytes  -> {0}" -f (Get-Item -LiteralPath $zipPath).Length)
}
