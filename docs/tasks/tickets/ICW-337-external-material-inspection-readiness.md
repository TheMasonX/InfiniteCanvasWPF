---
id: ICW-337
author: Copilot
key: ICW-337
title: Coordinate external material inspection viewport readiness
status: In Progress
type: Epic
priority: P0
tags:
  - external-viewport
  - material-inspection
  - readiness
  - architecture
dependsOn: []
related:
  - ICW-076
  - ICW-312
  - ICW-316A
  - ICW-328
  - ICW-144
  - ICW-343
links:
  - docs/audits/viewport-material-inspection-readiness-delta-2026-08-07.md
  - docs/audits/external-material-inspection-readiness-audit-26-08-08-12-35-58.md
  - docs/audits/external-material-source-annotation-readiness-audit-26-08-08.md
  - docs/ADR/0005-source-agnostic-background-tile-mips.md
  - docs/ADR/0007-canvas-reusable-component-boundary.md
  - docs/requirements/functional-requirements-and-invariants.md
created: 2026-08-07
updated: 2026-12-02
---

## Summary

Coordinate the remaining work required before the reusable canvas can replace an external material inspection viewport.
The current foundation provides semantic source identity, stale-frame rejection, frozen raster ownership, control-owned selection and tooltip registration, and ordered layer publication. The remaining readiness gates are deterministic overlap composition, external annotation adapters, sample-data isolation, complete materializer integration, callback-failure behavior, immutable item state, and application-like runtime evidence.

## Scope

- Coordinate ICW-338 through ICW-341 and ICW-343.
- Extend ICW-076 without creating a second materializer task.
- Preserve completed selection, tooltip, buffer fencing, semantic identity, and integer stale-frame work.
- Keep reusable contracts neutral to the external application's domain types.
- Keep tile `Priority` and deterministic tie breaking in the accepted material layer plan.
- Keep sample generation outside reusable rendering contracts.

## Acceptance Criteria

- All child tasks have implementation or validation evidence.
- One external host can publish a source-qualified material frame and its ordered layer plan.
- Source adapters provide arbitrary tile bounds and `Priority`; higher priority draws on top.
- Equal-priority overlaps draw the higher tile ID on top, independent of input order.
- The canvas contract does not expose camera columns, physical offsets, or fields of view.
- Stale source or layer revisions cannot update any visual layer.
- The active tile path uses the source-neutral materializer.
- An external host can supply arbitrarily positioned overlapping tiles and heterogeneous annotation data without sample types.
- Windows host stress evidence covers navigation, resize, regeneration, failure, and close.

## Target Consumer MVP Contract

The first target consumer requires a compatibility-oriented inspection viewport, not only a tiled raster control.
The host matrix must approve these behaviors before readiness is claimed.

- Viewport state includes visible area, navigable area, inspection or scene bounds, target or focus area, fit-to-width, fit-to-height, and manual-operation notifications.
- Interaction options select wheel zoom, modifier zoom, left, middle, or right drag pan, anchor pan, region selection, and keyboard behavior.
- One immutable frame context supplies world or material coordinates, raster pixels, screen coordinates, viewport size, device scale, calibration, units, and frame identity.
- The same frame context governs raster projection, overlay placement, hit testing, selection, pixel readout, rulers, plots, and tooltips.
- The minimum feature layer set includes the raster, threshold or display mapping, annotations, sparse imagery, tile grid, rulers, readout, and at least one plot or profile surface.
- Layer state supports visibility, order, invalidation, coordinate space, identity, and revision without adding a central enum for each host layer.
- Display mapping defines raw grayscale, threshold, color or colormap, and physical-unit conversion as source contracts. The viewport does not invent units.
- The inspection workflow supports point selection, region selection, feature values, labels, tooltips, pixel readout, and clear-on-regeneration behavior.
- External fixtures prove arbitrary tile overlap, deterministic priority, equal-priority tile-ID tie breaking, heterogeneous annotations, and source-session separation.

The matrix may defer richer domain layers, touch support, and a general plugin framework. It may not defer the behaviors listed above when the target consumer requires them.

## Validation

- Command: `pwsh -NoProfile -File scripts/Validate-TaskTracker.ps1 -Path docs/tasks`.
- Result: The Wave AF review confirms partial readiness. The reusable control now carries semantic identity, frozen raster ownership, complete-key resident payloads, and pre-commit layer publication. Item state stability, legacy materialization removal, callback rollback, same-epoch evidence, and WPF stress remain open. The first neutral-host matrix slice is recorded under `CanvasControlConsumerHostTests` and remains focused on the live control contract.

## Notes

Existing audit findings identify source contracts, layer parity, semantic revisions, and runtime validation as replacement blockers. The 2026-08-08 delta audit adds generic tile priority ordering, heterogeneous annotation input, and sample-data extraction. ICW-343 owns the new adapter boundary.

Complete ICW-338 item ownership and ICW-076 same-epoch evidence. Define ICW-340 rollback behavior, decide ICW-339 source-event ownership, then run ICW-341 evidence.

## Related Tasks

- ICW-338
- ICW-339
- ICW-340
- ICW-341
- ICW-343
- ICW-076

## Latest Audit

- [External material inspection readiness audit, 2026-08-08](../../audits/external-material-inspection-readiness-audit-26-08-08-12-35-58.md)

## Audit Synthesis Update, 2026-08-22

The private audit reconciliation confirms partial readiness only.
Before external-host adoption, approve a first-host matrix for interaction modes, layer types, units, transfer mapping, identity, ownership, and invalidation.
Record the minimum feature-layer set and the consumer list for a shared immutable frame context.

Existing layer-plan and visibility behavior remains valid. Do not replace it with a generalized layer framework.
Gate ICW-341 on lifecycle, reset ordering, callback failure, overlap ordering, and host-parity evidence.

## Implementation Slice, 2026-08-23

Add one neutral-host test for the minimum first-consumer viewport matrix.
The test covers viewport sizing, scene bounds, raster visibility, ordered layer state, and point selection.
It does not claim adapter, materializer, lifecycle, or performance readiness.

The live layer contract does not yet model mapping, rulers, or a plot or profile surface named by the broader target-consumer matrix.
Keep those capabilities open until the first consumer defines whether they belong in the host or the reusable frame contract.

## Viewport Audit Synthesis Update, 2026-12-02

The audit at `9737722` confirms that the first-consumer matrix remains incomplete.
Fit state and viewport areas remain in the demo host.
The control has no bounded interaction options.
The frame does not provide one shared coordinate, device-scale, calibration, and unit context.
The layer plan does not include display mapping, rulers, or plots.
Active composition still uses sample-owned data.

Keep these gaps under the existing target-consumer contract.
Do not create feature tasks before the first host approves the matrix.
Region selection works through `SelectedRegion`.
No region-change event exists, but the current requirement does not specify one.
ICW-347 still needs matched Release runtime evidence for annotation targets.