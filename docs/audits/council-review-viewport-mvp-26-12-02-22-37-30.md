# Council Review: Viewport MVP Audit Synthesis

## Decision

Keep the viewport gaps under existing owners, implement only the bounded CI and platform-symbol fixes, and defer decisions that lack host or runtime evidence.

## Evidence Reviewed

- [Viewport audit synthesis](./audit-synthesis-viewport-mvp-26-12-02-22-37-30.md).
- [User-supplied viewport audit](<./InfiniteCanvasWPF viewport MVP and agentic-readiness audit.md>), treated as an untracked input.
- Fixed-point source `9737722772af04f98a03ddc7107b68e6f81e9f95`.
- [Functional requirements](../requirements/functional-requirements-and-invariants.md).
- [ICW-337](../tasks/tickets/ICW-337-external-material-inspection-readiness.md), [ICW-129](../tasks/tickets/ICW-129-fastnoise2-background-noise.md), [ICW-368](../tasks/tickets/ICW-368-live-append-publication-atomicity.md), [ICW-377](../tasks/tickets/ICW-377-parallel-fast-ci-feedback.md), and [ICW-378](../tasks/tickets/ICW-378-remove-redundant-windows-define.md).
- Pinned CI, renderer, coordinator, coalescer, frame, and viewport source.

## Findings

| Seat | Recommendation | Confidence | Blocking concern |
|---|---|---:|---|
| CI and build reviewer | Keep ICW-129 as the native DLL owner. Do not copy the pinned test DLL before compatibility checks. Keep the bounded quality job and hang limits under ICW-377. | 90% on asset-path finding | The failure log is from `af021eda`, not the fixed point. No clean remote run proves a failure or fix at `9737722`. |
| Viewport contract reviewer | Keep the missing area, input, shared frame, layer, isolation, and runtime behaviors under existing ICW-337 child tasks. Reject a `SelectedRegion` event requirement until a host asks for it. | 95% to 99% | Host approval and full runtime evidence remain open. |
| Task-hygiene reviewer, summary-only | Lower ICW-368 to P3 because pending rows and queued defects remain available for later recovery. Reconcile stale statuses and duplicate task references under ICW-081. | 85% for the priority rationale | The seat prompt exists, but its result file is absent from the recovery workspace. The outcome summary cannot establish the full review or dissent. |

## Synthesis

### Changes now

- ICW-377 runs task validation and whitespace checks in a separate job. It also bounds jobs and stops tests after a five-minute hang.
- ICW-378 removes the redundant Debug-only `WINDOWS` define. Debug and Release renderer builds pass, and the focused Windows suite passes.
- ICW-368 remains P3. Its acceptance criteria require a behavior test for interruption and recovery.
- ICW-363 remains Done after the full Core suite passes 247/247 with temporary files on D.
- ICW-021 and ICW-028 now show Done. The stale duplicate ICW-028 tracker row has been removed.
- ICW-081 owns remaining status, task identity, ADR index, and cache-owner reconciliation.

### Deferred

- ICW-129 must prove a pinned FastNoise DLL source and clean-checkout compatibility.
- ICW-337 must receive first-host approval for area, fit, input, frame context, layers, and units.
- ICW-347 must collect matched WPF Release evidence. Aggregate benchmark results do not prove frame-rate acceptance.
- ICW-081 must reconcile ICW-019, ICW-110, ICW-141, ICW-142, and the ICW-104/ICW-305 overlap from ticket evidence.
- Broad coverage, formatting, SDK pinning, and package centralization remain deferred until owners define their acceptance value.

## Dissent

The retained CI and viewport seat results do not show substantive disagreement about the source evidence. The CI seat narrows the DLL claim to the missing configured path. The viewport seat confirms that the missing region event is not a requirement failure.

The task-hygiene result is not retained as a file. The available session summary supports its P3 recommendation for ICW-368, but it does not support a complete account of its findings or dissent. The synthesis therefore records the artifact gap instead of claiming full agreement.

## Risks and Assumptions

- The test DLL in the submodule may not match the binary expected by the app.
- A later live tick may reconcile an interrupted append, but no behavior test proves that contract.
- The target consumer may not require every feature in the current viewport matrix.
- The summary of the task-hygiene review may omit material findings.

## Acceptance Criteria

- ICW-129 proves DLL source, ABI and runtime compatibility, then passes clean-checkout CI.
- ICW-368 defines atomic-batch or consistent per-row publication and passes interruption and recovery tests.
- ICW-337 receives host approval before the team expands the viewport contract.
- ICW-347 records matched Release runtime evidence for the accepted workload.
- ICW-081 reconciles remaining ticket status and canonical-owner conflicts.
- The repository task validator and `git diff --check` pass after these documentation updates.

## Open Questions

- Which pinned artifact supplies `inc/FastNoise2/bin/FastNoise.dll`?
- Does a later successful tick guarantee complete live-append recovery?
- Which viewport matrix items does the first host require?
- Can the missing task-hygiene result be recovered?
