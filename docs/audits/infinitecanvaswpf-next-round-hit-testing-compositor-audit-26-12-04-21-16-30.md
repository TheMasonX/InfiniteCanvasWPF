# InfiniteCanvasWPF — Next-Round Hit-Testing and Compositor Audit

- **Audit ID (SHA-256 of canonical audit identity):** `1335c937a0166b2be1b6fef7b8dc9c8a4ce483a334c1e050f072ea826ac47b1a`
- **Date:** 2026-12-04 21:16:30 America/Chicago
- **Repository:** `TheMasonX/InfiniteCanvasWPF`
- **Branch:** `main`
- **Audited code fixed point:** `6ffec788c20d078d2ae398caf54f1ed70104425e`
- **Previous review fixed point:** `d3fbbcd8676c8f4764b818485006d9fef915b405`
- **Mode:** Independent source review, newest-commit review, round-5 peer-review validation, task/test reconciliation
- **Repository changes:** None. This report is local and the repository remains unchanged.

## 1. Executive decision brief

### Verdict

The latest commit makes two useful changes. Click selection now resolves against the accepted frame instead of relying on the source index's first match. Each map now owns a separate tile-grid overlay. The newest CI run is green.

The new code still has two correctness gaps:

1. The raster compositor uses different sampling phases for background pixels and defect pixels. The defect path samples pixel top-left coordinates, while the tile path samples pixel centers. Fractional camera offsets can therefore leave defect pixels missing along partially covered edges.
2. Frame publication advances the hit-test frame and updates the app-owned tile grid before annotation-layer construction completes. If an annotation provider throws, the old raster can remain visible while the hit-test frame and tile grid refer to the failed newer frame.

The round-5 stale-frame concern also remains. The host discards a completed render if the camera changes during the worker pass. With input arriving faster than rendering completes, no new frame is shown until input pauses. The round-5 settings-migration concern is also confirmed: nested version-1 settings do not receive the 96-to-zero migration.

No P0 or P1 security issue was established in the reviewed slice. The highest-value work is to align the compositor's sampling convention, make frame publication failure-safe, and preserve responsive navigation while rendering catches up.

### Findings at a glance

| ID | Finding | Priority | Confidence in mechanism | Existing owner |
|---|---|---:|---:|---|
| F-01 | Defect patch sampling uses pixel top-left while resident tile sampling uses pixel centers | P2 | 99% | Compositor sampling contract. No exact current ticket owner confirmed |
| F-02 | Failed annotation-layer construction can leave hit-test/grid state newer than the visible raster | P2 | 99% | ICW-340 |
| F-03 | Camera changes during rendering discard completed frames and can freeze visible navigation until input pauses | P2 | 99% mechanism, 80% impact under the stated timing condition | ICW-382 / ICW-386 |
| F-04 | Frame-based hit testing scans every visible frame item on the UI thread | P3 | 100% mechanism, 80% scaling concern | ICW-394 / ICW-347 |
| F-05 | Nested version-1 settings skip the legacy 96-pixel migration | P3 | 100% | ICW-391 |
| F-06 | Live catch-up has no per-tick row or time budget | P3 | 100% mechanism, 80% impact after a long stall | Live-simulation follow-up |
| F-07 | Per-pane tile-grid drawing rebuilds boundary sets on every visual render | P3 | 100% allocation behavior, 70% practical impact | ICW-384 / ICW-385 |

### Latest CI evidence

