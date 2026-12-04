---
id: ICW-383
author: Copilot
key: ICW-383
title: Expose region changes and host-directed target/focus areas
status: In Progress
type: Story
priority: P1
tags:
  - viewport
  - selection
  - region
  - focus
  - multi-viewport
dependsOn:
  - ICW-382
related:
  - ICW-314
  - ICW-337
  - ICW-385
links:
  - src/InfiniteCanvas.Controls/CanvasControl.Region.cs
  - src/InfiniteCanvas.Controls/CanvasControl.xaml.cs
  - tests/InfiniteCanvas.Windows.Tests/CanvasControlConsumerHostTests.cs
  - docs/requirements/functional-requirements-and-invariants.md
  - docs/audits/multi-viewport-inspection-readiness-audit-26-12-03-01-16-00.md
created: 2026-12-03
updated: 2026-12-03
---

# ICW-383 Expose region changes and host-directed target/focus areas

## Summary

The current selected region is control-local and privately set. A host cannot observe committed region changes through a public typed contract or direct a second viewport to focus that region. This blocks an overview-to-defect-detail workflow without host coupling to control internals.

## Scope

- Add a typed region-change event or bindable read-only state with explicit create, resize/edit, programmatic update, clear, and source-reset semantics.
- Expose a bounded programmatic region/target update operation with validation.
- Add a public host-directed fit/focus operation with fit-to-width, fit-to-height, fit-bounds-with-padding semantics.
- Distinguish selected region, target area, focus area, inspection bounds, navigable bounds, and visible bounds.
- Keep cameras and selection state independent per control; host code coordinates relationships.
- Define how manual interaction in a detail view pauses/resumes any host follow-selection behavior.
- Ensure event and provider subscriptions detach on unload/disposal and do not retain closed controls.

## Acceptance Criteria

- A consumer host observes exactly ordered notifications for committed region create/edit/clear operations.
- Frame/source replacement produces a documented clear or retention result and corresponding notification.
- The host can direct detail view B to fit region A while overview A's camera remains unchanged.
- A third view may remain focused on a different target.
- Manual detail navigation does not silently mutate the source view; host follow behavior is explicit and testable.
- Tests cover no-op updates, zero/invalid bounds, clear, repeated publication, resize, source switch, and unload.

## Validation

- Windows STA consumer-host tests for region events, focus operations, and two-control independence.
- Transform tests use ICW-382 frame context.
- Full Core/Windows suites and task validator.

## Notes

- This task is justified by the explicit overview/detail use case; the prior deferral of a region-change event no longer applies.
- Do not link `CanvasControl` instances directly. Expose state/commands and let the host implement coordination.

## Related Tasks

- ICW-314, ICW-337, ICW-382, ICW-385.

## Multi-view implementation evidence

CanvasControl now exposes RegionChanged for committed create/edit/clear operations, SetSelection for host-directed selection, and ShowWorldRegion for independent detail framing. A WPF test exercises an unequal-sized three-pane layout and verifies that detail magnification leaves both maps independent. The create/edit/clear test verifies the ordered notification chain.


## Latest audit reconciliation, 2026-12-03

`CanvasControl` now exposes region notifications, `ShowWorldRegion`, `ShowVerticalRange`, and host-directed selection, and the unequal-size map/detail integration test is present. The ticket remains In Progress: source-reset semantics, invalid/no-op bounds, event subscription lifetime, and complete fit-policy acceptance are not all proven by the current tests.


## Independent audit extension (2026-12-04)

Two contract edges need explicit treatment while completing the current viewport API:
- Region projection re-reads RegionLayer.ActualWidth/Height after drag begins. A collapse/resize between begin and update can make ToWorld/ToScreen divide by zero or an invalid size. Recheck at each projection and cancel safely.
- The app-level zoom/fit/custom zoom toolbar currently targets CanvasSurface only. Decide and document whether that is intentionally primary-only or should target a focused/selected pane; do not infer focus semantics.

The requirement that selected regions remain within SceneBounds is still open product policy. Do not clamp unilaterally before deciding whether external callers may request out-of-scene ROIs.

Add deterministic Windows STA tests for collapse during drag and the chosen toolbar target behavior.


## User-requested behavior extension (2026-12-04)

### Ctrl+Shift-click repositions the nearest existing region corner

When a selected region already exists, Ctrl+Shift+left-click should choose whichever of its four corners is nearest to the pointer in screen space and move that corner directly to the clicked world position. This is a click-to-reposition operation: a mouse drag is not required. It should behave as though the user had grabbed that corner and dragged it to the click location.

- Keep the opposite corner fixed and recompute the normalized rectangle from the moved and fixed corners.
- Do not require the pointer to be within the current 9-DIP corner-handle radius; the requested behavior selects the nearest corner from the click location.
- Commit once on mouse-up even when there was no pointer movement, and raise one RegionChanged notification only when the bounds actually changed.
- Preserve the existing Ctrl+Shift drag behavior if it remains useful; the click behavior must be a valid zero-distance gesture.
- Define deterministic tie-breaking for equidistant corners and cover all four corner directions, crossing the fixed corner, no-op clicks, and invalid/zero-size projection.

## Implementation evidence

Ctrl+Shift-click moves the nearest region corner and fixes the opposite corner. Region edits cancel if projection becomes unavailable. A Windows test verifies a distant click and one notification.

Continue host toolbar target policy and remaining region API checks.
