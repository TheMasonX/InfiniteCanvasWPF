---
id: ICW-341
author: Copilot
key: ICW-341
title: Prove external host parity and runtime stress behavior
status: In Progress
type: Spike
priority: P1
tags:
  - external-viewport
  - windows
  - runtime-validation
  - stress
dependsOn:
  - ICW-076
  - ICW-339
  - ICW-340
related:
  - ICW-337
  - ICW-144
  - ICW-316
  - ICW-343
links:
  - docs/audits/viewport-material-inspection-readiness-delta-2026-08-07.md
  - docs/audits/external-material-inspection-readiness-audit-26-08-08-12-35-58.md
  - docs/audits/external-material-source-annotation-readiness-audit-26-08-08.md
  - docs/audits/external-production-readiness-and-reusable-viewport-integration-audit-26-12-02-23-19-00.md
  - docs/audits/audit-synthesis-production-readiness-26-12-02-23-37-25.md
  - docs/audits/council-review-production-readiness-26-12-02-23-37-25.md
  - tests/InfiniteCanvas.Windows.Tests/CanvasControlConsumerHostTests.cs
  - benchmarks/InfiniteCanvas.Benchmarks/TileWorkCoordinatorBenchmarks.cs
  - docs/benchmarks/BENCHMARKS.md
created: 2026-08-07
updated: 2026-08-23
---

## Summary

Add application-like Windows evidence for an external material inspection host.
The current consumer-host tests prove generic construction and frame publication, while existing benchmarks focus on coordinator behavior.

The first vertical slice now uses a neutral external tile source, scene source, item, provider set, materializer, coordinator, and CanvasControl. It proves materialization, resident inspection, identity separation, ordered frame publication, selection, tooltip registration, and disposal during active work.

## Scope

- Add a neutral external source with source-qualified tile and layer revisions.
- Exercise the complete material layer plan through a second host fixture.
- Stress fast scroll, zoom, resize, scene regeneration, tile failure, and close during generation.
- Check stale publication, frame stability, resource cleanup, exception reporting, and resident cache behavior.
- Check colliding tile IDs across sources, revisions, and mip levels.
- Check several source-provided tiles with arbitrary world offsets and priorities.
- Prove that materialized external payload bytes reach the production raster compositor.
- Check priority ordering and equal-priority tile ID tie breaking independently of input order.
- Check defect, marker, and region data through one external annotation adapter.
- Check same-epoch duplicate-worker completion ordering and scene-reset re-request interleaving after the focused materializer tests pass.
- Archive machine, runtime, build, and result metadata.

## Acceptance Criteria

- A second host renders material layers without referencing `MainWindow` or synthetic source identity.
- Repeated navigation does not publish stale raster, layer, or pixelometer state.
- Resize and close during active generation complete without unobserved exceptions or leaked control resources.
- Failure and regeneration paths preserve the last valid frame or show the defined fallback.
- Identity-collision runs show that each requested source, revision, and mip receives its own payload.
- Same-epoch completion runs show one resident result, one reservation release, and the correct callback after cancel-and-re-request.
- Scene-reset runs show that a new same-key request cannot coalesce onto pre-reset work or strand its replacement reservation.
- Adapter runs show no reusable path dependency on `SampleImageGenerator`, `SampleAnnotation`, or camera geometry.
- Stress results include reproducible commands and target machine metadata.
- The evidence distinguishes unit, integration, and runtime validation levels.
- Each evidence record identifies fixture provenance and uses one of implemented, source-verified, experimentally validated, or unproven.
- Performance claims name the workload and target machine, and report frame-time distribution, allocations, working set, and cache or provider latency.

## Validation

- Command: `dotnet test tests/InfiniteCanvas.Windows.Tests/InfiniteCanvas.Windows.Tests.csproj --configuration Release`; `dotnet run --project benchmarks/InfiniteCanvas.Benchmarks/InfiniteCanvas.Benchmarks.csproj --configuration Release -- --filter *TileWorkCoordinator*`.
- Result: The external host fixture proves neutral materialization and frame publication. Source-neutral priority ordering has focused contract and compositor evidence. The isolated background-image visibility failure was a stale test expectation and now passes. MainWindow regeneration atomicity, legacy materialization removal, same-epoch completion ordering, repeated close, and long-running runtime stress remain open.
- Evidence update, 2026-08-10: focused Windows host, external viewport, and zero-copy tests pass 37/37. The Windows Release suite passes 45/45. The coordinator benchmark archive completed, but it does not exercise the external host. Same-epoch completion, reset-and-re-request, callback failure, and host navigation stress remain unimplemented.

