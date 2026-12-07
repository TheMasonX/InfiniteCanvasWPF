---
id: ICW-412-fast-pan-complete-frame-pacing
author: Copilot
key: ICW-412
title: Keep pan and scrollbar navigation atomic and responsive
status: In Progress
type: Improvement
priority: P1
tags:
  - rendering
  - performance
  - input
dependsOn: []
related:
  - ICW-010
  - ICW-381
links:
  - src/InfiniteCanvas.Controls/CanvasControl.xaml.cs
  - src/InfiniteCanvas.App/MainWindow.xaml.cs
  - benchmarks/InfiniteCanvas.LiveProbe/Program.cs
  - scripts/Run-LiveViewportProfile.ps1
  - docs/requirements/functional-requirements-and-invariants.md
created: 2026-12-06
updated: 2026-12-06
---

# ICW-412 - Keep pan and scrollbar navigation atomic and responsive

## Summary

Every navigation mode must keep the prior frozen raster until all visible material tiles for the target viewport are resident. The control must not expose partial tile frames during a drag, scrollbar seek, or after button release. Scrollbar thumb scrubbing must not queue a render for every intermediate coordinate.

## Scope

- Gate complete frame publication during pointer and anchor pan and scrollbar navigation.
- Keep the hold until the final matching frame arrives after release.
- Pace camera movement while preserving accumulated pointer movement.
- Coalesce scrollbar thumb scrubs into one final viewport request after release.
- Prefetch a bounded area in the pan direction, below visible tile priority.
- Measure the 4 × 4096 material fixture with the repeatable live profile.

## Acceptance Criteria

- Every published frame replaces the prior viewport snapshot atomically.
- Right-button pan, left-button drag, and scrollbar navigation do not publish a frame with missing visible material tiles.
- Left-button drag input advances only after the matching complete frame arrives.
- Scrollbar thumb scrubbing requests only the final target frame on release.
- Mouse release and capture loss do not clear a pending complete-frame hold.
- Visible tile work remains above directional prefetch work.
- Windows tests cover camera pacing and final-frame release.
- Windows tests cover complete-frame holds for left drag and scrollbar seek/release.
- Release profiling records frame gaps, scroll travel, CPU, allocations, and memory.

## Validation

- `dotnet test InfiniteCanvasWPF.slnx -c Release -m:1 -v:q`: passed 277 Core and 85 Windows tests after the final code edit.
- `dotnet build src/InfiniteCanvas.App -c Release -m:1 -v:q`: passed with no warnings or errors after the final code edit.
- `pwsh -NoProfile -File scripts/Run-LiveViewportProfile.ps1 -AnchorPan -Rows 4096 -Workers 4 -DurationSeconds 30`: the prefetch repaint run produced 465 frames, with 61.8 ms median, 102.5 ms p95, and 149.1 ms maximum gaps.
- The traced profile produced 418 frames under profiler overhead, with 73.5 ms median and 94.5 ms p95 gaps. Its largest gap was 262.8 ms.
- The rebuilt Release UI was tested with direct mouse input on the 4 × 4096 fixture: a thumb drag from the end toward the start, a track click back to the end, and left-button canvas drag. The AX status showed 24/24 visible background tiles after scrollbar moves and 28/28 after left drag; screenshots showed complete texture with no gray partial bands.
- The 30-second scrollbar scrub profile sent 1,189 thumb positions and issued only its final viewport request after release. The final full frame arrived in 207 ms; dispatcher heartbeat p95 was 16.3 ms.
- `pwsh -NoProfile -File scripts/Validate-TaskTracker.ps1 -Path docs/tasks`: validated 298 task files.
- `git diff --check`: passed after the final code edit.

The matched 4 × 4096 pointer-pan profile ran for 30 seconds with 422 complete frames and 422 distinct viewport positions. Frame gaps were 74.9 ms median, 92.9 ms p95, and 280.1 ms maximum; the 10 ms input-priority heartbeat measured 32.0 ms p95 and 124.4 ms maximum. The run traveled 693,450 world pixels, used 35.0 CPU seconds, allocated 567 MB, and ended at 540 MB working set.

The matched scrollbar-scrub profile ran for 30 seconds and delivered 1,189 thumb-position updates while keeping the displayed frame unchanged. The final complete frame arrived 207 ms after release. The dispatcher heartbeat measured 16.3 ms p95 and 141 ms maximum during the final render. The run used 2.2 CPU seconds, allocated 29 MB, and ended at 459 MB working set. A five-second harness smoke run also completed with a 210 ms final-frame latency.

## Notes

The initial complete-frame gate alone allowed only one to seven frames in a 30-second maximum pan. A 3/16 viewport step recorded 238 frames before directional prefetch, with 126.5 ms median, 158.2 ms p95, and 217.9 ms maximum publication gaps.

Directional prefetch increased the same run to 453 frames. Median, p95, and maximum publication gaps became 64.6, 94.9, and 198.4 ms. World travel increased from 934 thousand to 1.44 million pixels. Working set increased from 571 MB to 648 MB. A 1/8 step produced 491 frames and 90.3 ms p95, but traveled 1.12 million pixels. Keep the 3/16 step to preserve travel speed while maintaining similar frame gaps.

Prefetch completion initially triggered an unchanged viewport render. Suppressing that repaint produced 465 frames and 457 distinct camera positions, with 102.5 ms p95 and 149.1 ms maximum gaps. Travel increased to 1.83 million pixels. The run used 720 MB working set and allocated 2.17 GB. The earlier run used 648 MB and allocated 1.04 GB while traveling 1.44 million pixels. The greater allocation matches more tile work and needs continued monitoring.

A matched two-worker run produced 472 frames but only 362 positions. It traveled 1.45 million pixels, with 110 ms p95 and 193 ms maximum gaps. Four workers keep the current default on this four-core host.

The managed trace attributes 2.6 percent exclusive time to resident tile drawing and 0.3 percent to mip generation. Wait and dispatcher synchronization dominate the captured process stacks. Process CPU used about one core on a four-core host. The trace does not identify DWM presentation timing. Capture ETW presentation data when available. This shell lacks administrator rights for WPR.

## Related Tasks

- [ICW-010](ICW-010-annotation-modes-defect-layer-and-anchor-pan.md)
- [ICW-381](ICW-381-shared-session-viewport-interest-registry.md)
