---
id: ICW-347-annotation-overlay-scalability-and-removal-gate
author: Copilot
key: ICW-347
title: Scale annotation rendering and bound label composition
status: In Progress
type: Improvement
priority: P0
tags:
  - profiling
  - annotations
  - rendering
  - wpf
  - scalability
  - label-priority
  - label-budget
  - queue-liveness
  - eager-scene-load
dependsOn: []
related:
  - ICW-007
  - ICW-101
  - ICW-314
  - ICW-342
  - ICW-345
links:
  - src/InfiniteCanvas.App/MainWindow.xaml.cs
  - src/InfiniteCanvas.Controls/CanvasControl.xaml.cs
  - src/InfiniteCanvas.Rendering/ZeroCopyBitmapFactory.Windows.cs
  - src/InfiniteCanvas.Rendering/BackgroundTileMaterializer.cs
  - src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs
  - tests/InfiniteCanvas.Tests/AnnotationOverlayPoolingWiringTests.cs
  - benchmarks/InfiniteCanvas.Benchmarks/AnnotationOverlayPoolingBenchmarks.Windows.cs
  - benchmarks/InfiniteCanvas.Benchmarks/AnnotationRasterBenchmarks.Windows.cs
  - tests/InfiniteCanvas.Windows.Tests/ZeroCopyBitmapFactoryTests.cs
  - BenchmarkDotNet.Artifacts/results/InfiniteCanvas.Benchmarks.AnnotationRasterBenchmarks-report-github.md
  - docs/requirements/functional-requirements-and-invariants.md
created: 2026-08-08
updated: 2026-08-10
---

## Summary

The app can spend frame time creating, registering, and removing annotation visuals when boxes and labels are disabled. The current WPF child-per-annotation model also does not define a path for 100,000 visible annotations or 1,000,000 total boxes.

## Scope

- Gate annotation visual work on the effective box, label, and tooltip display state.
- Clear stale annotation visuals without a per-item removal loop when the overlay becomes disabled.
- Replace or bypass per-annotation WPF child composition for high visible counts.
- Bound label composition when thousands of annotations are visible.
- Rank the bounded labels by descending `SampleAnnotation.Metrics.Severity`, with a deterministic annotation-ID tie-break.
- Keep labels additive, anchored above each selected box's top-left corner.
- Keep all visible defect patches and all visible annotation boxes independent from label selection.
- Keep aggregate raster boxes enabled when labels are visible. Retain WPF overlay state only for the bounded label set and selected item.
- Generate the complete initial inspection, including defect pixel payloads, before publishing the scene.
- Stop and remove stale background work when background imagery is disabled.
- Skip resident background payload lookup when background imagery is disabled.
- Add a deterministic benchmark for 100,000 visible annotations and 1,000,000 total boxes.
- Defer incremental tile and annotation loading to a future explicit live-loading mode.
- Preserve selection, tooltip, camera, and layer-visibility contracts.
- Cancel stale queued tile work even when its claimant list is already empty, and release its reservation so a later request can run.
- Re-enable labels with an immediate retained-overlay rebuild, without waiting for a camera or unrelated redraw change.
- Persist a label budget that defaults to 512 and accepts values from 1 through 4,096.
- Render labels with Consolas, no heavy border, and a subtle translucent subtitle-style background or light outline.

## Acceptance Criteria

- With boxes and labels disabled, a frame creates no annotation visual state, registers no annotation tooltip, and does not remove annotations one at a time.
- The disabled-overlay path keeps frame publication work independent of the visible annotation count after existing overlay state is cleared.
- The implementation sustains 60 frames per second for a deterministic scene with at least 100,000 visible annotations, using a 16.67 millisecond frame budget.
- The implementation sustains more than 1 frame per second for a deterministic scene with at least 1,000,000 boxes.
- Benchmark results record build configuration, dimensions, display settings, warm-up, iteration count, and machine metadata.
- Existing annotation selection and tooltip tests remain valid when their layers are enabled.
- Label selection never reduces the visible defect or box set.
- High-count labels retain only the configured top-N priority items, plus the selected item when it falls outside the top-N set.
- A regression test covers equal-priority candidates on both sides of the maximum-label boundary and records the intended lower-ID selection policy.
- The application caches the ranked label set while visible annotation references and selection remain unchanged.
- The initial scene publishes only after every generated annotation owns its defect pixel payload.
- The current scene mode does not append tiles or annotations after publication.
- Hiding background imagery cancels stale tile work and does not scan the resident cache for hidden tiles.
- Enabling labels with thousands of visible annotations keeps retained WPF visuals bounded and responsive.
- A stale queued tile request cannot strand its cache key or reservation. A later request for that key is admitted and completes.
- Disabling and re-enabling labels rebuilds retained label visuals during the next render publication.
- The configured label budget round-trips through settings, rejects values outside 1 through 4,096, and participates in label-set cache identity.
- Label visuals use Consolas with no heavy colored border and a subtle translucent background or lightweight outline.

## Validation

