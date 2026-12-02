---
id: ICW-356
author: Copilot
key: ICW-356
title: Make the selection animation cover the full annotation box and render above other annotations
status: Done
type: Improvement
priority: P1
tags:
  - selection
  - annotation
  - overlay
  - rendering
  - z-order
dependsOn: []
related:
  - ICW-007
  - ICW-314
links:
  - docs/tasks/active-tasks.md
  - docs/requirements/functional-requirements-and-invariants.md
  - src/InfiniteCanvas.Controls/CanvasControl.xaml.cs
  - tests/InfiniteCanvas.Tests/AnnotationOverlayPoolingWiringTests.cs
created: 2026-08-23
updated: 2026-08-23
---

# ICW-356 - Make the selection animation cover the full annotation box and render above other annotations

## Summary

Ensure the selected annotation's animated outline spans the full visible box and remains visually above every other annotation overlay. This keeps the active selection prominent while preserving the per-annotation visual layering and animation continuity.

## Scope

- Selection overlay and highlight rendering in the annotation layer.
- Edge ordering and z-order during overlay composition.
- Animation lifecycle and retention for selected annotation visuals.
- Interaction with label, box, and defect overlay rendering.

## Acceptance Criteria

- The selection highlight wraps the full annotation box, not just a partial or cropped outline.
- The active selection visually sits above all other annotation overlays.
- The animation remains stable across re-renders and pan/zoom updates.
- Selected annotations do not lose their highlight when nearby objects update or re-order.
- The implementation preserves the retained overlay model and does not regress runtime performance for normal annotation scenes.

## Validation

- Command: `dotnet test tests/InfiniteCanvas.Windows.Tests/InfiniteCanvas.Windows.Tests.csproj --configuration Release --no-restore --filter FullyQualifiedName~CanvasControlConsumerHostTests`
- Result: The focused STA consumer-host suite passes 21/21. It verifies projected outline dimensions, maximum z-index, retained visuals across equivalent frames and nearby reordering, and animation cleanup after deselection and removal. The source wiring test remains passing.

## Notes

- This task should be implemented as a rendering-order fix first, before any broader animation redesign.
- Keep the selection animation consistent with the existing retained overlay and pooled visual model.
- The selected annotation should not be masked by nearby annotation layers or label surfaces.
- The retained selected element uses the projected annotation dimensions and a maximum canvas z-index.
- The selected outline clears its animation when the selection is cleared or the item leaves the displayed set.

## Related Tasks

- ICW-007
- ICW-314
- ICW-355
