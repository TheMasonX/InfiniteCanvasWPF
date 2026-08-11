# Audit Synthesis Second Pass

**Description:** Independently verify the supplied audit series against current source at `HEAD` and reconcile durable task ownership.
**Repo:** `InfiniteCanvasWPF`
**Fixed point:** `267e8c13e5decafa9150d4141067700511139643`
**Latest commit:** `267e8c13e5decafa9150d4141067700511139643` - `Reduce tile coordinator log flooding and track mip strip research`
**ID Hash:** `audit-synthesis-second-pass-2026-08-10`
**Author:** GitHub Copilot
**Timestamp:** 2026-08-10 20:01 US Central
**Review mode:** Full reconciliation, current-source second pass
**Scope:** Twelve supplied audit and handoff files, current source, tests, requirements, ADRs, task tickets, active tracker, and task log.

## Executive Summary

This second pass reviewed all twelve supplied documents at the fixed point above. It extracted 74 finding-like claims, then independently checked the material claims against current source and task records. The review confirms the existing synthesis direction and corrects additional stale task wording.

The material results are: 8 confirmed or partially confirmed mechanisms, 7 refuted historical claims, 4 unverified hypotheses or evidence gaps, and multiple duplicate or corroborating claims. The highest-risk confirmed gap is transactional scene regeneration without rollback evidence. The highest-risk rendering migration gap is the ICW-076 scene-reset and re-request interleaving, which can strand replacement reservation ownership until a deterministic test proves the ordering.

No source or configuration changes were made. Existing task owners remain authoritative. No duplicate ICW key was created.

## Review Method and Coverage

The review used current `HEAD`, direct source reads, focused council reviews, task-ticket cross-reference, and the existing synthesis report. The council seats covered viewport architecture, coordinator and concurrency behavior, and implementation sequencing and standards.

The review validated task metadata with:

`pwsh -NoProfile -File scripts/Validate-TaskTracker.ps1 -Path docs/tasks`

Result: `Validated 235 task file(s); skipped 5 legacy markdown file(s).`

The review did not run a WPF failure-injection test for regeneration, a deterministic reset and re-request materializer test, a benchmark run with diagnostics activation, or external-host runtime stress. The strategic audit's historical line-count trend was not reconstructed from fixed revisions.

## Table of Findings

| ID | Short name | Axis | Disposition | Verification | Severity | Confidence | Task | Sources |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| F-001 | Transactional regeneration gap | Spec | Update | Partially confirmed | P0 | 93% | ICW-P0-TRANSACTIONAL-REGEN | S1, S14, S15 |
| F-002 | Materializer reset ordering | Spec | Update | Partially confirmed | P1 | 88% | ICW-076, ICW-150 | S1, S6, S16 |
| F-003 | Callback failure contract | Spec | Defer | Unverified | P1 | 84% | ICW-340 | S1, S3 |
| F-004 | Active path remains sample-specific | Spec | Keep | Confirmed | P1 | 96% | ICW-337, ICW-343, ICW-076 | S1, S3, S5 |
| F-005 | Render orchestration repetition | Standards | Update | Confirmed | P2 | 98% | ICW-342 | S1, S10 |
| F-006 | Diagnostics activation evidence | Standards | Update | Confirmed | P2 | 96% | ICW-132, ICW-133 | S1, S10 |
| F-007 | Rounded integer interval validation | Standards | Update | Confirmed | P2 | 98% | ICW-067 | S1, S10 |
| F-008 | Documentation corpus consistency | Standards | Update | Confirmed | P1 | 96% | ICW-081 | S1, S14 |
| F-009 | Historical coordinator and compositor claims | Spec | Close | Refuted | none | 99% | ICW-327, ICW-328, ICW-329, ICW-330, ICW-350 | S1, S2, S4 |
| F-010 | Historical viewport ownership claims | Spec | Close | Refuted | none | 98% | ICW-314, ICW-316 | S1, S3, S7 |
| F-011 | Label comparator defect | Spec | Reject | Refuted | none | 94% | ICW-347 | S1, S10 |
| F-012 | Multi-claimant MVP necessity | Spec | Defer | Unverified | P2 | 70% | None | S1, S11 |
| F-013 | Strategic MainWindow growth trend | Standards | Defer | Unverified | P2 | 62% | ICW-022, ICW-081 | S1, S12 |

