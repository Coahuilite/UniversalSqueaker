# Acquire the AUTHORITATIVE CI-built FerriteLib release carrier as US's single compile payload.
#
# Release, unlike development CI, consumes a published asset rather than building its dependency.
# This entry validates the exact tag and closed payload, then pairs the DLL's embedded commit
# with the pinned source checkout. It never writes to the carrier source tree.
#
# Rehearsal input: -AssetZipPath uses an already-downloaded zip instead of the network (the digest
# checks stay active). Acquiring is read-only from the carrier repository's perspective.
#
# Filesystem ownership: each run has an exclusive child. Default drafts are retained on the same
# volume; explicit work parents keep the child in place. Only validated bytes enter the sibling.

[CmdletBinding()]
param(
    [string]$Repo = 'Coahuilite/FerriteLib',
    [Parameter(Mandatory = $true)][string]$Tag,
    # The carrier source checkout pinned at the release tag (for the harness support the sibling
    # needs); its HEAD must equal the asset DLL's embedded commit or pairing fails.
    [string]$SourceCheckout = 'ci-ferritelib',
    # Where the verified DLL is staged. Default: the sibling path the csproj HintPath and existing
    # local callers use. Absolute or repo-relative.
    [string]$SiblingRoot,
    [string]$AssetZipPath,
    [string]$ExpectedDigest,
    # Optional download-only cache. Release API flags/digest, closed set and source pairing are
    # still checked on every invocation. Never cache bin/obj or treat a cache hit as approval.
    [string]$DownloadCacheDirectory,
    # Work parent for an exclusive child; an explicit parent always keeps the child in place.
    [string]$WorkDir
)

if ($PSVersionTable.PSVersion.Major -lt 7) { throw 'Use pwsh 7+.' }
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$root = [IO.Path]::GetFullPath((Split-Path -Parent $PSScriptRoot))
function Resolve-InputPath([string]$Path) {
    if ([string]::IsNullOrWhiteSpace($Path)) { return $null }
    if ([IO.Path]::IsPathRooted($Path)) { return [IO.Path]::GetFullPath($Path) }
    return [IO.Path]::GetFullPath((Join-Path $root $Path))
}

if ([string]::IsNullOrWhiteSpace($SiblingRoot)) {
    $SiblingRoot = [IO.Path]::GetFullPath((Join-Path (Split-Path -Parent $root) 'ferritelib'))
} else {
    $SiblingRoot = Resolve-InputPath $SiblingRoot
}
$checkoutRoot = Resolve-InputPath $SourceCheckout
$expectedDigest = $ExpectedDigest
$assetZip = if ([string]::IsNullOrWhiteSpace($AssetZipPath)) { $null } else { Resolve-InputPath $AssetZipPath }

# An explicit release tag only: a floating ref (latest/main/default) cannot pin bytes and is refused
# by construction, and the dialect matches the release workflows' own vBASE / vBASE-rcN rule.
if ($Repo -cnotmatch '^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$') { throw 'Invalid FerriteLib repository coordinates.' }
if ($Tag -cnotmatch '^v(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)(-rc([1-9]\d*))?$') {
    throw "An explicit release tag vMAJOR.MINOR.PATCH[-rcN] is required (never 'latest'): $Tag"
}
$baseVersion = ($Tag -replace '^v', '') -replace '-rc.*$', ''
$assetName = "FerriteLib-$Tag.zip"

if ([string]::IsNullOrWhiteSpace($checkoutRoot) -or -not (Test-Path -LiteralPath (Join-Path $checkoutRoot '.git'))) {
    throw "The pinned carrier source checkout is required for pairing and was not found at $checkoutRoot."
}
if ($null -ne $assetZip -and -not (Test-Path -LiteralPath $assetZip -PathType Leaf)) {
    throw "Rehearsal asset not found: $assetZip"
}

