---
id: ICW-347-annotation-overlay-scalability-and-removal-gate
author: Copilot
key: ICW-347
title: Scale annotation rendering and remove disabled overlay work
status: In Progress
type: Improvement
priority: P0
tags:
  - profiling
  - annotations
  - rendering
  - wpf
  - scalability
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
  - tests/InfiniteCanvas.Tests/AnnotationOverlayPoolingWiringTests.cs
  - benchmarks/InfiniteCanvas.Benchmarks/AnnotationOverlayPoolingBenchmarks.Windows.cs
  - docs/requirements/functional-requirements-and-invariants.md
created: 2026-08-08
updated: 2026-08-08
---

## Summary

The app can spend frame time creating, registering, and removing annotation visuals when boxes and labels are disabled. The current WPF child-per-annotation model also does not define a path for 100,000 visible annotations or 1,000,000 total boxes.

## Scope

- Gate annotation visual work on the effective box, label, and tooltip display state.
- Clear stale annotation visuals without a per-item removal loop when the overlay becomes disabled.
- Replace or bypass per-annotation WPF child composition for high visible counts.
- Add a deterministic benchmark for 100,000 visible annotations and 1,000,000 total boxes.
- Preserve selection, tooltip, camera, and layer-visibility contracts.

## Acceptance Criteria

- With boxes and labels disabled, a frame creates no annotation visual state, registers no annotation tooltip, and does not remove annotations one at a time.
- The disabled-overlay path keeps frame publication work independent of the visible annotation count after existing overlay state is cleared.
- The implementation sustains 60 frames per second for a deterministic scene with at least 100,000 visible annotations, using a 16.67 millisecond frame budget.
- The implementation sustains more than 1 frame per second for a deterministic scene with at least 1,000,000 boxes.
- Benchmark results record build configuration, dimensions, display settings, warm-up, iteration count, and machine metadata.
- Existing annotation selection and tooltip tests remain valid when their layers are enabled.

## Validation

- Command: `dotnet test tests/InfiniteCanvas.Tests/InfiniteCanvas.Tests.csproj --configuration Release --no-restore`
- Command: `dotnet test tests/InfiniteCanvas.Windows.Tests/InfiniteCanvas.Windows.Tests.csproj --configuration Release --no-restore`
- Command: `dotnet build src/InfiniteCanvas.App/InfiniteCanvas.App.csproj --configuration Release --no-restore`
- Command: `dotnet run --project benchmarks/InfiniteCanvas.Benchmarks/InfiniteCanvas.Benchmarks.csproj --configuration Release --framework net10.0-windows --no-build -- --filter "*Annotation*"`
- Result: In progress. The disabled-overlay gate and high-count drawing benchmark remain to be implemented and measured.

## Notes

The 2026-08-08 CPU profile reports `UIElementCollection.RemoveInternal` at 5.3 percent CPU and `UpdateAnnotationLayer` at 9.54 percent total CPU. The current source also registers retained item visuals during the annotation fast path. These observations support the disabled-overlay gate as the first discriminating fix, but they do not yet prove that per-item removal is the only cause of the stall.

The high-count acceptance targets are user requirements. A Release benchmark must verify them on the target machine before the task can close.

## Related Tasks

- ICW-007 owns retained annotation visuals and prior lifecycle measurements.
- ICW-342 owns repeated scene-wide tile scans in `RenderFrameAsync`.
- ICW-345 owns cache-pressure and tile-materialization evidence.
