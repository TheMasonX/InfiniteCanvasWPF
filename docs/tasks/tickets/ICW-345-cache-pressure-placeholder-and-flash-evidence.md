---
id: ICW-345-cache-pressure-placeholder-and-flash-evidence
author: Copilot
key: ICW-345
title: Investigate cache-pressure placeholder stalls and flashing
status: In Review
type: Bug
priority: P0
tags:
  - profiling
  - rendering
  - tile-cache
  - cancellation
  - wpf
dependsOn: []
related:
  - ICW-064
  - ICW-076
  - ICW-144
  - ICW-P0-BUFFER-REUSE-SYNC
links:
  - src/InfiniteCanvas.Rendering/BackgroundTileMaterializer.cs
  - src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs
  - src/InfiniteCanvas.App/MainWindow.xaml.cs
  - docs/audits/infinitecanvaswpf-fast-scroll-profiling-evidence-26-08-08.md
  - artifacts/diagsessions/ScrollingReport20260808-1419.diagsession
  - artifacts/diagsessions/ScrollingReport_Mem20260808-1433.diagsession
  - docs/tasks/tickets/ICW-064-tile-cache-capacity-and-materialization-metrics.md
created: 2026-08-08
updated: 2026-08-08
---

## Summary

At approximately 4 GiB of tile cache use, rapid navigation shows stutter, black flashing, and unresolved or disappearing placeholder tiles. The report differs between screen capture and uncaptured runs, so the investigation must separate compositor timing from cache admission and cancellation behavior.

## Scope

- Inspect the raw application log at `%LOCALAPPDATA%/InfiniteCanvas/logs/infinitecanvas-20260808.log`.
- Correlate `FrameDiag`, coordinator cancellation, cache admission, eviction, and materializer completion events.
- Inspect `BackgroundTileMaterializer`, `TileWorkCoordinator`, frame-buffer handoff, and stale completion guards.
- Add live cache usage and terminal-work counters to `FrameDiag`.
- Add deterministic tests for claimant cancellation and same-key replacement work.
- Preserve matched Release, revision, cache state, viewport, zoom, display, and debugger metadata for any capture.

## Acceptance Criteria

- Identify whether visible requests fail because the cache is full of pinned entries.
- Identify whether cancellation, stale completion, or a lost retry state leaves placeholders unresolved.
- Identify whether black flashing requires compositor or buffer-handoff evidence.
- Keep observations, inferences, and open hypotheses separate.
- Preserve the raw capture and create a normalized export when repeated comparison requires one.

## Validation

- Command: `pwsh -NoProfile -File scripts/Validate-TaskTracker.ps1 -Path docs/tasks`
- Command: `dotnet test tests/InfiniteCanvas.Tests/InfiniteCanvas.Tests.csproj --configuration Release --no-restore`
- Command: `dotnet test tests/InfiniteCanvas.Windows.Tests/InfiniteCanvas.Windows.Tests.csproj --configuration Release --no-restore`
- Command: `dotnet build src/InfiniteCanvas.App/InfiniteCanvas.App.csproj --configuration Release --no-restore`
- Result: Focused queued-cancellation regression test, Core tests 218/218, Windows tests 38/38, App Release build, task tracker validation with 236 task files validated and 5 legacy markdown files skipped, and git diff check pass.

## Notes

### 2026-08-08 profiling evidence

The supplied CPU and memory profiles are preserved under `artifacts/diagsessions/`.
The memory profile ran much slower and covered less navigation, so the captures are not a matched A/B result.
The CPU profile identifies FastNoise generation as the largest user-code cost.
The memory profile identifies byte arrays, annotation feature closures, and strings as the largest allocation groups.

The same-day application log reaches the 4 GiB cache budget with hundreds of materializer in-flight variants, thousands of evictions, and low coordinator queue depth.
The log shows continued completions and no admission rejection in the extracted high-pressure records.

Source review found that queued coordinator cancellation disposed the coordinator reservation but did not invoke the materializer work-level failure callback.
That callback releases the materializer reservation.
The implementation now dispatches both queued-cancellation callbacks after releasing the coordinator lock.
The new `QueuedCancellation_ReleasesMaterializerReservation` regression test passes.
The full Core and Windows test suites and the App Release build pass after the fix.

The full evidence report is `docs/audits/infinitecanvaswpf-fast-scroll-profiling-evidence-26-08-08.md`.

Observed local metadata: revision `4a99aeaa705b94c062499b66ad3cabd3c4210f38`, Release-oriented app history, .NET SDK `10.0.302`, Windows `10.0.19045`. The current log contains `FrameDiag` records with a 4,294,967,296 byte budget and coordinator completion counts, but the active materializer has no dedicated admission-rejection diagnostic.

Confirmed defect: claimant cancellation can stop a coordinator worker after the materializer has reserved bytes. The claimant callback is gone before worker termination, so the reservation remains in flight. A cancel-and-re-request can then admit replacement work while both attempts share one materializer key. The old terminal callback can release the replacement reservation, leaving a resident payload with an undercounted `UsedBytes` value. The fix assigns an attempt identity and activates replacement ownership only when the coordinator admits a new work item.

Inference: the active materializer returns `false` when all eviction candidates are pinned, leaving the placeholder in place for that frame. The next frame retries the request, so this alone does not prove a permanent stuck state.

New evidence: `FrameDiag` now reports current cache bytes, maximum bytes, resident variants, in-flight variants, admission rejections, evictions, stale completions, and cancellations. The existing raw log cannot reconstruct these fields because it records the configured budget only.

Open hypothesis: the cache defect explains unresolved or disappearing placeholders. The black flashing path remains unproven because screen capture changes timing and the existing frame-buffer fence fixed an earlier black-band race. A matched uncaptured run with the new cache diagnostics and a profiler capture is required to distinguish cache starvation from compositor sampling.

## Related Tasks

- ICW-064 defines placeholder behavior when admission cannot evict a pinned entry.
- ICW-076 owns the active source-neutral materializer path.
- ICW-144 defines fast-scroll diagnostic and benchmark evidence.
- ICW-P0-BUFFER-REUSE-SYNC records the prior compositor handoff failure mode.

## Implementation Evidence

- `BackgroundTileMaterializer` tracks a unique attempt ID for each coordinator work item.
- `TileWorkCoordinator` exposes work-level admission, completion, and failure callbacks that remain available after claimant removal.
- Work-level callbacks own cache state. Claimant callbacks only receive completion or failure notifications.
- `FrameDiag` reports live cache state instead of only the configured budget.