Import-Module (Join-Path $PSScriptRoot 'UsRetirement.psm1')
function Assert-SiblingDestination {
    Assert-UsPlainPath $SiblingRoot
    if ((Test-UsContainsPath $checkoutRoot $SiblingRoot) -or (Test-UsContainsPath $SiblingRoot $checkoutRoot) -or
        (Test-UsContainsPath $SiblingRoot $root)) { throw 'SiblingRoot overlaps a checkout.' }
    if (Test-UsContainsPath $root $SiblingRoot) {
        $dist = Join-Path $root 'dist'
        if ($SiblingRoot -ieq $dist -or -not (Test-UsContainsPath $dist $SiblingRoot)) { throw 'Internal SiblingRoot must be an isolated dist child.' }
        $relative = [IO.Path]::GetRelativePath($root, $SiblingRoot).Replace([char]92, [char]47)
        if (@(& git -C $root ls-files -- $relative).Count -ne 0 -or $LASTEXITCODE -ne 0) { throw 'SiblingRoot is tracked or cannot be verified.' }
    }
    for ($parent = $SiblingRoot; $parent; $parent = [IO.Path]::GetDirectoryName($parent)) {
        if ($parent -ine $root -and (Test-Path -LiteralPath (Join-Path $parent '.git'))) { throw 'SiblingRoot belongs to a Git checkout.' }
    }
    Assert-UsPlainPath (Join-Path $SiblingRoot '1.6/Assemblies/FerriteLib.UiKit.dll')
}
function Copy-OrReuseCarrierFile([string]$From, [string]$To, [string]$Sha) {
    Assert-UsPlainPath $To
    [IO.Directory]::CreateDirectory((Split-Path -Parent $To)) | Out-Null
    Assert-UsPlainPath $To
    try { [IO.File]::Copy($From, $To, $false) }
    catch [IO.IOException] {
        if (-not (Test-Path -LiteralPath $To -PathType Leaf)) { throw }
    }
    Assert-UsPlainPath $To
    if ((Get-FileHash -LiteralPath $To -Algorithm SHA256).Hash.ToLowerInvariant() -cne $Sha) {
        throw 'Owned output contains different bytes; refusing overwrite.'
    }
}
Assert-UsPlainPath $checkoutRoot
Assert-SiblingDestination
if ($AssetZipPath) { Assert-UsPlainPath $assetZip }
$defaultWork = [string]::IsNullOrWhiteSpace($WorkDir)
$workParent = if ($defaultWork) { Join-Path $root 'dist' } else { Resolve-InputPath $WorkDir }
Assert-UsPlainPath $workParent
if (Test-UsContainsPath $checkoutRoot $workParent) { throw 'WorkDir must stay outside the pinned source checkout.' }
$null = [IO.Directory]::CreateDirectory($workParent)
$namePrefix = if ($defaultWork) { '.draft-acquire-' } else { 'us-carrier-' }
$work = Join-Path $workParent ($namePrefix + [guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $work
$cacheFile = $null

try {
    # ---- 1. release lookup + asset identity (public API read; a token is used only if present) ----
    $apiDigest = ''
    if ($null -eq $assetZip) {
        $headers = @{ 'User-Agent' = 'us-acquire-ferritelib-carrier'; 'Accept' = 'application/vnd.github+json' }
        if ($env:GH_TOKEN) { $headers['Authorization'] = "Bearer $($env:GH_TOKEN)" }
        $release = Invoke-RestMethod -Uri "https://api.github.com/repos/$Repo/releases/tags/$Tag" -Headers $headers -Method Get
        if ($release.draft) { throw "Release $Tag on $Repo is a DRAFT; an acquirable carrier must be published." }
        $expectPrerelease = [bool]($Tag -match '-rc[1-9]\d*$')
        if ([bool]$release.prerelease -ne $expectPrerelease) {
            throw "Release $Tag on $Repo has prerelease=$($release.prerelease); expected $expectPrerelease for this tag shape (a mis-flagged rc silently becomes the repository's Latest)."
        }
        $assets = @($release.assets | Where-Object { $_.name -ceq $assetName })
        if ($assets.Count -ne 1) { throw "Expected exactly one asset named '$assetName' on $Repo@$Tag; found $($assets.Count)." }
        $asset = $assets[0]
        if ($asset.digest) {
            if ($asset.digest -cnotmatch '^sha256:[0-9a-f]{64}$') { throw "Asset digest is not a sha256 digest: $($asset.digest)" }
            $apiDigest = [string]$asset.digest
        }
        $downloadUrl = [string]$asset.browser_download_url
        $expectedUrl = "https://github.com/$Repo/releases/download/$Tag/$assetName"
        if ($downloadUrl -cne $expectedUrl) { throw "Asset download URL drifted from the exact named route: $downloadUrl" }
        $assetZip = Join-Path $work $assetName
        if ($DownloadCacheDirectory) {
            $cacheRoot = Resolve-InputPath $DownloadCacheDirectory
            $cacheFile = Join-Path $cacheRoot $assetName
        }
        if ($cacheFile -and (Test-Path -LiteralPath $cacheFile -PathType Leaf)) {
            Copy-Item -LiteralPath $cacheFile -Destination $assetZip
            Write-Host '[carrier] cached download; performing the complete current release/identity validation'
        } else {
            Invoke-WebRequest -Uri $downloadUrl -OutFile $assetZip -Headers @{ 'User-Agent' = 'us-acquire-ferritelib-carrier' }
        }
    }
    $zipStream = [IO.File]::Open($assetZip, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]::Read)
    try {
        if ($zipStream.Length -gt 64MB) { throw 'The FerriteLib ZIP exceeds the carrier size limit.' }
        $zipHash = (Get-FileHash -InputStream $zipStream -Algorithm SHA256).Hash.ToLowerInvariant()
        $zipStream.Position = 0

        # ---- 2. digest discipline: server digest when available, expected digest when given -------------
        $digestSource = 'none (server digest unavailable; locally computed hash recorded)'
        if ($apiDigest) {
            if ("sha256:$zipHash" -cne $apiDigest) { throw "Asset digest mismatch: the API reports $apiDigest, the zip hashes to sha256:$zipHash." }
            $digestSource = 'api'
        }
        if (-not [string]::IsNullOrWhiteSpace($expectedDigest)) {
            if ($expectedDigest -cnotmatch '^sha256:[0-9a-f]{64}$') { throw "-ExpectedDigest must be sha256:<64-hex>: $expectedDigest" }
            if ($expectedDigest -cne "sha256:$zipHash") { throw "Asset digest mismatch: expected $expectedDigest, the zip hashes to sha256:$zipHash." }
            $digestSource = if ($digestSource -eq 'api') { 'api+expected' } else { 'expected' }
        }

        # ---- 3. extract + closed payload identity -----------------------------------------------------
        $extract = Join-Path $work 'extract'
        if (Test-Path -LiteralPath $extract) { throw "Refusing to overwrite preexisting extract content: $extract" }
        $expectedFiles = @('FerriteLib/About/About.xml', 'FerriteLib/LoadFolders.xml', 'FerriteLib/LICENSE',
            'FerriteLib/version.txt', 'FerriteLib/1.6/Assemblies/FerriteLib.UiKit.dll')
        $allowedDirs = @('FerriteLib/', 'FerriteLib/About/', 'FerriteLib/1.6/', 'FerriteLib/1.6/Assemblies/')
        $archive = [IO.Compression.ZipArchive]::new($zipStream, [IO.Compression.ZipArchiveMode]::Read, $true)
        try {
            $names = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
            $total = 0L
            foreach ($entry in $archive.Entries) {
                $name = $entry.FullName
                if (-not $names.Add($name) -or ($name -cnotin $expectedFiles -and $name -cnotin $allowedDirs)) {
                    throw 'Unexpected or duplicate FerriteLib ZIP entry.'
                }
                $total += $entry.Length
                if ((($entry.ExternalAttributes -shr 16) -band 0xF000) -eq 0xA000 -or
                    ($entry.ExternalAttributes -band 0x400) -or $total -gt 64MB -or
                    ($name.EndsWith('/') -and $entry.Length -ne 0)) { throw 'Unsupported FerriteLib ZIP entry.' }
            }
            foreach ($file in $expectedFiles) { if (-not $names.Contains($file)) { throw "ZIP is missing $file." } }
            $null = New-Item -ItemType Directory -Path $extract
            foreach ($entry in $archive.Entries) {
                if ($entry.FullName -cin $allowedDirs) { continue }
                $target = Join-Path $extract $entry.FullName
                $null = [IO.Directory]::CreateDirectory((Split-Path -Parent $target))
                $in = $entry.Open()
                try {
                    $out = [IO.File]::Open($target, [IO.FileMode]::CreateNew)
                    try {
                        $buffer = [byte[]]::new(65536)
                        $read = 0L
                        while (($count = $in.Read($buffer, 0, $buffer.Length)) -gt 0) {
                            $read += $count
                            if ($read -gt $entry.Length) { throw 'FerriteLib ZIP expands past its declared length.' }
                            $out.Write($buffer, 0, $count)
                        }
                        if ($read -ne $entry.Length) { throw 'FerriteLib ZIP entry length does not match.' }
                    } finally { $out.Dispose() }
                } finally { $in.Dispose() }
            }
        } finally { $archive.Dispose() }
    } finally { $zipStream.Dispose() }
    $payloadRoot = Join-Path $extract 'FerriteLib'

    # ---- 4. version.txt + DLL provenance ----------------------------------------------------------
    $versionLines = @(Get-Content -LiteralPath (Join-Path $payloadRoot 'version.txt') |
        ForEach-Object { $_.Trim() } | Where-Object { $_ })
    if ($versionLines.Count -notin @(5, 10) -or $versionLines[0] -cne "FerriteLib $Tag") {
        throw 'version.txt must be the matching historical 5-line or RimWorld16 10-line format.'
    }
    $targetStamped = $versionLines.Count -eq 10
    $sourceLine = "source https://github.com/$Repo"
    $fields = [Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
    if ($targetStamped) {
        $allowed = @('build', 'commit', 'target', 'payload-1.6-sha256', 'framework-1.6', 'mvid-1.6', 'identity-1.6', 'payload-sha256')
        $sourceFound = $false
        foreach ($line in $versionLines[1..9]) {
            if ($line -ceq $sourceLine -and -not $sourceFound) { $sourceFound = $true; continue }
            $key, $val = $line -csplit '=', 2
            if ($key -cnotin $allowed -or -not $val -or -not $fields.TryAdd($key, $val)) { throw 'Unexpected, empty or duplicate version.txt field.' }
        }
        if (-not $sourceFound -or $fields.Count -ne $allowed.Count -or $fields['target'] -cne 'RimWorld16') {
            throw 'Only a complete RimWorld16 receipt is accepted; RimWorld17 and Dual are refused.'
        }
    } else {
        if ($versionLines[1] -cne 'build=github' -or $versionLines[2] -cnotmatch '^commit=([0-9a-f]{7,40})$' -or
            $versionLines[3] -cnotmatch '^payload-sha256=[0-9a-fA-F]{64}$' -or $versionLines[4] -cne $sourceLine) {
            throw 'Malformed legacy 5-line carrier identity.'
        }
        $fields.Add('build', 'github')
        $fields.Add('commit', $versionLines[2].Substring(7))
        $fields.Add('payload-sha256', $versionLines[3].Substring(15))
    }
    $shortCommit = $fields['commit']
    $payloadHashFromText = $fields['payload-sha256'].ToLowerInvariant()
    if ($fields['build'] -cne 'github' -or $shortCommit -cnotmatch '^[0-9a-f]{7,40}$' -or
        $payloadHashFromText -cnotmatch '^[0-9a-f]{64}$' -or
        ($targetStamped -and $fields['payload-1.6-sha256'].ToLowerInvariant() -cne $payloadHashFromText)) {
        throw 'version.txt contains an invalid channel, commit, or conflicting payload digests.'
    }

    [xml]$about = Get-Content -LiteralPath (Join-Path $payloadRoot 'About/About.xml') -Raw
    $aboutId = $about.SelectSingleNode('/ModMetaData/packageId').InnerText.Trim()
    if ($aboutId -cne 'coahuilite.ferritelib') { throw "Asset About.xml packageId '$aboutId' is not coahuilite.ferritelib." }
    $aboutVersion = $about.SelectSingleNode('/ModMetaData/modVersion').InnerText.Trim()
    if ($aboutVersion -cne $baseVersion) { throw "Asset About.xml modVersion '$aboutVersion' does not match the tag base $baseVersion." }

    $dllPath = Join-Path $payloadRoot '1.6/Assemblies/FerriteLib.UiKit.dll'
    $dllHash = (Get-FileHash -LiteralPath $dllPath -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($dllHash -cne $payloadHashFromText) { throw "Asset DLL sha256 $dllHash does not match version.txt payload-sha256=$payloadHashFromText." }

    $stampScript = Join-Path $PSScriptRoot 'read-assembly-stamp.ps1'
    $config = (& $stampScript -Path $dllPath) -join ''
    if ($config -cne 'Release') { throw "The carrier payload must be Release-configured; the asset DLL reports '$config'." }
    $informational = (& $stampScript -Path $dllPath -AttributeName 'AssemblyInformationalVersionAttribute') -join ''
    $ivPattern = '^' + [regex]::Escape($baseVersion) + '\+([0-9a-f]{40})$'
    if ($informational -notmatch $ivPattern) { throw "The asset DLL's informational version '$informational' is not <$baseVersion>+<full 40-hex commit>." }
    $fullCommit = $Matches[1]
    if (-not $fullCommit.StartsWith($shortCommit)) { throw "Asset DLL commit $fullCommit does not extend version.txt commit $shortCommit." }

    # ---- 5. pairing with the pinned source checkout -----------------------------------------------
    $head = ((& git -C $checkoutRoot rev-parse 'HEAD^{commit}') -join '').Trim()
    if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($head)) { throw "Cannot read the pinned carrier checkout HEAD at $checkoutRoot." }
    if ($head -cne $fullCommit) {
        throw "Pairing mismatch: the asset DLL was built from $fullCommit but the pinned source checkout is at $head. Reconcile the pinned tag before proceeding."
    }
    if ($targetStamped) {
        $framework = (& $stampScript -Path $dllPath -AttributeName TargetFrameworkAttribute) -join ''
        $mvid = (& $stampScript -Path $dllPath -ModuleVersionId) -join ''
        if ($framework -cne '.NETFramework,Version=v4.7.2' -or $fields['framework-1.6'] -cne $framework -or
            $fields['mvid-1.6'] -ine $mvid -or $fields['identity-1.6'] -cne $informational) {
            throw 'RimWorld16 framework, MVID or identity conflicts with the DLL.'
        }
    }

    # ---- 6. stage only the verified DLL ---------------------------------------------------------
    Assert-SiblingDestination
    $siblingDll = Join-Path $SiblingRoot '1.6/Assemblies/FerriteLib.UiKit.dll'
    Copy-OrReuseCarrierFile $dllPath $siblingDll $dllHash
    if ($cacheFile) { Copy-OrReuseCarrierFile $assetZip $cacheFile $zipHash }

    # ---- 7. expose the pairing metadata (logs, step summary, step outputs) -------------------------
    Write-Host "[carrier] repo=$Repo tag=$Tag asset=$assetName asset-sha256=$zipHash dll-sha256=$dllHash source-commit=$fullCommit digest-source=$digestSource"
    Write-Host "[carrier] staged -> $siblingDll"
    if ($env:GITHUB_OUTPUT) {
        "fl-tag=$Tag" | Out-File -FilePath $env:GITHUB_OUTPUT -Append -Encoding utf8NoBOM
        "fl-commit=$fullCommit" | Out-File -FilePath $env:GITHUB_OUTPUT -Append -Encoding utf8NoBOM
        "fl-dll-sha256=$dllHash" | Out-File -FilePath $env:GITHUB_OUTPUT -Append -Encoding utf8NoBOM
        "fl-asset-sha256=$zipHash" | Out-File -FilePath $env:GITHUB_OUTPUT -Append -Encoding utf8NoBOM
    }
    if ($env:GITHUB_STEP_SUMMARY) {
        @"
### FerriteLib carrier (dependency pinning)

| | |
|---|---|
| Dependency | ``$Repo`` release ``$Tag`` |
| Asset | ``$assetName`` (zip sha256 ``$zipHash``; digest source: $digestSource) |
| Carrier DLL sha256 | ``$dllHash`` |
| Source commit | ``$fullCommit`` |
"@ | Out-File -FilePath $env:GITHUB_STEP_SUMMARY -Append -Encoding utf8NoBOM
    }
}
finally {
    if ($defaultWork) { Move-UsRetiredItem $root $work 'Retain carrier acquisition draft' }
    else { Write-Host '[carrier] explicit work directory retained' }
}