The latest run for `6ffec788c20d078d2ae398caf54f1ed70104425e` is [GitHub Actions run 47470562442](https://github.com/TheMasonX/InfiniteCanvasWPF/actions/runs/47470562442). Both `build-and-test` and `quality-gates` completed successfully. The run reports successful native-library provisioning, restore, solution build, Core tests, Windows tests, benchmark build, task validation, and whitespace validation.

I did not run the WPF application or test suite locally. CI success does not prove the new multi-pane visual behavior or the fractional defect-sampling case unless a test exercises those exact paths.

## 2. Scope, evidence, and limitations

### Scope reviewed

The review started from the new `main` commit and compared it with the round-5 fixed point. It concentrated on:

- Frame-based hit testing and the accepted-frame selection contract.
- Per-pane tile-grid construction, invalidation, and publication ordering.
- `DrawResidentTile`, `DrawDefectPatch`, cross-tile sampling, and available pixel-level tests.
- The frame publication path and provider failure behavior.
- Round-5 findings S-01 through S-04 and the relevant existing tickets.
- Existing annotation ranking, region, cache-eviction, settings, and live-append concerns where they intersect the new work.

I also reviewed the repository's audit and agent instructions, current task records, and the newest workflow run.

### Validation boundary

This is a source audit plus GitHub workflow metadata review. I did not compile locally, execute WPF input, reproduce the provider-exception path, or profile a large multi-pane scene. Confidence describes the strength of the source-level mechanism, not the probability that a user has already encountered it.

The uploaded round-5 report correctly labels its own findings as static review, with its runtime assumptions not reproduced. I treated it as a review input rather than as proof. Its scope and limitations are recorded in the attachment at lines 1–3 and 79–82.

## 3. Standards and architecture review

This review uses Matt Pocock's architecture vocabulary: module, interface, depth, seam, adapter, leverage, locality, and the deletion test. The guidance emphasizes deep modules, testability, and putting complexity behind an interface callers can use without knowing internal sequencing. It also cautions against speculative seams when only one implementation varies. See [Improve Codebase Architecture](https://github.com/mattpocock/skills/blob/main/skills/engineering/improve-codebase-architecture/SKILL.md) and [Codebase Design](https://github.com/mattpocock/skills/blob/main/skills/engineering/codebase-design/SKILL.md).

### A-01 — Make accepted-frame publication one coherent operation

**Strength:** Strong  
**Priority:** P2  
**Confidence:** 98%

The new work increases the number of representations that must agree for one viewport:

- The raster is composed in `MainWindow.RenderFrameAsync`.
- The map's tile grid is updated in `MainWindow.xaml.cs`.
- The control stores a separate accepted hit-test frame.
- The control updates retained annotation visuals and tooltips.
- The control finally assigns the raster and applies the frame to its view model.
- Other host overlays update from `FramePublished`.

These operations do not share one commit point. The current call sequence allows a later failure to leave a mixed-frame display. F-02 gives a concrete failure path.

The architectural opportunity is not another generic layer interface. It is a deeper frame-publication module with one small interface and internal preparation steps. It should own the ordering and failure contract for frame identity, hit-test data, raster, retained annotation visuals, and pane-local overlays. The module should either prepare all owned state before commit or provide a defined rollback/compensation mechanism.

**Deletion test:** Removing a dedicated publication module should push frame identity, preparation, failure cleanup, and ordering decisions back across the app host and control. That would increase caller knowledge, so a module with real depth is justified.

**Testability:** Tests should use the same publication interface as production. Inject a provider that throws after at least one visual has been prepared, then assert that the previous accepted raster, hit-test frame, tile grid, annotation visuals, tooltip registrations, and frame identity remain coherent.

### A-02 — Keep pixel sampling phase in one place

**Strength:** Strong  
**Priority:** P2  
**Confidence:** 98%

The tile renderer has an explicit pixel-center rule. The defect renderer independently calculates world coordinates using pixel top-left positions. These are two implementations of one coordinate convention, and their behavior diverges at fractional boundaries.

The right improvement is a shared sampling rule or pure mapping function used by both raster paths. Do not create a large rendering framework or an interface hierarchy. A small function that owns the conversion convention gives more leverage and locality than duplicating the formula in each compositor loop.

### A-03 — Preserve the accepted-frame hit-test semantics, but measure the linear scan

**Strength:** Worth exploring  
**Priority:** P3  
**Confidence:** 100% for the linear scan, 80% for the user-visible impact

Using the accepted frame is correct: the hit test uses the same camera and item list as the raster the user sees. The new test deliberately changes the live camera after publication and confirms that selection still follows the accepted frame. It also verifies hidden annotation boxes and deterministic tie-breaking.

The cost is that `HitTestFrame` scans every item in `frame.Items` and calculates projected rectangles and distances before it can choose the best match. The former path used the scene source's point query, which can use its spatial index. `frame.Items` is the complete visible-item set, not a small candidate list. At the repository's 100,000-visible-annotation target, the new path is O(Nvisible) on the UI thread.

Do not discard accepted-frame correctness to recover the old source-query path. First measure hit-test latency at 1,000, 10,000, and 100,000 visible items. If the scan is material, add candidate pruning or an index tied to the accepted frame identity. Keep that index internal to the hit-test module until a second implementation justifies a public seam.

### A-04 — Continue deepening the scene/render host rather than adding forwarding wrappers

**Strength:** Strong  
**Priority:** P2  
**Confidence:** 96%

`MainWindow.xaml.cs` still owns scene generation, tile geometry, per-pane render orchestration, source identity, cache interests, buffer ownership, viewport policy, and application UI. The latest changes add more frame-dependent work to this file. This is an existing ICW-349/ICW-385 concern, not a new ticket.

Continue toward a scene/session module that owns coherent scene state and a pane-render module that prepares one captured frame. Keep UI policy in `MainWindow`. Avoid a shallow `ViewportService` that only forwards the same parameters and state among existing objects.

## 4. Correctness findings

### F-01 — Defect patches sample pixel top-left instead of pixel center

**Priority:** P2  
**Confidence:** 99%  
**Type:** Confirmed coordinate-phase inconsistency

`DrawResidentTile` decides which tile owns a destination pixel by its center. Its source-coordinate calculation includes `+0.5` in screen space and `-0.5` in source space. That is an explicit convention in the current compositor.

`DrawDefectPatch` computes its destination coverage using `floor(topLeft)` and `ceil(bottomRight)`, but samples world coordinates with `(x - OffsetX) / ScaleX` and `(y - OffsetY) / ScaleY`. It omits the half-pixel center offset. `SampleAnnotation.TryGetDefectValue` then rejects coordinates outside the half-open defect image bounds.

This can omit defect values at the partially covered left or top edge. A simple source-derived case demonstrates the mismatch:

- Let the defect image's world left edge be `0`.
- Use `ScaleX = 1` and `OffsetX = 0.2`.
- The left edge projects to screen X `0.2`, so `DrawDefectPatch` includes destination pixel `x = 0` because `floor(0.2) = 0`.
- The defect path samples world X `(0 - 0.2) / 1 = -0.2`, which `TryGetDefectValue` rejects as left of the image.
- The pixel center maps to world X `(0.5 - 0.2) / 1 = 0.3`, which is inside the image.

The same issue occurs vertically. This is not only a visual-filter choice: the first covered output pixel can retain the background value instead of the defect value.

**Recommendation**

Use the same pixel-center convention as `DrawResidentTile` when converting destination pixels back to world coordinates. Add a Windows pixel test with fractional camera offsets on both axes and non-uniform scale. Assert the edge pixel and adjacent interior pixels against a small scalar reference implementation.

**Existing task disposition**

No exact active task currently owns this specific phase mismatch. Do not mark ICW-321 as the fix owner; that task removed an unused GDI+ read and does not define sampling coordinates. Add a focused compositor sampling task or explicitly extend the appropriate rendering-sampling ticket after the team confirms the intended convention.

Evidence:
- [Resident tile pixel-center coverage and sampling](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.Rendering/ZeroCopyBitmapFactory.Windows.cs#L305-L355)
- [Defect patch coverage and top-left sampling](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.Rendering/ZeroCopyBitmapFactory.Windows.cs#L829-L864)
- [Half-open defect image bounds and sample lookup](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.Rendering/SampleImageTile.cs#L1000-L1023)

### F-02 — A provider failure can leave the hit-test frame and tile grid ahead of the raster

**Priority:** P2  
**Confidence:** 99% for the state-ordering mechanism  
**Type:** Confirmed partial-publication path

The host updates `TileGridOverlay` before it calls `pane.PublishFrame`. Inside `PublishFrame`, the control assigns `_lastPublishedIdentity` and `_hitTestFrame`, clears registered visuals, updates shell and region state, and calls `UpdateAnnotationLayer(frame)`. Only after that method returns does it assign `_frameImage.Source` and apply the frame to `ViewModel`.

`UpdateAnnotationLayer` invokes provider-controlled methods while filtering and ranking items, then again while constructing visuals. These calls include `CanProvide`, `GetSeverity`, `GetPriority`, and `GetVisual`. The consumer-provider contract does not state that these methods cannot throw.

If one throws:

- The host has already updated the tile grid to the new viewport.
- The control has already advanced `_lastPublishedIdentity` and `_hitTestFrame`.
- The previous raster remains assigned because the source assignment occurs later.
- The annotation layer may have been partially changed.
- `RenderPanesAsync` catches the viewport render exception and displays its failure overlay.

A subsequent click can therefore select from the new frame's items while the user still sees the previous raster. The grid can also display the new frame's lines over the previous raster.

This is not the same as the `FrameLayersPublishing` preparation-callback failure already discussed in ICW-340. The new failure happens after that callback returns, during the control's own annotation-layer preparation and before raster commit.

**Recommendation**

Keep the previous accepted frame until annotation preparation succeeds. Stage new visual registrations and geometry separately, then commit `_lastPublishedIdentity`, `_hitTestFrame`, annotation visuals, raster, and view-model state together. Alternatively, define a complete compensating rollback path. A failure message alone is not rollback.

Add an injected-provider test that throws in each relevant callback stage. Assert that no part of the previous frame is replaced and no partial new frame remains.

**Existing task disposition**

Extend ICW-340. Its requirement already states that a rejected plan must update neither raster nor overlay state. The current implementation extends that invariant to frame-derived hit testing and the app-owned tile grid, which are not currently committed atomically.

Evidence:
- [Host freshness guard and pre-publication tile-grid update](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.App/MainWindow.xaml.cs#L773-L789)
- [Control frame identity and hit-test assignment before annotation update](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.Controls/CanvasControl.xaml.cs#L278-L305)
- [Provider filtering, sorting, and visual construction](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.Controls/CanvasControl.Annotations.cs#L80-L118)
- [ICW-340 publication contract](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/docs/tasks/tickets/ICW-340-atomic-material-layer-plan-publication.md)

### F-03 — Camera changes during rendering can suppress every completed frame while input continues

**Priority:** P2  
**Confidence:** 99% mechanism, 80% user impact under the timing condition  
**Type:** Confirmed conditional interactivity regression, round-5 S-01

After the worker finishes, `RenderFrameAsync` returns without publication whenever the current camera differs from the captured camera, viewport size differs, or source identity changed. The prior raster remains in the frame shell. The control does not reproject or transform that raster while waiting for the replacement frame.

If a render takes longer than the interval between camera updates, each render can finish after another input event and be discarded. The coalesced render action then starts another pass from the latest camera. While the input stream continues, the displayed raster can remain frozen. It catches up after the user pauses long enough for a render to finish without another invalidating change.

This also applies to a fast live stream if scene identity changes faster than a render can complete.

**Recommendation**

Choose and document the navigation presentation policy. Options include transforming the last accepted raster as a temporary preview, or allowing a bounded-stale frame to publish while a newer render remains scheduled. Do not weaken source-identity checks or allow an older scene to overwrite a newer scene.

Add a deterministic test with a blocked render worker, repeated camera mutations, and a controlled completion barrier. Assert that the viewport makes visible progress within a bounded number of completed render attempts. Then measure the real WPF presentation path on target hardware.

**Existing task disposition**

Extend ICW-382 and ICW-386. ICW-382 owns the captured frame context; ICW-386 owns deterministic render invalidation tests. Do not add a second generic render scheduler.

Evidence:
- [Render completion stale-frame checks](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.App/MainWindow.xaml.cs#L773-L789)
- [Frame shell retains the last raster until a new frame commits](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.Controls/CanvasControl.xaml.cs#L283-L305)

### F-04 — Accepted-frame hit testing changes click cost from indexed lookup to a full visible-item scan

**Priority:** P3  
**Confidence:** 100% mechanism, 80% scaling concern  
**Type:** Scalability risk, not a demonstrated latency regression

The new hit test correctly uses `CanvasFrame.Viewport`, the presenter's current dimensions, and `frame.Items`. This avoids mixing the accepted raster with the live camera or a changed scene source.

The implementation scans every item in `frame.Items` and calculates projected rectangles and distances before it can choose the best match. The previous path converted the click to world coordinates and used `SceneSource.QueryPoint`, which can use its spatial index. `frame.Items` is the complete visible-item set, not a small candidate list. At the repository's 100,000-visible-annotation target, the new path is O(Nvisible) on the UI thread.

Do not discard accepted-frame correctness to recover the old source-query path. First measure hit-test latency at 1,000, 10,000, and 100,000 visible items. If the scan is material, add candidate pruning or an index tied to the accepted frame identity. Keep that index internal to the hit-test module until a second implementation justifies a public seam.

**Existing task disposition**

Extend ICW-394 with large-visible-set hit-test measurements. ICW-347 owns high-count annotation behavior and can provide the target workload. The new hit-test algorithm itself is a useful improvement and should not be reverted to source-order selection.

Evidence:
- [Frame-based hit-test scan](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.Controls/CanvasControl.Annotations.cs#L28-L77)
- [Click path uses the accepted frame](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.Controls/CanvasControl.xaml.cs#L510-L535)
- [New accepted-frame and hidden-box test](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/tests/InfiniteCanvas.Windows.Tests/CanvasControlConsumerHostTests.cs#L20-L57)

### F-05 — Nested version-1 settings skip the legacy 96-pixel migration

**Priority:** P3  
**Confidence:** 100%  
**Type:** Confirmed compatibility regression, round-5 S-02

The previous version-1 settings store wrote the nested shape `{ Version, Display, DemoSimulation }`. Its load path applied the 96-to-zero migration after both nested and flat deserialization.

The current `LoadForEditing` applies the migration only in the flat-file `else` branch. When it sees a nested version-1 file, it deserializes `Display` and `DemoSimulation`, assigns the current version, and validates the settings without changing `MinimumSparseTilePixelSize == 96`.

This means a user upgrading from a nested version-1 settings file retains the old 96-pixel suppression threshold, even though the migration exists to remove that legacy default. The current tests cover a flat version-1 migration and a current-version explicit 96 round-trip. They do not cover nested version-1 with 96.

**Recommendation**

Apply the value migration to all supported version-1 layouts before setting `Version = CurrentVersion`. Add a nested version-1 fixture with `MinimumSparseTilePixelSize = 96`, and retain the current-version-2 test that proves an intentional 96 is preserved.

**Existing task disposition**

Reopen or extend ICW-391. The task is marked Done, but its active-task notes explicitly say to keep flat and nested version-1 coverage. The missing nested-96 case is a correctness gap in that completed work.

Evidence:
- [Current nested-versus-flat migration branches](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.Core/CanvasUserSettings.cs#L170-L199)
- [Previous version-1 nested save shape](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/99bdf4b8cbf6662465359f1ef6ba9baccc7bad72/src/InfiniteCanvas.Core/CanvasUserSettings.cs)
- [Current-version 96 round-trip test](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/tests/InfiniteCanvas.Tests/CanvasUserSettingsTests.cs#L29-L42)
- [Flat version-1 96 migration test](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/tests/InfiniteCanvas.Tests/CanvasUserSettingsTests.cs#L255-L265). No nested version-1 96 fixture is present.
- [ICW-391 status and next-step note](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/docs/tasks/active-tasks.md#L9)

### F-06 — Live catch-up has no row or time budget

**Priority:** P3  
**Confidence:** 100% unbounded loop, 80% impact after a long stall  
**Type:** Responsiveness risk, round-5 S-03

`AppendLiveRowsAsync` computes a target scene bottom from accumulated travel, then stages rows in a `while` loop until generated rows reach that bottom. There is no maximum row count or elapsed-time budget. Once generation finishes, the method publishes every staged row synchronously: it mutates tile collections, the background source, bounds lookup, defect queue, and material reports before updating scene bounds and revisions.

The generation calls are asynchronous, but the catch-up publication loop does not yield. If the generation gate blocked live accumulation for an extended period, or the dispatcher was stalled, the next timer tick can stage and commit a large batch. The operation can monopolize the UI thread during publication.

**Recommendation**

Define a maximum row count or time budget per UI publication turn. Keep the remaining travel as pending work and schedule another turn. Preserve a clear transaction boundary for each committed batch. Record backlog size and publication duration so the limit can be tuned from evidence.

**Open policy question**

Is live inspection history intentionally unbounded? If yes, the application still needs an explicit retention or archival policy for tile metadata, annotations, spatial history, and reports. Do not silently truncate history without product approval.

Evidence:
- [Unbounded row-staging loop](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.App/MainWindow.LiveSimulation.cs#L36-L57)
- [Synchronous staged-row publication and scene revision update](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.App/MainWindow.LiveSimulation.cs#L59-L96)

## 5. Per-pane tile-grid review

### Verified improvement

The previous primary-only tile grid is removed. Each map now receives its own `TileGridOverlay` in `AttachMapOverlays`, and `RenderFrameAsync` supplies that pane's viewport and visible tiles. `CreateLayerPlan` also reports pane-local TileGrid visibility.

This is the correct ownership direction. WPF visuals have one parent, so one overlay instance per pane avoids attempting to share a visual across multiple viewports.

### Remaining concerns

1. `TileGridOverlay.Update` compares the complete tile-reference list with `SequenceEqual` each time the frame updates.
2. `OnRender` allocates two new `HashSet<double>` instances and rebuilds all distinct row and column boundaries on each redraw.
3. The latest commit adds one frame-based hit-test test. It does not add an automated two-map tile-grid pixel test. The task tracker records a two-map WPF probe, but this is not the same as a checked-in test that CI can rerun.
4. The host updates the tile grid before calling `CanvasControl.PublishFrame`. This contributes to F-02 when later publication fails.

**Recommendation**

Cache the sorted unique X/Y boundary arrays when `Update` receives a changed tile set. Keep the visual invalidation pane-local. Add an automated Windows STA test that creates two panes with different cameras and visible tile sets, renders both overlays, and toggles grid visibility according to the documented shared-toggle policy.

Do not build a generic layer plugin framework to solve this. The current `TileGridOverlay` is a small concrete module; its main gap is publication ordering and repeated work, not a need for a larger interface.

Evidence:
- [Per-pane overlay update and drawing](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.App/TileGridOverlay.cs#L1-L56)
- [Host updates the map's tile grid before publishing its frame](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.App/MainWindow.xaml.cs#L781-L789)
- [Per-pane overlay registration](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.App/MainWindow.Panes.cs#L11-L45)
- [ICW-384 implementation notes](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/docs/tasks/active-tasks.md#L17)

## 6. Round-5 findings: independent disposition

The uploaded round-5 review is broadly useful. The following table records what I rechecked in the latest source.

| Round-5 item | Current disposition | Notes |
|---|---|---|
| S-01 stale-frame discard | **Confirmed still open** | F-03. The camera/size/source guard remains and the host does not transform the previous raster while a new frame renders. |
| S-02 nested version-1 migration | **Confirmed** | F-05. The old version-1 writer emitted nested settings; the current nested branch skips the 96 migration. |
| S-03 unbounded live catch-up | **Confirmed** | F-06. Staged row count and synchronous publication have no budget. |
| S-04 input/accessibility polish | **Partially confirmed** | `PointerExceededDragThreshold` still hard-codes 2 DIPs while region drag uses system drag thresholds. The Follow button uses `Ⅱ Pause` and has no explicit `AutomationProperties.Name`. Low priority. |
| T-03 annotation ranking before cache check | **Still open, existing owner** | `UpdateAnnotationLayer` filters, ranks, sorts, and materializes the displayed array before checking whether retained overlay state is equivalent. ICW-347 already has an independent audit extension for this cost. |
| T-04 full-scene keyboard cycle | **Still open, existing behavior** | `CycleSelection` queries `SelectedRegion ?? source.SceneBounds`; with no region, it scans the full scene. |
| T-05 fixed label placement | **Still open, existing behavior** | Labels still use `topLeft.Y - 22` with no viewport-edge clamp. Evidence: [label placement](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.Controls/CanvasControl.Annotations.cs#L276-L302). |
| T-06 index-order click selection | **Resolved for accepted frames** | The new hit test uses projected item bounds and deterministic distance/ID tie-breaking instead of selecting the first source query result. |
| T-07 region bounds and degenerate region | **Still open / policy-dependent** | Region commits do not enforce a minimum size or scene clamp. ICW-383 explicitly leaves the out-of-scene ROI policy open. A zero-width or zero-height region can be committed by moving the edited corner onto the fixed corner; `SpatialBounds` accepts zero dimensions. Evidence: [region commit](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.Controls/CanvasControl.Region.cs#L48-L88), [zero dimensions are accepted](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.Core/SpatialBounds.cs#L4-L24). |
| T-08 failed frame publication | **Still open and more concrete** | F-02 covers provider failure after `_hitTestFrame` changes and after the tile grid updates. Extend ICW-340. |
| R-01 arbitrary cache eviction | **Still open, existing owner** | `EvictForAdmission` chooses the first eligible resident entry and tracks no recency. ICW-104 is the active owner; ICW-305 overlaps it. |
| R-05/R-06 settings durability and wrapper order | **Still open, lower priority** | Settings still save only during shutdown, use a fixed `.tmp` name, and expose init accessors that update a nested record in assignment order. These are durability/API design questions, not newly reproduced data-loss paths. |
| R-08 live spatial-query buffer scans | **Still open, existing measurement concern** | The live spatial query still combines snapshot results with recent buffers. Extend the existing live query benchmark only if pane count or buffer size exceeds its current matrix. |
| R-09 primary-only toolbar target | **Still open, product policy** | Zoom, fit, and custom zoom still target `CanvasSurface`. Decide whether this is intentionally primary-only or should follow a focused pane. |
| Global selection/display revisions | **Still present** | The frame identity still carries window-level selection and display revisions. A pane-local state change can invalidate other panes even when their visible result is unchanged. Confirm whether the shared settings/selection policy makes this intentional. |

### Fixes from round 5 that remain supported by source

I rechecked the current per-pane follow controls, capture-loss cleanup, cumulative drag classification, finite camera-state protection, region notifications, settings recovery gate, and bounded materialization retry policy. The source supports the implementation direction described by round 5. I did not reproduce all behavioral claims locally.

## 7. Task and evidence reconciliation

Do not create duplicate task records for findings already owned by the current backlog.

| Existing task | Audit disposition |
|---|---|
| **ICW-340** | Extend with F-02. The current failure path includes `UpdateAnnotationLayer` and the app-owned `TileGridOverlay`, not only `FrameLayersPublishing`. |
| **ICW-382** | Extend with F-03. Captured frame context and invalidation policy need a presentation rule for continuous input. |
| **ICW-386** | Add deterministic F-02/F-03 tests and automated two-pane tile-grid rendering coverage. Current task scope already calls for barriers, behavior tests, and a controlled Windows lane. |
| **ICW-394** | Keep the accepted-frame semantics and add F-04 hit-test scaling measurements. |
| **ICW-391** | Reopen or extend for F-05 nested version-1 migration. The current task is marked Done, but the compatibility case is missing. |
| **ICW-383** | Keep zero-size region validation in the remaining acceptance work. Do not clamp out-of-scene regions until the ROI policy is decided. |
| **ICW-384** | Record that per-map tile grids now exist. Complete the layer lifecycle and publication contract rather than adding an app-specific layer enum entry for every new overlay. |
| **ICW-385** | Keep the multi-pane integration harness open. A WPF probe is useful evidence, but add repeatable automated coverage for pane-local visuals, source switching, and attach/detach. |
| **ICW-347** | Retain ownership of annotation ranking/cache locality and high-count runtime evidence. The current implementation still sorts before its retained-state equivalence check. |
| **ICW-104 / ICW-305** | Reconcile the duplicate eviction owner under ICW-081. Keep ICW-104 as the likely canonical owner unless the task corpus says otherwise. |
| **ICW-349** | Continue extraction of scene and render orchestration from `MainWindow`. The latest changes increase the number of pane-specific responsibilities in the host. |

The current tracker has status drift: ICW-387 and ICW-390 remain Proposed even though their source implementations have landed in part. Do not mark them Done solely because the UI exists. Update them to reflect implementation progress and preserve their remaining acceptance criteria. ICW-387 still includes first-frame follow positioning; ICW-390 still needs deterministic capture-loss and drag-classification tests.

## 8. Recommended implementation order

1. **Fix F-01 sampling phase.** Align defect samples to the destination pixel center and add fractional-offset/anisotropic pixel tests.
2. **Fix F-02 frame commit ordering.** Stage the complete frame-derived state, then commit the tile grid, hit-test frame, annotations, raster, identity, and view-model state together.
3. **Decide F-03 navigation presentation.** Define what the user sees while the replacement frame is rendering. Add a deterministic interleaving test before changing freshness rules.
4. **Fix F-05 migration.** Apply the version-1 migration for flat and nested layouts, then add nested version-1 96 coverage.
5. **Bound F-06 live catch-up.** Keep backlog state, limit work per UI turn, and report backlog/publication duration.
6. **Measure F-04 hit-test scaling.** Preserve accepted-frame semantics. Add candidate pruning only if the benchmark shows material latency.
7. **Add automated tile-grid tests and cache boundaries.** Make the two-pane check reproducible and avoid rebuilding identical boundary sets unnecessarily.
8. **Close existing work by evidence.** Finish ICW-340/382/383/384/385/386/394/347 and reconcile the task status drift without creating duplicate ticket IDs.

## 9. Assumptions and open questions

1. **Pixel-center policy:** The background renderer explicitly assigns a screen pixel to the tile containing its center. Is that also the intended sampling rule for defect-patch pixels? The current floor/ceil coverage plus top-left sample produces asymmetric edge behavior.
2. **Provider failure contract:** Are consumer-supplied annotation providers allowed to throw? If yes, frame publication must roll back or stage their outputs. If no, that restriction must be an explicit provider contract and still needs defensive handling.
3. **Navigation during render:** Should the viewport show a transformed last-accepted raster, a bounded-stale raster, or another preview while a new frame is rendering?
4. **Hit-test latency target:** What maximum click-selection latency is acceptable at 100,000 visible items? The implementation is linear, but I did not measure a target machine.
5. **Settings migration:** Was 96 intended as a legacy-only default in every version-1 shape? The previous store applied the migration to both nested and flat deserialization, so the current behavior appears unintended.
6. **Live history:** Is indefinite live scene growth intentional? If yes, define retention/archival policy and a maximum per-turn publication budget. If no, define the retention window and source-index compaction rules.
7. **ROI bounds:** May selected regions extend outside `SceneBounds`, or should the host reject, clip, or preserve them? ICW-383 correctly leaves this to product policy.
8. **Toolbar target:** Should the zoom/fit toolbar remain primary-pane-only, or target a focused/selected pane?
9. **Per-pane display preferences:** Are layer visibility and selection intentionally window-global, or should users be able to configure them independently per pane? The current frame revision identity is global.

## 10. Security and reliability summary

No new exploitable security vulnerability was established in the reviewed changes. Settings list lengths and counts are bounded before map restoration. The primary risks are correctness, interactivity, and unmeasured high-count UI work.

The highest-confidence correctness findings are F-01 and F-02. F-03 is a strong source-level interactivity risk whose visible impact depends on render latency relative to input frequency. F-04 and F-07 are scalability opportunities that require measurements before severity is raised.

## 11. Source ledger

All application and test links are pinned to `6ffec788c20d078d2ae398caf54f1ed70104425e` unless a historical version-1 source is explicitly identified.

- [Latest commit](https://github.com/TheMasonX/InfiniteCanvasWPF/commit/6ffec788c20d078d2ae398caf54f1ed70104425e)
- [Latest CI run](https://github.com/TheMasonX/InfiniteCanvasWPF/actions/runs/47470562442)
- [Matt Pocock Improve Codebase Architecture skill](https://github.com/mattpocock/skills/blob/main/skills/engineering/improve-codebase-architecture/SKILL.md)
- [Matt Pocock Codebase Design skill](https://github.com/mattpocock/skills/blob/main/skills/engineering/codebase-design/SKILL.md)

---

**Summary:** 7 findings in this round. The strongest correctness findings are the defect-patch sampling-phase mismatch and non-atomic frame publication. The highest interactivity risk is stale-frame suppression during continuous input. Existing task owners cover most follow-up work; do not add duplicate tickets for ICW-340, ICW-382, ICW-386, ICW-394, ICW-391, ICW-383, ICW-384, ICW-385, ICW-347, or ICW-104.