- Command: `dotnet test tests/InfiniteCanvas.Tests/InfiniteCanvas.Tests.csproj --configuration Release --no-restore`
- Command: `dotnet test tests/InfiniteCanvas.Windows.Tests/InfiniteCanvas.Windows.Tests.csproj --configuration Release --no-restore`
- Command: `dotnet build src/InfiniteCanvas.App/InfiniteCanvas.App.csproj --configuration Release --no-restore`
- Command: `dotnet run --project benchmarks/InfiniteCanvas.Benchmarks/InfiniteCanvas.Benchmarks.csproj --configuration Release --framework net10.0-windows --no-build -- --filter "*Annotation*"`
- Result: The focused coordinator, materializer, settings, and overlay wiring tests pass. The full Core suite passes 228/228. The Windows suite passes 39/39. The App Release build passes. Task validation passes with 239 task files validated and 5 legacy files skipped. Whitespace validation passes. The aggregate box benchmark runs on Windows 10, .NET 10.0.10, and an Intel Core i5-6600K at 1920 by 1080 with identity camera scale, outline boxes, and background plus defect imagery disabled. It uses two warmup iterations and five measured iterations. The current run measures 4.678 ms for 100,000 boxes and 44.535 ms for 1,000,000 boxes, with 584 B allocated. A later label/provider change regressed the path by disabling raster boxes and iterating every visible annotation through WPF overlay state. Recent logs record 132.23 ms average annotation updates and 73,856 created elements. The fix restores raster boxes, keeps the raster visible when boxes are enabled, bounds WPF iteration to the ranked label set, and invalidates the overlay cache when labels are disabled. A matched detached runtime capture remains open.

## Notes

The 2026-08-08 CPU profile reports `UIElementCollection.RemoveInternal` at 5.3 percent CPU and `UpdateAnnotationLayer` at 9.54 percent total CPU. The current source also registers retained item visuals during the annotation fast path. These observations support the disabled-overlay gate as the first discriminating fix, but they do not yet prove that per-item removal is the only cause of the stall.

The high-count acceptance targets are user requirements. A Release benchmark must verify them on the target machine before the task can close.

The current scene mode eagerly generates all annotation metadata and defect pixel payloads on the scene-generation worker before it assigns the generated tile set and publishes the spatial snapshot. Live loading remains future scope and must use a separate lifecycle contract.

The aggregate raster path now draws box-only overlays without WPF child visuals. The host clears retained annotation children in one operation when labels are hidden. The raster image remains visible when aggregate boxes are the only visible layer.

The latest runtime report shows frame times above one second while background imagery is hidden. The render path still performs resident payload lookup for every visible tile, even when the raster background is disabled. The coordinator also preserves running work during normal viewport changes, so layer disable needs an explicit cancellation policy.

The attached `BoxesOnlyThenBGTilesReport20260808-1940.diagsession` provides indicative CPU evidence. In the boxes-only selection, `DrawAnnotationBoxes` uses 7.93 percent total CPU and the spatial query uses 5.93 percent. In the background-tile selection, `BackgroundTileMaterializer.TryGetBestResident` uses 46.08 percent total CPU, `String.Equals` uses 26.66 percent, and the frame path spends 32.22 percent in tile request orchestration. These values identify the resident lookup scan as the next controlling path. The profile does not measure the post-index build or the high-count label policy.

The materializer now indexes resident payloads by source, tile, and content revision. Hidden background frames pass an empty resident map to the compositor. Explicit background-layer disablement cancels queued and running work outside the published interest set. Normal viewport publication keeps the no-flash rule.

The previous high-count label policy retained at most 512 screen-space samples. That policy did not express defect priority and coupled label sampling to visual density. The replacement policy retains a smaller configured top-N set ranked by severity, then annotation ID, and always retains the selected item. Aggregate raster boxes and sparse defect patches consume the complete visible annotation set, independent of the label set. Labels remain additive and use the selected box top-left anchor.

The audit synthesis rejected the reported comparator defect. The queue reverses the ID comparison because it removes the worst candidate first. Effective selection and final display both retain and display the lower ID for equal-priority candidates. Add the boundary regression test before changing comparator code.

The label policy has priority-selection, settings, and source-wiring coverage. Ranked label caching now honors every configured limit from 1 through 4,096. A full application frame benchmark and a detached runtime profile remain open.

The latest runtime report exposes a coordinator liveness defect. `PublishInterestSet` can leave a stale queued item in `_items` after `RebuildQueue` drops its heap entry. A later materializer request can then coalesce onto work that cannot start. The label path has a separate cache invalidation defect because clearing the overlay leaves the previous fast-path identity populated.

The extreme zoom-out guard rejects background tiles that project below one pixel on both axes. Focused projection and Windows compositor regressions cover the rule. The guard does not reduce the visible defect or annotation box inputs.

The current regression is localized to the label/provider integration. The fast predecessor kept raster boxes enabled and iterated only the ranked label set. The corrective change restores that ownership split while preserving provider-based label text and priority.

## Related Tasks

- ICW-007 owns retained annotation visuals and prior lifecycle measurements.
- ICW-342 owns repeated scene-wide tile scans in `RenderFrameAsync`.
- ICW-345 owns cache-pressure and tile-materialization evidence.


## Independent audit extension (2026-12-04)

The retained-overlay equivalence check still occurs after filtering, ordering, and materializing the ranked array. Therefore an equivalent frame can avoid WPF child updates but still pays the ranking pipeline cost. This is a separate scalability layer from the bounded child/label count already covered above.

**Follow-up:**
- Cache the ranked item sequence by stable input identity/revision plus provider revision and selection policy, or move ranking behind an equivalent-input fast path.
- Add a focused measurement that separates first publication from identical republish at 1k/10k/100k candidate items.
- Preserve priority and deterministic ID tie-breaking; include equal-priority boundary cases.
- Do not claim a production performance regression until measured on the target Windows configuration.
