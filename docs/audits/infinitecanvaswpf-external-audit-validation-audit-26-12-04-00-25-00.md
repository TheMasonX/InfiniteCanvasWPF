# InfiniteCanvasWPF — External Audit Validation and Independent Input/Settings Audit

- **Date:** 2026-12-04
- **Repository HEAD:** 4f2e7d5d2f5e59b319917b5069221670e6199997
- **Application/test fixed point:** 4c26ccc6365cd84387e02ddaf8e69f2c87d23244
- **Audit ID (SHA-256 of canonical audit identity):** ab5a916f9621a8280b7f2f243b7c7ccf46be0cd217336748301ce4d6fb0596ca
- **Inputs:** uploaded “bug-hunt round 3 and follow-live spec” and “bug-hunt round 4 (input, annotations, region)”
- **Mode:** source-level validation against current main; no local Windows/WPF execution. Runtime timing claims remain candidates until reproduced.
- **Source delta:** no application, test, benchmark, or CI source change since 4c26ccc. Changes since the previous audit are documentation/task records. Latest CI run 104 passed both jobs.

## 1. Executive verdict

The external audits are useful and mostly careful, but their conclusions need qualification. I independently re-read the current implementation and relevant tests rather than accepting the uploaded reports' conclusions.

| Area | Verdict | Priority | Confidence |
|---|---|---:|---:|
| Pointer capture cleanup (T-01) | Confirmed | P2 | 97% source-level |
| Cumulative drag threshold / accidental selection (T-02) | Confirmed | P2 | 99% source-level |
| Annotation sort before unchanged-frame cache check (T-03) | Confirmed | P2 | 97% mechanism |
| Full-scene keyboard selection scan (T-04) | Confirmed mechanism; cost depends on scene size | P3 | 95% |
| Label clipping/z-order (T-05) | Confirmed presentation risk | P3 | 92% |
| First-hit selection ordering (T-06) | Confirmed contract gap; exact UX impact depends on source query order | P3 | 93% |
| Region projection at zero size (T-07) | Confirmed missing guard; runtime transition not reproduced | P3 | 88% |
| Frame-layer callback failure (T-08) | Partially confirmed: failed preparation clears prior accepted-frame tooltip registrations | P3 | 98% |
| Absolute zoom-floor equality (T-09) | Confirmed numerical defect | P3 | 98% |
| Cache eviction not recency-aware (R-01) | Confirmed; already owned by ICW-104 / duplicate ICW-305 | P2 | 99% |
| Settings-save failure can short-circuit shutdown (R-02) | Confirmed latent lifecycle failure | P2 | 96% |
| Unsupported/invalid settings overwritten with defaults (R-03) | Confirmed data-loss path | P2 | 99% |
| Value-sentinel migration of 96 (R-04) | Confirmed migration defect | P3 | 100% |
| Save only on close / fixed temp file (R-05) | Durability/concurrency risk, not an established requirement violation | P3 note | 88% |
| Order-dependent settings wrappers (R-06) | Confirmed API fragility; current initializer order is correct | P3 | 99% |
| Invalid UTF-8 source file (R-07) | Confirmed | P2 process/tooling risk | 100% |
| Live spatial query scans hot/publishing buffers (R-08) | Confirmed mechanism; existing benchmark already covers buffer states | P3 | 98% |
| Toolbar targets only primary view (R-09) | Confirmed current behavior; product target policy is open | P2 UX gap | 99% |
| Materialization failure immediately retries/redraws (N-05) | Confirmed self-sustaining retry candidate | P1 | 98% source-level |
| Render exception in one pane aborts later panes (N-04) | Confirmed | P1 | 99% |
| Camera changes during worker render do not immediately invalidate it (N-03) | Confirmed race window in source; visual occurrence unmeasured | P1 candidate | 97% source-level |
| Global resident version invalidates unrelated panes (N-09) | Confirmed | P2 | 99% |
| Tile-grid resize cache omits dimensions (N-07) | Confirmed | P2 | 99% |
| Secondary frame default layer plan says all layers visible (N-08) | Confirmed contract inconsistency | P2 | 99% |
| Unbounded viewport assignment parsing (N-11) | Confirmed resource-amplification hardening gap | P2 | 99% |
| Live history/metadata has no retention policy (N-10) | Confirmed absence of policy; correctness depends on product retention requirement | P2 risk | 97% |

