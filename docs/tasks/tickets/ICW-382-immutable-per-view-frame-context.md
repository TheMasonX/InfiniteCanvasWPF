---
id: ICW-382
author: Copilot
key: ICW-382
title: Introduce an immutable per-view frame context
status: Proposed
type: Story
priority: P0
tags:
  - viewport
  - frame-context
  - coordinates
  - dpi
dependsOn:
  - ICW-338
  - ICW-339
related:
  - ICW-337
  - ICW-340
  - ICW-341
  - ICW-383
  - ICW-384
links:
  - src/InfiniteCanvas.Controls/CanvasFrame.cs
  - src/InfiniteCanvas.Core/CameraTransform.cs
  - src/InfiniteCanvas.Core/CanvasFrameIdentity.cs
  - tests/InfiniteCanvas.Tests/CameraTransformTests.cs
  - tests/InfiniteCanvas.Windows.Tests/ExternalViewportHostTests.cs
  - docs/audits/multi-viewport-inspection-readiness-audit-26-12-03-01-16-00.md
created: 2026-12-03
updated: 2026-12-03
---

# ICW-382 Introduce an immutable per-view frame context

## Summary

`CanvasFrame` now exposes a world/raster mapping, but the accepted frame still does not carry one immutable transform/context shared by raster composition, overlays, hit testing, region interaction, and readout. Different panes and extensions must not recompute transforms from different camera or layout snapshots.

## Scope

- Define a neutral immutable frame context created from one captured render request.
- Separate shared session/source/scene/coordinate-frame identity from per-view identity and render sequence.
- Capture world/material bounds, raster pixel dimensions, viewport dimensions in WPF DIPs, device scale/DPI, and the exact camera/projection used by that frame.
- Define explicit material/world, raster-pixel, viewport-DIP, and device-pixel conversion semantics.
- Document pixel-center versus pixel-edge conventions and behavior for non-zero origins and anisotropic source pitch.
- Allow host-supplied calibration/physical-unit transform metadata without putting camera hardware or domain policy in Core.
- Carry per-view display/layer revisions as values in the accepted context rather than only revision numbers detached from their configuration.

## Acceptance Criteria

- One immutable context accompanies every accepted frame.
- Raster composition, item/overlay placement, hit testing, selection, region handles, pixel probe, and extensions use the same captured context or a documented stable projection subset.
- A resize or camera change cannot mix a new transform with an older raster/frame.
- Session/source identity and per-view frame identity are distinct and stale publication is rejected consistently.
- Round-trip and anchor tests cover non-zero origins, anisotropic scales, high-DPI, unequal view sizes, fractional dimensions, orientation changes, source changes, and extreme supported coordinates.
- Host calibration and units are optional adapter inputs; Core does not infer them.

## Validation

- Core transform/property tests plus Windows STA consumer-host tests.
- Run full Core/Windows suites and Release build.
- Include a test extension/overlay and hit-test path that consume the exact same frame context.

## Notes

- Extend ICW-339 rather than replacing its complete tile/source identity.
- Preserve the existing `CanvasFrame.WorldToRaster` and `RasterToWorld` behavior until parity tests show the new context is equivalent.
- This task does not make cameras shared between viewports.

## Related Tasks

- ICW-338, ICW-339, ICW-340, ICW-383, ICW-384.

## Implementation update 2026-12-04

See docs/handoffs/2026-12-04-per-viewport-follow-controls.md for initial publication guards and pane failure isolation. Deterministic host acceptance remains open.