## Findings

### F-001 Transactional Regeneration Gap

**Axis:** Spec
**Provenance:** Corroboration
**Task disposition:** Update
**Verification:** Partially confirmed
**Severity:** P0
**Confidence:** 93%, direct source tracing confirms destructive mutation before asynchronous generation, but runtime failure impact remains untested.

#### Description

`RegenerateSceneAsync` clears or replaces scene state before generation and publication complete. Its `finally` block restores UI and gate state, but the current evidence does not show restoration of the previous scene after generation failure or cancellation.

#### Rationale

The current task records the mutation sequence and the missing rollback boundary in [ICW-P0-TRANSACTIONAL-REGEN.md](../tasks/tickets/ICW-P0-TRANSACTIONAL-REGEN.md#L29-L47). The mechanism remains a task-level concern, not an implementation claim.

#### Counter-evidence and Deduplication

No failure-injection test was run. This finding corroborates earlier regeneration and lifecycle audits. It is distinct from ICW-076 materializer reset ordering because it concerns the application scene transaction.

#### Recommendation and Validation

Add a generation-failure and cancellation test that preserves the prior tiles, annotations, spatial index, bounds, and user-visible error state. Run the focused regeneration test before implementation closure.

#### Finding Sources

S1, S14, S15.

### F-002 Materializer Reset Ordering

**Axis:** Spec
**Provenance:** Corroboration
**Task disposition:** Update
**Verification:** Partially confirmed
**Severity:** P1
**Confidence:** 88%, direct source evidence shows the ordering window, but no deterministic interleaving test demonstrates the leak.

#### Description

`AdvanceScene` clears materializer reservation state before coordinator cancellation. A same-key request can enter that interval and coalesce onto old work. The old completion then carries the old attempt identity, leaving replacement ownership unresolved.

#### Rationale

The existing ICW-076 ticket records the scene-reset race, current complete-key behavior, and missing reset-and-re-request test in [ICW-076-background-tile-mip-levels.md](../tasks/tickets/ICW-076-background-tile-mip-levels.md#L155-L205). The concurrency review confirms ordinary cancellation and attempt-aware release are covered, while reset interleaving is not.

#### Counter-evidence and Deduplication

Stale scene completions are rejected, claimant cancellation is wired, and ordinary cancellation tests pass. This is not a re-filing of ICW-327 through ICW-330.

#### Recommendation and Validation

Add a deterministic reset-and-re-request test that blocks the cancellation boundary, submits the same key, releases old work, and asserts the replacement reservation reaches zero. Define terminal behavior when canceled work returns success.

#### Finding Sources

S1, S2, S6, S16.

### F-003 Callback Failure Contract

**Axis:** Spec
**Provenance:** Extension
**Task disposition:** Defer
**Verification:** Unverified
**Severity:** P1
**Confidence:** 84%, control flow shows the callback boundary but no failure-injection result exists.

#### Description

`CanvasControl` publishes the layer callback after stale checks and before raster and view-model mutation. The current task does not define the result when host callback code mutates visuals and then throws.

#### Rationale

The current callback ordering and pending rollback concern are recorded in [ICW-340-atomic-material-layer-plan-publication.md](../tasks/tickets/ICW-340-atomic-material-layer-plan-publication.md#L42-L73). The second pass adds a testable callback-failure acceptance criterion.

#### Counter-evidence and Deduplication

Rejected-frame and layer-order tests already pass. The open issue is callback failure behavior, not stale-frame rejection or frame identity.

#### Recommendation and Validation

Choose transactional rollback or compensating cleanup. Add a failure-injection test that proves raster and view-model state remain unchanged after callback failure.

#### Finding Sources

S1, S3.

### F-004 Active Path Remains Sample-Specific

**Axis:** Spec
**Provenance:** Corroboration
**Task disposition:** Keep
**Verification:** Confirmed
**Severity:** P1
**Confidence:** 96%, current MainWindow source and ticket scope directly show sample tile and annotation types in the active path.

#### Description

The reusable control and materializer contracts are source-neutral, but active composition still uses sample-specific tile and annotation types. External-host parity therefore remains incomplete.

#### Rationale

The viewport review found current identity and control boundaries in [CanvasFrame.cs](../src/InfiniteCanvas.Controls/CanvasFrame.cs#L67-L98) and [CanvasControl.xaml.cs](../src/InfiniteCanvas.Controls/CanvasControl.xaml.cs#L216-L276), while MainWindow sample coupling remains recorded in [ICW-337-external-material-inspection-readiness.md](../tasks/tickets/ICW-337-external-material-inspection-readiness.md#L29-L64). ICW-343 owns adapter extraction.

#### Counter-evidence and Deduplication

ICW-316 physical extraction, ICW-314 control-owned selection and tooltip registration, semantic identity, stale rejection, and materializer contracts are already implemented. These facts narrow the remaining work; they do not close the adapter boundary.

#### Recommendation and Validation

Require one external host fixture with arbitrary tile bounds, priority ordering, heterogeneous annotations, and no sample types in reusable contracts. Keep ICW-337, ICW-343, and ICW-341 open.

#### Finding Sources

S1, S3, S5, S7.

### F-005 Render Orchestration Repetition

**Axis:** Standards
**Provenance:** Corroboration
**Task disposition:** Update
**Verification:** Confirmed
**Severity:** P2
**Confidence:** 98%, repeated request construction and scene-wide metric scans are directly visible in the current render path.

#### Description

`RenderFrameAsync` constructs equivalent background requests in multiple stages and scans the complete tile collection for aggregate metrics after publication. Runtime cost is not yet measured.

#### Rationale

The current owned scope is recorded in [ICW-342-render-orchestration-tile-scan-amortization.md](../tasks/tickets/ICW-342-render-orchestration-tile-scan-amortization.md#L28-L71). This is a maintainability and performance measurement finding, not proof of a user-visible frame-time regression.

#### Recommendation and Validation

Add an orchestration benchmark, reuse one visible tile snapshot and one request per tile, and compare allocations and predicate counts.

#### Finding Sources

S1, S10.

### F-006 Diagnostics Activation Evidence

**Axis:** Standards
**Provenance:** Corroboration
**Task disposition:** Update
**Verification:** Confirmed
**Severity:** P2
**Confidence:** 96%, tests activate diagnostics but no benchmark consumer was found in the reviewed source.

#### Description

`RenderingDiagnostics` is opt-in. The reviewed benchmark sources do not activate it, so existing benchmark artifacts do not provide stage-correlated diagnostics evidence.

#### Recommendation and Validation

Decide whether one benchmark case or a separate diagnostics mode activates the scope. Record the choice under ICW-132 and ICW-133 before claiming stage-correlated results.

#### Finding Sources

S1, S10.

### F-007 Rounded Integer Interval Validation

**Axis:** Standards
**Provenance:** Corroboration
**Task disposition:** Update
**Verification:** Confirmed
**Severity:** P2
**Confidence:** 98%, direct source logic permits an empty rounded integer interval before `Math.Clamp`.

#### Description

`BoundedNumeric` can round a decimal minimum upward and maximum downward into an inverted integer interval. The current ticket ICW-067 owns the fix and regression test.

#### Recommendation and Validation

Reject empty integer intervals before clamping and add the focused `BoundedNumeric` test. Do not create ICW-353.

#### Finding Sources

S1, S10.

### F-008 Documentation Corpus Consistency

**Axis:** Standards
**Provenance:** Corroboration
**Task disposition:** Update
**Verification:** Confirmed
**Severity:** P1
**Confidence:** 96%, the current inventory and task records show duplicate identities and validator coverage limits.

#### Description

The task corpus contains duplicate identities and status drift that can create duplicate work. The validator checks schema shape but does not yet enforce identity uniqueness, tracker parity, archive references, or active-path integrity.

#### Recommendation and Validation

Keep ICW-081 as the sole owner. Complete its fixed-point inventory, archive manifest, redirects, validator extensions, and post-migration validation.

#### Finding Sources

S1, S14.

### F-009 Historical Coordinator and Compositor Claims

**Axis:** Spec
**Provenance:** Correction
**Task disposition:** Close
**Verification:** Refuted
**Severity:** none
**Confidence:** 99%, current source and focused tests directly cover the reported mechanisms.

#### Description

Claims that claimant registration refresh, active-count ownership, resident-mip scanning, coordinator lock semantics, compositor fencing, or log demotion are missing describe historical states. Current task owners ICW-327, ICW-328, ICW-329, ICW-330, and ICW-350 are Done.

#### Recommendation and Validation

Do not recreate these findings. Preserve historical reports as provenance only and rerun focused tests when adjacent code changes.

#### Finding Sources

S1, S2, S4.

### F-010 Historical Viewport Ownership Claims

**Axis:** Spec
**Provenance:** Correction
**Task disposition:** Close
**Verification:** Refuted
**Severity:** none
**Confidence:** 98%, current control source and consumer-host tests directly disprove the old ownership description.

#### Description

The old claim that canvas extraction was incomplete and that tooltip ownership remained wholly in MainWindow is stale. CanvasControl now owns hit testing, selection notifications, tooltip registration, and cleanup. MainWindow retains application-specific selection projection.

#### Recommendation and Validation

Keep ICW-314 Done, but retain its current-state wording. Do not reopen physical extraction or re-file the old ownership claim.

#### Finding Sources

S1, S3, S7.

### F-011 Label Comparator Defect

**Axis:** Spec
**Provenance:** Correction
**Task disposition:** Reject
**Verification:** Refuted
**Severity:** none
**Confidence:** 94%, queue polarity and final ordering explain the observed comparator direction; the boundary test remains absent.

#### Description

The reported opposite-ID comparator defect is not supported. The queue removes the worst candidate, while final output ordering preserves the intended lower-ID boundary result.

#### Recommendation and Validation

Add the tied-priority boundary regression test under ICW-347. Do not change comparator code without a product decision that changes the tie policy.

#### Finding Sources

S1, S10.

### F-012 Multi-Claimant MVP Necessity

**Axis:** Spec
**Provenance:** Rejected
**Task disposition:** Defer
**Verification:** Unverified
**Severity:** P2
**Confidence:** 70%, the audit states a product hypothesis without a requirement or host test that resolves it.

#### Description

The claim that multi-claimant coordinator support is unnecessary for the MVP is a product decision. Current coordinator identity and token behavior do not prove or disprove future host needs.

#### Recommendation and Validation

No task is created. Resolve this only if the external host contract requires a simpler ownership model.

#### Finding Sources

S1, S11.

### F-013 Strategic MainWindow Growth Trend

**Axis:** Standards
**Provenance:** Rejected
**Task disposition:** Defer
**Verification:** Unverified
**Severity:** P2
**Confidence:** 62%, the supplied trend lacks a reconstructed fixed-point line-count ledger.

#### Description

The strategic audit's historical MainWindow growth claim is not independently verified at the pinned revision. Current decomposition work remains owned by ICW-022 and the external-boundary work by ICW-314 and ICW-337.

#### Recommendation and Validation

Do not treat historical line counts as runtime evidence. Reconstruct a revision-by-revision ledger before changing priority or creating a new task.

#### Finding Sources

S1, S12.

## Assumptions

| ID | Assumption | Effect if false | Evidence needed | Owner |
| --- | --- | --- | --- | --- |
| A-1 | `HEAD` is the intended current review point. | Findings may not describe the user's target state. | Confirm branch or commit before implementation. | User |
| A-2 | Existing uncommitted documentation changes belong to the current audit reconciliation. | A ticket update could overlap another agent's work. | Review the working-tree diff before commit. | Repository owner |
| A-3 | The external host requires arbitrary tile and annotation providers. | ICW-337 and ICW-343 priority may change. | Host contract or product decision. | Product owner |

## Open Questions

| ID | Question | Why it matters | Cheapest resolution | Owner |
| --- | --- | --- | --- | --- |
| Q-1 | What is the required callback failure contract for ICW-340? | Determines rollback and acceptance tests. | Add a throwing callback fixture and record the observed state. | Canvas owner |
| Q-2 | Can reset and re-request coalesce onto old work? | Determines whether ICW-076 strands replacement reservations. | Add the deterministic blocked-boundary test. | Rendering owner |
| Q-3 | What terminal state applies when canceled work returns success? | Prevents unprotected resident publication. | Define the callback policy and add a focused test. | Rendering owner |
| Q-4 | Should diagnostics activation be a benchmark mode or a separate suite? | Determines evidence quality for ICW-132 and ICW-133. | Record one benchmark contract decision. | Performance owner |
| Q-5 | What tie policy should the label boundary test encode? | Prevents a test from freezing an unintended product rule. | Confirm lower-ID or higher-ID retention. | Product owner |

## Requests

| Priority | Request | Rationale | Required response |
| --- | --- | --- | --- |
| P1 | Define ICW-340 callback failure behavior. | The current boundary has no rollback contract. | Choose rollback or compensating cleanup and add the test. |
| P1 | Provide the ICW-076 reset interleaving test result. | Static evidence identifies a race window without reproduction. | Record reservation and callback outcomes. |
| P2 | Confirm the label tie policy. | The comparator claim is refuted, but the intended boundary policy is not explicit. | State the expected winner. |

## Source Ledger

| ID | Source | Type | Revision or date | Read directly | Use and limitation |
| --- | --- | --- | --- | --- | --- |
| S1 | Twelve supplied audit and handoff files listed below | audit corpus | 2026-08-06 through 2026-08-10 | yes | Claims only. Audit prose is not source proof. |
| S2 | `src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs`, `tests/InfiniteCanvas.Tests/TileWorkCoordinatorTests.cs` | code and test | `HEAD` | yes | Coordinator and claimant evidence. |
| S3 | `src/InfiniteCanvas.Controls/CanvasControl.xaml.cs`, `src/InfiniteCanvas.Controls/CanvasFrame.cs`, `tests/InfiniteCanvas.Windows.Tests/CanvasControlConsumerHostTests.cs` | code and test | `HEAD` | yes | Control boundary, identity, selection, tooltip, and layer evidence. |
| S4 | `src/InfiniteCanvas.Rendering/FrameBufferPool.Windows.cs`, `tests/InfiniteCanvas.Windows.Tests/FrameBufferPoolTests.cs` | code and test | `HEAD` | yes | Composition fence evidence. |
| S5 | `src/InfiniteCanvas.App/MainWindow.xaml.cs`, `src/InfiniteCanvas.Rendering/BackgroundTileMaterializer.cs` | code | `HEAD` | yes | Active sample and materializer path evidence. |
| S6 | `src/InfiniteCanvas.Rendering/BackgroundTileMaterializer.cs`, `tests/InfiniteCanvas.Tests/BackgroundTileMaterializerTests.cs` | code and test | `HEAD` | yes | Reset, attempt, and reservation evidence. |
| S7 | `docs/ADR/0007-canvas-reusable-component-boundary.md`, `docs/ADR/0005-source-agnostic-background-tile-mips.md` | ADR | `HEAD` | yes | Architecture and staged migration requirements. |
| S8 | `DesignDoc.md`, `README.md`, `docs/requirements/functional-requirements-and-invariants.md` | design and requirements | `HEAD` | yes | Specification axis and validation commands. |
| S9 | `docs/tasks/active-tasks.md`, `docs/tasks/task-tracker.md`, `docs/tasks/tickets/` | task corpus | working tree | yes | Ownership and status. Existing uncommitted edits retained. |
| S10 | `docs/audits/audit-synthesis-reconciliation-26-08-10-18-46-21.md` | prior synthesis | working tree | yes | Prior dispositions. This report independently checks them. |
| S11 | `docs/audits/icw-streamlining-audit-delta-9.md`, `docs/audits/icw-streamlining-audit-delta-10.md`, `docs/audits/icw-streamlining-audit-delta-11.md`, `docs/audits/icw-streamlining-audit-delta-12.md`, `docs/audits/icw-simplification-audit-delta-13.md` | audit files | 2026-08-10 | yes | Streamlining and product-hypothesis claims. |
| S12 | `docs/audits/infinitecanvaswpf-icw-strategic-complexity-audit-26-08-10-23-26-34.md` | audit | 2026-08-10 | yes | Complexity claims. Historical trend not independently reconstructed. |
| S13 | `docs/audits/icw-viewport-requirements-audit.md`, `docs/audits/infinitecanvaswpf-implementer-handoff-26-08-06-19-53-24.md` | audit and handoff | 2026-08-06 | yes | Viewport requirements and implementation status claims. |
| S14 | `docs/audits/infinitecanvaswpf-icw-delta-findings-26-08-06-04-56-54.md`, `docs/audits/infinitecanvaswpf-icw-delta-findings-26-08-09-19-00-39.md`, `docs/audits/infinitecanvaswpf-icw-delta-findings-26-08-10-01-04-29.md`, `docs/audits/infinitecanvaswpf-icw-delta-findings-26-08-10-23-03-40.md` | audit files | 2026-08-06 through 2026-08-10 | yes | Delta claims and stale historical states. |
| S15 | `docs/tasks/tickets/ICW-P0-TRANSACTIONAL-REGEN.md` | task | working tree | yes | Existing owner for transactional regeneration. |
| S16 | `D:\Temp\Subagents\audit-synthesis-20260810-second-pass\master-findings-extract.json` | recovery artifact | 2026-08-10 | yes | Extracted claim inventory. Intermediate artifact remains outside repository. |

## Task and Sprint Updates

| Finding | Task action | Tracker locations | Sprint impact |
| --- | --- | --- | --- |
| F-001 | Update existing task evidence and retain Proposed status. | ICW-P0-TRANSACTIONAL-REGEN ticket, active tracker when applicable. | Keep P0 lifecycle gate before closure. |
| F-002 | Keep ICW-076 and ICW-150 In Progress. | Both tickets and current tracker rows. | Add reset-ordering evidence before migration closure. |
| F-003 | Add callback-failure acceptance gate to ICW-340. | ICW-340 ticket. | Blocks external layer readiness completion. |
| F-004 | Keep ICW-337 and ICW-343 open with staged readiness wording. | ICW-337 ticket, ICW-343 ticket, ICW-076 ticket. | No new key. |
| F-005 | Update ICW-342 evidence and scope. | ICW-342 ticket, active tracker, task log. | Benchmark before optimization claim. |
| F-006 | Update ICW-132 and ICW-133 activation decision. | Both tickets, task log. | No benchmark percentage claim until activation is explicit. |
| F-007 | Update ICW-067 with empty interval regression. | ICW-067 ticket, task log. | No new key. |
| F-008 | Keep ICW-081 as sole documentation owner. | ICW-081 ticket, active tracker, task log. | Archive and validator work remains open. |
| F-009 | Close as historical and do not re-file. | ICW-327, ICW-328, ICW-329, ICW-330, ICW-350. | None. |
| F-010 | Keep ICW-314 Done with current-state wording. | ICW-314 ticket, active tracker if present. | None. |
| F-011 | Reject defect, add boundary test under ICW-347. | ICW-347 ticket, task log. | Test gap remains. |
| F-012 | Defer without task. | None. | Product decision only. |
| F-013 | Defer historical trend until line-count ledger exists. | ICW-022 and ICW-081 remain owners. | No priority change. |