**The most important work is not another interface extraction.** It is to make user-input and async lifecycle boundaries explicit: capture-loss cleanup, cumulative gesture classification, per-pane render invalidation, materialization failure policy, and durable settings migration. Several findings already have task owners; avoid duplicating them.

## 2. Audit basis and limits

I checked the uploaded findings against the current source areas: CanvasControl.xaml.cs, CanvasControl.Region.cs, CanvasControl.Annotations.cs, CanvasViewModel.cs, CameraTransform.cs, CanvasUserSettings.cs, MainWindow.xaml.cs, MainWindow.Panes.cs, MainWindow.Views.cs, MainWindow.LiveSimulation.cs, LiveSpatialIndexService.cs, BackgroundTileMaterializer.cs, CanvasFrame.cs, CanvasFrameIdentity.cs, RenderRequestTracker.cs, CoalescingAsyncAction.cs, and the relevant existing Core/Windows tests and benchmarks.

I also checked task ownership in active-tasks.md, task-tracker.md, and the relevant tickets. CI run 104 (47244896754) passed. That proves the current checked-in tree builds and existing tests pass on the runner; it does not prove that the timing-dependent scenarios in these audits are covered. The source fixed point is still 4c26ccc, so this report does not claim the older bugs have been fixed by documentation commits.

No local WPF application, Windows STA stress run, profiler, or timing benchmark was executed in this environment. Findings about ordering, state transitions, and unchecked arithmetic are static-source conclusions; perceived UI impact and performance magnitude need the deterministic tests listed below.

## 3. Round 4 findings — independent validation

### T-01 — Lost mouse capture leaves gesture state active

**Verdict: Confirmed. Severity P2. Confidence 97%.**

The control subscribes to ViewportHost.LostMouseCapture, but the handler only calls CancelRegionDrag(). Right-button anchor pan has a separate active state (_anchorPanOrigin), a DispatcherTimer, and a process-wide override cursor. The timer continues to pan while _anchorPanOrigin remains set. Losing capture does not call StopAnchorPan(). Left-drag state likewise has no common capture-loss reset. OnControlUnloaded stops timers and resets some state, but the cleanup is incomplete as a reusable input lifecycle contract.

This is not just a theoretical “mouse left the control” case: WPF documents LostMouseCapture as the event raised when capture is lost, and captured elements normally continue receiving input outside their bounds. The control has already chosen that event as its cleanup seam but only cleans one gesture class.

**Recommendation:** one idempotent cancellation path for left pan, right anchor-pan, region drag, and scrollbar drag. It should stop timers, clear origins/pointer flags, release capture if still owned, hide adorners, and restore the cursor only when this control owns the override. Test capture loss for every gesture, not only region drag.

### T-02 — Per-event movement threshold misclassifies cumulative drags as clicks

**Verdict: Confirmed. Severity P2. Confidence 99%.**

OnViewportMouseMove updates _lastPointerPosition on every move, then sets _pointerMovedDuringDrag only when a single event's delta exceeds two pixels. The camera pans for any nonzero delta. Therefore a drag delivered as repeated 1–2px events can move the camera over a large distance while the state remains “not moved”. Mouse-up then calls SelectAtViewportPoint, changing or clearing selection.

This is a direct mismatch between the movement policy and the state variable's semantics. Track total displacement from pointer-down (or transition once a cumulative drag threshold is crossed); do not compare adjacent event deltas after replacing the origin.

**Test:** synthesize 1px steps over 50px, release, and assert camera moved but selection and SelectionChanged remain unchanged.

