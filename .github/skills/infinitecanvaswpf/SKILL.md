---
name: infinitecanvaswpf
description: Navigate and modify the InfiniteCanvasWPF inspection viewport, its WPF demo host, and its rendering and data contracts. Use for repository work on viewport behavior, overlays, integration, live updates, or rendering performance.
---

## Codebase primer

Start with a defect selection. The host gives a `CanvasControl` an `ICanvasSceneSource`, renders a frame for its camera, and publishes the frame on the UI dispatcher. The control can then hit-test the source and raise `SelectionChanged`. In the demo, the sidebar switches to the originating map's source and focuses its own camera on that same item. The [external host test](../../../tests/InfiniteCanvas.Windows.Tests/ExternalViewportHostTests.cs) shows the contract from a consumer's perspective. The [README](../../../README.md) has the matching host example.

| When the change concerns | Start here |
| --- | --- |
| Camera, interaction, selection, frame acceptance, WPF visuals | [Controls](../../../src/InfiniteCanvas.Controls) and [ViewModels](../../../src/InfiniteCanvas.ViewModels) |
| World coordinates, source contracts, frame identity, settings | [Core](../../../src/InfiniteCanvas.Core) |
| Gray8 tiles, mip selection, residency, worker scheduling, bitmap ownership | [Rendering](../../../src/InfiniteCanvas.Rendering) |
| Visible-item queries, newly arrived defects, snapshot publication | [Spatial](../../../src/InfiniteCanvas.Spatial) |
| Demo composition, pane routing, simulation, slit and edge reports | [App](../../../src/InfiniteCanvas.App) |

## Preserve the inspection contracts

- **Views and viewports.** A view identifies a feed. Each viewport has a camera and can share a feed with other viewports. When switching sources, exercise the case where two feeds reuse a defect ID and an old frame completes late. Verify the detail pane shows the originating object. The [consumer host tests](../../../tests/InfiniteCanvas.Windows.Tests/CanvasControlConsumerHostTests.cs) cover this case.
- **Material coordinates.** Crossweb runs along X and downweb along Y. Long-strip overview zoom can lock one dimension while the other continues scaling. Use the camera's transforms for drawing, hit tests and region editing. Exercise nonzero world origins and unequal X/Y scales when changing projection or mip selection.
- **Layers and settings.** Compose host overlays through the control's existing overlay slots and item visual providers. A WPF visual has one parent. Share report data across maps and project it into a separate visual for each camera, as in [map composition](../../../src/InfiniteCanvas.App/MainWindow.Panes.cs). Each slit report replaces the crossweb set from its downweb station onward. Live refresh cadence belongs to display settings. Material travel speed, generated defects and report geometry belong to the demo simulation.
- **Frames and pixels.** Capture camera, items, raster and identity for the same render request. Publish a frozen snapshot whose pixels survive worker buffer reuse or disposal. Keep resident pixel reads nonblocking. When changing tile cancellation, account for every interested viewport, including the detail pane. See the [buffer lifecycle](../../../docs/ADR/0004-zero-copy-buffer-lifecycle-and-handoff-policy.md) and [tile scheduling](../../../docs/ADR/0006-viewport-aware-tile-work-scheduling.md) decisions.
- **Live queries.** Preserve visibility of arrivals during an index rebuild. The query path combines a published immutable index with recent arrivals. Follow the [live indexing decision](../../../docs/ADR/0003-live-hybrid-spatial-indexing.md) when changing publication or deduplication.

## Choose evidence for the change

From the repository root on Windows, build with `dotnet build InfiniteCanvasWPF.slnx -c Release` and run the suite with `dotnet test InfiniteCanvasWPF.slnx -c Release --no-build`. Use [portable tests](../../../tests/InfiniteCanvas.Tests) for deterministic data and geometry, and [Windows tests](../../../tests/InfiniteCanvas.Windows.Tests) for frame ownership, WPF input and consumer integration.

For a visible regression, launch `dotnet run --project src/InfiniteCanvas.App -c Release --no-build` and reproduce the reported interaction. For example, inspect the same slit report in two maps at different zooms, then toggle its visibility. An overlay instance in the visual tree alone does not prove it drew pixels. For a performance claim, use the [profiling skill](../profiling-evidence/SKILL.md) to select a workload and record comparable Release measurements.

## Repository workflow

Consult the [repository agent](../../agents/infinitecanvas.agent.md) for engineering conventions, requirements capture and sprint handoffs. Check the [functional invariants](../../../docs/requirements/functional-requirements-and-invariants.md) and relevant [architecture decision](../../../docs/ADR/README.md) when changing a public contract. Use the [task tracker skill](../task-tracker/SKILL.md) for tracked ICW work, the [audit skill](../codebase-audit/SKILL.md) for a requested repository audit, and [audit synthesis](../audit-synthesis/SKILL.md) when reconciling findings from multiple reviews.
