# InfiniteCanvasWPF Next-Round Deep Bug Audit

- **Audit ID (SHA-256):** 72335d3835cdbbce3111712eb5332a75b459e5ca798de2ce41315e7eaf27bc72
- **Code fixed point:** 4c26ccc6365cd84387e02ddaf8e69f2c87d23244
- **Repository main at audit start:** 76e6290df8ea358626d4fa9436045387c439f840
- **Previous audit:** [Follow-live and multi-viewport delta audit](infinitecanvaswpf-follow-live-multiview-delta-audit-26-12-03-12-26-30.md)
- **Date:** 2026-12-03
- **Scope:** Render scheduling and publication, pane fault isolation, live-follow interaction, tile materialization failures, regeneration lifecycle, layer/frame contracts, live-history retention, and settings-load boundaries.
- **Validation evidence:** GitHub Actions run 47175302330 passed both build-and-test and quality-gates jobs, including solution build, Core tests, Windows tests, benchmark build, task validation, and whitespace checks.
- **Execution limitation:** This was a source-level audit against the fixed point. I did not launch the WPF application or reproduce the reported timing/failure scenarios interactively. Findings that depend on timing or prolonged operation are explicitly marked for deterministic/runtime confirmation.

## 1. Executive summary

The code fixed point has not changed since the prior round; the intervening commits are documentation and task-record updates. This pass therefore concentrated on deeper call-path issues not covered by the previous multi-viewport audit.

The highest-risk finding is that scene regeneration is still destructive before the replacement scene has been generated. The functional requirements explicitly require rollback to the previous scene on failure or cancellation, but the current method clears frames, replaces the spatial index, invalidates the materializer, cancels work, and disposes old defect-template pools before awaiting new generation. There is no rollback path.

The live-follow implementation also has a concrete user-facing state bug: clicking the global Follow Live checkbox to pause it starts the idle-resume timer through the parent Expander's preview event. The timer later turns Follow Live back on. Keyboard selection navigation is another missed manual-navigation path and does not pause follow.

The frame publication epoch does not currently invalidate a frame when new camera input arrives during its worker render. The render coalescer serializes render passes, but input can still change the camera while a pass awaits Task.Run. The request is queued for the next pass without advancing the tracker, so the older camera snapshot can pass IsCurrent and publish briefly before the next pass corrects it.

Other significant findings concern pane failure isolation, unbounded retry after materialization errors, global invalidation of every pane after any tile callback, stale tile-grid geometry after resize, and incorrect default layer metadata on non-primary frames.

### Priority summary

| ID | Finding | Priority | Confidence |
|---|---|---:|---:|
| N-01 | Regeneration destroys the active scene before replacement succeeds | P0 | 100% source-level |
| N-02 | Explicit Follow Live pause is re-enabled by the idle timer | P1 | 100% source-level |
| N-03 | Camera input during a render does not invalidate the in-flight frame | P1 candidate | 98% source-level; runtime reproduction pending |
| N-04 | One pane render exception aborts rendering for later panes | P1 | 100% source-level |
| N-05 | Persistent materialization failure can create an immediate retry/redraw loop | P1 | 98% source-level; runtime reproduction pending |
| N-06 | Keyboard selection navigation bypasses Follow Live manual-pause handling | P2 | 100% source-level |
| N-07 | Tile-grid redraw cache omits frame dimensions | P2 | 99% source-level |
| N-08 | Secondary frames report every layer as visible by default | P2 | 100% source-level |
| N-09 | Tile completion/failure globally invalidates every pane | P2 | 100% source-level |
| N-10 | Live tile/report metadata has no retention policy | P2 risk | 100% source-level; product policy unknown |
| N-11 | Persisted viewport assignments have no count/length bound | P2 hardening | 100% source-level |

## 2. Baseline and method

The current main head at audit start was 76e6290df8ea358626d4fa9436045387c439f840. The application code remains at 4c26ccc6365cd84387e02ddaf8e69f2c87d23244, the same code fixed point examined in the previous audit. The earlier audit report and its task updates are present on main.