## Notes

This task is an evidence gate. It does not claim that a benchmark result alone proves production readiness.

The 2026-08-08 correctness review identified a reset interval between materializer invalidation and coordinator cancellation.
The runtime stress fixture must force a same-key request through that interval.

The MVP proof stays in the Windows consumer-host test assembly. It does not add a second renderer, a production host abstraction, or a new executable.

The current external-host fixture uses synthetic constant bytes and creates its frame raster separately. It does not prove that materialized source pixels reach the production compositor. Keep that composition test in this task.

Add a reference comparison only after ICW-337 names a consumer and reference control.
Require matched image and annotation fixtures and repeatable navigation.
Until then, record parity as unproven, not failed.
Do not claim production performance without a named workload and measured results.

### Agent Guidance

Keep each missing gate separate. Reuse the ICW-076 materializer test for same-key reset behavior. Use ICW-340 for callback failure semantics. This task verifies their effect through the external host only after the focused tests define the contracts.

For host stress, use a bounded deterministic sequence of pan, zoom, resize, regeneration, failure, and close actions. Record the frame identity, raster source identity, resident keys, and cleanup counters after each action. Do not use elapsed time as a correctness oracle.

## Latest Audit Findings

- [F-003, same-epoch duplicate completion lacks direct proof](../../audits/external-material-inspection-readiness-audit-26-08-08-12-35-58.md)
- [F-005, tile overlap has no generic priority policy](../../audits/external-material-source-annotation-readiness-audit-26-08-08.md)
- [F-006, external heterogeneous annotations lack an adapter boundary](../../audits/external-material-source-annotation-readiness-audit-26-08-08.md)
- [F-007, deterministic demo data is not fully extracted](../../audits/external-material-source-annotation-readiness-audit-26-08-08.md)

## Related Tasks

## Audit Synthesis Update, 2026-08-22

Add evidence gates for same-epoch completion, reset and re-request ordering, callback failure, arbitrary overlap ordering, source-session separation, adapter isolation, and repeated close.
Record active work, reservations, callback counts, frame identity, and native resource state after each stress action.
Do not claim external viewport readiness until ICW-029, ICW-076, ICW-340, ICW-338, and ICW-343 gates pass.

The Windows Release suite previously passed 47/47. The current run passes 47/48 because `GenerateFrozenBitmap_SkipsTileIndexLabelsWhenBackgroundImagesHidden` fails independently of this slice.
Focused materializer reset ordering and canceled-success tests pass 3/3.
Repeated close during active generation, adapter isolation, overlap ordering, and the full consumer matrix remain open.

The 2026-08-23 implementation slice adds a neutral-host matrix test for viewport sizing, scene bounds, raster visibility, ordered layers, and point selection. The focused consumer-host test passes.
This is a partial host-parity gate only.

- ICW-337
- ICW-076
- ICW-144
- ICW-316
- ICW-343
## Sprint verification, 2026-12-03

New Windows compositor test passed for all 64 pixels from a materialized synthetic Gray8 ramp. Sample geometry and key conventions remain required by the compositor. See [sprint evidence](../../handoffs/2026-12-03-next-sprint-proof-first.md#local-sprint-execution-2026-12-03).


## Shared-session multi-viewport extension, 2026-12-03

Extend this integration task to prove multiple controls share one inspection session rather than testing controls with isolated coordinators. The target harness is tracked in ICW-385 and includes at least two overview controls with different viewport sizes/cameras and one high-magnification detail control.

Verify independent interest/pinning, same-key materialization coalescing, distinct mip demand, source/coordinate-frame isolation, hide/show, resize, region-driven focus changes, failure recovery, and close/detach during active work. Capture per-view and session-wide queue, cache, memory, decode, frame-latency, and working-set metrics. The deterministic encoded Gray8 fixture proves a narrow source-to-raster path only; consumer-provider parity and non-Gray8 support remain separate evidence states.
