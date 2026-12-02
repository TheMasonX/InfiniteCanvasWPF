# Simplification and Modularization Council Review

**Description:** Review the InfiniteCanvasWPF codebase and task corpus for maintainability, modularization, interface, and streamlining opportunities without loss of functionality.
**Repo:** `InfiniteCanvasWPF`
**Fixed point:** `70ea69d25a059d8b7ab364583a19daf23fca8bee`
**Latest commit:** `70ea69d - chore: strengthen agent architecture guidance`
**ID Hash:** `simplification-modularization-council-review-2026-08-10`
**Author:** GitHub Copilot
**Timestamp:** 2026-08-10 20:45 US Central
**Review mode:** Full reconciliation with independent council review
**Scope:** Architecture documents, requirements, ADRs, task trackers, existing audits, viewport composition, materialization, coordinator concurrency, raster ownership, tests, and benchmarks.

## Executive Summary

This review examined the current composition and rendering boundaries, existing task ownership, and three independent council reports. The review accepted six material findings, rejected or closed seven historical claims, and deferred two simplification hypotheses pending runtime evidence. No source implementation was changed.

The highest-risk result is the unproven rollback boundary in `RegenerateSceneAsync`. The most direct maintainability opportunity is repeated visible-tile request construction in `RenderFrameAsync`, already owned by ICW-342. The reusable boundary remains incomplete because active composition still carries sample-specific material and annotation types, already owned by ICW-076, ICW-337, ICW-343, and ICW-349.

The council agrees that claimant ownership, complete cache identity, scene epochs, reservation leases, persistent frame publication, zero-copy ownership, and compositor fencing are intentional complexity. Removing them without equivalent evidence would regress required behavior.

## Review Method and Coverage

The review read current source and planning documents at `HEAD`, checked existing audit provenance, and compared three independent seats covering viewport architecture, coordinator concurrency, and implementation sequencing. The review used direct source reads for the cited control paths and existing focused test and benchmark records.

No WPF failure-injection test, deterministic materializer reset interleaving test, external-host runtime stress test, or full render-orchestration benchmark ran in this session. No source, configuration, or test implementation changed.

## Table of Findings

| ID | Short name | Axis | Disposition | Verification | Severity | Confidence | Task | Sources |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| F-001 | Regeneration rollback boundary | Spec | Update | Partially confirmed | P0 | 93% | ICW-P0-TRANSACTIONAL-REGEN | S1, S2, S8 |
| F-002 | Materializer reset ordering | Spec | Update | Partially confirmed | P1 | 88% | ICW-076, ICW-341 | S1, S3, S9 |
| F-003 | Layer callback failure contract | Spec | Defer | Unverified | P1 | 84% | ICW-340 | S1, S4, S10 |
| F-004 | Active path remains sample-specific | Spec | Keep | Confirmed | P1 | 96% | ICW-076, ICW-337, ICW-343, ICW-349 | S1, S5, S6, S11 |
| F-005 | Repeated render orchestration | Standards | Update | Confirmed | P2 | 98% | ICW-342 | S1, S7, S12 |
| F-006 | Duplicate cancellation ownership | Standards | Defer | Confirmed | P3 | 95% | ICW-320, ICW-330 | S1, S3, S13 |
| F-007 | Reset revision wording and coverage | Standards | Update | Confirmed wording gap, behavior unverified | P2 | 91% | ICW-076, ICW-341 | S1, S9, S14 |
| F-008 | Coordinator simplification hypothesis | Spec | Defer | Unverified | P2 | 70% | ICW-144, ICW-320 | S1, S3, S15 |
| F-009 | Historical ownership and compositor claims | Spec | Close | Refuted or duplicate | none | 98% | ICW-314, ICW-316, ICW-327 through ICW-330, ICW-350 | S1, S4, S5, S16 |
| F-010 | Documentation corpus consistency | Standards | Update | Confirmed | P1 | 96% | ICW-081 | S1, S17 |

## Findings

### F-001 Regeneration Rollback Boundary

**Axis:** Spec  
**Provenance:** Corroboration  
**Task disposition:** Update  
**Verification:** Partially confirmed  
**Severity:** P0  
**Confidence:** 93%, direct source and task evidence confirm destructive state transitions before asynchronous generation, but no failure-injection run proves the user-visible result.