### T-03 — Annotation ordering is paid before the retained-overlay fast path

**Verdict: Confirmed. Severity P2. Confidence 97% mechanism.**

UpdateAnnotationLayer filters frame.Items, orders by priority and ID, takes the limit, and materializes an array before checking layout and AreEquivalentAnnotationItems. The cache fast path therefore avoids WPF element mutation but does not avoid the filter/sort/allocation work. The cost is paid again on an identical frame publication.

The existing ICW-347 work bounds the number of retained WPF visuals/labels and has aggregate raster benchmark evidence. It does not establish that this pre-cache ranking cost is negligible on a large visible set.

**Recommendation:** key ranking by item-set identity/revision plus provider revision and selection policy; reuse the ranked set before doing another full sort. Preserve deterministic priority/ID ties. Add a focused Windows STA or extracted ranking benchmark at 1k/10k/100k inputs, measuring the second identical publication separately from the first. Extend ICW-347 rather than introducing another annotation subsystem.

### T-04 — Keyboard selection cycling can scan the whole scene

**Verdict: Confirmed mechanism. Severity P3. Confidence 95%.**

Without a selected region, CycleSelection uses source.SceneBounds, queries that entire extent, and walks the result to find the next and wrap candidates. For a scene-wide keyboard cycle, the query can return the full scene and the method performs a full pass on each keypress. The spatial index can accelerate narrower queries, so this is not a claim that every query is intrinsically O(total items); it is specifically the full-scene keyboard path.

**Recommendation:** define whether cycling is expected across all items or only visible/filtered items. If full-scene order is required, maintain a deterministic ordered view keyed by scene revision and selection region instead of recomputing center comparisons on every keypress. Measure before adding an index.

### T-05 — Annotation labels can clip and selected labels do not inherit selected z-order

**Verdict: Confirmed presentation risk. Severity P3. Confidence 92%.**

Labels are positioned at topLeft.Y - 22 without viewport-edge clamping or a flip strategy. The annotation layer clips to its bounds. Labels whose box is near the top edge can therefore be clipped. The box element receives SelectedAnnotationZIndex; its separate label panel does not receive the same z-index, so a later ordinary element can be above a selected label.

This is a usability issue, not a data correctness issue. Use measured label height rather than a fixed 22px offset, clamp/flip placement, and define whether a selected label shares the selected item's z-order.

### T-06 — Hit-testing chooses the first matching query result

**Verdict: Confirmed contract gap. Severity P3. Confidence 93%.**

SelectAtViewportPoint calls QueryPoint(...).FirstOrDefault(...). It does not rank overlapping hits by z-order, smallest area, priority, or distance. The outcome is therefore whatever order the source returns. The external audit is correct that the policy is implicit; the exact claim that an inner item is “impossible to select” depends on actual source ordering and overlapping geometry.

**Recommendation:** define a host-neutral hit-test ordering contract (e.g. visual z-order, then smallest containing area, then stable ID) or let the source own that policy explicitly. Add nested/overlapping-item tests.

### T-07 — Region projection can divide by a collapsed layer size

**Verdict: Confirmed guard gap; runtime scenario unproven. Severity P3. Confidence 88%.**

BeginRegionDrag correctly checks region and layer width/height before starting. However, ToWorld and ToScreen divide directly by the current RegionLayer.ActualWidth/Height. A resize/collapse between begin and move/end can invalidate the precondition. SpatialBounds rejects non-finite coordinates, so a zero dimension can surface as an input-handler exception.

The claim that regions must be clamped to scene bounds is not validated as a correctness defect: a host may intentionally request an ROI extending beyond the material. The contract needs to decide whether region selection is clipped, rejected, or allowed to extend outside the scene.

**Recommendation:** revalidate dimensions at every conversion and cancel the gesture cleanly when the layer becomes non-projectable. Add collapse/resize-during-drag STA coverage. Extend ICW-383.

### T-08 — Frame-layer callback failure

