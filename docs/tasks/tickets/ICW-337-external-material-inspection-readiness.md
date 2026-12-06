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
  - docs/audits/external-production-readiness-and-reusable-viewport-integration-audit-26-12-02-23-19-00.md
  - docs/audits/audit-synthesis-production-readiness-26-12-02-23-37-25.md
  - docs/audits/council-review-production-readiness-26-12-02-23-37-25.md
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
- One immutable per-view frame context supplies world/material, raster, viewport-DIP and device-pixel mapping, viewport size, device scale, coordinate-frame identity, and the revisions used by that view. Calibration/units are host-supplied optional data.
- The same frame context governs raster projection, overlay placement, hit testing, selection, pixel readout, rulers, plots, and tooltips.
- The base viewport provides raster and neutral item/annotation presentation plus an extensible layer seam. Rulers, profiles/plots, histograms, threshold/colormap tools, measurement tools, and domain overlays are optional add-ons, not base-MVP dependencies.
- Layer state supports visibility, order, invalidation, coordinate space, identity, and revision without adding a central enum for each host layer.
- Raw material and its declared pixel format/precision are preserved by source contracts. Per-view display mapping and physical-unit formatting are host/add-on capabilities; the viewport does not invent units or calibration.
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

## External Production-Readiness Synthesis, 2026-12-02

The external audit provides guidance, not independent code proof. Its recommendations map to ICW-076, ICW-338 through ICW-341, ICW-343, ICW-347, and ICW-349. This review creates no task or requirement.

The current host fixture tests synthetic contracts. It does not prove payload composition, real-provider behavior, reference parity, or production performance. ICW-341 owns these evidence gates.

Mark each readiness claim as implemented, source-verified, experimentally validated, or unproven.

Keep reference comparison conditional on an approved consumer and a named reference control.
Require matched image and annotation fixtures and repeatable navigation.
Do not claim parity before those inputs exist.
## Consumer integration evidence, 2026-12-03

| Consumer capability | Current integration path | Evidence and remaining gate |
| --- | --- | --- |
| Recorded imagery | EncodedImageTileSource reads a TIFF or PNG image stream per native tile. Existing acquisition/pyramid implementations can return Gray8 payloads directly. | Lossless TIFF fixture passes through materialization, resident lookup and the production compositor. Expected BGRA values verified at every pixel. Consumer imagery and sensor-specific display mapping remain external inputs. |
| Physical coordinates | Descriptors separate world bounds and native dimensions. Mip selection uses the two projected pixel pitches. CanvasFrame supplies world/raster projection in both directions. | Tests exercise a nonzero origin, unequal pitches, a reduced mip and quarter-turn orientation. Consumer calibration conventions and device-scale comparisons remain open. |
| Live stream and history | Scene revisions and SceneChanged publish incremental updates; FollowLiveEnd tracks the material end. | Local live/follow and slit checks are in the sprint handoff. Consumer acquisition throughput and prolonged operation remain unmeasured. |
| Layers and interactions | Host composes WPF children in the two clipped overlay slots and uses item providers for selection, labels and inspection. | Existing selection, hit-testing and overlay tests cover the reusable control. Consumer-specific guides, transforms and reference-view behavior need matched fixtures. |
| Dataset switching | Named source sessions guard publication. Changing scene sources clears displayed data and selection. Interpolation resolves neighbors from the visible descriptors and revisions. | Late A frames before and after the first B frame are rejected. A stale adjacent payload cannot bleed into a current tile at a seam. |
| Raster ownership | RenderMaterialSnapshot writes a frozen WPF-owned BGRA surface. The caller can reuse or dispose the factory immediately after rendering. | A second render and factory disposal leave the earlier frame's pixel bytes intact. Sustained native working-set and UI latency require a representative consumer run. |
| Rendering throughput | MaterialSnapshotBenchmarks.PanRecordedMaterial pans four resident 4096-by-2048 native tiles at mip 2 into 1920-by-1080 snapshots with nonuniform zoom. | Windows 10, i5-6600K, .NET 10.0.15, Release, BenchmarkDotNet in-process ShortRun: 12.31 ms mean, 0.371 ms standard deviation, 5.91 KB managed allocation per operation. This covers resident raster composition. It excludes decoding, annotations, dispatcher latency, presentation and native bitmap memory. |

Reproduce the raster measurement with:

```powershell
dotnet run -c Release -f net10.0-windows --project benchmarks/InfiniteCanvas.Benchmarks -- --filter '*MaterialSnapshotBenchmarks*' --job short --inProcess
```

The consumer comparison still needs a reference viewport, shared imagery and annotations, agreed camera/navigation sequences and workload thresholds.


## Multi-viewport readiness expansion, 2026-12-03

The user-approved consumer target now includes two independently sized overview panes (for example, top and bottom) and one or more independently sized high-magnification detail panes. This epic coordinates ICW-381 (shared-session interest/cache pins), ICW-382 (immutable per-view frame context), ICW-383 (region/target focus), ICW-384 (extensible layer lifecycle), ICW-385 (three-pane shared-session harness), and ICW-386 (deterministic testing/agentic gates).

Each view owns its camera, dimensions, selection, display configuration, frame sequence, and presentation surface. The shared session owns raw material acquisition/cache/budget and aggregates view demand. The host owns pane layout and synchronization policy. Rulers, profiles, histograms, threshold/colormap UI, measurement widgets, and domain-specific overlays are optional add-ons.

Do not infer whether top/bottom represent separate sessions or coordinate frames, nor choose non-Gray8 format support, calibration conventions, or physical units until the first consumer matrix confirms those requirements. ICW-343 owns the explicit source-format and precision boundary.

### Multi-viewport workstation slice

Top and bottom webmaps can use separate sources with a shared downweb interval. A detail pane can use the selected side's provider and frame an item's world bounds at its own size and aspect ratio. The host chooses grid layout, overlays, readout visibility, and whether a second detail pane follows selection or stays pinned.

The three-pane Windows fixture lays out controls at different sizes, navigates from both maps, checks independent crossweb extents and selection, and disposes the link. A separate raster fixture uses the same station ID on both surfaces and checks distinct pixel values for the two maps and the higher-resolution top-side detail. These are integration checks; simultaneous multi-pane frame latency and sustained acquisition throughput remain separate performance gates.



## RGB and display-mapping decision link, 2026-12-06

The external agent transcribed the high-level request for RGB, arbitrary mono/RGB colormaps and mono/RGB/ eventual HSV readout. ICW-395..405 are now proposed. This resolves feature direction only; it does not select Gray16/float, alpha/premultiplication, ICC handling, physical units or the meaning of a colormap on RGB. ICW-396 owns the source-format/precision decision; retain the source-neutral, per-view display-mapping boundary.
