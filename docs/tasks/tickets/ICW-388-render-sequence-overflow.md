---
id: ICW-388-render-sequence-overflow
key: ICW-388
title: Keep render sequence monotonic across long-running sessions
status: Done
type: Bug
priority: P2
tags:
  - icw
  - rendering
  - frame-identity
dependsOn: []
related:
  - ICW-078
  - ICW-382
links:
  - src/InfiniteCanvas.Core/RenderRequestTracker.cs
  - src/InfiniteCanvas.Core/CanvasFrameIdentity.cs
  - src/InfiniteCanvas.Controls/CanvasFrame.cs
  - tests/InfiniteCanvas.Tests/RenderRequestTrackerTests.cs
  - docs/audits/infinitecanvaswpf-deep-architecture-audit-26-12-03-17-58-00.md
created: 2026-12-03
updated: 2026-12-03
---

# ICW-388 Keep render sequence monotonic across long-running sessions

## Summary

The request tracker uses a signed 32-bit counter, while frame identity exposes a 64-bit render sequence and freshness comparisons require monotonic ordering. The counter can wrap and cause valid newer frames to be rejected as stale.

## Scope

- Use a non-wrapping 64-bit sequence consistently across request tracking, frame identity, and frame revision.
- Remove narrowing conversions between the tracker and frame identity.
- Define the counter's overflow policy.
- Revisit ICW-078's acceptance criteria to include sequence-boundary behavior.

## Acceptance Criteria

- A render sequence remains monotonic across the signed 32-bit boundary.
- A newer frame is accepted after crossing the former int limit.
- Source/session replacement behavior remains independent of render sequence.
- A deterministic regression test seeds the counter near the boundary without requiring billions of increments.
- Existing stale-frame and render-order tests continue to pass.

## Validation

- Core tracker/identity tests.
- Windows consumer-host publication test.
- Full Core and Windows test suites and Release solution build.

## Evidence

The current tracker stores int and increments it; CanvasFrameIdentity.RenderSequence is long and CanReplace compares it monotonically. MainWindow increments the tracker at request and completion.

## Next Step

Implement the counter-width correction and deterministic boundary test, then update ICW-078's residual evidence.

## Implementation update 2026-12-04

The tracker now uses a 64-bit sequence throughout its API. A regression test crosses the previous signed 32-bit boundary.

## Implementation evidence

CanvasFrame now retains the long render sequence without narrowing. A Windows regression publishes a frame past Int32.MaxValue.
