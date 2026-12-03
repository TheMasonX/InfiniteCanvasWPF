# Council Review: Latest Deep-Dive Audit

## Decision

The audit supports distinct live-append and concurrency follow-ups, native DLL provisioning under ICW-129, and task and ADR corrections under ICW-081, while performance claims remain unproven.

## Evidence Reviewed

- [Audit synthesis report](./audit-synthesis-deep-dive-26-12-02-22-10-05.md), which defines source IDs S1-S23.
- [Deep-dive audit](./infinitecanvaswpf-deep-dive-peer-audit-26-12-02-21-47-07.md), added by `6020e4d` and corrected by `9737722`.
- Fixed source baseline `af021eda3780d178955c9b8cc974c80c9c811bf0`, with the corrected audit commit at `9737722772af04f98a03ddc7107b68e6f81e9f95`.
- [active-tasks.md](../tasks/active-tasks.md), [task-tracker.md](../tasks/task-tracker.md), related tickets, [functional requirements](../requirements/functional-requirements-and-invariants.md), [ADR index](../ADR/README.md), ADR-0004, and ADR-0008.
- Pinned source and tests listed in the synthesis report source ledger.
- Three independent seat reports under `D:\Temp\Subagents\audit-synthesis-2026-12-02-2156\`.

## Findings

| Seat | Recommendation | Confidence | Blocking concern |
|---|---|---:|---|
| Architecture and task coverage | Reconcile frame-path documentation without asserting an unmeasured regression. Fix ADR-0004 and ADR-0008 indexing. Keep cache and DPI work with existing owners. Reject C10 as stated. | 99% for frame-path evidence, 98% for task coverage | Do not choose zero-copy on performance grounds without matched Release measurements. |
| Coordinator and concurrency | Track disposal admission, pre-entry cleanup, claimant callback lock order, worker retirement, interest snapshot safety, and default-set handling as distinct mechanisms. | 82%-96%, depending on mechanism | Deterministic lifecycle and callback interleaving tests must prove cleanup and liveness. |
| Live append and CI dependency | Extend ICW-129 for native DLL provisioning. Create one live-append owner and combine C13's behavior-test gap with C02. Refute the broad all-tile scan claim. | 84%-96% | CI run head differs from the pinned source point. No append failure was reproduced. |

## Synthesis

### Changes now

- ICW-129 owns deterministic native FastNoise DLL provisioning. ICW-335 remains Done for managed submodule checkout.
- ICW-368 owns live-append publication semantics and behavior-level failure tests.
- ICW-369 through ICW-374 own separate coordinator disposal, pre-entry cleanup, claimant lock, coalescer handoff, interest snapshot, and default-value contracts.
- ICW-375 owns the current frame handoff decision and its documentation. ICW-318 remains historically Done.
- ICW-376 owns callback exception diagnostics. ICW-144's benchmark work remains Done.
- ICW-081 owns duplicate ticket identity, ADR indexing and status, ICW-305 wording, cache-owner selection, and canonical ICW-063 assignment.

### Rejected or deferred

- C10's broad all-tile scan claim is refuted. The code scans columns in the viewport-selected row band. No optimization task is justified without profiling.
- The frozen bitmap copy is confirmed, but its performance cost is not measured. The report does not call it a regression.
- C15, C17, and C18 remain unverified. C16 remains outside this source and task reconciliation.
- C08 and C09 do not justify new mechanism tasks. Existing ICW-305 and ICW-005 coverage exists, with ICW-081 identity cleanup required.

## Dissent

The seats report no direct disagreement about source evidence or task ownership. They leave two product decisions open.

First, ICW-375 must choose whether to document the frozen-copy path or reconnect the composition-fenced pool. Source evidence does not establish which path performs better.

Second, ICW-368 must choose atomic batch publication or a specified recoverable partial-commit contract. The control flow is confirmed, but no user-visible failure was reproduced.

The live append seat also qualifies C13. The behavior-test gap is clear, but “location-sensitive” describes source-text coupling, not fixed line numbers.

## Acceptance Criteria

- A new CI run provisions the native DLL before solution build and passes solution, test, and benchmark build steps.
- ICW-368 defines failure semantics and tests success plus interruption after one row, including row state, bounds, index, revisions, pending travel, and notification.
- ICW-369 tests request/dispose races and repeated disposal.
- ICW-370 deterministically cancels between reservation and delegate entry and proves one-time cleanup.
- ICW-371 tests callback-in-progress re-coalesce without deadlock.
- ICW-372 tests the worker exit boundary and proves accepted work runs once.
- ICW-373 tests coherent interest publication during cancellation callbacks and caller-set mutation.
- ICW-374 tests direct publication of `default(ViewportInterestSet)`.
- ICW-375 identifies the production frame path. Any performance choice uses matched Release measurements. Any zero-copy path proves compositor-safe reuse under resize and rapid publish.
- ICW-376 reports a callback exception while preserving other callbacks and terminal cleanup.
- ICW-081 records unique canonical ticket identities, registers ADR-0008, aligns ADR-0004 status and source claims, corrects ICW-305 wording, and assigns ICW-063's publish completion contract.

## Open Questions

- Which artifact or build step supplies `FastNoise.dll` in CI?
- Does live append commit all generated rows or preserve a documented partial commit after interruption?
- Does a concurrent index-publish caller wait, return an explicit skipped result, or enqueue a follow-up?
- Does the production frame path intentionally use a frozen bitmap copy, or should the pool be reconnected?
- Which task owns cache-eviction policy, ICW-104 or ICW-305?
- What diagnostic surface should report callback exceptions without disrupting other claimants?

## Evidence and Limitations

The seats inspected the same fixed-point evidence pack and did not edit repository files. Their reports distinguish source-confirmed mechanisms from runtime impact. They did not execute tests at the fixed point, reproduce concurrency failures, or collect matched frame-performance data.

