# Council Review: ICW-349 Annotation Visual Ownership

## Decision

Accept the annotation visual extraction as a scoped slice after adding provider revision invalidation, hidden-layer suppression, optional tooltip payloads, and neutral selection lookup.

## Evidence Reviewed

- [DesignDoc.md](../../DesignDoc.md)
- [Functional requirements registry](../requirements/functional-requirements-and-invariants.md)
- [ADR-0007](../ADR/0007-canvas-reusable-component-boundary.md)
- [ADR-0008](../ADR/0008-external-material-and-annotation-adapters.md)
- [ICW-349 ticket](../tasks/tickets/ICW-349-demo-canvas-host-surface-extraction.md)
- [ICW-349 handoff](../handoffs/2026-08-10-icw-349-annotation-visual-ownership.md)
- [CanvasControl.xaml.cs](../../src/InfiniteCanvas.Controls/CanvasControl.xaml.cs)
- [CanvasItemVisual.cs](../../src/InfiniteCanvas.Core/CanvasItemVisual.cs)
- [AnnotationLabelProvider.cs](../../src/InfiniteCanvas.Rendering/AnnotationLabelProvider.cs)
- [CanvasControlConsumerHostTests.cs](../../tests/InfiniteCanvas.Windows.Tests/CanvasControlConsumerHostTests.cs)

## Seat Findings

| Seat | Recommendation | Confidence | Blocking concern before follow-up fixes |
| --- | --- | ---: | --- |
| Viewport Architecture Reviewer | Add provider-state invalidation, optional tooltip semantics, and projection evidence. Track the Controls to ViewModels dependency as an architecture follow-up. | 0.98 | Provider changes could leave retained visuals stale. |
| Rendering Performance Reviewer | Suppress all retained work when annotation visuals are disabled. Separate bounded label overlays from aggregate high-count box rendering. | 0.99 | Hidden settings previously still created and registered visuals. |
| External Host and MVVM Contract Reviewer | Preserve compatibility for provider implementations, use neutral selection identity, and add external-provider regression coverage. | 0.96 | Required provider API changes and sample-specific selection casts weakened host parity. |

## Applied Findings

- `ICanvasItemVisualProvider` now supports default `IsEnabled` and `Revision` members.
- `CanvasControl` includes provider revision in retained-overlay fast-path invalidation.
- Disabled providers clear the annotation layer without creating or registering visuals.
- Tooltip payloads are nullable, so hosts can represent no tooltip.
- `MainWindow` maps selection by neutral item ID before projecting sample feature rows.
- The Windows consumer-host fixture covers provider revision refresh, retained element reuse, optional tooltip absence, and hidden-layer cleanup.

## Dissent

The narrow extraction scope is complete after these fixes. The broader external-host readiness scope remains open because the Controls assembly still references ViewModels, high-count control-overlay performance is not measured, and the external host does not yet provide heterogeneous annotation adapters. These items remain under ICW-337, ICW-341, and ICW-343 rather than expanding this slice.

## Deferred Work

- Decide whether the Controls assembly must depend only on Core and WPF, then update ADR-0007 if the current ViewModels dependency remains intentional.
- Define aggregate box rendering and benchmark the reusable control separately from raster annotation benchmarks.
- Add heterogeneous external annotation adapters and public external-host runtime evidence.
- Add translated, scaled, negative-offset, and non-square projection tests.

## Acceptance Criteria

- Provider revision changes refresh retained visual content without replacing unchanged visual elements.
- Disabled annotation visuals produce no annotation layer children or tooltip registrations.
- A null tooltip payload leaves the visual without a tooltip wrapper.
- Selection state uses `ICanvasItem.Id` at the control boundary and keeps sample feature formatting in the app adapter.
- Existing focused host tests and the full Core and Windows suites pass.
- Task tracker validation and whitespace validation pass.

## Open Questions

- Should `ICanvasProviderSet.AnnotationVisualProvider` remain an optional default interface member or move into a versioned provider contract before external API stabilization?
- Should high-count boxes remain raster-only, or should the control gain an aggregate drawing surface?
- When will ICW-341 provide runtime evidence for heterogeneous external hosts and lifecycle stress?

## Evidence Gates

- Focused Windows host tests pass, including the provider revision and hidden-layer regression.
- Full Core tests pass.
- Full Windows tests pass.
- Application Release build passes when output assemblies are not locked.
- Task tracker validation and `git diff --check` pass.
