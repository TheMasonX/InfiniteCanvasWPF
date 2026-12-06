---
id: ICW-394-screen-space-annotation-selection-target
key: ICW-394
title: Select annotations through their visible box at zoomed-out scales
status: In Progress
type: Improvement
priority: P2
tags:
  - selection
  - hit-testing
  - annotation
  - zoom
  - viewport
dependsOn:
  - ICW-334
  - ICW-382
related:
  - ICW-314
  - ICW-347
  - ICW-383
  - ICW-386
links:
  - src/InfiniteCanvas.Core/CanvasItemHitTesting.cs
  - src/InfiniteCanvas.Core/ICanvasItem.cs
  - src/InfiniteCanvas.Controls/CanvasControl.xaml.cs
  - src/InfiniteCanvas.Controls/CanvasControl.Annotations.cs
  - src/InfiniteCanvas.Rendering/ZeroCopyBitmapFactory.Windows.cs
  - tests/InfiniteCanvas.Windows.Tests/CanvasControlConsumerHostTests.cs
  - docs/requirements/functional-requirements-and-invariants.md
  - docs/audits/infinitecanvaswpf-external-audit-validation-audit-26-12-04-00-25-00.md
created: 2026-12-04
updated: 2026-12-04
---

# ICW-394 — Select annotations through their visible box at zoomed-out scales

## Summary

Click selection currently maps the pointer to a world coordinate and checks exact item bounds through `CanvasItemHitTesting.Contains`. The raster annotation box is projected from the same world bounds, but at zoomed-out scales that rectangle can be sub-pixel or only a few device-independent pixels wide. It becomes unnecessarily difficult to select even when the user can see the defect marker.

Selection should use the visible annotation-box target as presented in the current viewport, with a minimum screen-space hit target for tiny projected boxes. This must not make the entire underlying tile or sparse defect bitmap selectable.

## Scope

- Base annotation hit-testing on the projected visible annotation box for the accepted frame/camera, not an arbitrary world-space tolerance.
- Expand sub-pixel/small boxes to a named minimum screen-space target, centered on the visible box; choose and document the minimum DIPs value during implementation rather than embedding an unexplained constant.
- Convert the resulting screen-space target back to the world query region so the source query can return all candidate items.
- Keep the reusable control host-neutral: use `ICanvasItem.Bounds` and frame/camera context; do not reference `SampleAnnotation`.
- Define deterministic resolution when expanded targets overlap (nearest visible box, followed by a stable tie-break such as render priority/z-order and ID).
- Preserve empty-space deselection, manual-navigation pause behavior, and drag-versus-click semantics.
- Apply the expanded target only when the corresponding annotation box is intended to be visible; do not make hidden items unexpectedly selectable without an explicit policy.

## Acceptance Criteria

- At normal zoom, clicking inside the visible box selects its item.
- At zoomed-out scales where a box projects below the minimum target size, clicking within the expanded target selects the item reliably.
- The hit target follows the same accepted camera/frame projection as the visible box after pan, zoom, resize, and frame publication.
- Clicking only within the sparse defect image but outside the visible annotation-box target does not select the annotation unless that behavior is explicitly adopted as a separate product rule.
- Background tiles and unrelated item areas do not become selectable as a side effect of hit-target expansion.
- Overlapping expanded hit targets resolve deterministically and are covered by tests.
- Empty-space click still clears selection; an actual drag still does not select.
- Windows STA tests cover normal zoom, sub-pixel box, multiple zoom levels, edge/stroke clicks, overlap, and hidden-box behavior.

## Evidence

`SelectAtViewportPoint` queries the source around one world point and selects the first item whose exact world bounds contain it. `DrawAnnotationBoxes` projects `annotation.Bounds` into raster coordinates and rasterizes the rectangle; at low zoom its projected extent can become smaller than a comfortable pointer target. The visual target and hit target therefore need a shared screen-space contract.

## Next Step

Add a focused consumer-host test with a tiny projected annotation box and agree the minimum target size/overlap policy before changing hit testing.

## Implementation evidence

The accepted frame projects annotation hit targets with an eight DIP minimum. Hidden boxes retain exact hit bounds. Overlap resolves by box distance, center distance, and ordinal ID. A Windows test verifies subpixel selection, accepted frame projection, identical bounds, and a hidden box.



## External Round 6 policy reconciliation, 2026-12-06

The implementation notes currently say hidden boxes retain exact hit bounds, but the ticket's intended contract says expanded targets apply only when the box is intended visible. Make the policy explicit: specify behavior when both annotation boxes and labels are hidden, and when only one is visible. Do not automatically classify exact-bound hidden selection as a defect.

Add nested/concentric and partial-overlap cases. Current tie-break uses box distance, then center distance, then ordinal ID; concentric equal-center boxes therefore select by ID, not smallest area. Decide whether smallest containing area should precede center/ID and test the chosen stable policy.

## December 6 implementation

Rank equal-distance hits by area and reject fully hidden item targets. Keep labels-only exact hit behavior.

See [batch review](../../handoffs/2026-12-06-viewport-audit-batch.md) for verification and remaining scope.
