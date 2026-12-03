# InfiniteCanvasWPF Follow-Live and Multi-Viewport Delta Audit

- **Audit ID (SHA-256 of audit identity basis):** `c7a38a3e783c283bcad4bf602a3b660c663e6893b8878325a229226702567801`
- **Code fixed point:** `4c26ccc6365cd84387e02ddaf8e69f2c87d23244`
- **Previous audit baseline:** `78455ee3c0d26455af11d00a5b0afe17b665d72d`
- **Delta:** 5 source/implementation commits after the prior baseline; task/report commits from this audit follow the code fixed point.
- **Date:** 2026-12-03
- **Scope:** Current app multi-view host, per-pane live-follow behavior, source/view selection, overlays, shared-session integration, persistence, lifecycle, performance evidence, and agentic test readiness.
- **Validation:** Current fixed-point GitHub Actions run 47126217055 passed both quality gates and build/test jobs. No local Windows/WPF runtime was available in this audit environment; runtime claims are not inferred from source alone.

## 1. Executive summary

The recent multi-viewport work is a substantial step forward: controls now have separate cameras and render buffers, the host registers per-pane interest, source selection can be shared or distinct, viewport assignments are restored, region/focus APIs exist, and the current CI run is green.

The user's reported Follow Live defect is confirmed in the current source. The reusable control's `FollowLiveEnd` dependency property is per instance, but the demo binds it only on `CanvasSurface` to one global checkbox. Dynamically added map panes have no play/pause control and default to not following. They also have idle resume explicitly disabled. The second pane therefore does not follow live by default and has no way for the operator to latch it independently.

The review also found a newly introduced multi-view rendering gap: the tile-grid overlay is still a singleton attached only to the primary map and updated from the primary camera. This contradicts the expected camera-relative behavior of every viewport.

The next implementation round should not expand generic plugin or input-handler abstractions. First make the existing viewport instance semantics complete and testable: per-pane follow state and layer visuals, bounded/lazy view-source creation, consistent live-row publication, and persistence of meaningful pane state. Then prove the shared-session workflow through deterministic multi-pane integration tests and workload-level performance measurements.

## 2. Audit basis and delta

### Source baseline

The audit examined the current `main` code at `4c26ccc`, including:

- `MainWindow.Views.cs`, `MainWindow.Panes.cs`, `MainWindow.LiveSimulation.cs`, and `MainWindow.xaml.cs`
- `MainWindow.xaml`, `CanvasControl.Live.cs`, and `CanvasControl.xaml.cs`
- `ViewportInterestRegistry.cs`, `DemoMaterialReports.cs`, settings contracts, and multi-viewport tests/benchmark
- ICW-337, ICW-368, ICW-379, ICW-381 through ICW-386, the functional requirements registry, the 2026-12-03 readiness audit, and the next-sprint council review

The provided stalled-agent status was used as a lead only. The agent's full report was not present in the supplied material, so no unseen conclusions are attributed to it.

### Changes since baseline

The five commits after `78455ee` add or refine:

1. Shared viewport-interest aggregation and pane linking.
2. Independent selection of a shared or distinct generated view.
3. Restoration of view count and ordered viewport source assignments.
4. Value-equality-safe persistence of source assignments.
5. Separation of demo simulation settings and shared material reports.

These changes were reviewed as code, not accepted solely from their commit messages. They establish useful foundations, but do not yet prove independent follow-live controls, pane-local built-in layer visuals, or bounded full-host performance.

## 3. Source-verified findings

### A-01 — Follow Live is wired to the primary pane, not to each viewer

**Severity:** P1  
**Confidence:** 100% source-level; runtime symptom consistent with user's report.

The primary `CanvasSurface` binds `FollowLiveEnd` to the single `FollowLiveCheckBox` in `MainWindow.xaml`. `AddMap` creates new `CanvasControl` instances without binding that property or creating a pane-local control. A new control's dependency property defaults to `false`. The live source event subscription is correctly control-local, but only panes whose property is true subscribe and move their own camera.

