# Audit Synthesis Report: Current-State Reconciliation

Description: Reconcile supplied audits against the current repository and create durable task actions.
Repo: InfiniteCanvasWPF
Fixed point: `267e8c13e5decafa9150d4141067700511139643`
Timestamp: 2026-08-10 18:46:21 US Central
Review mode: Current-source audit synthesis
Author: InfiniteCanvas Agent

## Executive Summary

This review checked eleven claims from the supplied recovery evidence against the fixed-point repository.

The fixed-point inventory contains 108 audit documents, 245 ticket files, and 58 handoff documents.
The recovery workspace contains 120 audit documents because twelve supplied audit and handoff inputs are untracked.
The recovery count must not replace the fixed-point count without a manifest.

The review found four confirmed claims, two partially confirmed claims, four refuted defect claims, and one unverified product hypothesis.
The highest-risk existing finding is transactional regeneration, which remains a P0 task.
The highest-risk process finding is documentation consistency and archiving, which is now the expanded P1 ICW-081 epic.

The current ticket inventory reproduces five duplicate identities: ICW-065, ICW-098, ICW-099, ICW-100, and ICW-136.
The current validator reports `Validated 241 task file(s); skipped 5 legacy markdown file(s).`
This is a schema smoke check. It does not check duplicate identities, duplicate YAML keys, tracker parity, archive paths, or archived references.

No source or configuration changes were made.
The durable changes update task records, the requirements registry, this report, and the ICW-081 handoff.

## Review Method

1. Pin the repository at commit `267e8c13e5decafa9150d4141067700511139643`.
2. Separate tracked fixed-point files from untracked recovery inputs.
3. Read the recovery run manifest, source ledger, master findings, and three council reports.
4. Trace each claim to current source, tests, task records, or inventory output.
5. Separate Standards-axis findings from Spec-axis findings.
6. Update the existing task owner when ownership already exists.
7. Reject stale claims when current source disproves them.
8. Record evidence limits and unresolved questions.

The council review used documentation/process, source correctness, and implementation sequencing seats.
The source seat reported focused Core tests passing 51/51 for the selected test filter.
The main agent did not rerun that test command during this synthesis, so the result remains council evidence rather than final validation evidence.

## Coverage Limits

The supplied audits use different historical fixed points.
Claims about old file paths, old abstractions, old counts, and old status values are not current evidence without a matching revision.

The strategic complexity audit is an untracked recovery input, not a file at the fixed point.
Its historical line-count trend and reported corpus counts remain supplied evidence.

This review did not execute a WPF failure-injection scenario for regeneration.
It did not capture a benchmark run with diagnostics activation.
It did not resolve the product policy for equal-priority label IDs beyond source comparator analysis.

## Finding Table

| ID | Source claim | Axis | Verification | Severity | Confidence | Task disposition |
| --- | --- | --- | --- | --- | --- | --- |
| F-001 | Documentation and process artifacts exceed a reliable active search path. | Standards | Confirmed | P1 | 96% | Expand ICW-081. |
| F-002 | `MainWindow.xaml.cs` growth proves a historical complexity trend. | Standards | Partially confirmed | P2 | 82% | Documentation pressure supports ICW-081. Keep code decomposition in ICW-022 and ICW-314. |
| F-003 | Duplicate `CanvasControl` and `CanvasFrame` files remain compiled. | Spec | Refuted | none | 99% | Reject. |
| F-004 | `IRenderer` and `ViewportRenderRequest` remain dead abstractions. | Spec | Refuted | none | 99% | Reject. |
| F-005 | `BackgroundTileMaterializer` is constructed but unused. | Spec | Refuted | none | 99% | Reject. |
| F-006 | Regeneration lacks transactional rollback. | Spec | Partially confirmed | P0 | 93% | Update ICW-P0-TRANSACTIONAL-REGEN. |
| F-007 | `BoundedNumeric` can pass inverted rounded integer bounds to `Math.Clamp`. | Standards | Confirmed | P2 | 98% | Update ICW-067. Do not create ICW-353. |
| F-008 | `RenderFrameAsync` repeats request construction and scans all tiles for metrics. | Standards | Confirmed | P2 | 98% | Update ICW-342. |
| F-009 | `RenderingDiagnostics` has no benchmark consumer or default activation. | Standards | Confirmed | P2 | 96% | Update ICW-132 and ICW-133. Do not create ICW-354. |
| F-010 | Label selection and display have an opposite-ID tie-break defect. | Spec | Defect refuted, test gap confirmed | P2 | 94% | Update ICW-347 with a tied-boundary regression test. |
| F-011 | Multi-claimant coordinator support is unnecessary for the MVP. | Spec | Unverified | P2 | 70% | Defer. No task. |

## Findings

### F-001 Documentation consistency and archive coverage

The fixed-point inventory reproduces five duplicate ticket identities.
The validator does not detect duplicate identities, duplicate frontmatter keys, tracker status drift, orphan files, archive paths, or active references to archived files.
The active tracker also contained an obsolete ICW-081 Done row beside the current In Progress row.