**Verdict: Partially confirmed. Severity P3. Confidence 98% source-level.**

The uploaded report's broad claim needs to be narrowed. Current PublishFrame treats FrameLayersPublishing as a preparation callback before accepted raster/view-model commit. It clears registered temporary item visuals and rethrows on failure. ICW-340 correctly defines this callback as preparation-only: arbitrary direct host visual mutations cannot be rolled back, and hosts must not perform them before successful publication (or must compensate themselves). The demo does not subscribe to this callback.

However, the catch calls ClearRegisteredItemVisuals(), which clears the control's entire registration set, not just registrations created by the failed callback. After a prior accepted frame with annotation visuals, those already accepted visuals remain in the annotation layer but their ToolTip associations are cleared. The existing Windows test ConsumerHost_LayerPreparationFailurePreservesAcceptedFrameAndCleansRegistrations verifies that a temporary visual is cleaned and the previous ViewModel item remains, but it does not publish a prior tooltip-bearing annotation and assert that its tooltip registration survives a failed next-frame preparation.

This is a narrower failure-state leak than the external audit describes. It is not exercised by the current demo callback path, but it affects the reusable consumer-host contract. Extend ICW-340 with a test that first publishes an annotation with a tooltip, then injects a preparation callback that registers a temporary visual and throws; assert the previously accepted visual and tooltip remain intact while the temporary registration is removed.

The separate N-04 finding—one pane's render failure aborting the remaining pane loop—is independently confirmed and remains important.

### T-09 — Zoom-floor scale equality uses an absolute tolerance

**Verdict: Confirmed numerical defect. Severity P3. Confidence 98%.**

ApplyZoomFloor treats X/Y scales as uniform when their absolute difference is at most 0.0001. At permitted small scales, this comparison is not scale-relative. For example, two values around 10^-5 can differ by an order of magnitude and still fall inside the absolute tolerance. The uniform branch then scales both axes by a common factor derived from the larger floor and can leave the other axis below its own minimum.

**Recommendation:** compare using a relative tolerance or remove the equality branch and compute the minimum uniform factor directly from both axis constraints. Add the uploaded 10x-near-10^-5 regression plus boundary tests around the branch threshold.

## 4. Round 3 findings — independent validation

### R-01 — Cache eviction is not recency-aware

**Confirmed; existing owner is ICW-104.** EvictForAdmission selects the first eligible resident in dictionary enumeration and keeps no last-used/recency field. A recent hit does not promote the entry. It is not justified to describe dictionary order as a stable FIFO contract; it is simply not an explicit recency policy. ICW-104 is To Do and ICW-305 is a duplicate/proposed record. Keep one owner; add deterministic access-order tests there.

### R-02 — A settings-save exception can skip shutdown disposal

**Confirmed latent lifecycle risk; extend ICW-029.** OnClosedAsync calls SaveSettings() before stopping timers, cancellation, render drain, generation-gate wait, and disposal. SaveSettings builds the object before entering its IO/auth catch and performs a cast of each selector's SelectedItem to int. It also only repairs a subset of setting fields in its invalid-settings fallback. If construction or validation still throws (including CanvasUserSettingsStore.Save rejecting an invalid settings object), the outer async event helper catches the error but the rest of shutdown is skipped.

The current slider ranges mostly align with the validator, so this is latent rather than a routinely triggered path. Shutdown must not depend on settings serialization succeeding: isolate save errors and make teardown run in a finally-owned path.

There is also a related, already-tracked ICW-029 close-lifetime risk: the WPF Closed handler starts SafeAsyncEventHandler.Handle, which is async void, while App.xaml does not override ShutdownMode. WPF defaults to OnLastWindowClose and implicitly calls Shutdown when the last window closes. The source therefore does not establish that the asynchronous cleanup continuation completes before application shutdown; verify that with a blocked-render Windows STA close test rather than claiming a reproduced shutdown failure.

### R-03 — Invalid/newer-version settings can be silently replaced by defaults

