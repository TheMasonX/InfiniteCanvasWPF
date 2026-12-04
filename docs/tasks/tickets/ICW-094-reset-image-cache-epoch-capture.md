---
id: ICW-094-reset-image-cache-epoch-capture
key: ICW-094-RESET
title: Capture tile cache epoch when generation is admitted
status: In Progress
type: Bug
priority: P2
tags:
  - icw
  - tile-cache
  - async-lifecycle
  - stale-publication
dependsOn: []
related:
  - ICW-P0-STALE-PUB
  - ICW-142
links:
  - src/InfiniteCanvas.Rendering/SampleImageTile.cs
  - tests/InfiniteCanvas.Tests/SampleImageTileTests.cs
  - docs/audits/infinitecanvaswpf-external-audit-validation-audit-26-12-04-00-25-00.md
created: 2026-12-03
updated: 2026-12-03
---

# ICW-094-RESET — Capture tile cache epoch when generation is admitted

## Summary

The existing reset epoch guard protects work after its worker has started, but the no-coordinator path captures the epoch inside the scheduled Task.Run delegate. A worker that is queued before ResetImageCache and starts after the reset captures the new epoch and can publish the pre-reset request as current. The mip path has the same late capture and also clears its per-mip queued marker without proving it still owns that attempt.

This extends the existing tile-reset invariant. It is distinct from ICW-P0-STALE-PUB, which proves the coordinator callback compares its request revision with the current tile epoch.

## Scope

- Capture the generation epoch before scheduling native and mip workers.
- Carry that captured epoch through completion and only publish when it still matches the tile epoch.
- Ensure an old attempt cannot clear a new attempt's in-flight/dedup marker.
- Preserve coordinator-path protection and verify that its callback state is attempt/epoch scoped.
- Add a deterministic task-scheduler or worker-entry barrier seam so the test can hold an admitted job before its delegate begins.

## Acceptance Criteria

- A native request admitted before ResetImageCache cannot publish if its delegate starts after reset.
- A mip request admitted before ResetImageCache cannot publish if its delegate starts after reset.
- A stale completion cannot clear the in-flight marker for a newer request.
- Tests cover no-coordinator and coordinator modes; worker-start timing is forced deterministically rather than relying on sleeps.
- Existing native-reset and coordinator-stale-epoch tests remain green.

## Validation

- Core SampleImageTileTests and full Core tests.
- Windows tests and Release solution build.
- Exercise the legacy direct SampleImageTile/DrawTile path separately from the active BackgroundTileMaterializer path; do not claim current MainWindow materialization is affected without evidence.

## Evidence

At the audited code point, EnsurePixelsGenerationStarted and EnsureMipPixelsGenerationStarted create a request key with the current epoch before Task.Run, but the no-coordinator delegates read _generationEpoch only after they begin. The existing native reset test signals from inside the factory, so it resets only after worker entry; the coordinator test covers the coordinator-only guard.

## Next Step

Add a deterministic worker-scheduling seam, capture the epoch at admission, and assert reset invalidates work that has not entered its delegate.


## Audit reconciliation (2026-12-04)

The no-coordinator native and mip paths remain the scope. The current application render path uses BackgroundTileMaterializer payloads, so do not describe this as a reproduced defect in the active MainWindow materializer path. The regression test must force Task.Run work to remain queued after request admission, call ResetImageCache, then allow the worker delegate to begin.