I followed each finding through the producer, event/callback path, consumer, and available tests. The review included:
- MainWindow regeneration, live append, render orchestration, per-pane state, publication, and shutdown.
- CanvasControl input, keyboard selection, live-follow timer, frame acceptance, and overlay hosting.
- CoalescingAsyncAction, RenderRequestTracker, BackgroundTileMaterializer, TileWorkCoordinator, and ViewportInterestRegistry.
- CanvasFrame default layer plan, CanvasViewModel frame application, demo report storage, settings validation/load, and related requirements.
- Existing one-pane live-follow tests, region-selection tests, prior findings, task ownership, and CI evidence.

The CI run is evidence that the current checked-in code builds and its existing tests pass. It is not evidence that the specific interleavings and long-running behaviors in this report are covered.

## 3. Findings

### N-01 — Regeneration destroys the active scene before the replacement is ready

**Priority:** P0  
**Confidence:** 100% source-level; no induced runtime failure required to establish the missing rollback path.

The requirement registry states that RegenerateSceneAsync must be atomic from the user's perspective: failure or cancellation must restore the previous tiles, spatial index, settings, and displayed frame. Partial initialization must not become visible. The current implementation does the reverse.

At the beginning of regeneration it:
1. Clears every pane's frame and clears the detail view.
2. Replaces the spatial index.
3. Resets the primary camera and increments scene/layer revisions.
4. Advances the materializer scene epoch and cancels coordinator work.
5. Disposes defect-template pools belonging to the old tile set.
6. Only then awaits SampleImageGenerator.GenerateSet.

The new tile collection, source mapping, scene bounds, report data, and spatial index are installed only after that await succeeds. The method has a finally block for button/busy/gate cleanup, but no catch/rollback that restores the former scene.

A generation exception or cancellation after step 5 therefore leaves the old scene invalidated and the panes cleared, with no usable previous frame to return to. At startup this can leave the app with no scene; during user-triggered regeneration it loses the currently displayed inspection.

