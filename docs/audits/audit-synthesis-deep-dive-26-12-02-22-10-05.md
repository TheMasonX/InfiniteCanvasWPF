# Deep-Dive Audit Synthesis

**Description:** Verify the latest deep-dive audit and reconcile its findings with the current task corpus. Preserve evidence limits and assign work to existing owners where possible.
**Repo:** `TheMasonX/InfiniteCanvasWPF`
**Fixed point:** `9737722772af04f98a03ddc7107b68e6f81e9f95`
**Latest commit:** `9737722772af04f98a03ddc7107b68e6f81e9f95` - `docs(audit): correct pinned CI workflow source link`
**Audit source point:** `af021eda3780d178955c9b8cc974c80c9c811bf0`
**ID Hash:** `audit-syn-9737722-26-12-02`
**Author:** Copilot
**Timestamp:** 2026-12-02 22:10 US Central
**Review mode:** full reconciliation
**Scope:** Audit report introduced by `6020e4dde9e546127df70377273f0d8dcbccb7b4`, its link correction, C01-C18, cited source and tests, and current task coverage.

## Executive Summary

This review examined 23 source groups and 18 audit claims at the corrected fixed point. It split distinct mechanisms and combined C13 with the C02 live-append issue, producing 19 local findings. Nine findings are confirmed, five are partially confirmed, one is refuted, and four remain unverified. No code change was made.

The strongest correctness risks concern coordinator disposal, claimant callback deadlock, and a lost request during coalescer retirement. The live-append ordering is confirmed, but no runtime failure was reproduced. The rendering path publishes a frozen bitmap copy, contrary to current pool and zero-copy descriptions. The copy's performance impact remains unmeasured.

The cited CI run fails before tests because the DLL is missing from the required path. Its head differs from the audited source point, so it does not prove a failure on the exact pinned commit. A test-directory DLL exists in the pinned submodule, but it differs from the local expected-path binary and lacks runtime compatibility evidence. Existing tasks cover DPI and cache-policy work. The old ICW-305 orphan statement was corrected, while ICW-005 and ICW-063 identity conflicts remain for ICW-081.

## Review Method and Coverage

The review used full reconciliation. It read the audit and its corrected link, checked claims against source and tests at the fixed point, compared claims with both live trackers and related tickets, and obtained three independent council reviews. Code evidence matches the audit source point `af021eda`; the fixed point `9737722` changes the audit link only.

The council reviewed coordinator lifecycle and callbacks, frame architecture and task coverage, and live append plus CI provisioning. The task validator baseline passed 252 files before these new tickets. Final validation after the documentation updates is recorded below after the run.

This review did not reproduce concurrency failures, execute tests against the pinned source, profile frame publication, or re-audit C15, C17, and C18. It did not use uncommitted source changes as evidence. C16 is outside the actionable source scope. The audit's broad all-tile scan claim is refuted. No performance regression is claimed.

## Table of Findings

| ID | Short name | Axis | Disposition | Verification | Severity | Confidence | Task | Sources |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| F-001 | Native FastNoise provisioning | Spec | Update | Partially confirmed | P1 | 84% | ICW-129 | S1, S9-S12, S17-S18 |
| F-002 | Live-append publication | Spec | Create | Partially confirmed | P2 | 94% for ordering | ICW-368 | S1, S4, S15, S17-S19 |
| F-003 | Coordinator disposal admission | Spec | Create | Confirmed | P2 | 96% | ICW-369 | S1, S5, S13, S17-S18 |
| F-004 | Scheduled work pre-entry cleanup | Spec | Create | Confirmed | P2 | 94% | ICW-370 | S1, S5, S13, S17-S18 |
| F-005 | Claimant callback lock cycle | Spec | Create | Confirmed | P2 | 93% | ICW-371 | S1, S5, S13, S17-S18 |
| F-006 | Coalesced worker retirement | Spec | Create | Confirmed | P2 | 84% | ICW-372 | S1, S7, S13, S17-S18 |
| F-007 | Interest snapshot publication | Spec | Create | Confirmed | P2 | 82% | ICW-373 | S1, S5-S6, S13, S17-S18 |
| F-008 | Default interest-set value | Spec | Create | Confirmed | P2 | 96% | ICW-374 | S1, S5-S6, S13, S17-S18 |
| F-009 | Frame handoff contract drift | Spec | Create | Partially confirmed | P2 | 99% for path mismatch | ICW-375 | S1, S14, S16-S20 |
| F-010 | Cache-policy task coverage | Standards | Update | Partially confirmed | P3 | 98% for coverage | ICW-081, ICW-104, ICW-305 | S1, S17-S18 |
| F-011 | DPI task coverage and duplicate key | Standards | Update | Partially confirmed | P3 | 99% for coverage | ICW-005, ICW-081 | S1, S17-S18 |
| F-012 | All-tile scan claim | Spec | Reject | Refuted | None | 97% | None | S1, S4, S22-S23 |
| F-013 | Callback exception diagnostics | Spec | Create | Confirmed | P2 | 99% | ICW-376 | S1, S5, S17-S18 |
| F-014 | ADR index and status drift | Standards | Update | Confirmed | P3 | 100% | ICW-081 | S1, S20 |
| F-015 | Concurrent index publish contract | Spec | Update | Confirmed | P2 | 99% | ICW-081, canonical ICW-063 | S1, S8, S17-S18 |
| F-016 | Dead layer-plan items | Spec | Defer | Unverified | None | 40% | None | S1, S22-S23 |
| F-017 | Mega-commit size | Standards | Reject | Unverified | None | 30% | None | S1, S22-S23 |
| F-018 | Static Serilog concern | Standards | Defer | Unverified | None | 40% | None | S1, S22-S23 |
| F-019 | Settings reset and migration | Spec | Defer | Unverified | None | 40% | None | S1, S22-S23 |

