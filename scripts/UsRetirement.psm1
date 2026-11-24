if ($PSVersionTable.PSVersion.Major -lt 7) { throw 'Use pwsh 7+.' }
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Assert-UsPlainPath([string]$Path) {
    if ($Path.StartsWith('\\') -or $Path.StartsWith('//')) { throw "Use a local path: $Path" }
    $full = [IO.Path]::GetFullPath($Path)
    for ($item = $full; $item; $item = [IO.Path]::GetDirectoryName($item)) {
        $entry = Get-Item -LiteralPath $item -Force -ErrorAction SilentlyContinue
        if ($null -ne $entry -and ($entry.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "Refusing a reparse point: $item"
        }
        if ($null -ne $entry -and $item -ine $entry.FullName) { throw "Use a canonical path: $item" }
    }
}

function Test-UsContainsPath([string]$Parent, [string]$Child) {
    $parentPath = [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetFullPath($Parent))
    $childPath = [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetFullPath($Child))
    $prefix = if ([IO.Path]::EndsInDirectorySeparator($parentPath)) { $parentPath } else { $parentPath + [IO.Path]::DirectorySeparatorChar }
    return $childPath -ieq $parentPath -or $childPath.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)
}

function Move-UsRetiredItem([string]$ProjectRoot, [string]$Path, [string]$Reason) {
    $source = [IO.Path]::GetFullPath($Path)
    $dist = Join-Path $ProjectRoot 'dist'
    if ($source -ieq $dist -or -not (Test-UsContainsPath $dist $source)) { throw "Retirement escaped dist: $source" }
    Assert-UsPlainPath $source
    if (-not (Test-Path -LiteralPath $source)) { return }
    if (Test-Path -LiteralPath (Join-Path $ProjectRoot '.git')) {
        $relative = [IO.Path]::GetRelativePath($ProjectRoot, $source).Replace('\', '/')
        $tracked = @(& git -C $ProjectRoot ls-files -- $relative)
        if ($LASTEXITCODE -ne 0 -or $tracked.Count -ne 0) { throw "Cannot retire tracked or unverified source: $relative" }
    }
    $recovery = if ($env:US_RETIRE_ROOT) { [IO.Path]::GetFullPath($env:US_RETIRE_ROOT, $ProjectRoot) }
        else { Join-Path $dist '.retired-packages' }
    Assert-UsPlainPath $recovery
    if ([IO.Path]::GetPathRoot($source) -ine [IO.Path]::GetPathRoot($recovery)) { throw 'Retirement must stay on the source volume.' }
    if ((Test-UsContainsPath $source $recovery) -or (Test-UsContainsPath $recovery $ProjectRoot) -or
        (Test-UsContainsPath (Join-Path $dist 'ci-artifacts') $recovery)) {
        throw 'Recovery must stay outside the retained item and the CI projection.'
    }
    $slot = Join-Path $recovery ([guid]::NewGuid().ToString('N'))
    $destination = Join-Path $slot 'payload'
    $records = [Collections.Generic.List[object]]::new()
    function Read-UsRecords([string]$From, [string]$To) {
        $item = Get-Item -LiteralPath $From -Force
        if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Refusing to retain a reparse point: $From" }
        if ($item.PSIsContainer) {
            foreach ($child in Get-ChildItem -LiteralPath $From -Force) {
                Read-UsRecords $child.FullName (Join-Path $To $child.Name)
            }
        } else {
            $records.Add([ordered]@{ originalPath=$From; retiredPath=$To
                sha256=(Get-FileHash -LiteralPath $From -Algorithm SHA256).Hash.ToLowerInvariant(); bytes=$item.Length })
        }
    }
    Read-UsRecords $source $destination
    $null = New-Item -ItemType Directory -Path $slot
    $manifest = Join-Path $slot 'RESTORE-MANIFEST.json'
    [ordered]@{ originalPath=$source; retiredPath=$destination; reason=$Reason; recordedAt=[DateTimeOffset]::UtcNow.ToString('o')
        fileCount=$records.Count; files=@($records.ToArray()) } |
        ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $manifest -Encoding utf8
    if ((Get-Item -LiteralPath $source -Force).PSIsContainer) { [IO.Directory]::Move($source, $destination) }
    else { [IO.File]::Move($source, $destination, $false) }
    Write-Host "Retained $source -> $destination ($manifest)"
}

Export-ModuleMember -Function Assert-UsPlainPath, Test-UsContainsPath, Move-UsRetiredItem