**Evidence**
- [RegenerateSceneAsync invalidates old state before generation](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.xaml.cs#L370-L398)
- [New scene is installed only after GenerateSet returns](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.xaml.cs#L399-L450)
- [Requirement explicitly demands rollback](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/docs/requirements/functional-requirements-and-invariants.md#L112-L112)
- [Existing owner ticket](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/76e6290df8ea358626d4fa9436045387c439f840/docs/tasks/tickets/ICW-P0-TRANSACTIONAL-REGEN.md)

**Recommendation**
Implement regeneration as a staged transaction. Generate the replacement tiles, index, bounds map, reports, and source snapshot off to the side. Do not dispose old pools, advance the live materializer epoch, clear frames, or replace the current index until the new scene is fully prepared and can be committed. Define the commit point and make the old scene survive any failure before it. Add deterministic fault injection at generation, index publication, source installation, and first-frame publication. Keep old and new cache/session ownership explicit so rollback does not resurrect disposed template pools.

This is not a new task: ICW-P0-TRANSACTIONAL-REGEN already owns it. The source still violates its acceptance requirement.

### N-02 — Explicit Follow Live pause is undone by its own idle timer

**Priority:** P1  
**Confidence:** 100% source-level.

The Live Settings Expander handles PreviewMouseDown and PreviewKeyDown with OnLiveSettingsInteraction. That handler calls CanvasSurface.NotifyFollowLiveControlInteraction(), which starts the Follow Live idle timer. The FollowLiveCheckBox is a child of that same Expander.

When the operator clicks the Follow Live checkbox to turn it off, the sequence is:
1. The Expander preview handler runs and starts the idle timer.
2. The checkbox changes FollowLiveEnd to false.
3. OnFollowLiveEndChanged reconnects/disconnects the live source, but only stops the idle timer when the new FollowLiveEnd value is true.
4. The existing timer later sees FollowLiveEnd == false and sets it to true.

The result is that a direct user pause is temporary, even though the control is presented as a toggle. This is more concrete than the previous audit's general concern about distinguishing explicit pause from a navigation-induced pause.

**Evidence**
- [Expander preview handlers and Follow Live checkbox](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.xaml#L113-L134)
- [Preview interaction starts the timer](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.xaml.cs#L480-L482)
- [Timer starts on interaction and later re-enables FollowLiveEnd](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.Controls/CanvasControl.Live.cs#L45-L103)

**Recommendation**
Do not use a generic “interaction happened” callback for both the checkbox that changes the latch and unrelated live settings. Represent explicit user pause separately from temporary navigation pause. Explicit pause must stop and disarm idle resume; only navigation-induced pause should arm it. Include the exact checkbox click sequence in ICW-387's test acceptance, including the case where the idle delay is short.

### N-03 — Camera input during Task.Run does not invalidate the in-flight frame

**Priority:** P1 candidate  
**Confidence:** 98% source-level; the visible stale-frame interval needs a deterministic Windows reproduction.

RenderRequestTracker is incremented by BeginRequest inside RenderFrameAsync, immediately before the worker render. A new pan/zoom/selection request that occurs while that worker is running calls RequestRenderAsync, which only sets CoalescingAsyncAction's _requested flag. It does not advance RenderRequestTracker.

CoalescingAsyncAction serializes render passes: ProcessAsync awaits the current _action to completion before it loops and consumes _requested. That prevents two RenderPanesAsync calls from overlapping, but it does not freeze the camera while Task.Run is executing. The user can change the camera on the dispatcher during that await.

When the old worker completes, IsCurrent(requestVersion) can still be true because the new request did not change the tracker. The old raster/viewport can therefore publish against the new camera state. The queued pass renders the new camera afterward, but the intermediate stale frame is already visible.

CanvasViewModel.ApplyFrame updates the published viewport, counts, and visible-item list; it does not restore or validate the camera snapshot. CanvasControl.PublishFrame checks frame identity against the source and last published frame, not against the camera used to produce the frame.

This does not require two RenderFrameAsync calls to overlap. It is a change-in-input-state race within one serialized render pass. The earlier assessment that the epoch guard is inert under serialized renders was incomplete for this case.

**Evidence**
- [New requests are coalesced, not immediately executed](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.Core/CoalescingAsyncAction.cs#L22-L35)
- [The coalescer awaits each action before processing the next request](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.Core/CoalescingAsyncAction.cs#L69-L95)
- [Render captures camera and starts its epoch before Task.Run](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.xaml.cs#L585-L597)
- [The worker completes, checks the unchanged epoch, then publishes](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.xaml.cs#L672-L725)
- [RequestRenderAsync does not advance the tracker](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.xaml.cs#L506-L523)
- [ApplyFrame does not mutate or validate Camera](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.ViewModels/CanvasViewModel.cs#L83-L125)

**Recommendation**
Make the invalidation boundary match the user-visible request boundary. Advance a per-pane request epoch when a new viewport state is requested, or compare the captured camera/source/layer snapshot with the current pane state immediately before publication. A single global epoch is insufficient if independent panes can request and publish independently in a future scheduler. Add a deterministic test that blocks the worker after camera capture, pans the control, queues a render, releases the worker, and asserts the captured old frame is rejected.

Until that test exists, treat the source trace as a high-confidence bug candidate rather than claiming a reproduced visual flash.

### N-04 — A render exception in one pane aborts the rest of the pane pass

**Priority:** P1  
**Confidence:** 100% source-level.

RenderPanesAsync iterates every registered visible pane and directly awaits RenderFrameAsync. There is no per-pane exception boundary. An exception from source generation, spatial query, raster composition, or a frame callback exits the loop immediately.

The outer CoalescingAsyncAction catches the whole render action and calls OnRenderActionFaulted, which logs the exception. It does not resume the loop at the next pane. If pane A fails, panes registered after A do not receive a frame in that pass. A later UI event may retry, but without another request those panes can remain stale or unrendered.

This matters more as the host adds independent feeds and third-party providers: one defective or temporarily unavailable source should not prevent unrelated panes from presenting.

**Evidence**
- [RenderPanesAsync has one shared loop and no per-pane catch](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.xaml.cs#L556-L570)
- [The coalescer only catches at the whole-action boundary](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.Core/CoalescingAsyncAction.cs#L83-L95)
- [Render action fault handler only logs](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.xaml.cs#L525-L537)

**Recommendation**
Give each pane a terminal render outcome: published, superseded, hidden, canceled, or faulted. Catch faults around each pane render, record the pane/source identity, continue rendering the remaining panes, and expose the fault in per-pane diagnostics. Do not silently swallow the error. Add a three-pane test where the middle provider throws and the later healthy pane still publishes.

### N-05 — Materialization failure is treated as a resident change and can immediately retry forever

**Priority:** P1  
**Confidence:** 98% source-level; a persistent failing source is needed for runtime confirmation.

The render path supplies OnBackgroundTileMaterializationFailed as the onFailed callback. That method calls OnBackgroundTileMaterialized, which:
- increments the global resident version;
- queues another render pass.

The next RenderFrameAsync sees that the same key is still not resident and submits it again. The materializer/coordinator remove the failed attempt and dispatch the claimant failure callback, so the next request can be admitted as a new attempt. There is no retry delay, attempt ceiling, per-key fault state, or circuit breaker.

A source that persistently throws can therefore create a failure → global redraw → same request → failure loop. Cancellation callbacks also use the same path, despite cancellation not meaning that a resident payload changed. This turns normal viewport cancellation and provider failures into unnecessary redraw work.

The opposite path is also weakly represented: BackgroundTileMaterializer.Request can return false when its cache budget cannot admit the payload. MainWindow ignores that return value. No specific per-key status is stored to distinguish budget rejection from a failed decode or successful request.

**Evidence**
- [The render path retries every nonresident visible key and attaches the failure callback](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.xaml.cs#L650-L663)
- [Failure callback increments resident revision and schedules a full render](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.xaml.cs#L483-L504)
- [Materializer rejects admission with false when the budget cannot reserve bytes](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.Rendering/BackgroundTileMaterializer.cs#L165-L195)
- [Materializer forwards onFailed to the coordinator](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.Rendering/BackgroundTileMaterializer.cs#L204-L250)
- [Coordinator dispatches failures/cancellations to claimants](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs#L541-L568)

**Recommendation**
Distinguish resident publication, source failure, cancellation, and admission rejection. Only successful resident publication should increment a resident-content revision. Cancellation should not request a global redraw. For source failures, retain a per-key failure state scoped to the scene/content revision and retry with bounded backoff or explicit user retry. Admission rejection should be visible in diagnostics and retried only when capacity becomes available or the viewport changes. Add an always-throw source test and a budget-full test that assert bounded attempts and unaffected pane rendering.

### N-06 — Arrow-key selection navigation bypasses manual Follow Live pause

**Priority:** P2  
**Confidence:** 100% source-level.

CanvasControl handles Up/Down in OnKeyDown by calling CycleSelection. CycleSelection can move the camera directly with ViewModel.Pan, updates scrollbars, and raises ViewportChanged, then changes selection. It never calls NotifyManualNavigation or PauseFollowLiveEndForManualNavigation.

Mouse selection, drag pan, anchor pan, scrollbar interaction, wheel pan, and zoom do call the manual-navigation path. Keyboard navigation is therefore inconsistent. With Follow Live enabled, an arrow-key selection that moves the camera can be followed by the next live update snapping the view back to the end; it also fails to arm the intended idle-resume behavior consistently.

**Evidence**
- [Keyboard shortcut dispatches CycleSelection](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.Controls/CanvasControl.Region.cs#L108-L115)
- [CycleSelection pans and changes selection without manual-navigation notification](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.Controls/CanvasControl.Region.cs#L130-L164)
- [The normal manual-navigation path pauses follow and arms idle resume](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.Controls/CanvasControl.Live.cs#L74-L103)

**Recommendation**
Route keyboard-driven camera movement and selection through the same manual-interaction state transition as mouse input. Test both an arrow key that moves the camera and one that changes selection without camera movement. Ensure this is per-pane when ICW-387 is implemented.

### N-07 — Tile-grid cache key omits frame dimensions

**Priority:** P2  
**Confidence:** 99% source-level.

UpdateTileGridLayer skips rebuilding when the camera snapshot and visible tile IDs are unchanged. The line geometry it creates also depends on frameWidth and frameHeight: vertical line Y2 equals frameHeight; horizontal line X2 equals frameWidth. Those dimensions are not stored in the skip condition.

A resize can therefore produce a new raster/frame size while leaving camera and visible tile IDs unchanged. The method returns early and leaves the old line endpoints in the overlay. This is especially likely when the new viewport is smaller and the camera scale does not need to change.

**Evidence**
- [Frame dimensions are passed to tile-grid composition](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.xaml.cs#L815-L818)
- [Cache skip condition omits width and height](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.xaml.cs#L852-L883)
- [Line endpoints use the current frame dimensions](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.xaml.cs#L891-L910)

**Recommendation**
Include frame width/height (or a target-size revision) in the overlay cache key. Add a resize test that keeps the camera and visible tile identities constant while changing the raster size, then asserts all grid endpoints fit the new dimensions.

### N-08 — Non-primary frames claim all layers are visible

**Priority:** P2  
**Confidence:** 100% source-level; current demo's secondary rendering does not consume LayerPlan to decide its visuals.

The primary frame path explicitly passes CreateLayerPlan(identity), which reflects the current display options. The secondary/detail path constructs CanvasFrame without a layer plan. CanvasFrame's default constructor path marks all eight layer kinds visible, including background material, defect imagery, tile grid, labels, selection, and pixelometer.

This makes the frame metadata lie whenever display settings hide one of those layers or a secondary pane has no selection/readout. It is an externally observable contract mismatch even if the current demo renderer happens to compose some visuals outside LayerPlan.

**Evidence**
- [Secondary pane constructs CanvasFrame without layerPlan](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.xaml.cs#L713-L720)
- [CanvasFrame default plan marks every layer visible](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.Controls/CanvasFrame.cs#L114-L125)
- [Primary-only plan derives visibility from current host settings](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.xaml.cs#L821-L850)

**Recommendation**
Pass an explicit plan for every frame. The plan must be derived from the relevant pane's effective configuration and state, not from CanvasSurface's selected item or global values when per-pane overrides exist. Alternatively, change the default plan semantics so omission cannot falsely assert that all layers are enabled.

### N-09 — Any tile completion or failure invalidates every pane

**Priority:** P2  
**Confidence:** 100% source-level.

PaneFrameState includes one window-global _residentVersion. Every materialization callback increments it, regardless of which source, key, or viewport was affected. RenderPanesAsync then traverses every visible pane, and each pane's state comparison fails because the shared resident version changed.

The failure callback currently increments the same value as successful materialization, so failed/canceled work invalidates every pane too. In a multi-pane session with many visible tiles, one completed tile can cause unrelated panes to re-query, redraw, and recompose.

This compounds N-05: a failing tile can repeatedly invalidate all viewports, not only the pane that requested it.

**Evidence**
- [Global resident version increment and render request](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.xaml.cs#L483-L498)
- [PaneFrameState includes the global resident version](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.xaml.cs#L45-L55)
- [Every pane is traversed by the shared render action](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.xaml.cs#L556-L569)

**Recommendation**
Track content invalidation at the narrowest useful scope: source/session, cache key, or pane-visible-key set. Mark only panes that can consume the changed payload as dirty. Keep separate counters for successful resident publication, cancellation, failure, and cache eviction. Benchmark one tile arrival with one, two, and four panes and verify unrelated panes do not rerender.

### N-10 — Live inspection history grows without a defined retention boundary

**Priority:** P2 resource-policy risk  
**Confidence:** 100% source-level for unbounded accumulation; intended retention policy is an open product decision.

Each successful live row is appended to the main tile list, SampleImageTileSource dictionary, tile-bounds map, defect arrival/index data, and slit/edge report collections. The byte cache has a finite budget, but these metadata structures do not have a corresponding retention or archival policy. The initial configured tile-count limit does not constrain rows appended after live mode starts.

At the configured maximum material speed, the append loop can continue indefinitely. The image cache may evict pixel payloads, but it does not remove the tile descriptors, annotation metadata, and report history referenced by these structures. A long-running inspection can therefore grow managed memory and spatial-index cost without bound.

This may be intentional if the application is required to retain the complete inspection history in memory. The current code and requirements do not state that policy or define an archive boundary.

**Evidence**
- [Live append mutates tile, source, bounds, annotation, and report collections](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.LiveSimulation.cs#L30-L70)
- [DemoMaterialReports retains all slit and edge rows](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/DemoMaterialReports.cs)
- [SampleImageTileSource stores all currently registered tile descriptors](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.Rendering/SampleImageTileSource.cs)

**Recommendation**
Before production readiness, decide between full-history in-memory inspection, rolling-window retention, and durable archival with windowed indexing. If full history is required, measure and budget metadata/index growth separately from Gray8 image payloads. Add a prolonged live-ingestion test that records managed memory, tile/annotation/report counts, query latency, and frame cost over time.

### N-11 — ViewportAssignments can restore an unbounded number of panes

**Priority:** P2 hardening  
**Confidence:** 100% source-level; the practical impact requires an oversized or corrupted settings file.

LoadViewConfiguration clamps ViewCount to 1–4096, but it does not bound the number of entries in ViewportAssignments. It splits the entire persisted string into an array, then RestoreMaps creates one CanvasControl for every entry after the first. CanvasUserSettings.IsValid does not validate the assignment count or string length.

A malformed or hand-edited settings file can therefore bypass the ViewCount clamp and request an arbitrarily large number of WPF controls, registrations, buffers, selector bars, and overlay objects during startup. The number of available data sources may be bounded while the number of panes is not.

**Evidence**
- [Only ViewCount is clamped; assignments are split without a length/count cap](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.Views.cs#L19-L28)
- [RestoreMaps creates one pane for each remaining assignment](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.Views.cs#L31-L35)
- [IsValid does not validate ViewCount or ViewportAssignments](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.Core/CanvasUserSettings.cs#L110-L138)

**Recommendation**
Define a small operational maximum pane count and enforce it in settings validation, parsing, AddViewport, and RestoreMaps. Reject or safely truncate malformed assignments before allocating controls. Test an assignment string larger than the configured maximum and a file with extreme token count.

## 4. Reassessment of previously recorded findings

The previous report remains the source of truth for the findings it already owns. This pass does not mark them fixed:

- **ICW-387:** Independent Follow Live controls, explicit pause semantics, source labels, and per-pane persistence remain unimplemented. N-02 and N-06 add concrete input/timer cases to its acceptance tests.
- **ICW-384 / ICW-385:** The primary-only tile-grid behavior remains open. N-07 adds a resize regression to the tile-grid acceptance tests; N-08 adds frame-plan correctness for secondary panes.
- **ICW-368:** Partial live append publication remains open. N-10 adds long-run retention policy/measurements, which are a separate concern from row commit atomicity.
- **ICW-381:** The shared interest registry implementation exists, but the current active tracker still calls for direct registry behavior tests and focus/fairness evidence.
- **ICW-383:** Region and focus APIs exist; invalid/no-op/source-reset and lifecycle semantics remain incomplete.
- **ICW-078:** The request-epoch implementation is present, but N-03 identifies an input-state invalidation path not covered by the current unit tests. Keep the ticket marked Done only for the implemented tracker mechanism; add a regression test or reopen the acceptance criteria for stale publication after camera input.
- **ICW-P0-TRANSACTIONAL-REGEN:** The existing ticket is still Proposed and the source still has no rollback implementation. This remains a P0 requirement violation.

## 5. Recommended implementation order

### First: protect active inspection state

1. Implement transactional regeneration under ICW-P0-TRANSACTIONAL-REGEN.
2. Fix explicit Follow Live pause so idle resume cannot undo a direct user pause.
3. Route keyboard selection navigation through the same manual-navigation state transition.
4. Make render invalidation reflect camera/source changes that occur during an active worker render.

### Second: isolate failures and retries

1. Catch and report render failures per pane, then continue with later panes.
2. Separate success, cancellation, failure, and budget rejection in materialization callbacks.
3. Add bounded per-key retry/backoff and prevent failed/canceled work from incrementing resident-content revisions.
4. Scope resident invalidation to affected panes/keys rather than rerendering the entire host.

### Third: harden frame and layer correctness

1. Include frame dimensions in tile-grid geometry cache keys.
2. Supply explicit layer plans to every pane frame.
3. Add resize/source-switch/hidden-layer tests using unequal pane dimensions and distinct cameras.
4. Keep layer revisions and selection state per viewport where the product contract requires independence.

### Fourth: set resource and settings policy

1. Define live-history retention or archive behavior and budget metadata separately from pixel cache bytes.
2. Bound viewport assignment parsing and active pane creation.
3. Measure long-running ingestion and multi-pane working-set growth.

## 6. Deterministic regression tests required

| Test | Controlled setup | Required assertion |
|---|---|---|
| Regeneration rollback | Start with a published scene; inject failure after old scene is retained and before new scene commit | Prior scene, source, index, pools, and frame remain usable |
| Explicit Follow Live pause | Click Follow Live off while idle resume is enabled | It remains off beyond the idle delay |
| Keyboard manual navigation | Follow live; arrow-select an item outside the current viewport | Camera movement pauses only that pane's follow state |
| Stale render after input | Block worker after camera snapshot; pan and enqueue another render; release worker | Old-camera frame is not published |
| Pane fault isolation | Three panes; middle provider throws | Third pane still publishes and first pane remains unaffected |
| Persistent materialization failure | Source throws for one key on every attempt | Attempts are bounded; unrelated keys/panes continue rendering |
| Cancellation callback | Cancel queued offscreen work | Cancellation does not increment resident-content revision or force a full-host redraw |
| Tile-grid resize | Keep camera and visible tile IDs constant; change frame width/height | Grid endpoints match new frame dimensions |
| Secondary layer plan | Hide one or more layers and publish a secondary frame | LayerPlan reports the effective visibility for that pane |
| Long-run live retention | Append a sustained number of rows at known rate | Metadata/index growth matches the selected retention policy |
| Oversized assignments | Load a settings file with far more viewport tokens than permitted | Startup clamps/rejects before creating excess controls |

Prefer injected task gates and fake providers over sleeps. UI tests should use STA dispatchers and wait on explicit state transitions. Do not make shared CI depend on noisy wall-clock thresholds.

## 7. Assumptions and confidence

- The current code fixed point is 4c26ccc; the newer main commits are documentation/task changes only.
- No WPF desktop session was launched in this audit. P1/P2 timing and sustained-runtime findings need the tests listed above before claiming a reproduced user-visible failure.
- N-01, N-02, N-04, N-06, N-07, N-08, N-09, and N-11 are established by direct source control flow.
- N-03 and N-05 are high-confidence execution-path findings, but their exact visual/performance impact needs deterministic runtime proof.
- N-10 confirms unbounded accumulation in the current code. Whether that is unacceptable depends on the desired full-history/archive product policy.
- The current CI is green, but the existing test suite does not prove these new regression cases.

## 8. Audit conclusion

The next implementation round should begin with transactional regeneration, then correct the Follow Live latch semantics and stale-frame invalidation boundary. These are correctness issues, not refactoring preferences. Pane fault isolation and bounded tile retry should follow before adding more view/layer features; otherwise one failing provider can degrade the whole multi-pane host.

After those protections, close the frame/layer metadata gaps and define live-history retention. The green CI result is a useful baseline, but the new test cases in this report should become the acceptance gates that prevent these regressions from returning.
