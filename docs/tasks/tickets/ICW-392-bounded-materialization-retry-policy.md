---
id: ICW-392-bounded-materialization-retry-policy
key: ICW-392
title: Bound materialization retries and separate failure from resident-content invalidation
status: In Progress
type: Bug
priority: P1
tags:
  - materialization
  - retry-policy
  - multi-viewport
  - failure-state
dependsOn: []
related:
  - ICW-142
  - ICW-347
  - ICW-381
  - ICW-385
  - ICW-386
links:
  - src/InfiniteCanvas.App/MainWindow.xaml.cs
  - src/InfiniteCanvas.Rendering/BackgroundTileMaterializer.cs
  - src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs
  - tests/InfiniteCanvas.Tests/BackgroundTileMaterializerTests.cs
  - tests/InfiniteCanvas.Tests/TileWorkCoordinatorTests.cs
  - docs/audits/infinitecanvaswpf-external-audit-validation-audit-26-12-04-00-25-00.md
created: 2026-12-04
updated: 2026-12-04
---

# ICW-392 — Bound materialization retries and separate failure from resident-content invalidation

## Summary

The current failure callback follows the same path as successful materialization. OnBackgroundTileMaterializationFailed calls OnBackgroundTileMaterialized, which increments the window-global resident version and queues another render. The new render sees the same missing key and requests it again. The materializer releases the failed in-flight reservation, so a persistent source failure can be retried immediately and repeatedly.

This can create a self-sustaining retry/redraw loop. It also invalidates unrelated panes on failure.

## Scope

- Separate successful materialization, transient failure, permanent failure, cancellation, stale completion, and admission rejection.
- Advance resident-content revisions only after a new payload becomes resident.
- Store failure state by full cache key/source revision, not only TileId.
- Define bounded retry behavior for transient failures (attempt budget and backoff).
- Define terminal behavior for permanent failures and cancellation.
- Reset failure state when content revision/scene epoch changes or an explicit retry is requested.
- Avoid rerendering unrelated panes for failures or source keys they do not consume.
- Keep diagnostics sufficient to distinguish retry wait, permanent failure, cancellation, and success.

## Acceptance Criteria

- A deterministic source that always fails does not create an unbounded render/request loop.
- A transient failure retries only according to the selected bounded policy.
- A permanent failure leaves a stable placeholder/error state until source revision or explicit retry.
- Cancellation and admission rejection do not advance resident content revision.
- A successful completion invalidates only panes whose source/interest includes the completed cache key.
- Reservations and coordinator work return to zero on terminal outcomes.
- Tests cover repeated failure, transient recovery, permanent failure, cancellation, and multi-pane isolation.

## Evidence

MainWindow passes OnBackgroundTileMaterializationFailed to the materializer. That callback delegates to OnBackgroundTileMaterialized, which increments _residentVersion and requests another render. PaneFrameState includes _residentVersion, and RenderFrameAsync retries any visible key not resident. BackgroundTileMaterializer releases the in-flight reservation on failure, allowing the same key to be admitted again.

See N-05 and N-09 in the linked audit.

## Next Step

Add a deterministic failing source and render-request barrier, then select a per-key failure-state and retry policy before changing scheduling.

## Implementation evidence

Per-key backoff limits materialization to three attempts per scene and content revision. A successful request refreshes only its claimant pane. Persistent and transient source tests verify admission, recovery, and released bytes.

Verify timed recovery and isolation in the full host.
