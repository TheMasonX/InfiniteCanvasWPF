---
id: ICW-010-annotation-modes-defect-layer-and-anchor-pan
key: ICW-010
title: Icw 010 Annotation Modes Defect Layer And Anchor Pan
status: Proposed
type: Task
priority: P2
tags:
  - icw
  - task-tracker
dependsOn: []
related: []
links:
  - docs/tasks/README.md
created: 2026-07-25
updated: 2026-07-25
---

# ICW-010-annotation-modes-defect-layer-and-anchor-pan

## Summary

- Status: Done

## Scope

- Review and update the relevant implementation area.
- Capture the acceptance criteria and validation path.

## Acceptance Criteria

- The task has a clear implementation goal.
- The task is linked to the relevant files or design notes.
- The validation command and outcome are recorded.

## Validation

- Command: dotnet test tests/InfiniteCanvas.Tests --configuration Release
- Result: To be completed when implemented.

## Notes

- Add implementation details, blockers, or follow-up questions here.

## Related Tasks

- ICW-000

## Held anchor pan redraw

The right-button timer can advance the camera before the preceding frame finishes. Exact camera equality previously discarded that frame. During an active anchor pan the host now publishes completed translations in sequence when the scale and other frame checks still match. Each frame retains its captured viewport.

A Release WPF probe held both raster slots across multiple anchor ticks. After the slots opened, the pane published a moved frame before the gesture ended. It then published a frame matching the final camera. The probe drove the anchor timer directly.

In a five-second live run with 16,384 tiles, the close viewport published 95 frames. The wide viewport published 20 frames with a maximum interval of 518 ms. The control now translates the completed raster, overlays, selection, and region together on anchor ticks. A matching frame removes the translation. Newly exposed pixels wait for raster publication.

The wide follow-up produced 102 preview changes with a maximum interval of 267 ms. It published only six fresh raster frames, with a maximum interval of 866 ms. An input-priority render scheduling experiment also failed to improve raster cadence, so it was removed. The probe measures WPF state changes and frame publication. Sustained wide raster latency and display presentation remain open.

An attached EventPipe run reproduced the gap between preview and raster updates. Defect raster drawing, defect sampling, and WPF composition calls appeared above material tile drawing in the exclusive stack summary. The trace includes startup and waiting threads. Use a matched defect-layer comparison to quantify its contribution. Local artifacts are under `obj/sustained-wide-final`.

## Maximum-speed single-viewport repro

A Release probe held the anchor near the top and the pointer near the bottom for 16 seconds. It used one viewport, 16,384 tiles, and live acquisition. A dispatcher timer supplied the same pointer position on every tick.

The host publishes an anchor-pan frame from resident tiles before it admits cold tile requests. Initial evidence suggested stopping the old admission pass when the camera moved would reduce stale work. The screenshot-sized run showed that fast camera changes can repeatedly stop admission before visible tiles are requested. The host now completes admission for each published pan frame.

| Measurement | Before | After |
| --- | ---: | ---: |
| Fresh frames during hold | 32 | 43 |
| Longest interval through the last published frame | 4.36 s | 1.65 s |
| Longest interval through the last preview change | 1.11 s | 0.96 s |

The long gap still occurred in the previous run. The probe measures control publication and preview changes. It does not confirm display presentation. Logs are under `obj/max-anchor-compare-before` and `obj/max-anchor-after`.

An exploratory run with sparse defect imagery disabled published 55 frames with a longest fresh-frame interval of 823 ms. Tests ran concurrently for part of this capture. Use a separate matched run before attributing the difference to that layer.

## Screenshot-sized long material run

The next probe used one viewport, four tile columns, 4096 rows, 8192 × 4096 tile pixels, 16 defects per tile, and a camera scale of 0.04. This creates 16,384 tiles and 262,144 defects. Live acquisition remained active. The 60-second drag held the pointer near the viewport bottom.

The viewport published 885 fresh frames, about 14.8 frames per second. The largest publication gap was 163 ms. The translated preview changed 2,985 times, with a largest interval of 78 ms. The drag advanced about 11.1 million world pixels. It did not reach the bottom of the 16.8-million-pixel material.

Startup reached about 2.0 GB working set while generating the full fixture. The run demonstrates that this fixture has a high memory cost. It does not cover the final part of the drag. The Release suite passed 277 Core and 81 Windows tests before this measurement.

## Recheck after completing tile admission

Repeated the same one-viewport, 4 × 4096, 8192 × 4096, 16-defect, 0.04-scale test for 30 seconds. After the change, each published pan frame finishes admitting its captured tile requests, even when the camera moves before the request batch finishes. The run published 387 fresh frames, about 12.9 frames per second. The largest gap was 217 ms. Preview changes numbered 1,348, with a largest interval of 97 ms.

The comparison runs have different durations and system load. This run did not capture per-frame resident tile coverage, and it did not include the final bottom segment. It supports continued fresh publication during the drag. It does not yet prove that the visible strip stays fully populated or eliminate flashes.

## Atomic material frames

The user's capture showed the moving viewport publishing gray material placeholders across most of its area. The anchor-pan path now requests the captured viewport tiles before rendering and rejects that raster when any requested background payload is missing. WPF keeps the prior frozen raster until a complete material frame can replace it.

The Release App build and all 358 tests pass. The standard Release app output was rebuilt after the fix. The captured placeholder regression still needs an interactive repeat on this build. The held old raster can lag the camera while uncached tiles generate. Confirm both atomic presentation and useful scroll response in the next UI run.

## Publication rule

Right-button pan publishes a replacement only when every visible background request has a resident payload. The current camera can continue moving while the prior frozen frame remains displayed. This deliberately prioritizes complete frames over partial placeholders.

## Follow-up performance review

The December 6 app log records render averages around 38 to 56 ms during prior fast pans. Coordinator snapshots show four active workers and as many as 16 queued tiles. Generation and raster work share the four-core host. A first maximum-speed probe produced only one complete frame with four tile workers and seven with two workers over 30 seconds. The longest complete-frame gap exceeded seven seconds in both runs. These captures happened before pan backpressure and show that continuously replacing viewport interest can prevent a complete viewport from becoming resident.

The control now accumulates right-drag movement while a complete frame is pending. It advances the camera by at most one quarter of the viewport, then waits for a frame matching that camera before applying the next step. It caps accumulated distance at two viewport lengths and applies pending movement on button release. This bounds each unpublished camera step while preserving complete-frame publication. Re-run the 4 × 4096 profile to measure its effect.
