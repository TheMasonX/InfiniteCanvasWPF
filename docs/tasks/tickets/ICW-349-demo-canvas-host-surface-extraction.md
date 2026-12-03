---
id: ICW-349-demo-canvas-host-surface-extraction
author: GitHub Copilot
key: ICW-349
title: Extract demo-owned canvas host services
status: In Progress
type: Epic
priority: P2
tags:
  - icw
  - canvas
  - adapters
  - extraction
dependsOn:
  - ICW-348
related:
  - ICW-031
  - ICW-076
  - ICW-313
  - ICW-314
  - ICW-336
  - ICW-339
  - ICW-340
  - ICW-343
links:
  - docs/audits/external-production-readiness-and-reusable-viewport-integration-audit-26-12-02-23-19-00.md
  - docs/audits/audit-synthesis-production-readiness-26-12-02-23-37-25.md
  - src/InfiniteCanvas.App/MainWindow.xaml.cs
  - src/InfiniteCanvas.Controls/CanvasControl.xaml.cs
  - src/InfiniteCanvas.Core/ICanvasSceneSource.cs
  - src/InfiniteCanvas.Core/ICanvasProviderSet.cs
  - src/InfiniteCanvas.Rendering/AnnotationLabelProvider.cs
  - docs/ADR/0007-canvas-reusable-component-boundary.md
  - docs/ADR/0008-external-material-and-annotation-adapters.md
created: 2026-08-08
updated: 2026-12-02
---

# ICW-349 Extract Demo-Owned Canvas Host Services

## Summary

The demo host still owns several sample-specific canvas behaviors. The reusable
canvas boundary must receive these behaviors through interfaces and provider sets.

The first slice injects the host-owned annotation label provider set through
`CanvasControl.ProviderSet`. This slice moves retained annotation visual
ownership into the reusable control through a neutral visual provider. The
app continues to supply sample labels, colors, and tooltip text. The council
review added provider revision invalidation, hidden-layer suppression, nullable
tooltip payloads, and neutral selection lookup.

## Surface Inventory

- Scene generation and regeneration use `SampleImageGenerator` and `GeneratorOptions`.
- Tile placement and tile identity use `SampleImageTile` and `TileGridIndexLookup`.
- Background material uses `SampleImageTileSource`, `BackgroundTileMaterializer`, and tile settings.
- Annotation data uses `SampleAnnotation`, `AnnotationGenerator`, and the spatial index.
- Annotation labels use the injected provider set and provider-owned priority and text.
- Annotation boxes and selection outlines use sample colors and WPF overlay state.
- Annotation tooltips and feature rows use `AnnotationFeaturePresenter` and `GetFeatureDisplayItems`.
- Defect imagery and pixelometer reads use sample tile payload and defect sampling rules.
- Tile-grid lines use sample tile bounds and camera projection.
- Zoom presets, fit policies, camera clamping, and scene bounds use demo scene assumptions.
- Layer revisions, render identity, and frame publication use host-owned material state.

## Existing Task Mapping

- Scene generation and regeneration map to ICW-022 and ICW-312.
- Tile placement and stable tile identity map to ICW-339 and ICW-340.
- Background material and mip requests map to ICW-076, ICW-150, and ICW-346.
- Typed annotation data and feature presentation map to ICW-031 and ICW-080.
- Annotation labels map to ICW-348.
- Annotation boxes and selection outlines map to ICW-007, ICW-314, and ICW-347.
- Annotation tooltips map to ICW-101 and ICW-314.
- Defect imagery and pixelometer reads map to ICW-008, ICW-020, ICW-035, and ICW-346.
- Tile-grid lines map to ICW-040, ICW-326, and ICW-346.
- Camera presets and fit policy map to ICW-013, ICW-308, and ICW-311.
- Layer revisions and frame identity map to ICW-339, ICW-340, and ICW-342.
- External material and annotation adapter contracts map to ICW-337 and ICW-343.

## New Follow-up Slices

- Define a neutral annotation visual provider for box style, selection style, and tooltip content.
- Move retained annotation visual creation, pooling, and selection animation into `CanvasControl`.
- Keep sample annotation conversion and feature formatting in the app provider.
- Define a tile geometry and grid provider that returns world bounds and stable tile identity.
- Define a resident pixel and defect inspection service without sample tile downcasts.
- Move sample scene generation and spatial-index construction behind a host scene adapter.
- Move zoom presets and fit policy behind a host camera policy service.
- Move layer revision and frame identity assembly behind a host frame-plan service.

## Acceptance Criteria

- `CanvasControl` depends only on Core contracts and host-provided provider sets.
- The reusable canvas does not reference `SampleImageTile`, `SampleAnnotation`, or sample generators.
- The reusable canvas owns WPF annotation visual lifetime and does not cast `ICanvasItem` to a sample type.
- Each listed demo-owned surface has one implementation task or an explicit existing-task link.
- The app remains the owner of sample data, sample display names, and sample formatting.
- Provider replacement works without changing the reusable canvas assembly.

## Validation

- Command: `dotnet test tests/InfiniteCanvas.Tests/InfiniteCanvas.Tests.csproj --configuration Release`.
- Command: `dotnet test tests/InfiniteCanvas.Windows.Tests/InfiniteCanvas.Windows.Tests.csproj --configuration Release`.
- Command: `dotnet build src/InfiniteCanvas.App/InfiniteCanvas.App.csproj --configuration Release`.
- Command: `pwsh -NoProfile -File scripts/Validate-TaskTracker.ps1 -Path docs/tasks`.

## Findings

- The current host owns the listed behavior in `MainWindow.xaml.cs`.
- Existing ADR-0007 and ADR-0008 define the target boundary and several linked slices.
- ICW-348 injects annotation label providers through `CanvasControl.ProviderSet`.
- The current host still owns retained annotation WPF elements and skips non-sample items.
- The council review found stale provider output, hidden-layer visual work, optional-tooltip representation, and sample-specific selection lookup. The follow-up fixes address these findings.

## Next Step

The neutral annotation visual provider slice is complete after the council fixes. Run
the full Core and Windows suites, validate the task tracker, then extract tile
geometry and grid composition under the linked extraction tasks.

## Boundary Wording Review, 2026-12-02

The acceptance criterion says `CanvasControl` depends only on Core contracts and provider sets. The Controls project also references ViewModels. The boundary test allows Core and ViewModels, but rejects App, Rendering, and Spatial references.

Resolve this wording against ADR-0007 before closing this task. Do not remove the ViewModels reference without an approved architecture decision.

## Related Tasks

- ICW-337 coordinates external viewport readiness.
- ICW-341 proves external host parity after the provider boundary is complete.