**Confirmed data-loss path. Severity P2. Confidence 99%.**

CanvasUserSettingsStore.Load returns defaults for version mismatch, invalid fields, unsupported object shape, incompatible material width, and selected parse/read errors. The application then saves current settings on close to the same path. A newer-version settings file opened by an older build can therefore be interpreted as defaults and overwritten when the user closes the app. A malformed or invalid file can likewise be replaced without preserving the original.

**Recommendation:** distinguish “no settings file” from “settings rejected”. Preserve the original file (backup/quarantine or read-only recovery mode), surface the recovery state, and do not persist defaults over an unrecognized schema without an explicit policy. Add tests that load an unsupported higher version and verify the bytes remain recoverable after application close.

### R-04 — The 96 migration sentinel corrupts a legitimate value

**Confirmed. Severity P3. Confidence 100%.**

The settings schema permits MinimumSparseTilePixelSize=96, but Load unconditionally rewrites that value to the new default of zero. The migration is keyed on a value, not on a schema version or explicit migration marker. A user who deliberately chooses 96 cannot round-trip that choice.

**Recommendation:** move the migration to a versioned schema transition. Add tests for legacy-version 96 migration and current-version 96 preservation.

### R-05 — Save-at-close durability and fixed temporary path

**Risk, not confirmed defect.** The current requirement asks that settings be saved on close; absence of continuous autosave is not itself a requirement failure. A fixed .tmp path can collide across two app instances, but I found no evidence of a single-instance guard or a demonstrated concurrent writer. Treat autosave and cross-process serialization as product/durability questions, not established bugs.

### R-06 — Settings wrapper init accessors depend on initializer order

**Confirmed API fragility; low immediate impact.** Wrapper properties such as TileColumns update a nested Simulation record. A later Simulation = ... assignment replaces those earlier updates. The current production SaveSettings initializer correctly assigns Simulation first, so the external report does not establish a current misconfiguration. Prefer one canonical settings representation or add a constructor/factory that avoids order-dependent init setters.

### R-07 — MainWindow.xaml.cs is not valid UTF-8

**Confirmed. Severity P2 process/tooling risk. Confidence 100%.**

The Git blob for src/InfiniteCanvas.App/MainWindow.xaml.cs fails UTF-8 decoding at byte offset 43,607 with byte 0xB7. The repo has no .editorconfig or .gitattributes. Roslyn's source-text reader attempts UTF-8 and has fallback behavior that can use the machine ANSI code page, then CP1252/Latin1. This makes tool/compiler interpretation dependent on decoding environment and breaks strict UTF-8 tooling.

**Recommendation:** normalize the file to UTF-8 (preferably UTF-8 without BOM consistently), add charset = utf-8 policy, and add a CI quality gate that scans tracked text files for valid UTF-8. Do not infer that the rest of the repository has a mixed-BOM defect without a full byte scan; the direct proven issue is this file.

### R-08 — LiveSpatialIndexService queries scan Hot and Publishing buffers

**Confirmed mechanism; benchmark already exists.** The query path asks the snapshot index, then filters PublishingItems and HotItems and copies results into an array. Cost therefore scales with those buffers as they grow. Importantly, the repo already has LiveSpatialQueryBenchmarks covering SnapshotOnly, Hot, and Publishing states (100k snapshot plus 1k buffered items). The external audit's suggested benchmark is not wholly missing. Extend it only if current buffer limits/multi-pane load exceed the existing parameter matrix. The data path appears correct; classify this as a measurement/aggregation concern, not a correctness bug.

### R-09 — Toolbar zoom/fit is primary-view-only

**Confirmed current behavior.** The top-level zoom preset, custom zoom, fit, and clamp helpers use CanvasSurface / _camera; they do not select a focused pane. This is consistent with a single global toolbar but becomes ambiguous now that map panes have independent cameras. The requirement “toolbar acts on active view” is a product policy, not established from the current UI contract. Extend ICW-383's host target/focus semantics, or keep/document the toolbar as primary-only. Do not bolt on an implicit keyboard-focus heuristic without defining it.

