# External Viewport Audit Synthesis

**Description:** Reconcile 21 private external viewport audits against the repository and capture accepted work without copying sensitive source content.
**Repo:** InfiniteCanvasWPF
**Fixed point:** `2de89b56e5faee2e8aaa41f179d5a64e3b861d53`
**Latest commit:** `2de89b56e5faee2e8aaa41f179d5a64e3b861d53`
**ID Hash:** `external-viewport-audit-synthesis-2026-08-22`
**Author:** GitHub Copilot
**Timestamp:** 2026-08-22 09:51 US Central
**Review mode:** Full reconciliation
**Scope:** 21 private audits, source verification, council review, current tasks, requirements, ADRs, tests, and implementation surfaces.

## Executive Summary

All 21 private audit files were read directly. Verification grouped their claims into 15 mechanisms: 5 Confirmed, 6 Partially confirmed, 1 Refuted, 2 Duplicate, and 1 Unverified.

Accepted work updates existing owners ICW-029, ICW-076, ICW-313, ICW-337, ICW-338, ICW-340, ICW-341, ICW-343, and ICW-081. No new ICW key was created. The frame-context item remains a candidate until the first-host consumer matrix is approved. The disposed-success cleanup item remains absorbable by ICW-029.

The highest-risk result is readiness blocking. Lifecycle, reset epoch ownership, callback failure, overlap ordering, and host evidence remain incomplete. The existing layer-plan claim is refuted and remains closed under existing work.

The first pass under-captured the target consumer contract. The audit source requires more than infrastructure readiness. It requires compatibility with viewport areas and fit state, configurable interaction modes, material-space coordinate conversion, display mapping, a minimum feature-layer set, and the complete inspection workflow. These requirements are now recorded under ICW-337 and the requirements registry.

## Target Consumer MVP Coverage

| Consumer requirement | Captured before this review | Durable action |
| --- | --- | --- |
| Viewport areas, focus, fit state, and manual-operation behavior | Partial | Added to ICW-337 and requirements registry |
| Configurable interaction modes | Partial | Kept bounded under ICW-313 and added to ICW-337 |
| Immutable material, raster, and screen frame context | Candidate only | Added as a first-host requirement. New task remains deferred pending consumer approval |
| Minimum feature layers, including raster, mapping, annotations, sparse imagery, grid, rulers, readout, and plot | Partial | Added to ICW-337, ICW-340, ICW-343, and requirements registry |
| Physical units and transfer mapping | Deferred too broadly | Kept source-owned and added as an explicit host matrix decision |
| Point and region inspection workflow | Distributed across older tasks | Added as one ICW-337 readiness contract |
| Lifecycle, reset, overlap, identity, and adapter evidence | Yes | Existing owners and evidence gates remain authoritative |

## Review Method and Coverage

The repository revision was pinned before claim review. External reports were treated as provenance, not proof. Independent source verification checked current code, focused tests, ADRs, requirements, task records, and tracker state. A three-seat council reviewed the grouped findings and sequencing.

No source code, private audit file, private audit path, or private audit prose entered the repository. No WPF runtime stress, fresh benchmark, or Visual Studio profile ran during this synthesis.

## Table of Findings