Evidence:
- [Primary-only FollowLive binding](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.xaml#L79-L86)
- [Pane creation and selector](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.Panes.cs#L84-L105)
- [Per-control FollowLive property and source subscription](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.Controls/CanvasControl.Live.cs#L9-L57)
- [Source subscription lifecycle](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.Controls/CanvasControl.Live.cs#L105-L164)

**Required fix:** Add a play/pause toggle beside each pane's source selector. It must control that pane's `FollowLiveEnd` state only. Keep acquisition/live generation shared at the session/host level; do not make one pane's playback toggle stop the source for every pane.

### A-02 — Explicit pause and temporary navigation pause are not distinct states

**Severity:** P1  
**Confidence:** 98% source-level; intended UX should be confirmed against the user.

`NotifyManualNavigation` sets `FollowLiveEnd=false` and starts the idle timer. `NotifyFollowLiveControlInteraction` also starts that timer. The global Live Settings panel's preview interaction handler is wired to `CanvasSurface`. If a play/pause button simply toggles the current property and invokes the existing interaction hook, an explicit pause can be automatically undone by the idle timer. That is not a reliable latched play/pause contract.

Evidence:
- [Manual pause and idle timer](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.Controls/CanvasControl.Live.cs#L45-L103)
- [Global settings interaction handler](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.xaml.cs#L477-L482)
- [Additional panes disable idle resume](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.Panes.cs#L44-L52)

**Required fix:** Separate the user's follow preference/latch from the temporary pause caused by manual navigation. Explicit pause must remain paused; only navigation-induced pause should be eligible for configured idle resume. Do not introduce a large state framework: a small explicit state/reason contract is sufficient.

### A-03 — Tile-grid overlay is primary-pane-only

**Severity:** P1  
**Confidence:** 100% source-level.

The host stores one `_tileGridOverlay`, adds it only when `pane == CanvasSurface`, and updates it only from `CanvasSurface.FramePublished` using the primary camera and visible tile list. Other map panes receive slit and edge overlays but not the tile grid. A second camera cannot display the correct tile boundaries through this singleton.

Evidence:
- [Overlay attachment conditional](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.Panes.cs#L11-L25)
- [Primary-only frame callback and grid state](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.xaml.cs#L815-L882)

**Required fix:** Each viewport needs its own grid visual and camera/visible-tile snapshot, or the grid must be implemented as a proper view-local layer using that pane's accepted frame. Do not share one WPF visual across visual trees. ICW-384 owns the layer contract; ICW-385 must add the regression.

### A-04 — Selecting a generated view eagerly generates its entire historical tile set

**Severity:** P1 for large configured scenes; measured cost still open.  
**Confidence:** 99% source-level.

`GeneratedView.EnsureRowsAsync` calculates `end = owner._tiles.Count / layout.Columns` and loops from the view's first generated row to that end. The call occurs before the pane's frame is composed. A newly selected distinct view therefore generates metadata and annotations for the whole existing scene, not only rows intersecting the current viewport. The generated view count is clamped to 4096 when loaded, but the Add View command itself has no matching cap.

Evidence:
- [Full-scene generation loop and generated view cache](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.Views.cs#L89-L145)
- [Unbounded Add View handler and load-time clamp](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.Views.cs#L19-L23)

This multiplies demo scene/index work by the number of distinct generated feeds used. It can delay the first useful frame and create substantial retained metadata for large scenes. The exact wall time and memory impact have not been benchmarked.

**Required fix:** Make generated feed creation viewport/region-driven or explicitly bounded. Avoid generating every row solely because a pane selected a source. Add a maximum view-source count enforced by both UI and settings validation; the load-time clamp must not be the only guard.

### A-05 — Multi-row live catch-up can mutate unpublished state before an early return

**Severity:** P2 pending deterministic reproduction  
**Confidence:** 95% code-path; recovery impact not yet demonstrated as a user-visible failure.

The append loop adds generated tiles to the host list, background source, bounds map, and report data one row at a time. It checks whether live mode was disabled after each asynchronous row generation and may return after an earlier row has already been appended. Scene bounds, index publication, revisions, and `SceneChanged` occur after the loop. This leaves a temporary mismatch between backing collections and published scene state; a later tick may converge, but that is not a tested transaction contract.

Evidence:
- [Row mutation and mid-loop early return](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.LiveSimulation.cs#L30-L79)

**Required fix:** Under ICW-368, stage the catch-up batch or define a consistent per-row commit boundary. Add a deterministic test that disables live mode after row 1 has completed and before row 2 commits. Do not claim permanent corruption without reproducing it.

### A-06 — View assignments persist, but viewport navigation and follow state do not

**Severity:** P2  
**Confidence:** 100% source-level.

The app persists `ViewCount` and ordered `ViewportAssignments`. It does not persist each pane's camera/region, explicit follow latch, or per-pane idle-resume settings. Restored panes are created from the primary camera's current viewport bounds, so user-arranged top/bottom or overview/detail regions are not restored independently.

Evidence:
- [View configuration and restore](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.Views.cs#L19-L36)
- [New pane initializes from primary camera](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.Panes.cs#L84-L105)
- [Settings save persists source assignments and one global follow value](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.xaml.cs#L1565-L1583)

**Required fix:** Define a per-pane persisted state record (stable pane ID preferred; document migration if positional). Store source assignment, camera/region, follow latch, and relevant local display/layer settings. Keep session-wide live acquisition options separate.

### A-07 — Source selector shows bare integers instead of named views

**Severity:** P2 UX defect  
**Confidence:** 100% source-level.

The selector uses `ObservableCollection<int>` and binds those integer objects directly. Its separate label says `View`, leaving the selection displayed as `1` or `2`. The requested format is `View 1`, `View 2`, etc.

Evidence:
- [Integer selector construction](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.Views.cs#L13-L45)

**Required fix:** Use a small source-option view model/value object with stable ID and display name, or a display converter. Avoid coupling identity to a localized label. Place the pane's follow toggle adjacent to this selector.

### A-08 — View-source count and viewport count have no enforced operational limit

**Severity:** P2 resource/UX risk  
**Confidence:** 99% source-level.

The view-source load path clamps to 4096, while `OnAddView` simply increments and appends. `AddViewport` has no explicit maximum. Each viewport registers interest, owns a render buffer, participates in the global render loop, and may create overlays. The shared cache budget does not bound per-pane frame buffers, view metadata, WPF visuals, or registration overhead.

Evidence:
- [View source count clamp and unbounded Add View](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.Views.cs#L19-L23)
- [Pane registration and per-pane lifecycle](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.Panes.cs#L44-L52)
- [Per-pane frame buffers and render loop](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.xaml.cs#L556-L608)

**Required fix:** Enforce sane configurable limits for demo view sources and panes, and account for frame-buffer working set as well as shared source-cache bytes. If production hosts need many panes, use virtualization or a host-owned active-pane policy rather than allowing unbounded live controls.

### A-09 — Demo layer/display behavior is still globally configured, despite independent view cameras

**Severity:** P2 integration gap; partly an intentional demo policy  
**Confidence:** 100% source-level.

The README explicitly says display settings are shared in the demo. Overlay visibility bindings use the same global checkboxes, and annotation/raster settings are host-global. That is acceptable for the current demo if deliberate, but it does not prove the requested production viewport can configure overview, detail, material, and defect layers differently. The current tile-grid singleton is a correctness bug (A-03); the broader per-view configuration is a missing integration capability.

Evidence:
- [README states shared demo display settings](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/README.md#L91-L120)
- [Shared overlay bindings](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.Panes.cs#L11-L34)
- [ICW-384 layer lifecycle scope](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/docs/tasks/tickets/ICW-384-extensible-viewport-layer-lifecycle.md)

**Required fix:** Keep shared settings as a default/profile if useful, but support per-view overrides and view-local layer state. Use ICW-384 rather than adding more global checkboxes or app-specific enums to Core.

### A-10 — Detail-view real estate is fixed and not representative of the target workflow

**Severity:** P2 demo-host limitation  
**Confidence:** 100% source-level.

The defect viewer is fixed at 175 DIP high inside a 280-DIP sidebar, while map panes use a two-column UniformGrid. The layout has no splitter between overview and detail panes and does not adapt its space allocation to a high-detail inspection workflow. The reusable control is independent of this limitation, but the sample host does not yet demonstrate the flexible layout requirement.

Evidence:
- [Fixed detail viewer dimensions](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.xaml#L93-L106)
- [Two-column map layout and pane commands](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.xaml#L71-L90)

**Required fix:** For the consumer harness, use resizable/weighted regions and test multiple pane sizes/aspect ratios. Do not hardcode industrial layout policy into CanvasControl.

### A-11 — Multi-viewport benchmark is a raster-kernel benchmark, not a full-host readiness proof

**Severity:** P2 evidence gap  
**Confidence:** 100% benchmark scope.

`MultiViewportBenchmarks` measures warm `RenderMaterialSnapshot` calls for 1–4 panes using synthetic resident payloads. It does not exercise the WPF dispatcher, pane render scheduling, source-row generation, annotation queries, interest aggregation, asynchronous materialization, live ingestion, overlays, or pane removal. Its reported raster timings are useful, but must not be used as an end-to-end latency or memory-bound claim.

Evidence:
- [Benchmark workload](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/benchmarks/InfiniteCanvas.Benchmarks/MultiViewportBenchmarks.Windows.cs#L8-L45)
- [ICW-385 remaining full-host evidence](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/docs/tasks/tickets/ICW-385-shared-session-multiviewport-harness.md)

**Required fix:** Retain the kernel benchmark and add a controlled Windows host harness measuring input-to-present p50/p95/p99, per-pane and aggregate frame time, dropped/coalesced frames, source/decode latency, queue age, pinned/resident bytes, allocations, working-set growth, and UI-thread stalls.

### A-12 — Task evidence/status drift after the multi-view commits

**Severity:** P2 engineering integrity  
**Confidence:** 100% repository evidence.

ICW-381 and ICW-383 remained `Proposed` in both live trackers after implementation evidence was added to their tickets. The active ICW-381 description still claimed that the coordinator/materializer had only one replaceable interest set and was unsafe for multiple panes, while `ViewportInterestRegistry` and per-pane app registrations now exist. Conversely, the tickets' implementation notes should not imply full acceptance: direct registry aggregation/detach tests and complete region lifecycle semantics remain unverified.

This audit reconciles the records to **In Progress**, not Done. The distinction preserves evidence without overstating closure.

## 4. Findings from the agentic-readiness pass

The current repository CI is healthy at the audited fixed point: run [47126217055](https://github.com/TheMasonX/InfiniteCanvasWPF/actions/runs/47126217055) passed quality gates, solution build, Core tests, Windows tests, and benchmark build.

The remaining risk is not a missing CI command; it is missing *behavioral coverage for the new interactions*:

- Existing live-follow test `LiveFollowTracksWorkerUpdatesAndCanPause` exercises one control, not two controls sharing a source with opposite follow states.
- Existing three-pane test proves independent cameras/detail framing, but does not prove per-pane play/pause or per-pane tile-grid rendering.
- Current test tree has no clearly identifiable direct `ViewportInterestRegistry` behavior fixture. The ticket's claim of Core coverage should be tied to exact tests or replaced with explicit tests.
- The generated-view eager full-scene path has no workload that varies total scene size and number of selected distinct feeds.
- Source selection, view deletion, pane deletion, live source replacement, and follow timer cleanup need a combined lifecycle test.
- Keep race tests deterministic using gates and observable callbacks. Avoid fixed sleeps as the primary proof.

## 5. Recommended implementation order

### Slice 1 — ICW-387: per-viewport follow latch and controls

1. Add the pane-local play/pause next to the view selector.
2. Show `View N` as the source option's display name.
3. Separate explicit user pause from temporary manual-navigation pause.
4. Give each pane independent idle-resume policy and persisted state.
5. Add two-control tests using the same growing source: one follows, one remains stationary.

Do not make Follow Live a global source/session switch. The live feed can continue while any individual viewport is paused.

### Slice 2 — ICW-384: view-local built-in and extension layers

1. Replace the primary-only tile-grid singleton with pane-owned visuals or a frame-driven layer presenter.
2. Make every overlay consume that pane's accepted frame/camera.
3. Support shared default display profiles with per-view overrides.
4. Test different cameras, hidden layers, source changes, resize, and detach.

### Slice 3 — ICW-368: consistent live append commit

1. Choose staged multi-row publication or a per-row transaction.
2. Ensure tile list, background source, bounds map, reports, index, revisions, and event notifications agree at each published boundary.
3. Force live disable/cancellation after the first row using a deterministic gate.
4. Preserve pending travel and defect arrival semantics explicitly.

### Slice 4 — ICW-385 and ICW-381: integration and bounded scaling

1. Add a full two-overview-plus-detail host fixture with a shared source/session.
2. Test source switching, same-key sharing, mixed mips, live follow, overlays, and close during work.
3. Make generated demo feeds lazy by viewport/region; avoid complete historical generation on first view selection.
4. Enforce view-source and pane limits or introduce virtualization.
5. Benchmark the actual host path and sustained working set, not only the raster kernel.

### Slice 5 — persistence and test gate reconciliation

1. Persist pane state separately from source/session state.
2. Test ordered assignments, pane camera regions, follow latch, and idle policy across restart.
3. Keep ICW-381/383 In Progress until their residual acceptance criteria are tested.
4. Add an agent handoff that names the fixed point, exact ticket, focused tests, broad validation, and remaining evidence.

## 6. Task ownership

- **ICW-387 (new, P1):** independent follow-live latch, adjacent play/pause, View N labels, pause semantics, per-pane persistence.
- **ICW-379:** global live acquisition/settings plus idle-resume behavior; reconcile so it does not own one global camera-follow value.
- **ICW-384:** pane-local layer lifecycle; explicitly fix the current primary-only tile grid.
- **ICW-368:** live append publication consistency.
- **ICW-381:** implemented registry slice; direct aggregation/disposal tests and scheduling fairness remain.
- **ICW-383:** implemented region/focus slice; complete no-op, invalid-bounds, source-reset, and lifecycle semantics remain.
- **ICW-385:** multi-pane integration and full-host performance proof.
- **ICW-386:** deterministic test seams, architecture gates, and reliable agent handoffs.

## 7. Assumptions and open questions

- Follow-live is navigation state per viewport; live acquisition is shared host/session state. This is the recommended interpretation of the user's requirement.
- The source selector chooses a data view; it does not define the identity of the viewport. A pane's follow latch and camera must survive source changes independently.
- Whether per-pane follow and camera state should persist across app restarts is assumed yes because viewport assignments already persist and the target workflow requires distinct regions. The exact stable pane-ID/migration shape remains a design choice.
- The demo may retain shared display defaults. Per-view overrides are needed for the production viewport contract.
- No runtime failure was reproduced for ICW-368 during this audit. The finding remains a consistency/test gap pending deterministic interruption evidence.
- Current CI is green; this audit did not rerun Windows tests locally.

## 8. Audit conclusion

The multi-viewport foundation is now real enough to build on, but the host still treats Follow Live and some visual state as primary-view/global concerns. Fix the per-pane contract before expanding the number of views or optional overlays. The next release-readiness gate should be behavioral: two viewports on one live source, one following and one latched paused, with correctly aligned pane-local layers, stable source switching, bounded resource use, and restartable pane state.
