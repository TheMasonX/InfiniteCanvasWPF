---
id: ICW-346-background-display-gating-tile-grid-and-pixelometer-mip
author: Copilot
key: ICW-346
title: Gate hidden background work and expose selected tile mip state
status: In Review
type: Bug
priority: P1
tags:
  - rendering
  - background-tiles
  - viewport-culling
  - layer-visibility
  - pixelometer
dependsOn: []
related:
  - ICW-073
  - ICW-143
  - ICW-150
  - ICW-205
  - ICW-076
links:
  - src/InfiniteCanvas.App/MainWindow.xaml
  - src/InfiniteCanvas.App/MainWindow.xaml.cs
  - src/InfiniteCanvas.Core/CanvasUserSettings.cs
  - src/InfiniteCanvas.Rendering/BackgroundTileMaterializer.cs
  - docs/requirements/functional-requirements-and-invariants.md
created: 2026-08-08
updated: 2026-08-08
---

## Summary

The render path requests background tile payloads even when background imagery is hidden. The tile-grid overlay has no independent visibility setting. The pixelometer selects a camera mip but the scene-source read path always requests and reports mip 0.

## Scope

- Gate background interest publication and materializer requests on background-image visibility.
- Cancel stale background work when the background layer becomes hidden.
- Add persisted tile-grid visibility with a separate display-panel checkbox.
- Report the camera-selected mip and actual resident fallback mip in pixelometer output.
- Preserve non-blocking resident-only pixelometer reads.

## Acceptance Criteria

- Hidden background imagery publishes an empty background interest set and does not admit new background work.
- Existing background work loses its interest when the layer becomes hidden and can be re-requested when the layer becomes visible.
- The tile-grid overlay can be hidden, shown again, and persisted independently from annotation boxes.
- Pixelometer output reports the selected mip or the actual closest resident fallback mip, with canonical dimensions.
- Pixelometer reads never start tile generation.

## Validation

- Command: `dotnet test tests/InfiniteCanvas.Tests/InfiniteCanvas.Tests.csproj --configuration Release --no-restore`
- Command: `dotnet test tests/InfiniteCanvas.Windows.Tests/InfiniteCanvas.Windows.Tests.csproj --configuration Release --no-restore`
- Command: `dotnet build src/InfiniteCanvas.App/InfiniteCanvas.App.csproj --configuration Release --no-restore`
- Command: `pwsh -NoProfile -File scripts/Validate-TaskTracker.ps1 -Path docs/tasks`
- Result: Core tests pass, 256 of 256. Windows tests pass, 11 of 11. App Release build passes. Tracker validation passes, 236 task files validated and 5 legacy files skipped.

## Notes

The render path publishes an empty background interest set and skips materializer requests when background imagery is hidden. The visibility handler cancels existing coordinator work. The existing `ShowBoxes` setting controls annotation rectangles, so tile-grid visibility uses a separate setting. The pixelometer uses the requested mip and reports the closest resident payload mip without generation.

## Related Tasks

- ICW-073 defines independent display-layer settings.
- ICW-143 and ICW-205 define viewport interest and cancellation behavior.
- ICW-150 and ICW-076 define mip-aware materialization and resident fallback.