| ID | Short name | Axis | Disposition | Verification | Severity | Confidence | Task | Sources |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| F-001 | Cache source identity split | Spec | Update | Confirmed | P1 | 93% | ICW-076 | S01-S21 |
| F-002 | Callback failure atomicity | Spec | Update | Partially confirmed | P1 | 90% | ICW-340, ICW-341 | S01-S21 |
| F-003 | Reset registration ownership | Spec | Update | Partially confirmed | P1 | 86% | ICW-076, ICW-341 | S01-S21 |
| F-004 | Disposed-worker cleanup | Standards | Update | Confirmed | P1 | 92% | ICW-029 | S01-S21 |
| F-005 | Materializer host disposal | Standards | Update | Confirmed | P1 | 95% | ICW-029, ICW-341 | S01-S21 |
| F-006 | Frame CTS disposal | Standards | Update | Confirmed | P1 | 88% | ICW-029, ICW-341 | S01-S21 |
| F-007 | Awaitable shutdown cleanup | Standards | Update | Partially confirmed | P1 | 82% | ICW-029, ICW-341 | S01-S21 |
| F-008 | Interaction mode selection | Spec | Update | Partially confirmed | P2 | 90% | ICW-313, ICW-337 | S01-S21 |
| F-009 | Gray8 transfer mapping | Spec | Defer | Partially confirmed | P2 | 84% | ICW-131, ICW-135, ICW-076 | S01-S21 |
| F-010 | Missing layer plan | Spec | Close | Refuted | P2 | 96% | ICW-340, ICW-346, ICW-348, ICW-349 | S01-S21 |
| F-011 | Immutable frame context | Spec | Defer | Confirmed | P1 | 91% | Candidate, no ICW key | S01-S21 |
| F-012 | Rich layer capabilities | Spec | Update | Partially confirmed | P1 | 89% | ICW-337, ICW-340, ICW-343 | S01-S21 |
| F-013 | Ownership and extraction | Standards | Close | Duplicate | P2 | 97% | ICW-022, ICW-316, ICW-349 | S01-S21 |
| F-014 | Adapter overlap priority | Spec | Update | Partially confirmed | P1 | 94% | ICW-337, ICW-341, ICW-343, ICW-076 | S01-S21 |
| F-015 | Public-safe documentation | Standards | Close | Duplicate | P2 | 98% | ICW-081, ICW-331 | S01-S21 |

## Findings

### F-001 Cache Source Identity Split

**Provenance:** Corroboration. **Task disposition:** Update. **Verification:** Confirmed. **Severity:** P1. **Confidence:** 93%.

Direct and materializer tile paths can construct different source identities. This can create separate cache keys for one logical tile and split admission or ownership accounting. The source-qualified contract exists in [BackgroundTileContracts.cs](../../src/InfiniteCanvas.Rendering/BackgroundTileContracts.cs) and ADR-0005. ICW-076 now requires one canonical identity test and one-admission proof.

### F-002 Callback Failure Atomicity

**Provenance:** Extension. **Task disposition:** Update. **Verification:** Partially confirmed. **Severity:** P1. **Confidence:** 90%.

The layer publication callback crosses a host-owned state boundary. A mutating callback that throws has no documented rollback or containment contract. [CanvasControl.xaml.cs](../../src/InfiniteCanvas.Controls/CanvasControl.xaml.cs) and [CanvasFrame.cs](../../src/InfiniteCanvas.Controls/CanvasFrame.cs) define the relevant publication boundary. ICW-340 and ICW-341 now require mutating failure injection and observable post-throw state.

### F-003 Reset Registration Ownership

**Provenance:** Corroboration. **Task disposition:** Update. **Verification:** Partially confirmed. **Severity:** P1. **Confidence:** 86%.

Reset and same-key re-request interleavings remain unproven. Existing ICW-320 and ICW-327 fixes remain valid and are not re-filed. ICW-076 and ICW-341 now require both completion orders and exactly-once reservation release.

### F-004 through F-007 Lifecycle Ownership

**Provenance:** Net-new and corroboration. **Task disposition:** Update. **Verification:** Confirmed or Partially confirmed. **Severity:** P1. **Confidence:** 82% to 95%.

The host does not yet prove complete materializer ownership, frame CTS disposal, awaitable close completion, or disposed-success terminal cleanup. ICW-029 now owns one ordered close sequence. ICW-341 owns repeated Windows close evidence. The required order is cancellation, render and materializer quiescence, callback detachment, materializer disposal, coordinator disposal, CTS disposal, and native resource release.

### F-008 Interaction Mode Selection

**Provenance:** Extension. **Task disposition:** Update. **Verification:** Partially confirmed. **Severity:** P2. **Confidence:** 90%.

Wheel, modifier, pan, selection, and region behavior need a bounded host options matrix. ICW-313 remains user-deferred and must not expand into a general plugin framework. ICW-337 owns the first-host compatibility matrix.

