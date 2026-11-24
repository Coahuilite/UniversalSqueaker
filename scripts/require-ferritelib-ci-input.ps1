param(
    [string]$Repository = $env:FL_CARRIER_REPOSITORY,
    [string]$Tag = $env:FL_CARRIER_TAG,
    [string]$Commit = $env:FL_CARRIER_COMMIT
)
if ($PSVersionTable.PSVersion.Major -lt 7) { throw 'Use pwsh 7+.' }
$ErrorActionPreference = 'Stop'
# The maintainer supplies real published coordinates. Empty input must fail before checkout can
# interpret an empty ref as a moving default branch; the former 0.7 carrier is not a fallback.
if ($Repository -notmatch '^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$' -or
    $Tag -notmatch '^v(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)(-rc[1-9]\d*)?$' -or
    $Commit -notmatch '^[0-9a-f]{40}$') {
    throw 'FerriteLib CI input pending: set approved FERRITELIB_CARRIER_REPOSITORY, FERRITELIB_CARRIER_TAG, and FERRITELIB_CARRIER_COMMIT repository variables. The release asset must be Release-configured, digest-verified and paired with that exact source. No default-branch fallback is allowed.'
}
$identity = & (Join-Path $PSScriptRoot 'resolve-carrier.ps1') -BuildIdentity
$version = [Version]::Parse(($Tag.Substring(1) -replace '-rc.*$', ''))
if ($version -lt $identity.ApiMinimum -or $version -ge $identity.ApiExclusiveMaximum) {
    throw "The approved published carrier tag must be in [$($identity.ApiMinimum),$($identity.ApiExclusiveMaximum)): $Tag"
}
Write-Host "FerriteLib CI selection: $Repository $Tag $Commit; Release asset pairing is verified by acquire-ferritelib-carrier.ps1."
