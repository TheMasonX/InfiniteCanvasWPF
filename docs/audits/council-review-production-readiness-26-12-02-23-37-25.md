# Council Review: External Viewport Production Readiness

## Decision

Keep the recommendations under existing ICW owners, add payload-to-raster and evidence-provenance gates to ICW-341, and defer reference comparison until a consumer and matched fixtures exist.

## Evidence Reviewed

- [External production-readiness audit](./external-production-readiness-and-reusable-viewport-integration-audit-26-12-02-23-19-00.md)
- [Audit synthesis](./audit-synthesis-production-readiness-26-12-02-23-37-25.md)
- [ICW-337 readiness ticket](../tasks/tickets/ICW-337-external-material-inspection-readiness.md)
- [ICW-341 external-host ticket](../tasks/tickets/ICW-341-external-host-parity-and-runtime-stress.md)
- [ICW-343 adapter ticket](../tasks/tickets/ICW-343-external-material-and-annotation-adapters.md)
- [ICW-349 extraction ticket](../tasks/tickets/ICW-349-demo-canvas-host-surface-extraction.md)
- [Reusable boundary ADR](../ADR/0007-canvas-reusable-component-boundary.md)
- [Adapter ADR](../ADR/0008-external-material-and-annotation-adapters.md)
- [External host test](../../tests/InfiniteCanvas.Windows.Tests/ExternalViewportHostTests.cs)
- [Canvas boundary test](../../tests/InfiniteCanvas.Tests/CanvasBoundaryZeroReferenceTests.cs)

## Findings

| Seat | Recommendation | Confidence | Blocking concern |
|---|---|---:|---|
| Viewport contract reviewer | Keep C-01 through C-04 in ICW-337, ICW-338, ICW-339, ICW-340, ICW-343, and ICW-349. Create no duplicate task. | 94% | The shared frame context and approved consumer matrix remain incomplete. ICW-349 dependency wording conflicts with the tested project graph. |
| Integration evidence reviewer | Update ICW-341 with a source-to-raster test and provenance labels. Keep real-provider and reference comparison conditional. | 97% | The fixture materializes synthetic bytes but publishes a separately constructed raster. No real provider, reference control, or host performance capture exists. |
| Task ownership reviewer | Keep C-01 through C-08 under existing owners. Record the synthesis under ICW-081. | 96% | Comparison and performance gates need a named consumer, reference, fixtures, and workload. |

## Synthesis

### Changes now

- ICW-337 links this audit and records four readiness states, existing ownership, and conditional comparison criteria.
- ICW-341 requires materialized payload bytes to reach the production raster compositor. It also records fixture provenance and measurement context.
- ICW-349 records the discrepancy between its Core-only wording and the current Core-plus-ViewModels project graph.
- ICW-081 records the synthesis and council result.
- The task trackers reflect these changes. No task key, functional requirement, or ADR was added.

### Deferred

- Do not add a side-by-side comparator until ICW-337 names a consumer and reference control and provides matched image and annotation fixtures with repeatable navigation.
- Do not claim production performance until ICW-341 defines a workload, target machine, and measured result.
- Do not change the Controls project graph until the architecture owner resolves the ViewModels dependency wording.

## Dissent

All seats recommend no new task key. The integration seat rejects an unconditional reference-comparison criterion before a consumer and matched fixtures exist. The other seats support that conditional gate.

The contract seat identifies a boundary wording conflict. The ownership seat does not recommend an ADR change without an architecture decision. This remains an open question, not an adopted dependency change.

## Acceptance Criteria

- A Windows integration test traces materialized external payload bytes through the production compositor and asserts output pixels.
- Each integration result records fixture provenance and one readiness state, implemented, source-verified, experimentally validated, or unproven.
- A reference comparison names the consumer and reference control and uses matched image, annotation, and navigation fixtures.
- A performance claim names the workload and target machine and reports frame-time distribution, allocations, working set, and cache or provider latency.
- ICW-349 and ADR-0007 use wording that matches the approved Controls project boundary before the extraction task closes.

## Open Questions

- Which application approves the first consumer matrix?
- Which reference control and matched data support a side-by-side comparison?
- Which workload, target machine, and metrics define external-host performance evidence?
- Does the accepted Controls boundary allow the current ViewModels project reference?

## Council Artifacts

Three independent seats reviewed the same evidence pack. Their prompts, notes, results, and handoffs remain in `D:\Temp\Subagents\audit-synthesis-2026-12-02-2327\`.