### F-009 Gray8 Transfer Mapping

**Provenance:** Corroboration. **Task disposition:** Defer. **Verification:** Partially confirmed. **Severity:** P2. **Confidence:** 84%.

Transfer mapping depends on the first external source's physical units and display contract. Keep ICW-131 and ICW-135 as context. Do not implement a mapping without an approved source contract.

### F-010 Missing Layer Plan

**Provenance:** Rejected. **Task disposition:** Close. **Verification:** Refuted. **Severity:** P2. **Confidence:** 96%.

[CanvasFrame.cs](../../src/InfiniteCanvas.Controls/CanvasFrame.cs) already carries an ordered layer plan, and visibility behavior exists. Keep existing layer work under ICW-340, ICW-346, ICW-348, and ICW-349. Do not create a replacement layer framework.

### F-011 Immutable Frame Context

**Provenance:** Net-new. **Task disposition:** Defer. **Verification:** Confirmed. **Severity:** P1. **Confidence:** 91%.

A first host needs one immutable context for coordinate conversion, bounds, viewport dimensions, device scale, raster mapping, units, revisions, and identity. Record this as a candidate only. Create a task after ICW-337 approves the consumer matrix.

### F-012 Rich Layer Capabilities

**Provenance:** Extension. **Task disposition:** Update. **Verification:** Partially confirmed. **Severity:** P1. **Confidence:** 89%.

The minimum host layer matrix remains undefined. ICW-337, ICW-340, and ICW-343 now own the bounded matrix, composition metadata, and adapter fixtures. Defer richer layer expansion until the first host defines actual consumers.

### F-013 Ownership and Extraction

**Provenance:** Duplicate. **Task disposition:** Close. **Verification:** Duplicate. **Severity:** P2. **Confidence:** 97%.

Existing ICW-022, ICW-316, ICW-349, and ICW-076 records cover assembly extraction and ownership concerns. Do not create another task.

### F-014 Adapter Overlap Priority

**Provenance:** Extension. **Task disposition:** Update. **Verification:** Partially confirmed. **Severity:** P1. **Confidence:** 94%.

External fixtures must accept arbitrary bounds, source sessions, heterogeneous annotations, and reversed input order. Higher priority draws on top. Equal priority uses higher tile ID. ICW-343 and ICW-341 now own these fixtures and evidence gates.

### F-015 Public-Safe Documentation

**Provenance:** Duplicate. **Task disposition:** Close. **Verification:** Duplicate. **Severity:** P2. **Confidence:** 98%.

ICW-331 completed the earlier public-safe corpus cleanup. ICW-081 owns archive and tracker reconciliation. This report retains only aggregate private source IDs and does not expose private paths or report text.

## Assumptions

| ID | Assumption | Effect if false | Evidence needed | Owner |
| --- | --- | --- | --- | --- |
| A-001 | The pinned repository revision is the intended review fixed point. | Finding evidence may target another source state. | Confirm branch and revision before implementation. | ICW-081 |
| A-002 | The first external host will approve interaction, layer, unit, and transfer consumers. | Frame-context and transfer work may need a different boundary. | Approved host compatibility matrix. | ICW-337 |
| A-003 | ICW-029 can absorb disposed-success cleanup. | A child task needs a unique owner and identity. | Focused coordinator test and owner review. | ICW-029 |

## Open Questions

| ID | Question | Why it matters | Cheapest resolution | Owner |
| --- | --- | --- | --- | --- |
| Q-001 | Which callback failure contract does the host require? | It determines rollback, containment, and reporting behavior. | Approve the ICW-340 contract and run failure injection. | ICW-340 |
| Q-002 | Which consumers require the shared frame context? | It determines whether a new task and type are justified. | Complete the ICW-337 consumer matrix. | ICW-337 |
| Q-003 | Which source units and transfer mapping apply? | It determines Gray8 conversion behavior. | Record the first source contract. | ICW-337 |

## Requests

