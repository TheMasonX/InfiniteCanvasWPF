---
id: ICW-381
author: Copilot
key: ICW-381
title: Aggregate viewport interest and cache pins in a shared inspection session
status: In Progress
type: Epic
priority: P0
tags:
  - multi-viewport
  - session
  - scheduling
  - cache
  - concurrency
dependsOn:
  - ICW-373
  - ICW-374
  - ICW-076
related:
  - ICW-337
  - ICW-341
  - ICW-369
  - ICW-370
  - ICW-371
  - ICW-372
links:
  - src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs
  - src/InfiniteCanvas.Rendering/BackgroundTileMaterializer.cs
  - src/InfiniteCanvas.Rendering/BackgroundTileContracts.cs
  - tests/InfiniteCanvas.Tests/TileWorkCoordinatorTests.cs
  - docs/audits/multi-viewport-inspection-readiness-audit-26-12-03-01-16-00.md
created: 2026-12-03
updated: 2026-12-03
---

# ICW-381 Aggregate viewport interest and cache pins in a shared inspection session

## Summary

The coordinator and materializer currently hold one replaceable viewport-interest set and one replaceable pinned-key set. A second viewport publishing its state can cancel or unpin material still needed by the first. Introduce explicit per-viewport registrations and aggregate their demand at the shared session boundary.

## Scope

- Add a stable `ViewportId` and idempotently disposable viewport registration.
- Store one immutable interest snapshot per active viewport.
- Aggregate visible and prefetch key membership across all active registrations.
- Preserve per-view priority contributions (visibility class, focus/urgency, distance, mip target) rather than merging camera-dependent values into one synthetic center.
- Aggregate materializer pins across views and remove only a detached/updated view's contribution.
- Coalesce identical complete keys `(SourceId, TileId, ContentRevision, MipLevel)` into one shared materialization.
- Preserve one global worker-concurrency limit, byte budget, and reservation accounting for the session.
- Define hidden/collapsed view policy, source replacement, session reset, and last-view/session shutdown behavior.
- Keep view-local camera, frame, selection, display configuration, and frame-surface ownership outside the shared scheduler.

## Acceptance Criteria

- Two or more viewport registrations can publish and replace interest independently.
- Publishing B's interest never cancels work still required by A.
- A and B requesting the same complete cache key produce one source/materialization operation and both can consume the immutable resident result.
- Different mip keys remain distinct and are accounted against one shared budget.
- Removing or hiding A withdraws only A's interests/pins; B's remain.
- Work is canceled only when no active viewport or claimant requires it, subject to an explicit bounded cache-warming policy.
- Queue ordering is deterministic and does not starve a focused detail viewport behind overview demand.
- Closing a view during work releases its subscriptions and claimant state exactly once without disposing session services still used by other views.
- Tests force overlapping, disjoint, same-key, mixed-mip, source-switch, hide/show, and detach interleavings without timing sleeps.

## Validation

- Focused Core tests for registry aggregation, key coalescing, and disposal.
- Windows consumer-host tests with two controls sharing one registry/coordinator/materializer.
- Full Core and Windows test suites and the task validator.
- A shared-session benchmark compares one, two, and four active viewports with fixture metadata.

## Notes

- ICW-373 owns coherent immutable interest publication; ICW-374 owns default-value validation.
- The current `ViewportInterestSet` still contains one camera-distance delegate. Do not merge multiple view-specific delegates or camera centers into one set; preserve their per-view context in the registry.
- Do not create one coordinator/cache per viewport as a workaround.
- Coordinator findings ICW-369 through ICW-372 must be reproduced deterministically before changing their implementation, consistent with the 2026-12-03 council decision.

## Related Tasks

- ICW-076, ICW-337, ICW-341, ICW-373, ICW-374.

## Multi-view implementation evidence

ViewportInterestRegistry now unions per-view visible/prefetch demand and visible pins, keeps the best contributing priority for each key, and removes the departing registration as claimant. Source implementation and app registration are present, but the current test tree does not contain a direct `ViewportInterestRegistry` behavior fixture proving per-view aggregate demand/pins, same-key claimant reuse, and detach under a shared session. Treat the earlier 'Core tests exercise...' statement as unverified until the exact test is identified or added. Explicit focused-pane scheduling and starvation measurements remain open.


## Latest audit reconciliation, 2026-12-03

The current `main` implementation registers one `ViewportInterestRegistry.View` per app pane and unions key demand/pins. This is meaningful implementation progress, not completion of the Epic's acceptance criteria. The registry's host-thread contract, aggregate priorities, same-key coalescing, source reset, and disposal interleavings still need dedicated deterministic tests. The active tracker was stale at `Proposed`; status is now `In Progress`.

## December 6 implementation

Verify source replacement, pane detach, priority, and shared pins with a held scheduler. Withdraw old demand on source switch.

See [batch review](../../handoffs/2026-12-06-viewport-audit-batch.md) for verification and remaining scope.
