---
id: ICW-380-viewport-and-area-image-export
author: Copilot
key: ICW-380
title: Export viewport captures and detailed area images
status: Proposed
type: Story
priority: P2
tags:
  - export
  - viewport
  - image-output
  - sample-library
dependsOn: []
related:
  - ICW-076
  - ICW-112
  - ICW-337
  - ICW-341
links:
  - src/InfiniteCanvas.App/MainWindow.xaml
  - src/InfiniteCanvas.App/MainWindow.xaml.cs
  - src/InfiniteCanvas.Controls/CanvasFrame.cs
  - src/InfiniteCanvas.Rendering/ZeroCopyBitmapFactory.Windows.cs
  - src/InfiniteCanvas.Rendering/TileCacheDiagnosticsExporter.cs
  - docs/requirements/functional-requirements-and-invariants.md
  - docs/tasks/tickets/ICW-076-background-tile-mip-levels.md
  - docs/tasks/tickets/ICW-112-tilecache-diagnostics-snapshot.md
  - docs/tasks/tickets/ICW-341-external-host-parity-and-runtime-stress.md
created: 2026-12-03
updated: 2026-12-03
---

# ICW-380 - Export viewport captures and detailed area images

## Summary

The app needs two export modes. Viewport export captures the current view with visible overlays at screen resolution. Area export renders a selected area from detailed tiles with the underlay background at 1:1 scale for sample-library use.

## Scope

- Add a viewport capture mode with visible overlays.
- Add an area image mode with detailed tile content and the underlay background.
- Keep viewport resolution separate from the area image scale.
- Define output file handling and any sample-library integration.

## Acceptance Criteria

- Viewport export matches the viewport screen dimensions and includes visible overlays.
- Area export accepts explicit world bounds and renders detailed tiles over the underlay background.
- Area export uses a defined 1:1 mapping that does not depend on the current viewport zoom.
- Export leaves the active viewport unchanged.
- Tests verify viewport dimensions and overlays, plus area bounds, scale, and underlay output.

## Validation

- Command: `dotnet test tests/InfiniteCanvas.Windows.Tests/InfiniteCanvas.Windows.Tests.csproj --configuration Release --filter "FullyQualifiedName~ViewportExportTests|FullyQualifiedName~AreaImageExportTests"`
- Result: Not run. This ticket records a new requirement.

## Notes

- Define whether screen resolution means device pixels or WPF device-independent pixels.
- Define which source pixel or world unit maps to one output pixel at 1:1 scale.
- Define whether area exports include overlays.
- Define the output format and whether users save files directly or add images to a sample library.
- Keep export output tied to one scene or frame revision.

## Related Tasks

- ICW-076
- ICW-112
- ICW-337
- ICW-341
