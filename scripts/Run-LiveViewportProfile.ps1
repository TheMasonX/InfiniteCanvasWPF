[CmdletBinding()]
param(
    [ValidateRange(32, 8192)][int]$Rows = 1024,
    [string]$OutputDirectory,
    [string]$TraceTool = 'dotnet-trace',
    [ValidateRange(1, 4)][int]$Workers = 4,
    [ValidateRange(5, 300)][int]$DurationSeconds = 30,
    [switch]$AnchorPan,
    [switch]$PointerPan,
    [switch]$ScrollbarScrub,
    [switch]$Trace,
    [switch]$WindowsTrace
)

$ErrorActionPreference = 'Stop'
if ($Trace -and $WindowsTrace) { throw 'Run managed and Windows traces separately.' }
$panModes = @([bool]$AnchorPan, [bool]$PointerPan, [bool]$ScrollbarScrub).Where({ $_ }).Count
if ($panModes -gt 1) { throw 'Choose only one pan scenario.' }
$panProfile = $panModes -eq 1
$scenario = if ($AnchorPan) { 'anchor-pan' } elseif ($PointerPan) { 'pointer-pan' } elseif ($ScrollbarScrub) { 'scrollbar-scrub' } else { 'multi-viewport-live' }
$repo = Split-Path -Parent $PSScriptRoot
if (!$OutputDirectory) {
    $OutputDirectory = Join-Path $repo "obj/live-profile/$(Get-Date -Format yyyyMMdd-HHmmss-fff)"
}
$directory = New-Item -ItemType Directory -Path $OutputDirectory
$metadata = [ordered]@{
    commit = git -C $repo rev-parse HEAD
    workingTreeDirty = [bool](git -C $repo status --porcelain)
    configuration = 'Release'
    rows = $Rows
    scenario = $scenario
    workers = $Workers
    durationSeconds = $DurationSeconds
    traced = [bool]$Trace
    windowsTrace = [bool]$WindowsTrace
    logicalProcessors = [Environment]::ProcessorCount
    os = [Environment]::OSVersion.VersionString
}
$metadata | ConvertTo-Json | Set-Content (Join-Path $directory.FullName 'run.json')
$project = Join-Path $repo 'benchmarks/InfiniteCanvas.LiveProbe'
$build = Join-Path $directory.FullName 'build'
dotnet build $project -c Release -o $build
if ($LASTEXITCODE) { throw "Benchmark build failed ($LASTEXITCODE)." }

$exe = Join-Path $build 'InfiniteCanvas.LiveProbe.exe'
$fixture = Join-Path $directory.FullName 'fixture'
$probeMode = if ($AnchorPan) { '--anchor-pan' } elseif ($PointerPan) { '--pointer-pan' } elseif ($ScrollbarScrub) { '--scrollbar-scrub' }
$probeArguments = if ($panProfile) { @($probeMode, $fixture, $Rows, $Workers, $DurationSeconds) } else { @($fixture, $Rows) }
$log = Join-Path $directory.FullName 'run.log'
if ($Trace) {
    $tracePath = Join-Path $directory.FullName 'profile.nettrace'
    & $TraceTool collect --profile dotnet-sampled-thread-time,gc-verbose --format Speedscope -o $tracePath --show-child-io -- $exe @probeArguments |
        Tee-Object -FilePath $log
}
elseif ($WindowsTrace) {
    $tracePath = Join-Path $directory.FullName 'presentation.etl'
    wpr -start CPU -start GPU -start DesktopComposition -filemode
    if ($LASTEXITCODE) { throw 'WPR could not start. Run from an elevated terminal with system profiling rights.' }
    try {
        & $exe @probeArguments | Tee-Object -FilePath $log
        $probeExit = $LASTEXITCODE
    }
    finally {
        wpr -stop $tracePath
        if ($LASTEXITCODE) { throw 'WPR could not save the Windows trace.' }
    }
    if ($probeExit) { throw "Benchmark failed ($probeExit). See $log." }
}
else {
    & $exe @probeArguments | Tee-Object -FilePath $log
}

if ($LASTEXITCODE) { throw "Benchmark failed ($LASTEXITCODE). See $log." }
$results = if ($panProfile) {
    @(Get-Content $log | Where-Object { $_ -match '^(frames|scrub_ticks),' -or $_ -match '^\d+,' })
} else {
    @(Get-Content $log | Where-Object { $_ -match '^(trial,|[1-4],)' })
}
$expectedLines = if ($panProfile) { 2 } else { 5 }
if ($results.Count -ne $expectedLines) { throw "Expected $($expectedLines - 1) completed result rows. See $log." }
$results | Set-Content (Join-Path $directory.FullName 'trials.csv')
if ($Trace) {
    & $TraceTool report $tracePath topN -n 30 |
        Set-Content (Join-Path $directory.FullName 'top-stacks.txt')
    if ($LASTEXITCODE) { throw "Trace report failed ($LASTEXITCODE)." }
}
