---
id: ICW-386
author: Copilot
key: ICW-386
title: Add deterministic viewport test seams and agentic engineering gates
status: In Progress
type: Improvement
priority: P1
tags:
  - agentic
  - testing
  - determinism
  - ci
  - architecture
dependsOn: []
related:
  - ICW-081
  - ICW-341
  - ICW-369
  - ICW-370
  - ICW-371
  - ICW-372
  - ICW-373
  - ICW-377
  - ICW-381
  - ICW-385
links:
  - .github/workflows/ci.yml
  - scripts/Validate-TaskTracker.ps1
  - tests/InfiniteCanvas.Tests/TileWorkCoordinatorTests.cs
  - tests/InfiniteCanvas.Tests/CoalescingAsyncActionTests.cs
  - tests/InfiniteCanvas.Tests/CanvasBoundaryZeroReferenceTests.cs
  - tests/InfiniteCanvas.Tests/FrameShellWiringTests.cs
  - docs/audits/multi-viewport-inspection-readiness-audit-26-12-03-01-16-00.md
created: 2026-12-03
updated: 2026-12-04
---

# ICW-386 Add deterministic viewport test seams and agentic engineering gates

## Summary

The repository has strong agent instructions, focused tests, task schemas, CI, and benchmark projects. The remaining weakness is that important concurrency and integration contracts are not mechanically reproducible, while some tests infer behavior from source text and the task validator is schema-oriented.

## Scope

- Introduce injectable scheduler/dispatcher/barrier seams for coordinator, coalescer, and shared viewport-interest lifecycles.
- Replace timing-based race assertions with deterministic task gates and controlled provider completions.
- Replace `Request_CoalescesDuplicateCacheKey`'s immediate factory with a blocked factory/barrier so active/coalesced counters are asserted before worker completion.
- Prefer behavior tests and compiled assembly-reference checks over broad source-text wiring assertions.
- Retain source-text checks only for explicit structural constraints that cannot be tested at runtime.
- Add an opt-in strict task validation mode for unique IDs, valid dependency/related references, Done evidence, explicit supersession, and stale "next step" detection without breaking historical/legacy records.
- Keep CI fast gates independent of build/test jobs; upload TRX and benchmark metadata where useful.
- Add a controlled Windows performance lane for multi-viewport workloads; do not gate shared CI on noisy wall-clock thresholds.
- Ensure every task/agent handoff names fixed commit, invariant, exact files, focused tests, broad validation, unresolved risks, and evidence expected for closure.

## Acceptance Criteria

- Critical scheduling and lifecycle races can be forced by deterministic barriers without Thread.Sleep or arbitrary delays.
- Shared-session multi-viewport tests prove registration/update/disposal ordering.
- Assembly boundary tests operate on compiled project references, not file-name text searches alone.
- Strict task validation runs over active tasks and linked records, reports missing/contradictory ownership, and leaves documented legacy exceptions explicit.
- CI reports focused test results and hangs fail within the configured timeout.
- Performance jobs use recorded fixtures and environment metadata; wall-clock regression thresholds run only on controlled hardware.
- Agent instructions and task templates link to the new gates and prescribe their use.

## Validation

- Unit tests for injected scheduler/barrier behavior.
- Script tests against valid, invalid, and legacy task corpora.
- CI dry run and a representative Windows multi-view performance run.

## Notes

- Current audit evidence: run 47476802979 passes quality gates and the Release build but failed 1/261 Core tests at `Request_CoalescesDuplicateCacheKey`; a subsequent docs-only run 47477217597 passed the same tests without source/test changes. The counter assertion remains timing-dependent because there is no barrier to keep its worker active. Keep this as a test-determinism fix, not a production failure claim.
- Do not attempt to fix ICW-369 through ICW-376 without deterministic reproductions, per the 2026-12-03 council review.
- Prefer a small number of high-signal gates over a large analyzer/package rollout.

## Related Tasks

- ICW-081, ICW-341, ICW-377, ICW-381, ICW-385.


## Independent audit extension (2026-12-04)

Add two concrete engineering gates:
- Re-verify source encoding with byte-preserving Git blob data. A prior note asserted an invalid UTF-8 byte at offset 43,607 in MainWindow.xaml.cs, but the Round 3 audit could not reproduce that claim from byte-preserving repository data. Treat the byte offset and invalid-UTF-8 assertion as unverified until strict decoding confirms them. If confirmed, add repository encoding policy and a CI regression check.
- Add deterministic Windows STA input tests for LostMouseCapture across left/right/region/scrollbar gestures and cumulative 1px-step drag classification.

The render/failure tests in this ticket should also cover stale camera-frame rejection and bounded materialization retry. Avoid source-text-only assertions where a behavior test can force the interleaving directly.



## External audit reconciliation, 2026-12-06

Add deterministic behavior tests for: (1) nested hit-target tie-break and the explicit hidden-box policy (ICW-394); (2) tile-grid state remaining aligned with the prior accepted frame when publication is rejected or throws (ICW-340); and (3) supported format/mip/readout/accounting combinations (ICW-395..405). Replace source-text tests only in modules touched by these features; avoid an unrelated wholesale rewrite.

## December 6 implementation

Replace the timing-dependent duplicate-key assertion with a held worker and verify callback bytes for both claimants.

See [batch review](../../handoffs/2026-12-06-viewport-audit-batch.md) for verification and remaining scope.