## 5. Previous agent findings revalidated

The round-3 upload also summarizes earlier agent findings A-01, A-07, N-02, N-03, N-04, N-06, N-07, N-08, N-09, N-10, and N-11. Current source still supports the following:

| Finding | Result | Current owner / disposition |
|---|---|---|
| A-01 Follow Live is bound only on primary | Confirmed | ICW-387 |
| A-07 selector displays integer values with a separate “View” label | Confirmed | ICW-387 |
| N-02 explicit pause re-arms idle resume | Confirmed | ICW-387 / ICW-379 |
| N-03 camera changes during worker render do not advance request epoch | Confirmed race candidate; no repro yet | ICW-078 acceptance revisit; ICW-382 / ICW-386 |
| N-04 one pane failure aborts later panes | Confirmed | ICW-385 / ICW-386 |
| N-05 failure callback increments resident version and schedules a retry | Confirmed, high-priority | New ICW-392 |
| N-06 keyboard selection can pan without pausing Follow Live | Confirmed | ICW-387 |
| N-07 tile-grid cache key omits output width/height | Confirmed | Existing tile-grid/viewport work; include in ICW-384 / host matrix |
| N-08 secondary frame default plan marks every layer visible | Confirmed | ICW-384 / ICW-385 |
| N-09 global resident version invalidates unrelated panes | Confirmed | ICW-382 / ICW-385 |
| N-10 live tile/report metadata grows without an explicit retention policy | Confirmed absence of policy; may be intentional | Product decision required |
| N-11 persisted assignment count bypasses ViewCount clamp | Confirmed | New ICW-391 |

### N-05 detail — materialization failure can self-sustain retry

The render call passes OnBackgroundTileMaterializationFailed as onFailed. That handler calls OnBackgroundTileMaterialized, which increments _residentVersion and queues RequestRenderAsync. The pane frame-state key includes that global version. When the render repeats, the same missing tile is requested again. The materializer releases the failed in-flight reservation, so another request for the same key can be admitted. For a persistent provider error, this is a retry/redraw loop with no per-key backoff or terminal failure state. Failure is also treated as a “resident content changed” invalidation.

**Fix policy:** separate success, transient failure, permanent failure, cancellation, and admission rejection. Only a successful new resident payload should advance content revision. Retry transient errors under a bounded per-key policy (attempt budget, backoff, reset on source revision/new request); permanent failures should render an error/placeholder state without immediate requeue.

## 6. Additional cross-cutting architecture observations

### Input should be one per-control gesture state machine

The current fields encode a state machine implicitly across _lastPointerPosition, _pointerMovedDuringDrag, _anchorPanOrigin, _anchorPanPointer, _regionStart, _editingCorner, _scrollbarDragAxis, capture ownership, timers, and Mouse.OverrideCursor. The two confirmed pointer bugs are related: cleanup and gesture classification are split across handlers. A small private state object or explicit gesture enum with one cancellation transition is a better deep module than a public IInputHandler class hierarchy. User had deferred that broader extraction under ICW-313; do not reopen it just to fix these bugs.

### Render invalidation should be a pane-scoped publication contract

Current orchestration queues a redraw on the coalescer but increments the render sequence only when the next RenderFrameAsync begins. That leaves a window where a frame captured before input can still pass its stale check. Meanwhile the resident-version integer is global, so an unrelated tile completion invalidates every pane. A future immutable per-pane render context should capture camera/source/layer identity and have a pane-scoped request epoch advanced at the input/invalidating event boundary. This is a coherent ICW-382/385 direction, not a reason to create another scheduler.

### Annotation ranking is its own measurable module

The WPF overlay retains the visual elements, but the ranking/sorting pipeline is still executed on each accepted frame before the retention check. Extract a small pure ranking function only if it can own stable ordering, tie semantics, provider revision, and cache key. Benchmark and test it before creating an additional interface.