## Findings

### F-001 Native FastNoise provisioning

**Axis:** Spec  
**Provenance:** Correction  
**Task disposition:** Update  
**Verification:** Partially confirmed  
**Severity:** P1 for the observed CI failure  
**Confidence:** 84%. The run log directly confirms failure, but the run head differs from the audited source point.  
**Origin:** C01, S1.

#### Description

Run `47028933279` fails the solution build because `inc/FastNoise2/bin/FastNoise.dll` is missing from the required path. The run does not reach tests. The pinned project declares that path as a copy input. The run proves its own head's failure, not a failure at the exact audit source point.

#### Rationale

The workflow checks out submodules recursively. The Rendering project separately copies the DLL from `inc/FastNoise2/bin`. That path is absent from the pinned tree. The submodule contains `CSharp/test/FastNoise.dll`, but it is a separate artifact and its runtime compatibility is unverified. See [ci.yml](../../.github/workflows/ci.yml#L16), [InfiniteCanvas.Rendering.csproj](../../src/InfiniteCanvas.Rendering/InfiniteCanvas.Rendering.csproj#L8), and S11/S24. S12 records the run head as `af021eda`, which differs from fixed point `9737722`.

#### Counter-evidence and Deduplication

The checkout and restore steps succeeded. This is not evidence that ICW-335's managed-submodule change failed. The submodule's test DLL is a possible source, not a validated replacement for the expected local binary. ICW-129 already owns native FastNoise integration.

#### Recommendation and Validation

Extend ICW-129 to provision the native DLL before the solution build. Require a new CI run that builds the solution, runs both test projects, and builds benchmarks.

#### Related Artifacts

| Type | ID or path | Relationship |
| --- | --- | --- |
| Task | ICW-129 | Existing native dependency owner and candidate compatibility gate |
| Task | ICW-335 | Completed managed submodule checkout, not native DLL provisioning |
| Audit | [deep-dive audit](./infinitecanvaswpf-deep-dive-peer-audit-26-12-02-21-47-07.md) | Origin of C01 |

#### Finding Sources

S1, S9-S12, S17-S18.

### F-002 Live-append publication

**Axis:** Spec  
**Provenance:** Net-new  
**Task disposition:** Create  
**Verification:** Partially confirmed  
**Severity:** P1 if partial state becomes observable; no incident was reproduced  
**Confidence:** 94% for mutation ordering. Runtime impact remains unproven.  
**Origin:** C02 and C13, S1.

#### Description

`AppendLiveRowAsync` mutates row-related collections inside its generation loop. It updates bounds, index state, revisions, and notifications after that loop. An early return or exception after one row can leave intermediate state without the later commit. This is a risk, not a reproduced failure.

#### Rationale

The row loop mutates `_tiles`, source bounds, defect queue, and web edges before `_sceneBounds`, spatial-index additions, revisions, and `SceneChanged` update. The `finally` releases the generation gate but does not roll back those mutations. See [MainWindow.xaml.cs](../../src/InfiniteCanvas.App/MainWindow.xaml.cs#L480) and the related test search in S15.

#### Counter-evidence and Deduplication

The reviewed tests did not contain a direct live-append orchestration or failure-atomicity test. C13's test gap belongs with this mechanism and does not warrant a second task. No production failure was reproduced.

#### Recommendation and Validation

ICW-368 requires a defined atomic-batch or recoverable partial-commit policy. Add behavior-level coverage for successful multi-row append and interruption after an earlier row. Assert that tile/source state, bounds, index, revisions, pending travel, and notifications satisfy the chosen policy.

#### Related Artifacts

| Type | ID or path | Relationship |
| --- | --- | --- |
| Task | ICW-368 | New owner for append semantics and behavior tests |
| Requirement | [functional requirements](../requirements/functional-requirements-and-invariants.md) | Records the live-batch publication invariant |

#### Finding Sources

S1, S4, S15, S17-S19.

### F-003 Coordinator disposal admission

**Axis:** Spec  
**Provenance:** Net-new  
**Task disposition:** Create  
**Verification:** Confirmed  
**Severity:** P2  
**Confidence:** 96%. Source shows the unsynchronized admission gap; no concurrent runtime reproduction was run.  
**Origin:** C03, S1.

#### Description

`Dispose` calls `CancelAll` before it closes admission. A concurrent `Request` can enter after the cancellation sweep and before `_disposed` becomes true. Repeated disposal also calls cancellation after the token source has been disposed.

#### Rationale

`Request` checks `_disposed` during admission. `Dispose` invokes `CancelAll`, then cancels and disposes its source, while `CancelAll` releases the coordinator lock before returning. See [TileWorkCoordinator.cs](../../src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs#L174), [TileWorkCoordinator.cs](../../src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs#L340), and [TileWorkCoordinator.cs](../../src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs#L461).

#### Counter-evidence and Deduplication

ICW-320 covers terminal re-request behavior, not admission closure during disposal. This lifecycle concern remains distinct from scheduled delegate cleanup in F-004.

#### Recommendation and Validation

ICW-369 requires an atomic admission-close and disposal policy. Add deterministic request-versus-dispose coverage and repeated-dispose coverage. Verify no admitted work escapes the sweep.

#### Related Artifacts

| Type | ID or path | Relationship |
| --- | --- | --- |
| Task | ICW-369 | New disposal admission owner |
| Task | ICW-320 | Related cancellation follow-up, different mechanism |

#### Finding Sources

S1, S5, S13, S17-S18.

### F-004 Scheduled work pre-entry cleanup

**Axis:** Spec  
**Provenance:** Net-new  
**Task disposition:** Create  
**Verification:** Confirmed  
**Severity:** P2  
**Confidence:** 94%. Scheduling and cleanup control flow confirm the gap; the race was not reproduced.  
**Origin:** C03, S1.

#### Description

The coordinator reserves active work before scheduling the delegate with the disposal token. If cancellation prevents delegate entry, the delegate's terminal cleanup does not run. The active count and reservation can remain stranded.

#### Rationale

`StartWorkItem` increments `_activeCount` before scheduling. Cleanup occurs through `HandleWorkStopped` in the worker path. A scheduler-canceled task never enters that path. See [TileWorkCoordinator.cs](../../src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs#L478) and [TileWorkCoordinator.cs](../../src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs#L560).

#### Counter-evidence and Deduplication

Closing admission in F-003 does not clean up tasks already scheduled. This requires an independent terminal path.

#### Recommendation and Validation

ICW-370 requires deterministic cancellation between reservation and delegate entry. Assert that active count returns to zero and the reservation is disposed exactly once. Use a gated scheduler seam rather than probabilistic timing.

#### Related Artifacts

| Type | ID or path | Relationship |
| --- | --- | --- |
| Task | ICW-370 | New pre-entry cleanup owner |
| Task | ICW-369 | Related disposal lifecycle action |

#### Finding Sources

S1, S5, S13, S17-S18.

### F-005 Claimant callback lock cycle

**Axis:** Spec  
**Provenance:** Net-new  
**Task disposition:** Create  
**Verification:** Confirmed  
**Severity:** P2  
**Confidence:** 93%. Lock and callback paths establish a wait cycle; no deadlock reproduction was run.  
**Origin:** C04, S1.

#### Description

Re-coalescing disposes a cancellation registration while holding the claimant lock. The callback needs the same lock. If the callback is already running on another thread, disposal can wait while retaining the lock that the callback needs.

#### Rationale

The registration disposal occurs inside the lock. The registered callback calls `RemoveClaimant`, which must acquire that lock. See [TileWorkCoordinator.cs](../../src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs#L874) and [TileWorkCoordinator.cs](../../src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs#L956).

#### Counter-evidence and Deduplication

ICW-327 tests refresh of a spent token. It does not cover callback-in-progress registration disposal.

#### Recommendation and Validation

ICW-371 requires a lock ordering that does not synchronously wait for a callback while holding its required lock. Add a deterministic callback-running/re-coalesce test and preserve current-token cancellation behavior.

#### Related Artifacts

| Type | ID or path | Relationship |
| --- | --- | --- |
| Task | ICW-371 | New claimant registration lock owner |
| Task | ICW-327 | Completed token-refresh work, not this interleaving |

#### Finding Sources

S1, S5, S13, S17-S18.

### F-006 Coalesced worker retirement

**Axis:** Spec  
**Provenance:** Net-new  
**Task disposition:** Create  
**Verification:** Confirmed  
**Severity:** P2  
**Confidence:** 84%. The source protocol permits the race, but the exit boundary lacks a focused test.  
**Origin:** C05, S1.

#### Description

A request can arrive after the worker checks `_requested` but before its task completes. The request returns the retiring task, while the worker has already decided to exit. No successor worker consumes the request.

#### Rationale

`RequestAsync` marks work requested and starts a worker only when `_processingTask` is null or complete. `ProcessAsync` can observe no request and exit before that task reports completion. See [CoalescingAsyncAction.cs](../../src/InfiniteCanvas.Core/CoalescingAsyncAction.cs#L22) and [CoalescingAsyncAction.cs](../../src/InfiniteCanvas.Core/CoalescingAsyncAction.cs#L69).

#### Counter-evidence and Deduplication

Existing tests cover requests while work is blocked, not the no-request/task-completion boundary.

#### Recommendation and Validation

ICW-372 requires an atomic handoff or successor worker. Add a gated boundary test proving the request executes exactly once and its returned task represents completion.

#### Related Artifacts

| Type | ID or path | Relationship |
| --- | --- | --- |
| Task | ICW-372 | New coalescer handoff owner |

#### Finding Sources

S1, S7, S13, S17-S18.

### F-007 Interest snapshot publication

**Axis:** Spec  
**Provenance:** Net-new  
**Task disposition:** Create  
**Verification:** Confirmed  
**Severity:** P2  
**Confidence:** 82%. The callback path reads outside the publication lock; runtime impact depends on concurrent use and collection ownership.  
**Origin:** C06, S1.

#### Description

Interest publication replaces the set under the coordinator lock. Cancellation callbacks can read interest membership without that lock. Caller-owned mutable sets can also change after publication.

#### Rationale

`PublishInterestSet` replaces `_interestSet` while locked. Callback paths call `ShouldCancelWhenNoClaimants`, which reads `_interestSet` without that lock. `ViewportInterestSet` stores collection references. See [TileWorkCoordinator.cs](../../src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs#L389), [TileWorkCoordinator.cs](../../src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs#L682), and [BackgroundTileContracts.cs](../../src/InfiniteCanvas.Rendering/BackgroundTileContracts.cs#L247).

#### Counter-evidence and Deduplication

ICW-205 covers priority behavior, not snapshot ownership or synchronization.

#### Recommendation and Validation

ICW-373 requires a coherent immutable snapshot for coordinator and callback reads. Test publication against cancellation callbacks and caller mutation.

#### Related Artifacts

| Type | ID or path | Relationship |
| --- | --- | --- |
| Task | ICW-373 | New interest snapshot owner |
| Task | ICW-205 | Related priority behavior, separate concern |

#### Finding Sources

S1, S5-S6, S13, S17-S18.

### F-008 Default interest-set value

**Axis:** Spec  
**Provenance:** Net-new  
**Task disposition:** Create  
**Verification:** Confirmed  
**Severity:** P2  
**Confidence:** 96%. The public struct's default value bypasses constructor validation and later dereferences null collections.  
**Origin:** C06, S1.

#### Description

`default(ViewportInterestSet)` bypasses constructors that reject null sets. Membership methods dereference those missing sets, and publication accepts the default value.

#### Rationale

The constructors validate supplied sets, but `Contains` and `IsVisible` access the set properties. `PublishInterestSet` does not reject the default value. See [BackgroundTileContracts.cs](../../src/InfiniteCanvas.Rendering/BackgroundTileContracts.cs#L274), [BackgroundTileContracts.cs](../../src/InfiniteCanvas.Rendering/BackgroundTileContracts.cs#L331), and [TileWorkCoordinator.cs](../../src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs#L389).

#### Counter-evidence and Deduplication

Tests for a null scheduling context do not test a default interest set.

#### Recommendation and Validation

ICW-374 requires rejection, normalization, or safe default behavior at the public boundary. Add a direct default-input regression test.

#### Related Artifacts

| Type | ID or path | Relationship |
| --- | --- | --- |
| Task | ICW-374 | New default-value contract owner |

#### Finding Sources

S1, S5-S6, S13, S17-S18.

### F-009 Frame handoff contract drift

**Axis:** Spec  
**Provenance:** Correction  
**Task disposition:** Create  
**Verification:** Partially confirmed  
**Severity:** P2 for architecture confusion. No performance severity is assigned.  
**Confidence:** 99% for the production path mismatch. No performance measurement exists.  
**Origin:** C07, S1.

#### Description

At the fixed point, MainWindow renders into a scratch buffer, creates a frozen bitmap copy, and publishes that copy. ADR-0004 and the CanvasFrame contract describe active composition-fenced pool handoff. The current production path does not use the pool. The copy's performance cost is unknown.

#### Rationale

The rendering path constructs `WriteableBitmap(bitmap)` after rendering into the scratch buffer, then publishes the frozen bitmap. The pool exists in helper code and tests, but not in the production MainWindow path. See [MainWindow.xaml.cs](../../src/InfiniteCanvas.App/MainWindow.xaml.cs#L694), [MainWindow.xaml.cs](../../src/InfiniteCanvas.App/MainWindow.xaml.cs#L813), [CanvasFrame.cs](../../src/InfiniteCanvas.Controls/CanvasFrame.cs#L7), and [ICW-318](../tasks/tickets/ICW-318-composition-fenced-buffer-handoff.md).

#### Counter-evidence and Deduplication

The frozen copy separates worker writes from the published snapshot. Source review does not prove a performance regression or establish that zero-copy is faster. Pool unit tests do not prove production integration.

#### Recommendation and Validation

ICW-375 requires a decision to document the copy path or reconnect the pool to production. Verify the actual published path. Require matched Release profiling before any performance conclusion. If choosing zero-copy, verify compositor-safe reuse under resize and rapid publication.

#### Related Artifacts

| Type | ID or path | Relationship |
| --- | --- | --- |
| Task | ICW-375 | New current-contract reconciliation owner |
| Task | ICW-318 | Historical completed pool integration |
| ADR | [ADR-0004](../ADR/0004-zero-copy-buffer-lifecycle-and-handoff-policy.md) | Stale production and status claims |
| Requirement | [functional requirements](../requirements/functional-requirements-and-invariants.md) | Frame ownership contract |

#### Finding Sources

S1, S14, S16-S20.

### F-010 Cache-policy task coverage

**Axis:** Standards  
**Provenance:** Correction  
**Task disposition:** Update  
**Verification:** Partially confirmed  
**Severity:** P3  
**Confidence:** 98% for existing task coverage; cache mechanism details were not re-traced by this seat.  
**Origin:** C08, S1.

#### Description

ICW-305 is present in both live trackers. Its prior active row incorrectly called it orphaned, and ICW-104 overlaps its cache-eviction scope. The audit does not justify a duplicate cache task.

#### Rationale

Both trackers list ICW-305. The row now states that ICW-104 overlaps and assigns canonical ownership to ICW-081. The cache eviction mechanism itself was not re-traced in this council seat.

#### Counter-evidence and Deduplication

The audit's assertion that eviction lacks an explicit policy is not independently verified here. Existing task coverage makes a new task unnecessary.

#### Recommendation and Validation

ICW-081 must choose one canonical owner for ICW-104 and ICW-305, preserve provenance, and keep the tracker wording accurate.

#### Related Artifacts

| Type | ID or path | Relationship |
| --- | --- | --- |
| Task | ICW-081 | Canonical task-corpus owner |
| Task | ICW-104 | Overlapping cache-eviction scope |
| Task | ICW-305 | Existing policy task |

#### Finding Sources

S1, S17-S18.

### F-011 DPI task coverage and duplicate key

**Axis:** Standards  
**Provenance:** Correction  
**Task disposition:** Update  
**Verification:** Partially confirmed  
**Severity:** P3  
**Confidence:** 99% that ICW-005 already covers DPI policy; implementation behavior was not independently verified here.  
**Origin:** C09, S1.

#### Description

ICW-005 already owns DPI-aware resize and surface policy. Two ticket files use the ICW-005 key, so identity cleanup belongs to ICW-081. Do not create a duplicate DPI task.

#### Rationale

The active tracker points to the DPI ticket. A second ticket has the same numeric key but covers array-pool pixel buffers. The independent architecture seat did not verify the implementation claim that DPI handling is absent.

#### Counter-evidence and Deduplication

Task coverage does not prove the policy is implemented. No runtime conclusion is made.

#### Recommendation and Validation

Keep DPI work under ICW-005. Resolve its duplicate ticket identity under ICW-081. Verify implementation only through the ICW-005 acceptance tests.

#### Related Artifacts

| Type | ID or path | Relationship |
| --- | --- | --- |
| Task | ICW-005 | Existing DPI policy owner |
| Task | ICW-081 | Canonical duplicate identity owner |

#### Finding Sources

S1, S17-S18.

### F-012 All-tile scan claim

**Axis:** Spec  
**Provenance:** Rejected  
**Task disposition:** Reject  
**Verification:** Refuted  
**Severity:** None  
**Confidence:** 97%. The render path selects viewport rows and consumes the resulting raster subset.  
**Origin:** C10, S1.

#### Description

The claim that frame rasterization scans all scene tiles is false as stated. The code selects a vertical row band and filters candidates by viewport intersection.

#### Rationale

`GetVisibleTiles` iterates rows derived from viewport bounds. `RenderFrameAsync` narrows the result to `rasterTiles`, which the later render path consumes. It checks every column in the selected rows, so row-band cost remains possible. See [MainWindow.xaml.cs](../../src/InfiniteCanvas.App/MainWindow.xaml.cs#L591) and [MainWindow.xaml.cs](../../src/InfiniteCanvas.App/MainWindow.xaml.cs#L632).

#### Counter-evidence and Deduplication

If the viewport spans every row, the code can touch every tile. No benchmark proves that candidate checks cause a performance issue.

#### Recommendation and Validation

Create no task. Revisit only if profiling shows row-band candidate checks are costly at supported layouts.

#### Related Artifacts

| Type | ID or path | Relationship |
| --- | --- | --- |
| Source | [MainWindow.xaml.cs](../../src/InfiniteCanvas.App/MainWindow.xaml.cs#L591) | Refutes the broad scan claim |
| Task | ICW-342 | Separate orchestration performance task |

#### Finding Sources

S1, S4, S22-S23.

### F-013 Callback exception diagnostics

**Axis:** Spec  
**Provenance:** Extension  
**Task disposition:** Create  
**Verification:** Confirmed  
**Severity:** P2  
**Confidence:** 99%. The callback catches suppress exceptions without local reporting.  
**Origin:** C11, S1.

#### Description

Coordinator completion and failure callbacks catch and suppress exceptions. This hides callback failures from diagnostics while isolating other callbacks.

#### Rationale

Several callback boundaries use empty catches. ICW-144 lists callback diagnostics as a follow-up, although its benchmark work is complete. See [TileWorkCoordinator.cs](../../src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs#L1026) and [ICW-144](../tasks/tickets/ICW-144-fast-scroll-tile-queue-stress-validation.md).

#### Counter-evidence and Deduplication

Callback isolation remains useful. The recommendation must preserve later callbacks and terminal cleanup. The benchmark task does not need to reopen.

#### Recommendation and Validation

ICW-376 requires safe failure reporting and tests that prove later callbacks and cleanup still run.

#### Related Artifacts

| Type | ID or path | Relationship |
| --- | --- | --- |
| Task | ICW-376 | New diagnostics follow-up |
| Task | ICW-144 | Completed benchmark owner with follow-up evidence |

#### Finding Sources

S1, S5, S17-S18.

### F-014 ADR index and status drift

**Axis:** Standards  
**Provenance:** Extension  
**Task disposition:** Update  
**Verification:** Confirmed  
**Severity:** P3  
**Confidence:** 100%. The index omits ADR-0008 and ADR-0004 states conflicting status text.  
**Origin:** C12, S1.

#### Description

The ADR index omits ADR-0008. ADR-0004 says Accepted in its header, Proposed in the index, and Proposed in its body. Its production description also conflicts with the current frame path.

#### Rationale

The index lists ADR-0001 through ADR-0007. ADR-0004 contains the conflicting states and describes active MainWindow pool integration. See [ADR index](../ADR/README.md#L5) and [ADR-0004](../ADR/0004-zero-copy-buffer-lifecycle-and-handoff-policy.md#L3).

#### Counter-evidence and Deduplication

ICW-349 links ADR-0008 but does not repair the index or ADR-0004 status. ICW-024 is Done and need not reopen for this separate corpus correction.

#### Recommendation and Validation

ICW-081 requires ADR-0008 registration and a consistent ADR-0004 status and implementation description. Keep the implementation decision in ICW-375.

#### Related Artifacts

| Type | ID or path | Relationship |
| --- | --- | --- |
| Task | ICW-081 | Index and corpus correction owner |
| Task | ICW-349 | Existing ADR-0008-related adapter work |
| ADR | [ADR-0004](../ADR/0004-zero-copy-buffer-lifecycle-and-handoff-policy.md) | Status and implementation drift |
| ADR | [ADR-0008](../ADR/0008-external-material-and-annotation-adapters.md) | Missing from index |

#### Finding Sources

S1, S20.

### F-015 Concurrent index publish contract

**Axis:** Spec  
**Provenance:** Extension  
**Task disposition:** Update  
**Verification:** Confirmed  
**Severity:** P2  
**Confidence:** 99%. The concurrent caller returns before the active publish completes.  
**Origin:** C14, S1.

#### Description

A concurrent `PublishSnapshotAsync` caller returns when another publish is in progress. It does not await that active publish. The duplicate ICW-063 tickets lack a live canonical owner.

#### Rationale

The early return occurs when `_publishInProgress` is already set, while the first caller builds and publishes the snapshot asynchronously. See [LiveSpatialIndexService.cs](../../src/InfiniteCanvas.Spatial/LiveSpatialIndexService.cs#L58) and [LiveSpatialIndexService.cs](../../src/InfiniteCanvas.Spatial/LiveSpatialIndexService.cs#L90).

#### Counter-evidence and Deduplication

The existing tests cover promotions and rebuilds but do not establish the concurrent-caller completion contract. ICW-081 already owns duplicate ticket reconciliation.

#### Recommendation and Validation

ICW-081 must canonicalize ICW-063 and assign this contract to that owner. Add a deterministic test for whether the second caller awaits, receives an explicit skipped result, or follows another documented outcome.

#### Related Artifacts

| Type | ID or path | Relationship |
| --- | --- | --- |
| Task | ICW-081 | Resolve duplicate identity and live owner |
| Task | Canonical ICW-063 | Own completion semantics after reconciliation |
| Source | [LiveSpatialIndexService.cs](../../src/InfiniteCanvas.Spatial/LiveSpatialIndexService.cs#L58) | Concurrent publish path |

#### Finding Sources

S1, S8, S17-S18.

### F-016 Dead layer-plan items

**Axis:** Spec  
**Provenance:** Unverified  
**Task disposition:** Defer  
**Verification:** Unverified  
**Severity:** None  
**Confidence:** 40%. The review did not trace the reported items through all call paths.  
**Origin:** C15, S1.

#### Description

The audit raises dead `CanvasLayerPlan` or revision items. The council did not verify call-site reachability or production impact.

#### Rationale

No direct call-path proof was collected in this review.

#### Counter-evidence and Deduplication

No evidence refutes the claim. Absence of a trace is not proof that the items are live or dead.

#### Recommendation and Validation

Defer task creation until a source trace identifies the unused members and their callers.

#### Related Artifacts

| Type | ID or path | Relationship |
| --- | --- | --- |
| Audit | [deep-dive audit](./infinitecanvaswpf-deep-dive-peer-audit-26-12-02-21-47-07.md) | Origin of C15 |

#### Finding Sources

S1, S22-S23.

### F-017 Mega-commit size

**Axis:** Standards  
**Provenance:** Rejected  
**Task disposition:** Reject  
**Verification:** Unverified  
**Severity:** None  
**Confidence:** 30%. No commit-history analysis was needed for this source-focused task.  
**Origin:** C16, S1.

#### Description

The audit notes commit size as a process concern. This review does not assess that historical concern as a source defect or actionable task.

#### Rationale

The council excluded this process observation from the current source and task reconciliation.

#### Counter-evidence and Deduplication

No evidence was collected to confirm or refute the process claim.

#### Recommendation and Validation

Create no ICW task in this synthesis. A separate process review can define an actionable acceptance criterion if needed.

#### Related Artifacts

| Type | ID or path | Relationship |
| --- | --- | --- |
| Audit | [deep-dive audit](./infinitecanvaswpf-deep-dive-peer-audit-26-12-02-21-47-07.md) | Origin of C16 |

#### Finding Sources

S1, S22-S23.

### F-018 Static Serilog concern

**Axis:** Standards  
**Provenance:** Unverified  
**Task disposition:** Defer  
**Verification:** Unverified  
**Severity:** None  
**Confidence:** 40%. The audit claim was explicitly not re-audited.  
**Origin:** C17, S1.

#### Description

The static Serilog concern remains outside the verified scope. This review makes no conclusion about its design or impact.

#### Rationale

The council did not inspect the logging path or its requirements.

#### Counter-evidence and Deduplication

No confirming or refuting evidence was collected.

#### Recommendation and Validation

Defer task creation until a targeted logging review traces consumers and the repository's diagnostic contract.

#### Related Artifacts

| Type | ID or path | Relationship |
| --- | --- | --- |
| Audit | [deep-dive audit](./infinitecanvaswpf-deep-dive-peer-audit-26-12-02-21-47-07.md) | Origin of C17 |

#### Finding Sources

S1, S22-S23.

### F-019 Settings reset and migration

**Axis:** Spec  
**Provenance:** Unverified  
**Task disposition:** Defer  
**Verification:** Unverified  
**Severity:** None  
**Confidence:** 40%. The audit claim was explicitly not re-audited.  
**Origin:** C18, S1.

#### Description

The settings reset and migration concern remains outside this review's verified scope. This review makes no conclusion about user impact.

#### Rationale

The council did not inspect the settings migration path or its tests.

#### Counter-evidence and Deduplication

No confirming or refuting evidence was collected.

#### Recommendation and Validation

Defer task creation until a targeted settings migration review identifies the affected values and a reproducible compatibility failure.

#### Related Artifacts

| Type | ID or path | Relationship |
| --- | --- | --- |
| Audit | [deep-dive audit](./infinitecanvaswpf-deep-dive-peer-audit-26-12-02-21-47-07.md) | Origin of C18 |

#### Finding Sources

S1, S22-S23.

## Assumptions

| ID | Assumption | Effect if false | Evidence needed | Owner |
| --- | --- | --- | --- | --- |
| A-1 | The intended frame handoff contract must match the production path. | ICW-375 may need a different acceptance boundary. | Maintainer decision and current-path integration check. | ICW-375 |
| A-2 | Live append requires consistent published state across rows, bounds, index, revisions, and notifications. | ICW-368 may define a recoverable partial-commit contract instead of atomic batching. | Product and implementation decision plus behavior test. | ICW-368 |
| A-3 | Concurrent index publish callers need a documented completion result. | ICW-063 acceptance may choose an explicit skip instead of waiting. | API contract decision and deterministic test. | ICW-081, canonical ICW-063 |
| A-4 | Native FastNoise provisioning is required in CI. | ICW-129 may choose a different build artifact contract. | Maintainer decision and successful CI run. | ICW-129 |

## Open Questions

| ID | Question | Why it matters | Cheapest resolution | Owner |
| --- | --- | --- | --- | --- |
| Q-1 | Should multi-row append commit atomically or expose a documented recoverable partial commit? | Determines ICW-368 behavior and tests. | Specify the failure policy and add a gated test. | ICW-368 |
| Q-2 | Should a concurrent index publish caller wait, skip explicitly, or enqueue? | Determines the canonical ICW-063 contract. | Resolve ticket identity, select contract, and test it. | ICW-081, canonical ICW-063 |
| Q-3 | Should production retain bitmap copies or reconnect the composition-fenced pool? | Changes the frame ownership contract. | Verify production path and obtain matched Release measurements before a performance decision. | ICW-375 |
| Q-4 | Can the pinned test DLL supply the expected runtime asset, or does CI need another build source? | The expected path is absent, and the available test DLL differs from the local file. | Compare ABI and runtime behavior, then run a clean CI build. | ICW-129 |
| Q-5 | Which cache task owns policy implementation, ICW-104 or ICW-305? | Prevents duplicate work and conflicting acceptance criteria. | Compare ticket scopes under ICW-081. | ICW-081 |

## Requests

| Priority | Request | Rationale | Required response |
| --- | --- | --- | --- |
| P1 | Decide the production frame-handoff contract. | Source and ADR text disagree, but performance is unmeasured. | Select the intended path and state whether performance evidence is required. |
| P1 | Define live-append failure semantics. | The implementation mutates state before the later publication steps. | Choose atomic batching or a recoverable partial-commit contract. |
| P2 | Define concurrent index publish completion semantics. | A concurrent caller returns before the current publish completes. | Choose wait, explicit skip, queueing, or another testable outcome. |
| P2 | Define a validated CI source for `FastNoise.dll`. | The cited CI run stops at solution build, and the pinned test DLL has no compatibility proof. | Confirm the binary source and provide a successful clean-checkout run. |

## Source Ledger

| ID | Source | Type | Revision or date | Read directly | Use and limitation |
| --- | --- | --- | --- | --- | --- |
| S1 | [deep-dive audit](./infinitecanvaswpf-deep-dive-peer-audit-26-12-02-21-47-07.md) | Audit | 6020e4d, corrected by 9737722 | yes | Claim source; not proof of its own findings. |
| S2 | Commit `9737722772af04f98a03ddc7107b68e6f81e9f95` | Git commit | 2026-12-02 | yes | Corrects the pinned CI workflow link. |
| S3 | Commit `6020e4dde9e546127df70377273f0d8dcbccb7b4` | Git commit | 2026-12-02 | yes | Adds the audit report. |
| S4 | [MainWindow.xaml.cs](../../src/InfiniteCanvas.App/MainWindow.xaml.cs) | Code | `af021eda` source baseline | yes | Live append, visible row selection, and frame publication. |
| S5 | [TileWorkCoordinator.cs](../../src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs) | Code | `af021eda` source baseline | yes | Admission, disposal, callbacks, claimant locks, and interest reads. |
| S6 | [BackgroundTileContracts.cs](../../src/InfiniteCanvas.Rendering/BackgroundTileContracts.cs) | Code | `af021eda` source baseline | yes | Interest-set construction and default-value behavior. |
| S7 | [CoalescingAsyncAction.cs](../../src/InfiniteCanvas.Core/CoalescingAsyncAction.cs) | Code | `af021eda` source baseline | yes | Request and worker retirement protocol. |
| S8 | [LiveSpatialIndexService.cs](../../src/InfiniteCanvas.Spatial/LiveSpatialIndexService.cs) | Code | `af021eda` source baseline | yes | Concurrent snapshot publish behavior. |
| S9 | [ci.yml](../../.github/workflows/ci.yml) | Workflow | `af021eda` source baseline | yes | Recursive submodule checkout and build sequence. |
| S10 | [InfiniteCanvas.Rendering.csproj](../../src/InfiniteCanvas.Rendering/InfiniteCanvas.Rendering.csproj) | Project | `af021eda` source baseline | yes | Native DLL build input and managed bindings. |
| S11 | `.gitmodules` and pinned Git tree | Git metadata | `af021eda` | yes | Confirms the expected `inc` path is absent and the managed submodule is pinned. |
| S12 | GitHub Actions run 47028933279 | CI log | Head `af021eda` | yes | Confirms missing-DLL solution-build failure; head differs from fixed point. |
| S13 | [TileWorkCoordinatorTests.cs](../../tests/InfiniteCanvas.Tests/TileWorkCoordinatorTests.cs) and [CoalescingAsyncActionTests.cs](../../tests/InfiniteCanvas.Tests/CoalescingAsyncActionTests.cs) | Tests | `af021eda` source baseline | yes | Existing coverage; tests were inspected, not run at the fixed point. |
| S14 | [CanvasFrame.cs](../../src/InfiniteCanvas.Controls/CanvasFrame.cs), [FrameBufferPool.Windows.cs](../../src/InfiniteCanvas.Rendering/FrameBufferPool.Windows.cs), and [FrameBufferPoolTests.cs](../../tests/InfiniteCanvas.Windows.Tests/FrameBufferPoolTests.cs) | Code and tests | `af021eda` source baseline | yes | Contract and pool helper coverage; tests do not prove production integration. |
| S15 | MainWindow test search, including `EpochWiringTests`, `CanvasScrollbarWiringTests`, and tile generator tests | Tests | `af021eda` source baseline | yes | Search found no direct append orchestration test; search is not proof of all indirect coverage. |
| S16 | [ICW-318 composition handoff ticket](../tasks/tickets/ICW-318-composition-fenced-buffer-handoff.md) and 2026-08-04 handoff | Task and handoff | Fixed-point tree | yes | Historical pool integration description; not current production evidence. |
| S17 | [active-tasks.md](../tasks/active-tasks.md) and [task-tracker.md](../tasks/task-tracker.md) | Task trackers | Fixed-point tree, then updated 2026-12-02 | yes | Current task coverage and this synthesis's durable actions. |
| S18 | Related ICW tickets, including ICW-005, ICW-063, ICW-081, ICW-104, ICW-129, ICW-144, ICW-305, ICW-335, and ICW-349 | Tasks | Fixed-point tree | yes | Existing ownership and overlap; duplicate ticket IDs remain unresolved. |
| S19 | [functional requirements](../requirements/functional-requirements-and-invariants.md) | Requirement | Updated 2026-12-02 | yes | Includes the live batch publication invariant. |
| S20 | [ADR index](../ADR/README.md), [ADR-0004](../ADR/0004-zero-copy-buffer-lifecycle-and-handoff-policy.md), and [ADR-0008](../ADR/0008-external-material-and-annotation-adapters.md) | ADR | Fixed-point tree | yes | Confirms index omission and ADR-0004 status/implementation drift. |
| S21 | `D:\Temp\Subagents\audit-synthesis-2026-12-02-2156\master-findings.md`, `council-evidence-pack.md`, and `run-manifest.md` | Recovery artifacts | 2026-12-02 | yes | Preserves extracted candidates, fixed point, and scope. |
| S22 | Three independent seat reports under `D:\Temp\Subagents\audit-synthesis-2026-12-02-2156\seat-*` | Council reports | 2026-12-02 | yes | Independent source, concurrency, and task-coverage reviews. |
| S23 | Audit commit history and fixed-point resolution | Git history | 6020e4d, 9737722, `af021eda` | yes | Confirms report introduction, link correction, and code baseline. |
| S24 | Pinned `FastNoise2Bindings/CSharp/test/FastNoise.dll` and sample project | Submodule artifact | `fae174e81092f02796347e776ad89c501d2686a8` | yes | Candidate test DLL. It differs from the local ignored DLL at the expected path. Runtime compatibility is unverified. |

## Task and Sprint Updates

| Finding | Task action | Tracker locations | Sprint impact |
| --- | --- | --- | --- |
| F-001 | Extend existing ICW-129 with native DLL provisioning. Keep ICW-335 Done. | ICW-129 ticket and both trackers | CI dependency gate; no new task |
| F-002 | Create ICW-368 and record the live-batch invariant. | ICW-368 ticket, both trackers, requirements registry | New behavior gate |
| F-003-F-008 | Create ICW-369 through ICW-374 for distinct lifecycle, cleanup, callback, coalescer, and interest contracts. | Tickets and both trackers | Separate deterministic concurrency gates |
| F-009 | Create ICW-375 for current frame-contract reconciliation. Preserve ICW-318 historical completion. | ICW-375 ticket, both trackers, ICW-318 references | Architecture choice remains open |
| F-010-F-011, F-014-F-015 | Extend ICW-081 with identity, ADR, cache-owner, and ICW-063 completion-contract reconciliation. | ICW-081 ticket and both trackers | Resolve canonical owners before implementation |
| F-012 | No task. Reject the all-tile scan claim. | None | No change |
| F-013 | Create ICW-376 for callback diagnostics. Keep ICW-144's benchmark work complete. | ICW-376 ticket, both trackers | Focused diagnostics follow-up |
| F-016-F-019 | Defer or reject without new tasks. | None | Await evidence or separate process scope |

## Validation

- Baseline before adding audit tickets: `pwsh -NoProfile -File scripts/Validate-TaskTracker.ps1 -Path docs/tasks` passed 252 task files and skipped 5 legacy files.
- Final validation: `pwsh -NoProfile -File scripts/Validate-TaskTracker.ps1 -Path docs/tasks` passed 261 task files and skipped 5 legacy markdown files.
- Whitespace validation: `git diff --check` passed. Git emitted a line-ending warning for the unrelated working-copy change to `README.md`.
