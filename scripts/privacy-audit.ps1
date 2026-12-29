# Compatibility entry point. Node owns all privacy checks and their results.
[CmdletBinding(DefaultParameterSetName = 'Worktree')]
param(
    [Parameter(ParameterSetName = 'Worktree')][switch]$FullHistory,
    [Parameter(ParameterSetName = 'Worktree')][switch]$PrePush,
    [Parameter(Mandatory, ParameterSetName = 'Index')][switch]$Staged,
    [Parameter(Mandatory, ParameterSetName = 'Candidates')][Alias('candidate-list')][string]$CandidateList,
    [switch]$NoCache,
    [switch]$ShowPaths
)

if ($PSVersionTable.PSVersion.Major -lt 7) { throw 'Use pwsh 7+.' }
$ErrorActionPreference = 'Stop'
$node = Get-Command node -CommandType Application -TotalCount 1 -ErrorAction SilentlyContinue
if (!$node) {
    [Console]::Error.WriteLine('privacy-audit: Node.js 20+ is required; node was not found on PATH.')
    exit 1
}

$nodeArgs = @((Join-Path $PSScriptRoot 'privacy-audit.mjs'))
if ($FullHistory) { $nodeArgs += '--full-history' }
if ($PrePush) { $nodeArgs += '--pre-push' }
if ($Staged) { $nodeArgs += '--staged' }
if ($CandidateList) {
    $nodeArgs += '--candidate-list=' + $PSCmdlet.GetUnresolvedProviderPathFromPSPath($CandidateList)
}
if ($NoCache) { $nodeArgs += '--no-cache' }
if ($ShowPaths) { $nodeArgs += '--show-paths' }
$PSNativeCommandUseErrorActionPreference = $false
& $node.Source @nodeArgs
exit $LASTEXITCODE
