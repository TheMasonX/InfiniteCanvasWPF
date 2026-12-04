---
id: ICW-393-relative-zoom-floor-tolerance
key: ICW-393
title: Make zoom-floor scale comparison relative to the active scale
status: Done
type: Bug
priority: P3
tags:
  - camera
  - zoom
  - numeric-invariants
dependsOn: []
related:
  - ICW-389
  - ICW-386
links:
  - src/InfiniteCanvas.ViewModels/CanvasViewModel.cs
  - src/InfiniteCanvas.Core/CameraTransform.cs
  - tests/InfiniteCanvas.Tests/CanvasViewModelTests.cs
  - docs/audits/infinitecanvaswpf-external-audit-validation-audit-26-12-04-00-25-00.md
created: 2026-12-04
updated: 2026-12-04
---

# ICW-393 — Make zoom-floor scale comparison relative to the active scale

## Summary

ApplyZoomFloor uses an absolute 0.0001 difference to decide whether X and Y scales are effectively uniform. At the supported very small scales, values differing by an order of magnitude can pass this equality test. The uniform branch can then leave one axis below its independently computed minimum.

This is a distinct numerical policy issue from ICW-389, which covers non-finite transform arithmetic.

## Scope

- Replace the absolute uniformity threshold with scale-relative comparison or remove the branch if the same result can be derived without it.
- Preserve the intentional axis-clamp and uniform-recovery behavior.
- Use the actual per-axis floor constraints when calculating the correction.
- Keep the tolerance named and documented.

## Acceptance Criteria

- A regression with scales around 1e-5 that differ by 10x never leaves either axis below its floor.
- Values near the relative-tolerance boundary behave deterministically.
- Existing uniform-recovery and anisotropic zoom tests remain green.
- No unintended camera anchoring or aspect-ratio behavior change is introduced.

## Evidence

CanvasViewModel.ApplyZoomFloor branches on Math.Abs(currentScaleX - currentScaleY) <= 0.0001. The threshold is absolute and is larger than the active scale values in the extreme zoom-out range allowed by CameraTransform.

See T-09 in the linked audit.

## Implementation evidence

The zoom floor uses a relative scale comparison. A regression test proves that two small scales with a tenfold ratio receive independent correction.

Keep the long strip regression.
