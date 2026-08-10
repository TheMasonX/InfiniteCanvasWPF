---
id: ICW-350-coordinator-and-cache-summary-log-flooding
author: Copilot
key: ICW-350
title: Reduce tile-coordinator and cache-summary log flooding
status: Done
type: Improvement
priority: P2
tags:
  - logging
  - diagnostics
  - tile-coordinator
  - cache
dependsOn: []
related:
  - ICW-142
  - ICW-143
  - ICW-146
  - ICW-205
links:
  - src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs
  - src/InfiniteCanvas.App/MainWindow.xaml.cs
  - src/InfiniteCanvas.App/Logging/SerilogHost.cs
created: 2026-08-09
updated: 2026-08-09
---

# ICW-350 - Reduce tile-coordinator and cache-summary log flooding

## Summary

A zoomed-out session floods the Serilog log with per-tile coordinator events and an identical per-frame cache summary. The Debug-configured file sink writes hundreds of `CoordReq START`, `CoordReq QUEUE`, `Coord START`, `Coord COMPLETE`, and `Coord CANCEL` lines per viewport change, plus one identical `Cache summary` line per rendered frame.

## Scope

- `src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs`: per-tile event log levels.
- `src/InfiniteCanvas.App/MainWindow.xaml.cs`: `UpdateCacheStatus` debug log throttling.
- `src/InfiniteCanvas.App/Logging/SerilogHost.cs`: sink configuration remains unchanged.

## Acceptance Criteria

- A static viewport writes at most one `Cache summary` debug line until the summary or visible background count changes.
- Per-tile coordinator events log at Verbose only: `CoordReq COALESCE`, `CoordReq START`, `CoordReq QUEUE`, `Coord START`, `Coord COMPLETE`, and both `Coord CANCEL` sites.
- In-flight cancellation and orphaned-work batch cancellation log at Debug or below.
- Actionable events stay visible: `CoordReq REJECTED` stays Warning, `Coord FAILED` stays Error, `Coord CancelAll` stays Information.
- Normal Debug-configured runs no longer flood, while Verbose configuration restores full per-tile detail.

## Validation

- Command: `dotnet build InfiniteCanvasWPF.slnx --configuration Release`
- Command: `dotnet test tests/InfiniteCanvas.Tests/InfiniteCanvas.Tests.csproj --configuration Release`
- Command: `dotnet test tests/InfiniteCanvas.Windows.Tests/InfiniteCanvas.Windows.Tests.csproj --configuration Release`
- Command: `pwsh -NoProfile -File scripts/Validate-TaskTracker.ps1 -Path docs/tasks`
- Result: Solution Release build passes. Core tests pass, 229 of 229. Windows tests pass, 40 of 40. Tracker validation passes, 241 task files validated and 5 legacy files skipped.

## Notes

- SerilogHost uses `MinimumLevel.Debug`, so Verbose per-tile events remain silent by default.
- A future task can add a configurable minimum level or a diagnostics verbosity toggle if deeper runtime tracing is needed.
- The coordinator keeps one aggregate `Coord RemoveAllClaimants` Debug line and one `Coord CancelAll` Information line per operation, so batch cancellation remains traceable.

## Related Tasks

- ICW-142
- ICW-143
- ICW-146
