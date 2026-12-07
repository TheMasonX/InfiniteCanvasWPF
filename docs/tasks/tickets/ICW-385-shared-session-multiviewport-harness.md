---
id: ICW-385
author: Copilot
key: ICW-385
title: Prove shared-session operation with a three-pane viewport harness
status: Proposed
type: Epic
priority: P0
tags:
  - multi-viewport
  - integration
  - performance
  - windows
  - stress
dependsOn:
  - ICW-381
  - ICW-382
  - ICW-383
  - ICW-384
  - ICW-341
related:
  - ICW-337
  - ICW-343
  - ICW-347
  - ICW-375
links:
  - tests/InfiniteCanvas.Windows.Tests/ExternalViewportHostTests.cs
  - tests/InfiniteCanvas.Windows.Tests/CanvasControlConsumerHostTests.cs
  - benchmarks/InfiniteCanvas.Benchmarks/MaterialSnapshotBenchmarks.Windows.cs
  - docs/handoffs/2026-12-03-next-sprint-proof-first.md
  - docs/audits/multi-viewport-inspection-readiness-audit-26-12-03-01-16-00.md
created: 2026-12-03
updated: 2026-12-03
---

# ICW-385 Prove shared-session operation with a three-pane viewport harness

## Summary

Current tests prove an external source can materialize and compose a deterministic single-view fixture. They do not prove multiple controls sharing the same coordinator, materializer, cache budget, source session, and live updates. Add a consumer-style Windows harness for overview and defect-detail workflows.

## Scope

- Build a host harness with two independently sized overview controls (for example, top and bottom material surfaces) and at least one independently sized high-magnification detail control.
- Share the same session services, raw material cache, reservation budget, and bounded coordinator across all panes.
- Give every control its own camera, frame context, viewport-specific mip demand, display configuration, selection, and presentation surface.
- Exercise same-key coalescing and different-mip requests across panes.
- Exercise cross-source and cross-coordinate-frame isolation.
- Exercise per-viewport Follow Live state: one pane follows a shared growing source while another remains paused; explicit pause and idle-resume behavior are independent.
- Verify each pane's camera-relative tile-grid and overlay output, including a hidden/removed pane.
- Exercise region-to-detail focus, overlays, annotation/provider updates, source switching, hide/show, resize, delayed/failing providers, and close during active work.
- Add per-viewport and session-wide diagnostics and performance benchmarks.
- Record fixture provenance, image dimensions/format, annotations, navigation paths, build/runtime, and target machine for every result.

## Acceptance Criteria

- One session can serve all panes without duplicated cache or worker budgets.
- Publishing one pane's interest, changing its mip, or closing it does not cancel/unpin work used by another.
- A detail pane can magnify a selected region while both overview cameras remain unchanged.
- Live growth advances only the panes whose follow latch is enabled; toggling one pane's control does not change another.
- Tile-grid and custom layer geometry matches each pane's own frame/camera, not the primary pane.
- Each pane displays the expected source/layer revisions with no cross-source contamination or stale overlays.
- Delayed/faulted tile requests in one pane do not stall other panes beyond the shared concurrency policy.
- Tests cover one, two, and three-plus active panes and include repeated attach/detach cycles.
- A Windows Release workload reports p50/p95/p99 input-to-present latency, frame duration per pane, dropped/coalesced frames, provider/decode latency, queue age, cache hits/misses, reserved/resident/pinned bytes, allocations, working-set growth, and UI-thread stalls.
- State an explicit 60 FPS goal only with a defined workload and identify whether it applies per view or to the aggregate session.

## Validation

- Windows STA integration and stress suites.
- Repeatable BenchmarkDotNet or harness runs with one, two, and four active panes.
- Run Core/Windows tests, Release build, benchmark build, and task validation.
- Compare resident raw-cache bytes and materialization counts to prove shared reuse.

## Notes

- This harness is an implementation/validation artifact, not a new docking or split-pane UI feature in the base control.
- Use deterministic synthetic fixtures first, then a consumer-approved provider fixture. Do not label synthetic parity as production-provider parity.
- A single-view material snapshot benchmark is not a multi-view performance claim.

## Related Tasks

- ICW-337, ICW-341, ICW-381, ICW-382, ICW-383, ICW-384.

## Multi-view implementation evidence

Release ShortRun of MultiViewportBenchmarks.RenderActivePanes, Windows x64/.NET 10.0.15: mean aggregate warm raster times were 2.271, 4.583, 5.162, and 5.843 ms for 1, 2, 3, and 4 panes respectively. The workload uses 480x720 overview panes and 320x240 detail panes, shared resident source-qualified pixels and per-view camera/mip selection. UI presentation, live decode and sustained working-set measurements remain open.


## Current-state delta, 2026-12-03

The app's primary Follow Live checkbox is not pane-local and the tile-grid visual is attached only to CanvasSurface. Add both behaviors to the integration fixture; do not count the current independent-camera/mip tests as proof of independent live-follow or complete per-pane overlays.

## Implementation update 2026-12-04

See docs/handoffs/2026-12-04-per-viewport-follow-controls.md for initial publication guards and pane failure isolation. Deterministic host acceptance remains open.



## External Round 6 reconciliation, 2026-12-06

Add a two-source fixture with distinct pane report/overlay data and verify no cross-source contamination. Measure edge-overlay invalidation on a paused pane whose viewport does not intersect newly appended rows; the external audit confirmed the revision-driven invalidation mechanism but did not benchmark its cost. Extend this harness rather than adding a general overlay plugin framework.

## December 6 measured pane isolation

See the [matched WPF probe](../../handoffs/2026-12-06-multi-viewport-render-latency.md) for pan latency during cold feed preparation. Sustained presentation and live ingestion evidence remain open.

## Dev branch container evidence

A WPF probe hid and detached the secondary map. The map released tile interest and stopped publishing while hidden. It resumed after attachment to a separate WPF window. The primary map rendered independently. See the [dispatcher review](../../handoffs/2026-12-06-multi-viewport-render-latency.md).

## Repeatable live profiling

The [live WPF benchmark](../../../benchmarks/InfiniteCanvas.LiveProbe/README.md) uses a fixed three-map fixture, a separate settings file, and four cold source switches during live acquisition. The runner records trial timing, process CPU time, managed allocation totals, private memory, and working set. The trace option adds managed sample stacks and GC events. The remaining performance work includes sustained pan and compositor presentation.

The runner also accepts `-WindowsTrace` for WPR CPU, GPU, and desktop composition events. The local capture attempt returned `0xc5585011` before recording. The next capture requires an elevated Windows session with system profiling rights.