ICW-081 already owns identity normalization, duplicate resolution, orphan disposition, stale-claim correction, and validator extension.
The review expands ICW-081 into the canonical documentation consistency and archive epic.
It defines archive locations, dispositions, provenance, redirects, active search paths, archive eligibility, and acceptance gates.

This is a Standards-axis process finding because the repository cannot reliably identify its current planning records.
It is also a Spec-axis planning risk because stale records can create duplicate implementation work.
The report does not create ICW-352 because a second owner would reproduce the corpus duplication that ICW-081 must remove.

### F-002 Documentation scale and MainWindow complexity

The recovery inventory confirms documentation-scale pressure.
The supplied strategic audit reports a historical `MainWindow.xaml.cs` growth trend, but the source revision and historical baseline were not reconstructed at this fixed point.
Treat the growth trend as unverified until a line-count ledger names each revision.

The documentation portion belongs in ICW-081.
MainWindow decomposition remains with existing ICW-022 and ICW-314 ownership.

### F-003 Duplicate Canvas files

The current reusable control files exist under [src/InfiniteCanvas.Controls/CanvasControl.xaml.cs](src/InfiniteCanvas.Controls/CanvasControl.xaml.cs) and [src/InfiniteCanvas.Controls/CanvasFrame.cs](src/InfiniteCanvas.Controls/CanvasFrame.cs).
The old `src/InfiniteCanvas.App/Controls/CanvasControl` path and duplicate App `CanvasFrame` path are absent.
Reject the historical claim.

### F-004 Dead renderer abstractions

The current source tree contains no `IRenderer` or `ViewportRenderRequest` declaration or file.
The old abstraction claim is stale and must not create a task.

### F-005 Dormant background materializer

[MainWindow.xaml.cs](src/InfiniteCanvas.App/MainWindow.xaml.cs) constructs `BackgroundTileMaterializer`, publishes pinned keys, requests missing residents, reads resident payloads, and reports materializer status.
[BackgroundTileMaterializer.cs](src/InfiniteCanvas.Rendering/BackgroundTileMaterializer.cs) is active in the live render path.
Reject the historical unused-component claim.

### F-006 Transactional regeneration

[MainWindow.xaml.cs](src/InfiniteCanvas.App/MainWindow.xaml.cs) clears the frame, initializes spatial state, advances materializer state, cancels tile work, and disposes prior defect pools before asynchronous generation and publication.
The enclosing `finally` restores UI and gate state, but it does not restore prior scene fields.

The source confirms the missing rollback mechanism.
The full runtime impact remains unverified because this review did not run WPF failure injection.
Update [ICW-P0-TRANSACTIONAL-REGEN](docs/tasks/tickets/ICW-P0-TRANSACTIONAL-REGEN.md).

### F-007 Bounded integer bounds

[BoundedNumeric.cs](src/InfiniteCanvas.Core/BoundedNumeric.cs) rounds the minimum upward and maximum downward before calling `Math.Clamp`.
For bounds `0.1` and `0.9`, the rounded interval is `1` through `0`.
The call can throw `ArgumentException` instead of rejecting an empty integer interval.

[ICW-067](docs/tasks/tickets/ICW-067-debug-property-editor.md) already owns `BoundedNumeric` and the shared numeric control contract.
The review adds the narrow regression requirement to ICW-067 and does not create ICW-353.

### F-008 Render orchestration repetition

[MainWindow.xaml.cs](src/InfiniteCanvas.App/MainWindow.xaml.cs) constructs equivalent background requests while building interest keys, admitting missing work, and reading resident payloads.
The same method scans `_tiles` after publication for generation and conversion averages.

The source fact is confirmed.
Runtime scaling impact remains a measurement question.
Update [ICW-342](docs/tasks/tickets/ICW-342-render-orchestration-tile-scan-amortization.md) with request reuse and aggregate metric acceptance criteria.

### F-009 Diagnostics activation

[RenderingDiagnostics.cs](src/InfiniteCanvas.Rendering/RenderingDiagnostics.cs) exposes opt-in activation.
The current test suite activates the scope, but the source review found no benchmark caller.
Production rendering remains inert unless a host activates a scope.

This is not proof that external hosts cannot activate the public API.
Update [ICW-132](docs/tasks/tickets/ICW-132-rendering-performance-stage-instrumentation.md) with the activation contract and [ICW-133](docs/tasks/tickets/ICW-133-rendering-benchmark-matrix-and-baselines.md) with the benchmark consumer decision.
Do not create ICW-354.

### F-010 Label comparator finding

[AnnotationLabelSelector.cs](src/InfiniteCanvas.Rendering/AnnotationLabelSelector.cs) sorts final output by ascending ID.
The bounded queue reverses the ID comparison because the queue removes the worst candidate first.
The effective selection therefore retains the lower ID at an equal-priority boundary, which matches final display order.

The reported comparator defect is refuted.
The missing test is real because the current tests do not place equal-priority candidates across the maximum-label boundary.
Update [ICW-347](docs/tasks/tickets/ICW-347-annotation-overlay-scalability-and-removal-gate.md) with the boundary regression test.
Do not change comparator code without a product decision that changes the ID policy.