#### Description

`RegenerateSceneAsync` mutates scene, materializer, tile, and frame state before generation and publication complete. The current evidence does not show restoration of the previous scene after generation failure or cancellation.

#### Rationale

The existing task identifies the rollback boundary and the dependency on bitmap-pool disposal fencing in [ICW-P0-TRANSACTIONAL-REGEN.md](../tasks/tickets/ICW-P0-TRANSACTIONAL-REGEN.md). This is an application scene transaction issue. It is separate from materializer reset ordering because it includes spatial state, annotations, bounds, frame state, and user-visible recovery.

#### Counter-evidence and Deduplication

The method has a `finally` path that restores gate and UI state. That does not establish scene rollback. No runtime failure injection ran. The finding corroborates the existing task and does not create a new key.

#### Recommendation and Validation

Complete the existing prerequisite and failure-injection gate before broad `MainWindow` extraction. Test generation failure and cancellation after the first scene exists. Assert preservation of the prior tiles, annotations, spatial index, bounds, displayed frame, and settings.

#### Related Artifacts

| Type | ID or path | Relationship |
| --- | --- | --- |
| Task | [ICW-P0-TRANSACTIONAL-REGEN](../tasks/tickets/ICW-P0-TRANSACTIONAL-REGEN.md) | Existing owner |
| Task | ICW-022 | Decomposition waits for lifecycle evidence |

#### Finding Sources

S1, S2, S8.

### F-002 Materializer Reset Ordering

**Axis:** Spec  
**Provenance:** Corroboration  
**Task disposition:** Update  
**Verification:** Partially confirmed  
**Severity:** P1  
**Confidence:** 88%, direct source shows state clearing before coordinator cancellation, but deterministic interleaving evidence is missing.

#### Description

`BackgroundTileMaterializer.AdvanceScene` clears in-flight state and then calls coordinator cancellation. A same-key request can enter that interval and coalesce with old coordinator work. Old completion identity can then fail to release replacement reservation state.

#### Rationale