### Settings need an explicit schema-recovery contract

A versioned settings file has two separate responsibilities: parse/migrate supported versions and preserve data when a future or corrupt version is encountered. “Return defaults” is appropriate for first run; it is not safe as an indistinguishable result for both first run and rejected schema. Parse result should carry status/recovery information, and writes should be blocked until the user/host resolves that status.

### Avoid premature abstraction

The reusable Core/Controls/Rendering boundaries are not disproven by these findings. Fix the behavior at the narrow owner:
- Pointer gesture semantics in CanvasControl.
- Ranking/cache in annotation overlay owner.
- Retry policy at the materializer/request boundary.
- Pane request epochs in render context/invalidation owner.
- Settings migration in the settings store.
- Current eviction policy in ICW-104.

Do not introduce generic plugin registries, broad input-handler hierarchies, or service wrappers that merely forward calls.

## 7. CI, security, and agentic-development gates

### CI

Latest main is 4f2e7d5d2f5e59b319917b5069221670e6199997. Workflow run 104 (47244896754) completed successfully. The recent audit/ticket/trackers-only commits also passed. No active CI failure was found to repair. The concrete CI improvement from this round is a tracked-text UTF-8 validation gate, not a change to build/test scheduling.

### Security

No new exploitable vulnerability was established in this review. The most credible input-hardening item is the unbounded ViewportAssignments persisted string: it can request far more panes than the clamped ViewCount. Treat settings as untrusted input and apply count/length limits before Split and before constructing controls/buffers.

### Agentic-development tests worth adding

Prefer deterministic behavior tests over source-text checks:
1. Input state machine: inject LostMouseCapture during left/right/region/scrollbar drag; verify timer/cursor/capture/selection state.
2. Render invalidation: block worker after camera capture, mutate camera, then release; assert the stale frame cannot publish.
3. Materializer: force repeated transient and permanent failures; verify bounded retries, no global resident revision bump on failure, and unrelated panes do not rerender.
4. Settings: unsupported version, malformed JSON, invalid assignment count, current-version 96, legacy-version 96, and save failure during shutdown.
5. Annotation ranking: first render vs identical second render; verify ranking work is skipped on the second publication.
6. Region: resize/collapse layer during drag; test explicit out-of-scene policy once defined.
7. Multi-pane: one pane fault does not suppress later pane publication; secondary layer plans reflect actual visibility; successful tile materialization invalidates only panes whose source/interest includes the key.

CI can keep fast static gates in its current job and run heavier WPF STA/runtime stress and performance profiling in a controlled Windows lane. Do not gate shared CI on noisy wall-clock numbers.

## 8. Task disposition

**Create new owners:**
- ICW-390 — pointer capture loss and cumulative drag classification (T-01/T-02).
- ICW-391 — settings schema preservation, migration, and bounded viewport assignments (R-03/R-04/N-11).
- ICW-392 — bounded materialization retry and success/failure invalidation semantics (N-05).
- ICW-393 — scale-relative zoom-floor policy (T-09).

**Extend existing owners rather than duplicating:**
- ICW-347: annotation pre-cache ranking/sort path (T-03).
- ICW-383: region projection guard/policy and active-pane toolbar target policy (T-07/R-09).
- ICW-386: valid UTF-8 gate and deterministic input/render tests (R-07/N-03).
- ICW-029: make settings-save failure unable to skip teardown (R-02), and prove async WPF close lifecycle.
- ICW-104: recency-aware eviction (R-01); ICW-305 is redundant.
- ICW-387/379: Follow Live pause/play, per-pane state, keyboard navigation.
- ICW-382/385: per-pane render invalidation and isolated fault handling; secondary layer metadata and global resident invalidation.
- ICW-340: keep the preparation-only callback contract; T-08 is not a new finding.
- ICW-P0-TRANSACTIONAL-REGEN: still owns destructive regeneration / rollback (N-01).

