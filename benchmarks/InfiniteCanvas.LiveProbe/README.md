# Live viewport profiling

Run this benchmark from an interactive Windows desktop. The fixture opens the WPF demo with three maps and writes its own settings in the run directory.

```powershell
pwsh -NoProfile -File scripts/Run-LiveViewportProfile.ps1
dotnet tool install dotnet-trace --tool-path obj/profile-tools
pwsh -NoProfile -File scripts/Run-LiveViewportProfile.ps1 -Trace -TraceTool ./obj/profile-tools/dotnet-trace.exe
```

Use `-Rows 8192` for 16,384 tiles per source. The default is 1,024 rows and 2,048 tiles. Each run warms the first map, enables live acquisition, and pans the first map as the second switches to four distinct cold feeds. Keep the display scale, desktop layout, and background load consistent across comparisons.

The runner creates a timestamped directory under `obj/live-profile`. It records the revision, fixture size, four trial rows, and raw console output. The trace run also records sampled managed thread stacks, GC events, and allocation samples. Open `profile.speedscope.json` for thread stacks or the original `profile.nettrace` in PerfView for GC and allocation analysis.

The trial CSV measures process CPU time and cumulative managed bytes allocated over each trial. Private bytes and working set are point samples at trial end. The dispatcher heartbeat measures input-priority timer gaps. Frame timing ends at WPF control publication. Use detached runs for timing comparisons. The managed stack trace includes blocked threads and the startup phase. A separate presentation trace is required to measure display cadence.

## Complete-frame anchor pan

Use `-AnchorPan` to run one viewport over the 4-column long-material fixture. The default fixture dimensions are 8192 × 4096 pixels per tile with 16 defects per tile. Set `-Rows 4096` to match the large scrolling reproduction. The probe measures complete frame gaps, world travel, process CPU, allocations, and memory.

```powershell
pwsh -NoProfile -File scripts/Run-LiveViewportProfile.ps1 -AnchorPan -Rows 4096 -Workers 4 -DurationSeconds 30
```

Use `-Trace` to collect managed stacks and GC events during the same pan. Use `-Workers 2` for a matched concurrency comparison. The runner saves its fixture and results under `obj/live-profile`.

## Pointer pan and scrollbar scrub

Use `-PointerPan` to send an 8 ms stream of left-drag deltas through the control's input path. It records complete-frame gaps, dispatcher heartbeat gaps, world travel, CPU, allocations, and memory. Use `-ScrollbarScrub` to move the thumb across the full material range. The control coalesces thumb positions while a complete frame renders, publishes the latest target as the thumb moves, and records complete frames during the scrub plus release-to-settled latency.

```powershell
pwsh -NoProfile -File scripts/Run-LiveViewportProfile.ps1 -PointerPan -Rows 4096 -Workers 4 -DurationSeconds 30
pwsh -NoProfile -File scripts/Run-LiveViewportProfile.ps1 -ScrollbarScrub -Rows 4096 -Workers 4 -DurationSeconds 30
```

Both use the same 4-column, 8192 × 4096 tile fixture as the anchor-pan profile. Keep display size, zoom, and worker count consistent when comparing results.

From an elevated Windows terminal with system profiling rights, use the built-in Windows Performance Recorder:

```powershell
pwsh -NoProfile -File scripts/Run-LiveViewportProfile.ps1 -WindowsTrace
```

This mode records CPU, GPU, and desktop composition events in `presentation.etl`. Open it in Windows Performance Analyzer and compare CPU thread activity, GPU engine usage, and DWM activity around the scrolling workload. Run WPR and EventPipe in separate passes. No additional profiler is needed to capture the ETL.

## SIMD raster benchmarks

Run the two benchmarks in fresh processes. The AVX2 switch affects only the launched runtime. Both workloads use the same inputs in each process.

```powershell
dotnet build benchmarks/InfiniteCanvas.LiveProbe -c Release -o obj/simd-probe
$probe = './obj/simd-probe/InfiniteCanvas.LiveProbe.exe'
$previousAvx2 = $env:DOTNET_EnableAVX2
try {
    foreach ($mode in '0', '1', '1', '0') {
        $env:DOTNET_EnableAVX2 = $mode
        & $probe --simd
    }
}
finally {
    $env:DOTNET_EnableAVX2 = $previousAvx2
}
```

The probe checks the detected instruction set and reports median and p95 over 60 samples after 15 warmup draws. Aligned interpolation measures a 1921 × 1080 frozen bitmap at a fractional row offset. Box reduction measures an odd-sized 3843 × 2161 Gray8 image, including its right and bottom edges.
