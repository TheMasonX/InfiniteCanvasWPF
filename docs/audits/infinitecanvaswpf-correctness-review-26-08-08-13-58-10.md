---
id: infinitecanvaswpf-correctness-review-26-08-08-13-58-10
author: Copilot
status: Complete
scope: Repository correctness review with net-new findings only
fixedPoint: 4a99aeaa705b94c062499b66ad3cabd3c4210f38
created: 2026-08-08
updated: 2026-08-08
---

# InfiniteCanvasWPF Correctness Review

## Executive Summary

This review checks the repository at `HEAD 4a99aea` and the current dirty working tree.
The audit made no source-code changes.

The review used the repository `codebase-audit` two-axis method.
It also used the external [AI Hero code-review skill](https://www.aihero.dev/skills-code-review) as a review-process reference.
The external skill focuses on changed code, so this audit applied its evidence and regression checks to the repository scope.

The Standards axis has no net-new finding.
The Spec axis has one current P1 extension to existing ICW-076 completion-ordering work.
A scene reset can clear a new materializer reservation before coordinator cancellation completes.
A same-key request can then coalesce onto pre-reset work and leave the new reservation held.

The committed `HEAD` also contains the earlier last-claimant reservation leak.
The current dirty source adds work-level completion and failure callbacks that address that path.
The focused Core tests and Release App build pass against the dirty tree.
The audit does not report the committed-HEAD defect as a current finding because the working tree is the active evidence baseline.

## Review Method and Baseline

The review read `DesignDoc.md`, `README.md`, the requirements registry, ADRs, current task trackers, existing audits, and relevant rendering tests.
It verified candidate findings against source control flow and current tests.

The fixed point is commit `4a99aeaa705b94c062499b66ad3cabd3c4210f38`.
The current working tree contains pre-existing source, test, and documentation changes.
The audit treats those changes as baseline evidence and does not attribute them to this audit.

The review checked these paths:

- [BackgroundTileMaterializer.cs](../../src/InfiniteCanvas.Rendering/BackgroundTileMaterializer.cs)
- [TileWorkCoordinator.cs](../../src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs)
- [BackgroundTileMaterializerTests.cs](../../tests/InfiniteCanvas.Tests/BackgroundTileMaterializerTests.cs)
- [ICW-076](../tasks/tickets/ICW-076-background-tile-mip-levels.md)
- [ICW-341](../tasks/tickets/ICW-341-external-host-parity-and-runtime-stress.md)
- [ICW-345](../tasks/tickets/ICW-345-cache-pressure-placeholder-and-flash-evidence.md)

Validation completed before this audit document was created:

- Focused Release Core tests passed, 84 of 84.
- Release App build passed.
- `git diff --check` passed.
- Task tracker validation passed, 235 task files validated and 5 legacy files skipped.

## Standards Findings

No net-new Standards finding remains after de-duplication.

The dual materialization ownership smell remains present and remains tracked by ICW-076.
The current materializer migration still coexists with legacy `SampleImageTile` ownership.
This review does not create a duplicate task for that existing finding.

## Spec Findings

### F-001 Scene Reset Can Strand a Replacement Reservation

| Field | Value |
| --- | --- |
| Axis | Spec |
| Disposition | Update ICW-076 and ICW-341 |
| Verification | Direct control-flow proof, focused interleaving test missing |
| Severity | P1 |
| Confidence | 93% |
| Requirement | Scene replacement cannot leave a reservation behind or coalesce new work onto pre-reset work |

#### Evidence

`BackgroundTileMaterializer.AdvanceScene` clears resident and in-flight state under the materializer lock.
It releases that lock before calling `TileWorkCoordinator.CancelAll` at [BackgroundTileMaterializer.cs](../../src/InfiniteCanvas.Rendering/BackgroundTileMaterializer.cs#L257-L277).

A same-key request can enter this interval and reserve a new attempt.
`TileWorkCoordinator.Request` coalesces when the old item remains active at [TileWorkCoordinator.cs](../../src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs#L191-L204).
The coalesced path does not invoke `onWorkAdmitted`, because that callback runs only for a new work item.

The old coordinator item retains the old work-level callback.
The new materializer request owns a new attempt and a new reservation.
When the old worker stops, the old callback reaches the attempt check at [BackgroundTileMaterializer.cs](../../src/InfiniteCanvas.Rendering/BackgroundTileMaterializer.cs#L315-L323).
The old attempt does not match the new reservation.
`ReleaseInFlight` therefore refuses to release the new reservation at [BackgroundTileMaterializer.cs](../../src/InfiniteCanvas.Rendering/BackgroundTileMaterializer.cs#L386-L400).

The result is a held reservation with no work-level callback for the new attempt.
The same sequence occurs whether the old factory throws cancellation or returns after cancellation.

#### Missing Test

[BackgroundTileMaterializerTests.cs](../../tests/InfiniteCanvas.Tests/BackgroundTileMaterializerTests.cs) covers scene invalidation at `AdvanceScene_DiscardsCompletionFromPreviousScene` and worker replacement at `CancelAndReRequest_PreservesResidentByteAccounting`.
It does not coordinate a new same-key request between materializer invalidation and coordinator cancellation.

Add a deterministic test that blocks this interleaving.
The test must assert that `UsedBytes`, `ReservationCount`, and resident state recover after the old worker stops.
It must also assert that the new request receives either the new completion or a terminal failure callback.

## Corrections and Extensions to Existing Tasks

### ICW-076

The current dirty source adds attempt-aware work-level completion and failure callbacks.
The selected Core tests pass 84 of 84, and the Release App build passes.
The earlier committed-HEAD reservation leak after last-claimant cancellation is corrected in the current working tree.

ICW-076 now records the reset and re-request race as an open acceptance gap.
It also records the existing canceled-success callback concern.
A factory that returns pixels after cancellation still reaches `DispatchWorkCompleted` at [TileWorkCoordinator.cs](../../src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs#L463-L490).
This can install a resident payload for work without a claimant or interest-set protection.
That concern already appears in historical audit evidence as ICW-DEEP-010, so this review treats it as corroboration, not a new finding.

### ICW-341

The external-host stress task now remains dependent on a deterministic reset and re-request completion test.
Runtime stress must include scene regeneration during active tile work.
The evidence must distinguish cancellation, stale completion, useful completion, and resident cache warming.

### ICW-345

ICW-345 already owns cache-pressure, placeholder, and flashing evidence.
This review creates no duplicate cache-pressure or compositor task.

### Full-Key Raster Identity

The prior full-key raster identity finding is corrected in the current working tree.
`MainWindow` now uses the complete `BackgroundTileCacheKey` for resident payload lookup.
The finding remains an ICW-339 and ICW-076 acceptance contract, but it is not a current defect in this audit baseline.

## Priority Order

1. P1, update ICW-076 to coordinate scene reset with coordinator cancellation and add the deterministic interleaving test.
2. P1, define terminal behavior when a canceled factory returns successful pixels.
3. P1, complete the existing ICW-076 legacy materialization migration and preserve full-key identity.
4. P0 investigation, continue ICW-345 runtime evidence for cache pressure and flashing without duplicating its task.

## Open Questions and Validation Gaps

- No test currently forces a request between materializer state reset and coordinator `CancelAll`.
- No test defines whether successful pixels after cancellation become resident, become stale, or trigger failure cleanup.
- The focused tests run against the dirty tree, not the pinned commit.
- No Windows runtime stress or external-host run was performed in this audit.
- The focused Core test command reported a transient test-host file-lock warning during concurrent build activity, but all 84 selected tests passed.

## Final Finding Count

Standards: 0 net-new findings. Worst issue: none.
Spec: 1 current extension. Worst issue: P1 scene-reset coalescing can strand a replacement reservation.