## 9. Assumptions and open questions

1. **Pane target policy:** Should toolbar zoom/fit act on the primary pane, focused pane, or a user-selected target? Current behavior is primary-only; no policy was inferred.
2. **Region policy:** Are ROIs allowed outside scene bounds, clipped, or rejected? Only zero-size projection is an input robustness gap.
3. **Hit-test order:** Should overlapping selection prefer visual z-order, smallest bounds, severity/priority, or source-defined ordering?
4. **Failure classes:** Which tile provider errors are transient vs permanent? Retry/backoff requires that classification.
5. **Live retention:** Is infinite inspection history intentional, or should tiles/reports/spatial history be windowed/archived?
6. **Settings recovery:** Should unsupported settings open read-only, preserve a backup and run defaults, or prompt the user? Silent overwrite is not safe.
7. **Runtime validation:** No Windows STA interaction, stress, or profiler session was run for this audit. The listed deterministic tests are the acceptance gate before changing severity based on user-visible frequency.

## 10. Source ledger

All source links below point at the unchanged application/test fixed point 4c26ccc6365cd84387e02ddaf8e69f2c87d23244 so the evidence stays reproducible.

- [CanvasControl input and capture lifecycle](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.Controls/CanvasControl.xaml.cs#L410-L616)
- [Region projection, commit, and selection cycle](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.Controls/CanvasControl.Region.cs#L14-L143)
- [Annotation ranking, cache check, and label placement](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.Controls/CanvasControl.Annotations.cs#L25-L270)
- [Zoom-floor branch](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.ViewModels/CanvasViewModel.cs#L169-L195)
- [Camera pan/zoom arithmetic](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.Core/CameraTransform.cs#L55-L124)
- [Settings validation, load/migration/save](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.Core/CanvasUserSettings.cs#L105-L215)
- [Per-pane render and materializer callback paths](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.xaml.cs#L483-L725)
- [Tile-grid redraw cache key](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.xaml.cs#L852-L920)
- [Secondary frame construction and default layer plan](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.Controls/CanvasFrame.cs#L95-L130)
- [First-eligible cache eviction](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.Rendering/BackgroundTileMaterializer.cs#L401-L418)
- [Live buffer query path](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.Spatial/LiveSpatialIndexService.cs#L44-L122)
- [Multi-pane source selection and assignment restore](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/src/InfiniteCanvas.App/MainWindow.Views.cs#L19-L87)
- [Current tile-grid and callback failure tests](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/tests/InfiniteCanvas.Windows.Tests/CanvasControlConsumerHostTests.cs#L225-L290)
- [Existing LiveSpatialQuery benchmark](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/4c26ccc6365cd84387e02ddaf8e69f2c87d23244/benchmarks/InfiniteCanvas.Benchmarks/LiveSpatialQueryBenchmarks.cs)


## 11. External framework references

- [WPF UIElement.LostMouseCapture](https://learn.microsoft.com/en-us/dotnet/api/system.windows.uielement.lostmousecapture?view=windowsdesktop-10.0): specifies that the event occurs when the element loses mouse capture and that the event bubbles. Used only to validate the framework semantics behind T-01; repository evidence establishes that only region drag is currently canceled.
- [WPF Application.ShutdownMode](https://learn.microsoft.com/en-us/dotnet/api/system.windows.application.shutdownmode?view=windowsdesktop-10.0): documents OnLastWindowClose as the default and states that WPF implicitly calls Shutdown when the last window closes. This supports the ICW-029 test requirement but does not by itself prove that a particular async continuation will be lost.
- [Roslyn EncodedStringText](https://source.dot.net/Roslyn.Diagnostics.Analyzers/src/roslyn/src/Compilers/Core/Portable/EncodedStringText.cs.html): documents fallback encoding selection after UTF-8 fails (OS ANSI code page, then CP1252, then Latin1). This supports the toolchain-portability risk from the invalid byte in MainWindow.xaml.cs.