| Priority | Request | Rationale | Required response |
| --- | --- | --- | --- |
| P1 | Approve the first-host compatibility matrix. | Readiness cannot be assessed without host consumers and modes. | Record interaction, layer, unit, transfer, identity, and ownership decisions in ICW-337. |
| P1 | Approve the callback failure contract. | ICW-340 cannot claim atomic publication without an outcome. | Choose rollback, containment, or explicit partial-publication reporting. |
| P2 | Provide Windows close-stress evidence after implementation. | Source inspection does not prove shutdown safety. | Attach repeated close results to ICW-341. |

## Source Ledger

Private source names and paths are intentionally omitted. The private recovery workspace maps these stable IDs to the 21 files.

| ID | Source | Type | Revision or date | Read directly | Use and limitation |
| --- | --- | --- | --- | --- | --- |
| S01-S21 | Private external source, stable ID only | Audit | 2026-08-11 | yes | Claim provenance only. Repository evidence controls verification. |
| R01 | `2de89b56e5faee2e8aaa41f179d5a64e3b861d53` | Repository fixed point | 2026-08-22 | yes | Source state for verification. |
| R02 | [functional-requirements-and-invariants.md](../requirements/functional-requirements-and-invariants.md) | Requirement registry | 2026-08-22 | yes | Canonical behavioral requirements. |
| R03 | [ADR-0005-source-agnostic-background-tile-mips.md](../ADR/0005-source-agnostic-background-tile-mips.md) | ADR | Current | yes | Source identity and materializer boundary. |
| R04 | [ADR-0007-canvas-reusable-component-boundary.md](../ADR/0007-canvas-reusable-component-boundary.md) | ADR | Current | yes | Reusable control and interaction ownership. |
| R05 | [ADR-0008-external-material-and-annotation-adapters.md](../ADR/0008-external-material-and-annotation-adapters.md) | ADR | Current | yes | Neutral adapter boundary. |
| R06 | [ICW-029-shutdown-lifecycle-race-hardening.md](../tasks/tickets/ICW-029-shutdown-lifecycle-race-hardening.md) | Task | Current | yes | Lifecycle owner. |
| R07 | [ICW-076-background-tile-mip-levels.md](../tasks/tickets/ICW-076-background-tile-mip-levels.md) | Task | Current | yes | Materializer and reset owner. |
| R08 | [ICW-340-atomic-material-layer-plan-publication.md](../tasks/tickets/ICW-340-atomic-material-layer-plan-publication.md) | Task | Current | yes | Callback and layer publication owner. |
| R09 | [ICW-341-external-host-parity-and-runtime-stress.md](../tasks/tickets/ICW-341-external-host-parity-and-runtime-stress.md) | Task | Current | yes | Host evidence owner. |

## Task and Sprint Updates

| Finding | Task action | Tracker locations | Sprint impact |
| --- | --- | --- | --- |
| F-001, F-003 | Update ICW-076 | Ticket and live tracker | Reset and identity tests precede host evidence. |
| F-002 | Update ICW-340 and ICW-341 | Tickets and live tracker | Callback contract precedes atomicity claim. |
| F-004-F-007 | Update ICW-029 and ICW-341 | Tickets and live tracker | Lifecycle evidence blocks readiness. |
| F-008 | Update ICW-313 and ICW-337 | Tickets and live tracker | Keep interaction work bounded and deferred. |
| F-011-F-012 | Update ICW-337, defer new task | Ticket, requirements registry | Approve consumer matrix before abstraction. |
| F-014 | Update ICW-343 and ICW-341 | Tickets and live tracker | Add external overlap and adapter fixtures. |
| F-015 | Update ICW-081 | Ticket | Keep private provenance outside repository. |

## Validation

The focused task validator passed after the first ticket edits:

```text
Validated 237 task file(s); skipped 5 legacy markdown file(s).
```

Run `pwsh -NoProfile -File scripts/Validate-TaskTracker.ps1 -Path docs/tasks` after the complete documentation update. Run `git diff --check` before completion.
