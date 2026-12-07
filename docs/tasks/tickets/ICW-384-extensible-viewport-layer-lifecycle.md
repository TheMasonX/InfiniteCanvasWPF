---
id: ICW-384
author: Copilot
key: ICW-384
title: Define a neutral extensible viewport layer lifecycle
status: In Progress
type: Story
priority: P1
tags:
  - viewport
  - layers
  - extensions
  - rendering
dependsOn:
  - ICW-340
  - ICW-382
related:
  - ICW-337
  - ICW-343
  - ICW-349
  - ICW-385
links:
  - src/InfiniteCanvas.Core/CanvasFrameIdentity.cs
  - src/InfiniteCanvas.Controls/CanvasControl.Overlays.cs
  - src/InfiniteCanvas.Controls/CanvasControl.xaml.cs
  - docs/ADR/0007-canvas-reusable-component-boundary.md
  - docs/ADR/0008-external-material-and-annotation-adapters.md
  - docs/audits/multi-viewport-inspection-readiness-audit-26-12-03-01-16-00.md
created: 2026-12-03
updated: 2026-12-03
---

# ICW-384 Define a neutral extensible viewport layer lifecycle

## Summary

The fixed `CanvasLayerKind` enum and one background/foreground UIElement slot are useful internal composition seams, but they do not provide independent identity, state, invalidation, interaction, or per-view lifecycle for arbitrary inspection overlays and data providers.

## Scope

- Define a small stable layer identity and immutable per-frame layer descriptor/plan.
- Support deterministic order, visibility, opacity, coordinate space, clipping, revision/invalidation, and hit-test/input policy.
- Define provider/source and renderer/presenter roles so data acquisition is not owned by the visual layer.
- Define attach, detach, replacement, cancellation, and disposal semantics.
- Ensure each viewport creates/owns its own WPF visual instance; share immutable data/provider services rather than a single UIElement across visual trees.
- Make viewport-relative built-in/demo layers (including tile-grid boundaries) render from that pane's accepted camera/frame, not a primary-view singleton.
- Preserve existing built-in raster, neutral annotation, selection, and readout behavior.
- Keep rulers, measurement, profiles/plots, histograms, threshold/colormap tools, and domain overlays as optional add-ons.
- Avoid a general plugin marketplace, arbitrary code loading, and an enum value for every domain-specific layer.

## Acceptance Criteria

- A host can add/remove two distinct custom layers without modifying Core or CanvasControl source.
- Layer z-order, visibility, coordinate mapping, clipping, and hit-test policy are deterministic.
- Hidden layers do not continue expensive requests or visual work unless their declared policy requires it.
- A stale layer revision cannot publish over a newer accepted frame.
- A layer attached to one viewport has no visual or invalidation side effects on another unless explicitly shared through host policy.
- Two panes with different cameras each display correctly aligned tile-grid/overlay geometry; disabling or updating one pane's layer does not mutate the other pane's visual state.
- Dispatcher affinity and visual ownership are tested.
- A measurement/guide or profile vertical slice demonstrates the extension contract; it remains optional to the base control.

## Validation

- Core contract tests and Windows STA lifecycle/visual tests.
- Boundary tests prove the base Controls assembly does not depend on host/sample layer types.
- Compare before/after allocation and UI-thread costs for representative overlay counts.

## Notes

- The current two overlay dependency properties each host one WPF child. WPF visual-parent ownership prevents reusing one child element across multiple visual trees.
- Prefer proving one small extension vertical slice over expanding the base feature list.
- Coordinate with ICW-343/349 to keep sources and data providers neutral.

## Related Tasks

- ICW-337, ICW-340, ICW-343, ICW-349, ICW-382, ICW-385.


## Current-state delta, 2026-12-03

The demo currently adds the single `_tileGridOverlay` only when `pane == CanvasSurface`; `OnCanvasFramePublished` and `UpdateTileGridLayer` also use only the primary camera and visible-tile snapshot. The new multi-view harness must catch this before ICW-384 is closed. This is a demo-host wiring defect, not evidence that a reusable layer provider API already exists.

## Implementation evidence

Every map projects its own tile grid. Secondary frames report pane layer visibility, and an omitted layer reports hidden. A two-map WPF probe verifies rendered grid pixels and visibility toggling. The extension provider contract remains open.


## Audit delta — 2026-12-04

The frame plan contains separate `Annotations` and `Labels` visibility entries, but `CanvasControl.UpdateAnnotationLayer` does not apply them. The sample visual provider remains enabled when either labels or boxes are enabled; in labels-only mode it returns `CanvasItemFillMode.Outline`, and the control always assigns an outline stroke. The raster path hides annotation boxes, but the WPF annotation overlay can still draw rectangles.

Add Windows STA tests for (a) labels on / boxes off (label visible, rectangle absent), (b) boxes on / labels off (rectangle visible, label absent), and (c) a consumer frame whose layer plan omits one of those layers even when the provider returns visual data. Ensure the plan or neutral visual contract is the single authority for each layer's visibility.

## December 6 implementation

Enforce independent label and box flags, including omitted layers, in the WPF presenter. The extension API remains open.

See [batch review](../../handoffs/2026-12-06-viewport-audit-batch.md) for verification and remaining scope.
