---
id: ICW-389-camera-transform-finite-state
key: ICW-389
title: Preserve finite camera state when transform arithmetic overflows
status: Done
type: Bug
priority: P2
tags:
  - icw
  - core
  - camera
  - numeric-invariants
dependsOn: []
related:
  - ICW-382
links:
  - src/InfiniteCanvas.Core/CameraTransform.cs
  - src/InfiniteCanvas.Core/SpatialBounds.cs
  - tests/InfiniteCanvas.Tests/CameraTransformTests.cs
  - docs/audits/infinitecanvaswpf-deep-architecture-audit-26-12-03-17-58-00.md
created: 2026-12-03
updated: 2026-12-03
---

# ICW-389 Preserve finite camera state when transform arithmetic overflows

## Summary

CameraTransform validates input values but does not validate candidate offsets after pan/zoom arithmetic. Finite inputs can overflow and store Infinity or NaN, after which viewport-bound construction fails.

## Scope

- Compute candidate transform state before publishing it.
- Reject an operation if any resulting scale, offset, or supported projection is non-finite.
- Preserve the previous valid state on rejection.
- Apply the invariant consistently to Pan, Zoom, and ClampToBounds.
- Define the supported coordinate/offset range if the application intends a narrower domain than finite double.

## Acceptance Criteria

- Finite inputs that overflow arithmetic cannot poison the stored transform.
- Rejected operations leave the previous state unchanged.
- GetViewportBounds succeeds after every accepted operation.
- Tests cover pan overflow, zoom-offset overflow with valid scale, and bounds near the supported numeric limit.
- Existing camera anchor, fit, clamp, and round-trip tests remain green.

## Validation

- Core CameraTransform tests.
- Full Core and Windows test suites and Release solution build.

## Evidence

Pan adds validated finite deltas to existing offsets without validating the sum. Zoom validates scales but not the computed offsets. SpatialBounds rejects non-finite coordinates downstream.

## Next Step

Add candidate-state validation and property/regression tests at the camera transform seam.

## Implementation evidence

The camera rejects candidate offsets whose inverse projection produces a nonfinite origin. Regression tests cover pan and zoom overflow and an unrepresentable world origin.

Keep coordinate bounds tests with the camera contract.