The ordering is visible in [BackgroundTileMaterializer.cs](../../src/InfiniteCanvas.Rendering/BackgroundTileMaterializer.cs#L257-L281). The existing ICW-076 record already names this reset and re-request gap. The required behavior includes scene epoch rejection, claimant cancellation, and exactly-once reservation release.

#### Counter-evidence and Deduplication

Normal scene invalidation, claimant cancellation, and attempt-aware completion tests exist. The finding is not a regression of the historical coordinator findings. It is an untested boundary interleaving under existing ownership.

#### Recommendation and Validation

Keep ICW-076 and ICW-341 as owners. Add a deterministic test that blocks the cancellation boundary, submits a same-key replacement request, releases old work, and asserts one valid resident result and zero residual reservation bytes. Define the terminal policy for a canceled worker that returns success.

#### Finding Sources

S1, S3, S9.

### F-003 Layer Callback Failure Contract

**Axis:** Spec  
**Provenance:** Extension  
**Task disposition:** Defer  
**Verification:** Unverified  
**Severity:** P1  
**Confidence:** 84%, callback ordering is directly visible, but no failure-injection result defines the post-throw state.

#### Description

`CanvasControl.PublishFrame` invokes `FrameLayersPublishing` after stale checks and before raster and view-model mutation. A host callback can mutate visuals and throw before the remaining publication steps complete.

#### Rationale

The callback boundary is visible in [CanvasControl.xaml.cs](../../src/InfiniteCanvas.Controls/CanvasControl.xaml.cs#L238-L276). ICW-340 records atomic publication as an active requirement and rollback behavior as pending. The issue is callback failure semantics, not stale-frame rejection.

#### Counter-evidence and Deduplication

Existing consumer-host tests cover rejected frames and layer order. They do not prove behavior after a callback mutates state and throws. No new task is needed.

#### Recommendation and Validation

ICW-340 must choose transactional rollback or deterministic compensating cleanup before external readiness claims. Add a failure-injection test that proves no partial raster, overlay, selection, or view-model publication remains after callback failure.

#### Finding Sources

S1, S4, S10.

### F-004 Active Path Remains Sample-Specific

**Axis:** Spec  
**Provenance:** Corroboration  
**Task disposition:** Keep  
**Verification:** Confirmed  
**Severity:** P1  
**Confidence:** 96%, current composition and task records directly show sample tile and annotation dependencies in the active path.

#### Description

Neutral contracts exist, but active composition still uses `SampleImageTile`, `SampleAnnotation`, and sample-owned raster paths. External material and annotation replacement therefore remains incomplete.

#### Rationale

The reusable boundary is described by [ADR-0007](../ADR/0007-canvas-reusable-component-boundary.md) and [ADR-0008](../ADR/0008-external-material-and-annotation-adapters.md). The current active path retains sample-specific work in [MainWindow.xaml.cs](../../src/InfiniteCanvas.App/MainWindow.xaml.cs#L490-L665) and [ZeroCopyBitmapFactory.Windows.cs](../../src/InfiniteCanvas.Rendering/ZeroCopyBitmapFactory.Windows.cs#L120-L190).

#### Counter-evidence and Deduplication

CanvasControl retains annotation visuals and owns stale-frame guards. CanvasFrame snapshots item input. These completed boundaries narrow the remaining migration. They do not justify moving host-specific selection projection out of the host, which ICW-314 intentionally permits.

#### Recommendation and Validation

Complete the existing ICW-076, ICW-337, ICW-343, and ICW-349 sequence. Require a second host fixture with arbitrary tile bounds, source-qualified identity, priority ordering, and heterogeneous annotations without sample types in reusable assemblies.

#### Finding Sources

S1, S5, S6, S11.

### F-005 Repeated Render Orchestration

**Axis:** Standards  
**Provenance:** Corroboration  
**Task disposition:** Update  
**Verification:** Confirmed  
**Severity:** P2  
**Confidence:** 98%, repeated request construction and full tile scans are directly visible in the current render path.

#### Description

`RenderFrameAsync` derives visible tile data and equivalent requests in multiple stages for interest publication, material admission, pinning, raster lookup, and metrics. This creates allocation and drift risk.

#### Rationale

The affected path is [MainWindow.xaml.cs](../../src/InfiniteCanvas.App/MainWindow.xaml.cs#L490-L665). ICW-342 already specifies one frame-local visible-tile snapshot and one request per visible tile, plus a benchmark before optimization.

#### Counter-evidence and Deduplication

The runtime cost is not yet measured. This is a confirmed structural repetition finding, not a confirmed performance regression. It is not new work under ICW-022.

#### Recommendation and Validation

Run the ICW-342 Release orchestration benchmark first. Vary total and visible tile counts. Measure allocations, predicate evaluations, elapsed time, cache behavior, and displayed metrics. Apply request reuse only if the baseline confirms material cost and focused tests remain unchanged.

#### Finding Sources

S1, S7, S12.

### F-006 Duplicate Cancellation Ownership

**Axis:** Standards  
**Provenance:** Corroboration  
**Task disposition:** Defer  
**Verification:** Confirmed  
**Severity:** P3  
**Confidence:** 95%, direct source shows cancellation through both scene advancement and an additional `CancelAll` call.

#### Description

Scene regeneration invokes materializer scene advancement, which cancels coordinator work, and then separately invokes coordinator cancellation. Disposal also owns cancellation.

#### Rationale

The materializer cancellation boundary is visible in [BackgroundTileMaterializer.cs](../../src/InfiniteCanvas.Rendering/BackgroundTileMaterializer.cs#L257-L315). MainWindow lifecycle calls are recorded in the council evidence and existing ICW-320 and ICW-330 scope.

#### Counter-evidence and Deduplication

The operations are currently idempotent. No correctness defect is proven. Removing one call before documenting callback ordering would make ownership less clear, not more clear.

#### Recommendation and Validation

Defer cleanup until reset and disposal callback tests prove the lifecycle contract. Then document one owner for scene invalidation and one owner for disposal, and remove redundant calls only if reservation and callback behavior remains identical.

#### Finding Sources

S1, S3, S13.

### F-007 Reset Revision Wording and Coverage

**Axis:** Standards  
**Provenance:** Extension  
**Task disposition:** Update  
**Verification:** Confirmed wording gap, behavior unverified  
**Severity:** P2  
**Confidence:** 91%, the comment promises all old revisions while the method constructs only `epoch - 1` keys; the resulting resource impact requires a multi-reset test.

#### Description

`SampleImageTile.ResetImageCache` states that it removes work across all old revisions, but it removes keys for only the immediately previous revision. The current source does not prove whether older work remains reachable through another lifecycle path.

#### Rationale

The mismatch appears in [SampleImageTile.cs](../../src/InfiniteCanvas.Rendering/SampleImageTile.cs#L414-L431). The method increments the epoch and then creates one old revision per mip. This is a contract and naming problem even before runtime impact is proven.

#### Counter-evidence and Deduplication

The materializer and coordinator have broader scene invalidation paths. `SampleImageTile` is already part of ICW-076 migration, so this finding does not create a new lifecycle ticket.

#### Recommendation and Validation

ICW-076 should either narrow the comment and method contract to the immediately prior revision or prove a broader removal mechanism. Add a multi-reset test with revisions `n`, `n + 1`, and `n + 2`, including cooperative and non-cooperative factories. Assert no stale publication, no reservation leak, and zero active work after release.

#### Finding Sources

S1, S9, S14.

### F-008 Coordinator Simplification Hypothesis

**Axis:** Spec  
**Provenance:** Correction  
**Task disposition:** Defer  
**Verification:** Unverified  
**Severity:** P2  
**Confidence:** 70%, current contract evidence supports the machinery, but current product-wide usage and duplicate-work cost lack a full runtime baseline.

#### Description

The multi-claimant and cancel-and-re-request state machine may appear disproportionate for a single-viewport application. The current requirements, however, require shared-fill survival, viewport interest culling, physical concurrency limits, no-flash retention, scene epochs, and exactly-once lease release.

#### Rationale

The coordinator contract and tests are represented by [TileWorkCoordinator.cs](../../src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs#L159-L608) and [TileWorkCoordinatorTests.cs](../../tests/InfiniteCanvas.Tests/TileWorkCoordinatorTests.cs#L173-L420). A single cancellation token or frame-only ownership model would risk the lost-generation behavior documented by ICW-204.

#### Counter-evidence and Deduplication

No evidence proves that the current implementation is optimal. This remains a design hypothesis, not a confirmed smell requiring simplification.

#### Recommendation and Validation

Do not simplify claimant or reservation concepts before ICW-144 fast-scroll evidence. Measure duplicate execution, cancellation latency, visible completion latency, physical active count, stale callback rejection, and reservation residency for cooperative and non-cooperative factories. Preserve the current invariants unless an equivalent ownership model passes the same gates.

#### Finding Sources

S1, S3, S15.

### F-009 Historical Ownership and Compositor Claims

**Axis:** Spec  
**Provenance:** Rejected and Duplicate  
**Task disposition:** Close  
**Verification:** Refuted or duplicate  
**Severity:** none  
**Confidence:** 98%, current source and task records directly show the claimed protections or existing ownership.

#### Description

Historical claims that CanvasFrame borrows mutable item lists, CanvasControl rebuilds annotation visuals, persistent frame shells or buffer fencing are absent, or coordinator claimant machinery is inherently defective do not describe the current working tree.

#### Recommendation and Validation

Do not reopen ICW-314, ICW-316, ICW-327, ICW-328, ICW-329, ICW-330, or ICW-350 for these historical claims. Preserve the current immutable publication, retained visuals, stale-frame guards, and fence ownership in future refactors.

#### Finding Sources

S1, S4, S5, S16.

### F-010 Documentation Corpus Consistency

**Axis:** Standards  
**Provenance:** Corroboration  
**Task disposition:** Update  
**Verification:** Confirmed  
**Severity:** P1  
**Confidence:** 96%, current tracker and ticket records show status and fixed-point reconciliation remains active under ICW-081.

#### Description

Audit-derived task records still require reconciliation of status, duplicate identities, archive paths, and fixed-point versus recovery evidence. Documentation drift can misorder implementation work or create duplicate tickets.

#### Recommendation and Validation

Keep ICW-081 as the sole documentation owner. Run `pwsh -NoProfile -File scripts/Validate-TaskTracker.ps1 -Path docs/tasks` and the deterministic corpus inventory before adding audit-derived tasks. Do not create a parallel simplification ticket.

#### Finding Sources

S1, S17.

## Standards Findings

The standards findings are F-005, F-006, F-007, and F-010. They concern duplicated orchestration, lifecycle ownership clarity, contract wording, and documentation consistency. They do not justify removing correctness machinery without evidence.

## Spec Findings

The specification findings are F-001, F-002, F-003, F-004, F-008, and F-009. They concern rollback, reset ordering, atomic publication, external-host readiness, coordinator invariants, and refuted historical claims.

## Must Not Be Simplified

- Preserve unmanaged bitmap ownership and frozen `InteropBitmap` lifetime.
- Preserve persistent frame-shell publication and compositor buffer fencing.
- Preserve semantic frame identity and stale-frame rejection.
- Preserve defensive immutable frame and payload ownership.
- Preserve source, tile, revision, and mip-complete cache identity.
- Preserve scene epochs and stale completion rejection.
- Preserve claimant ownership, no-flash visible-work retention, physical concurrency accounting, and exactly-once reservation release.
- Preserve host-owned application selection projection where ICW-314 defines that boundary.

## Change Now Versus Defer

Change or validate now:

- Complete the ICW-P0-TRANSACTIONAL-REGEN evidence gate.
- Add the ICW-076 reset and re-request interleaving test.
- Define ICW-340 callback failure behavior.
- Run the ICW-342 orchestration baseline.
- Reconcile ICW-081 documentation status before creating any new audit-derived task.

Defer:

- Broad MainWindow extraction before regeneration rollback evidence.
- New input-handler interfaces under ICW-313.
- Generalized provider expansion beyond ICW-343.
- Coordinator simplification without ICW-144 fast-scroll evidence.
- Any optimization without matched Release measurements.

## Assumptions

| ID | Assumption | Effect if false | Evidence needed | Owner |
| --- | --- | --- | --- | --- |
| A-1 | `ResetImageCache` is normally followed by broader scene cancellation. | Older revision work may remain active longer than expected. | Multi-reset lifecycle test. | ICW-076 |
| A-2 | Layer callbacks do not intentionally retain mutable visual state after return. | Compensating cleanup may be insufficient. | Consumer-host callback contract decision. | ICW-340 |
| A-3 | Current coordinator tests represent the supported single-viewport ownership model. | Simplification scope may be larger or smaller. | Product scope decision and fast-scroll baseline. | ICW-144 |

## Open Questions

| ID | Question | Why it matters | Cheapest resolution | Owner |
| --- | --- | --- | --- | --- |
| Q-1 | Does reset invalidate every revision or only the immediately previous revision? | Determines the correct `ResetImageCache` contract. | Multi-reset test and ICW-076 decision. | ICW-076 |
| Q-2 | What is the required state after a layer callback throws? | Determines whether ICW-340 needs rollback or compensating cleanup. | Failure-injection consumer-host test. | ICW-340 |
| Q-3 | Is one viewport the permanent supported coordinator scope? | Determines whether claimant complexity can ever be reduced. | Product decision plus ICW-144 evidence. | ICW-144 |

## Requests

| Priority | Request | Rationale | Required response |
| --- | --- | --- | --- |
| P1 | Run the existing lifecycle, publication, and orchestration evidence gates. | The accepted findings are mostly source-proven but runtime-unverified. | Record results under the existing task owners. |

## Source Ledger

| ID | Source | Type | Revision or date | Read directly | Use and limitation |
| --- | --- | --- | --- | --- | --- |
| S1 | Current source, requirements, ADRs, task trackers, and tests listed in this report | Repository corpus | `70ea69d` | yes | Primary evidence set. No runtime execution in this review. |
| S2 | [ICW-P0-TRANSACTIONAL-REGEN](../tasks/tickets/ICW-P0-TRANSACTIONAL-REGEN.md) | Task | 2026-08-10 | yes | Existing rollback owner. Runtime impact remains untested. |
| S3 | [ICW-076](../tasks/tickets/ICW-076-background-tile-mip-levels.md) | Task | 2026-08-09 | yes | Materializer migration and reset owner. |
| S4 | [CanvasControl.xaml.cs](../../src/InfiniteCanvas.Controls/CanvasControl.xaml.cs) | Code | `70ea69d` | yes | Frame publication and callback boundary. |
| S5 | [CanvasFrame.cs](../../src/InfiniteCanvas.Controls/CanvasFrame.cs) | Code | `70ea69d` | yes | Immutable frame input ownership. |
| S6 | [ADR-0007](../ADR/0007-canvas-reusable-component-boundary.md) and [ADR-0008](../ADR/0008-external-material-and-annotation-adapters.md) | ADR | Current | yes | Reusable boundary and adapter requirements. |
| S7 | [MainWindow.xaml.cs](../../src/InfiniteCanvas.App/MainWindow.xaml.cs) | Code | `70ea69d` | yes | Render orchestration and regeneration ownership. |
| S8 | [audit-synthesis-second-pass-26-08-10-20-01-12.md](audit-synthesis-second-pass-26-08-10-20-01-12.md) | Audit | 2026-08-10 | yes | Prior verified findings and coverage limits. |
| S9 | [BackgroundTileMaterializer.cs](../../src/InfiniteCanvas.Rendering/BackgroundTileMaterializer.cs) and [SampleImageTile.cs](../../src/InfiniteCanvas.Rendering/SampleImageTile.cs) | Code | `70ea69d` | yes | Reset ordering and revision wording. |
| S10 | [ICW-340](../tasks/tickets/ICW-340-atomic-material-layer-plan-publication.md) | Task | Current | yes | Callback failure contract owner. |
| S11 | [ICW-337](../tasks/tickets/ICW-337-external-material-inspection-readiness.md), [ICW-343](../tasks/tickets/ICW-343-external-material-and-annotation-adapters.md), and ICW-349 | Tasks | Current | yes | External-host readiness ownership. |
| S12 | [ICW-342](../tasks/tickets/ICW-342-render-orchestration-tile-scan-amortization.md) | Task | Current | yes | Render repetition benchmark owner. |
| S13 | ICW-320 and ICW-330 | Tasks | Current | yes | Cancellation ownership and lock contract context. |
| S14 | [SampleImageTile.cs](../../src/InfiniteCanvas.Rendering/SampleImageTile.cs) | Code | `70ea69d` | yes | Direct reset implementation. |
| S15 | [TileWorkCoordinator.cs](../../src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs) and [TileWorkCoordinatorTests.cs](../../tests/InfiniteCanvas.Tests/TileWorkCoordinatorTests.cs) | Code and tests | `70ea69d` | yes | Coordinator invariants and simplification limits. |
| S16 | Three council seat reports | Council reports | 2026-08-10 | yes | Independent synthesis input. Reports are advisory and were checked against source. |
| S17 | [ICW-081](../tasks/tickets/ICW-081-audit-ticket-corpus-reconciliation.md), `active-tasks.md`, and `task-tracker.md` | Planning records | Current | yes | Documentation consistency ownership. |

## Task and Sprint Updates

| Finding | Task action | Tracker locations | Sprint impact |
| --- | --- | --- | --- |
| F-001 | Keep existing owner and evidence gate | ICW-P0-TRANSACTIONAL-REGEN, ICW-022 | Rollback evidence precedes broad decomposition. |
| F-002 | Keep existing owner and add deterministic coverage | ICW-076, ICW-341 | Reset evidence precedes active adapter expansion. |
| F-003 | Keep existing owner and define callback failure contract | ICW-340, ICW-337 | External readiness remains gated. |
| F-004 | Keep existing adapter ownership | ICW-076, ICW-337, ICW-343, ICW-349 | No duplicate extraction task. |
| F-005 | Keep existing benchmark owner | ICW-342 | Measure before request reuse. |
| F-006 | Defer cleanup under existing lifecycle ownership | ICW-320, ICW-330 | No immediate refactor. |
| F-007 | Extend existing evidence under ICW-076 | ICW-076, ICW-341 | No new ICW key. |
| F-008 | Defer pending fast-scroll evidence | ICW-144, ICW-320 | Preserve coordinator complexity. |
| F-009 | Close historical claims | ICW-314, ICW-316, ICW-327 through ICW-330, ICW-350 | Do not reopen refuted work. |
| F-010 | Continue corpus reconciliation | ICW-081 | Documentation remains a sequencing dependency. |

No new task or ADR was created. Existing task owners already cover every accepted action. No source or configuration implementation was performed.