### F-011 Multi-claimant MVP hypothesis

The current coordinator uses claimant identity and token lifecycle mechanisms.
The supplied claim that multi-claimant support is unnecessary is a product decision, not a source defect.
No current evidence resolves the future host requirement.
Defer without a task.

## Standards and Spec Axes

### Standards Axis

Confirmed or actionable standards findings are the documentation search-path failure, duplicate task identities, missing archive validation, inverted numeric clamp bounds, repeated request construction, scene-wide metric scans, and absent benchmark activation evidence.
These findings concern maintainability, validation, evidence quality, and predictable failure behavior.

The label comparator expressions are not a standards defect after queue polarity analysis.
The missing boundary test remains a standards test-coverage gap.

### Spec Axis

The transactional regeneration contract remains unmet because a failed regeneration does not restore the prior scene state.
The old duplicate-file, dead-abstraction, and dormant-materializer claims are refuted at the current fixed point.
The label defect claim is refuted, while the intended tie policy still needs an explicit boundary test.
The multi-claimant requirement is unverified.

## Task Dispositions

| Task | Action | Reason |
| --- | --- | --- |
| ICW-081 | Expanded into the canonical documentation consistency and archive epic. | Existing ownership already covers identity, orphan, stale-claim, and validator reconciliation. |
| ICW-067 | Extended with the inverted rounded integer-bound defect and regression test. | Existing ticket owns `BoundedNumeric`. |
| ICW-P0-TRANSACTIONAL-REGEN | Updated with current source evidence and runtime evidence limits. | Existing task owns the missing rollback contract. |
| ICW-342 | Updated with request reuse and aggregate metric evidence. | Existing task owns MainWindow orchestration scaling. |
| ICW-132 and ICW-133 | Updated with the explicit diagnostics activation decision. | Existing tasks own instrumentation and benchmark evidence. |
| ICW-347 | Updated with a tied-boundary regression requirement. | Existing task owns label ranking and bounded composition. |
| ICW-352 | Not created. | Duplicate ownership with ICW-081. |
| ICW-353 | Not created. | Duplicate ownership with ICW-067. |
| ICW-354 | Not created. | Duplicate ownership with ICW-132 and ICW-133. |

## Documentation Handoff

The detailed next-agent instructions are in [2026-08-10-icw-081-documentation-archive-handoff.md](docs/handoffs/2026-08-10-icw-081-documentation-archive-handoff.md).

The handoff requires separate fixed-point and recovery manifests, identity and status inventory, archive locations, disposition vocabulary, redirects, archive eligibility gates, validator extensions, one archive migration, and post-migration evidence.

## Validation Evidence

Completed before this report:

- `git rev-parse HEAD` returned `267e8c13e5decafa9150d4141067700511139643`.
- The baseline task validator reported `Validated 241 task file(s); skipped 5 legacy markdown file(s).`
- The validator passed after the ICW-081 ticket edit.
- The validator passed after the ICW-067 ticket edit.

Pending for the next implementation task:

- Extend the validator for duplicate identities, duplicate YAML keys, tracker parity, archive paths, and active archived references.
- Add the `BoundedNumeric` empty-integer-interval regression test.
- Add the label tied-boundary regression test.
- Resolve the benchmark diagnostics activation design.
- Run the complete post-edit validator and `git diff --check` after all current documentation edits.

## Provenance Ledger

| Source | Provenance | Use in this report |
| --- | --- | --- |
| Recovery run manifest | Temporary review workspace | Fixed-point pin and supplied audit inventory. |
| Recovery source ledger | Temporary review workspace | Claim-to-source routing and stale-claim classification. |
| Recovery master findings | Temporary review workspace | Eleven-claim synthesis input. |
| Documentation/process council seat | Temporary review workspace | ICW-081 ownership, archive policy, and evidence limits. |
| Source correctness council seat | Temporary review workspace | Current source verification and C-009 dissent. |
| Sequencing council seat | Temporary review workspace | Task ownership, dependencies, and acceptance gates. |
| Current repository source and tests | Fixed point `267e8c13e5decafa9150d4141067700511139643` | Primary evidence for source claims. |
| Current task corpus | Fixed point plus current working-tree planning edits | Durable task ownership and status evidence. |

## Open Questions

- Should archived ticket files remain under the recursive `docs/tasks/tickets` validator path, or should the validator support an explicit archive exclusion with manifest validation?
- Does the tracker require a separate child task for archive movement after ICW-081 reconciliation?
- Should the benchmark harness activate diagnostics for every run, or should it expose a separate opt-in benchmark case?
- What exact product policy should the tied label boundary test encode if lower-ID retention changes?
- What fixed-point line-count history supports the strategic audit's MainWindow growth claim?

## Conclusion

The current source refutes several historical audit claims.
The durable process problem is real and now has one canonical owner in ICW-081.
The remaining source actions stay with existing tickets, so this synthesis does not add duplicate task identities.
