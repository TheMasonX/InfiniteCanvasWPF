---
id: ICW-343
author: Copilot
key: ICW-343
title: Extract sample data and define external material and annotation adapters
status: In Progress
type: Story
priority: P0
tags:
  - external-viewport
  - source-agnostic
  - annotations
  - sample-data
  - adapters
dependsOn:
  - ICW-076
  - ICW-339
  - ICW-340
related:
  - ICW-337
  - ICW-341
links:
  - docs/ADR/0005-source-agnostic-background-tile-mips.md
  - docs/ADR/0007-canvas-reusable-component-boundary.md
  - docs/ADR/0008-external-material-and-annotation-adapters.md
  - docs/requirements/functional-requirements-and-invariants.md
  - src/InfiniteCanvas.Rendering/BackgroundTileContracts.cs
  - src/InfiniteCanvas.Rendering/SampleImageGenerator.cs
  - src/InfiniteCanvas.Rendering/SampleImageTile.cs
  - src/InfiniteCanvas.Rendering/SampleImageTileSource.cs
  - src/InfiniteCanvas.App/MainWindow.xaml.cs
created: 2026-08-08
updated: 2026-12-03
---

## Summary

Move random sample data behind an application or test adapter.
Define neutral material and annotation inputs for external hosts.

The current source-neutral tile cache is a partial boundary.
The active raster path still accepts sample tiles and sample annotations.

## Scope

- Remove sample tile and sample annotation ownership from reusable rendering contracts.
- Keep deterministic sample generation in the demo application or a test fixture.
- Let an external tile adapter provide arbitrary world bounds and a `Priority` value.
- Draw higher-priority tiles on top of lower-priority tiles.
- Draw the higher tile ID on top when priorities tie.
- Keep camera geometry, physical offsets, and fields of view outside the canvas contract.
- Let an annotation adapter map defects, markers, regions, and other host objects to neutral render information.
- Carry annotation kind, identity, bounds, order, style, label policy, tooltip data, and optional image data through the frame boundary.
- Keep external domain types outside `InfiniteCanvas.Core`, `InfiniteCanvas.Controls`, and source-neutral rendering contracts.

## Acceptance Criteria

- The reusable canvas and raster contracts contain no `SampleImageTile`, `SampleAnnotation`, or random-data generator dependency.
- The demo application and test fixtures still create deterministic sample tiles and annotations with explicit seeds.
- An external tile source can supply several tiles with arbitrary positions and overlap.
- Higher `Priority` draws on top, independent of input list order.
- Equal `Priority` draws the higher tile ID on top, independent of input list order.
- A consumer-host test proves that camera geometry stays inside the source adapter.
- One neutral annotation adapter can expose at least defect, marker, and region inputs without generic application types in Core.
- Annotation settings support type visibility, style, label policy, and draw order.
- The accepted frame carries tile composition metadata and annotation settings with the same identity and revision rules.
- A consumer-host test uses external adapter data and does not call `SampleImageGenerator` from the reusable control path.
- Deterministic sample tests retain pixel, geometry, and annotation parity coverage after extraction.

## Validation

- Command: `dotnet test tests/InfiniteCanvas.Tests/InfiniteCanvas.Tests.csproj --configuration Release`; `dotnet test tests/InfiniteCanvas.Windows.Tests/InfiniteCanvas.Windows.Tests.csproj --configuration Release`; `dotnet build src/InfiniteCanvas.App/InfiniteCanvas.App.csproj --configuration Release`; `pwsh -NoProfile -File scripts/Validate-TaskTracker.ps1 -Path docs/tasks`
- Result: Source-neutral tile priority and deterministic back-to-front ordering are implemented. Focused Core contract tests pass 3/3, and focused Windows compositor tests pass 20/20. Heterogeneous annotation adapters and sample-data extraction remain open.

## Notes

ICW-076 owns tile materialization and full cache identity.
ICW-340 owns atomic layer publication.
This task owns the adapter boundary and removal of sample-data ownership from reusable paths.
ADR-0008 records the proposed boundary and the open API shape.

## Related Tasks

- ICW-076
- ICW-337
- ICW-339
- ICW-340
- ICW-341

## Audit Synthesis Update, 2026-08-22

Add neutral host fixtures for arbitrary tile bounds, reversed input order, priority ordering, equal-priority tile-ID tie breaking, and source-session separation.
Add one adapter fixture for defect, marker, and region data without reusable references to sample types.
Keep camera geometry and sample generation outside reusable contracts.

Record the approved minimum layer matrix before adding richer layer contracts.

The 2026-08-23 test slice consumes neutral `ICanvasItem` and `ICanvasSceneSource` fixtures.
It does not yet prove material or annotation adapter isolation.

## Pixel-format and precision boundary, 2026-12-03

The encoded TIFF/PNG adapter currently normalizes decoded imagery to Gray8 before creating `BackgroundTilePayload`; the payload contract and `CanvasPixelSample` are byte/Gray8-specific. The new TIFF compositor fixture validates that narrow contract only.

Before expanding adapters, approve the first consumer's required formats and pixel-probe semantics. If Gray8 is the accepted v1 limit, reject unsupported input explicitly and document that limit. If Gray16, RGB/BGRA, multiple channels, or floating-point imagery are required, define format, channel count, stride, orientation, color space, numeric range, and raw/display sample semantics while preserving source precision in the shared cache. Per-view display mapping must not rewrite or duplicate shared raw material.



## External audit reconciliation, 2026-12-06

The uploaded Round 6 audit confirms the demo host constructs each pane's slit/edge overlays from the same `_materialReports`. This is expected for the current shared sample source, but does not prove source-specific overlay behavior. Add a provider/report binding associated with the pane's scene-source/session seam only if heterogeneous-source consumers require it; add a two-source fixture that proves no overlay/report cross-contamination. Do not introduce a generic plugin registry.

Link the RGB/colormap proposal ICW-395/396/397/401/404. The high-level feature direction is recorded, but supported formats, precision, alpha, color profile and RGB colormap semantics remain unresolved. ICW-396 is the decision gate; shared raw payloads must remain independent of per-view display mapping.
