---
id: ICW-351-vertical-tile-strip-mip-merging
author: Copilot
key: ICW-351
title: Research vertical tile-strip merging for zoomed-out mip drawing
status: Proposed
type: Spike
priority: P2
tags:
  - research
  - rendering
  - mip
  - tiles
  - zoom-out
  - performance
dependsOn: []
related:
  - ICW-004
  - ICW-076
  - ICW-097
  - ICW-150
links:
  - src/InfiniteCanvas.Rendering/BackgroundTileContracts.cs
  - src/InfiniteCanvas.Rendering/BackgroundTileMaterializer.cs
  - src/InfiniteCanvas.Rendering/SampleImageTile.cs
  - src/InfiniteCanvas.Rendering/ZeroCopyBitmapFactory.Windows.cs
  - src/InfiniteCanvas.App/MainWindow.xaml.cs
  - docs/ADR/0005-source-agnostic-background-tile-mips.md
created: 2026-08-09
updated: 2026-08-09
---

# ICW-351 - Research vertical tile-strip merging for zoomed-out mip drawing

## Summary

Drawing tiles at high mips is slow. The current uniform mip scheme keeps per-tile draw cost high because zoomed-out frames still address a large number of small tiles. Research a non-quad-tree mip scheme that merges tiles into vertical strips.

The proposed scheme does not use a uniform quad tree. It merges vertical strips of tiles to make a mip that covers 2 vertical tiles at half width, but the same height, not horizontal.

## Scope

- Research only. This task does not change rendering code.
- Investigate the tile draw and materialization cost at mip4 through mip7.
- Define the vertical-strip mip layout, its cache keys, and its draw geometry.
- Compare the strip scheme against the current uniform mip scheme for draw cost and memory.
- Record findings and a recommendation in this ticket.

## Evidence

A zoomed-out session produced these runtime observations:

- Visible background tile counts grow with mip: 4 at mip4, 144 at mip5, 352 at mip6, 608 at mip7.
- Coordinator queue depth reached 500 or more at mip7.
- `FrameDiag` reported about 120 frames with an average of 60.6 ms per frame while zoomed out.
- The per-frame visible tile set drives draw, composition, and interest-set work.
- Hundreds of small tiles are addressed per frame at high mips.

## Acceptance Criteria

- The report documents why high-mip drawing is slow in the current scheme.
- The report specifies the vertical-strip mip layout: 2 vertical tiles merged at half width, same height, no horizontal merging.
- The report defines cache identity and resident-mip semantics for strip payloads.
- The report states which render paths change and which tests and benchmarks must cover the change.
- The report marks the implementation as a future task.

## Validation

- No code change is required for this research task.
- Validation is the completed report in this ticket.

## Notes

- The strip scheme is not a quad tree. It merges only in the vertical direction.
- The user asked to research and track this idea, not to implement it yet.
- Related existing work: ICW-076 defines mip payload and cache identity, ICW-150 defines mip-aware cache accounting, ICW-004 covers zoomed-out draw cost.

## Related Tasks

- ICW-004
- ICW-076
- ICW-150
