---
id: ICW-314-canvas-selection-and-tooltip-ownership
author: Copilot
key: ICW-314
title: Move selection and tooltip hover into the canvas control
status: Done
type: Story
priority: P2
tags:
  - canvas
  - selection
  - tooltip
  - library-extraction
dependsOn:
  - ICW-312
  - ICW-031
related:
  - ADR-0007
  - ICW-101
  - ICW-315
links:
  - src/InfiniteCanvas.App/MainWindow.xaml.cs
  - docs/ADR/0007-canvas-reusable-component-boundary.md
  - docs/audits/canvas-data-source-abstraction-council-review-26-08-04.md
created: 2026-08-04
updated: 2026-08-10
---

# ICW-314-canvas-selection-and-tooltip-ownership

## Summary

User requirement: the canvas control must be responsible for object selection and tooltip hovers.

CanvasControl now owns host-neutral hit testing, selection notifications, tooltip registration, and frame-boundary tooltip cleanup. MainWindow still projects the selected item into application-specific feature and status views, so this task is complete for control ownership but does not remove all sample-specific host presentation.

## Audit Synthesis Scope Note (2026-08-04)

- Item-query authority: ICW-314 consumes `QueryVisible`. The duplicate-authority decision (finding F-001, gated in ICW-316A) must precede hit-testing. Record as a soft dependency.
- `SceneChanged` is declared and raised but has no subscriber; decide event-vs-polling within this ticket's scope (finding C2-031).
- Item identity and instance lifetime across scene revisions are undefined and must be designed before selection migrates (finding C1-026).

## Current-State Review Note (2026-08-10)

- Wave W and Wave X delivered control-owned selection, tooltip registration, and detached-frame cleanup.
- The older 2026-08-06 note below is historical. It correctly described the pre-implementation state, but it must not be used as current evidence.
- Remaining application-specific selection projection belongs to the host boundary and is not a missing CanvasControl ownership gate.

## Audit Synthesis Scope Note (2026-08-06)

Verified at HEAD c552830 (Wave H landed). This ticket is the next functional slice on the ADR-0007 path to a reusable web-inspection viewport. State of the code:

- `ICanvasItem` exposes only `Id` + `Bounds` (`src/InfiniteCanvas.Core/ICanvasItem.cs`); its own doc comment says ICW-314 extends it with interaction members. The contract must grow (hit testing, tooltip payload, visual template) before selection/tooltip move honestly.
- Historical state before Wave W: `MainWindow` owned selection state, tooltip creation, and selection writeback. Current control ownership supersedes that observation. MainWindow still owns application-specific selected-item projection.
- Assembly extraction (ICW-316) and interaction ownership (this ticket) are orthogonal; extraction landed, this ticket remains the behavioral slice.
- Scope wording should read: "Move selection and tooltip hover into `CanvasControl`, extend `ICanvasItem` with the interaction payloads needed for hit testing and tooltip rendering, and keep `CanvasViewModel` only as the bridge until the control owns the full interaction path."
- Council 2026-08-04: tooltip half waits on ICW-031 (typed metrics).

## Scope

- Define a host-neutral tooltip registration value at the control boundary.
- Keep selection state and hit testing in the canvas control.
- Attach lazy tooltips through the canvas control and clear them at frame boundaries.
- Keep visual creation in the host because item colors and labels remain application-specific.
- Expose selection changes to the host through the existing event.

## Acceptance Criteria

- Canvas selection, hit testing, tooltip registration, and cleanup do not reference `SampleAnnotation`.
- The control owns tooltip attachment and removes stale tooltip registrations before a new frame.
- A host visual with no tooltip payload remains valid and has no tooltip.
- The host receives selection notifications and supplies item visuals.
- The host may project the selected neutral item into application-specific feature views without transferring control ownership back to the host.
- The app builds and the full core test suite passes.

## Validation

- Command: `dotnet build src/InfiniteCanvas.App/InfiniteCanvas.App.csproj --configuration Release`
- Command: `dotnet test tests/InfiniteCanvas.Tests/InfiniteCanvas.Tests.csproj --configuration Release`

## Notes

- Depends on the data source abstraction (ICW-312), which defines how the canvas receives items.
- Wave V completed ICW-031 typed metrics. The host passes formatted tooltip text through the control registration API.
- `ICanvasItem` remains the stable Id and Bounds contract. The control does not depend on `SampleAnnotation` or rendering types.
- The view model stores the visible item list as `IReadOnlyList<ICanvasItem>` so the control can hit-test; the control owns tooltip attachment for host-created visuals.
- Wave W moved tooltip creation and frame cleanup into CanvasControl.
- Wave X closes the direct-detach cleanup gap in DetachFrameShell and adds consumer-host coverage.
- Full council report: docs/audits/canvas-data-source-abstraction-council-review-26-08-04.md.

## Related Tasks

- ICW-312 (data source abstraction)
- ADR-0007 (component boundary)
