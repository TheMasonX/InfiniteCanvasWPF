# InfiniteCanvasWPF — Independent Audit Round 3

- **Repository:** `TheMasonX/InfiniteCanvasWPF`
- **Pre-audit docs HEAD:** `54d0491ceaf21ba725023d613999db5b56a6f3b4` (before this round’s task-record reconciliation)
- **Application/source fixed point:** `6ffec788c20d078d2ae398caf54f1ed70104425e`
- **Date:** 2026-12-04 21:55:00 America/Chicago
- **Audit ID (SHA-256 of canonical audit identity):** `89af476aab205e785742afef57a5b2081be283ee186048d39e69d89ef4bf898a`
- **Inputs reviewed:** external Round 2 audit; previous compositor/hit-testing audit; existing external validation and architecture audits; current source, focused tests, task records, and CI.
- **Method:** source-level re-review pinned to the application fixed point; trace prior findings into current code and tests; verify relevant owners in the task tracker; inspect Actions run for the documentation correction commit.
- **Execution limits:** no local build, test, WPF visual run, profiler, or benchmark was performed. CI is used as build/test evidence. UI-visible effects and performance impacts are not claimed as runtime-reproduced.

---

## 1. Executive summary

The audit archive is now complete for the reports currently supplied in this conversation: the uploaded external Round 2 report and the previous compositor/hit-testing report are committed under `docs/audits`. The older external-agent audits were already present in that directory. This round also corrects the ICW-340 agent guidance, adds the ICW-384 visibility regression requirement, reopens ICW-391 for missing nested-v1 coverage, and synchronizes both task trackers. No application source was changed.

The current source has a more important issue than the remaining report-volume or partial-class concerns: **the independent annotation visibility flags are not consistently honoured by the reusable control.** In labels-only mode, the provider stays enabled and returns an outline-style visual; the control always assigns an outline stroke. The app raster hides the annotation boxes, but the WPF annotation overlay can still draw them. `CanvasLayerPlan` already carries separate `Annotations` and `Labels` visibility, but `UpdateAnnotationLayer` does not consume those flags.

The previous audit's main correctness findings remain open: annotation-provider callbacks can fail after frame identity/hit-test state is advanced but before raster and view-model commit; defect patches use a pixel-top-left sampling coordinate while background tiles use pixel centers; and repeated input changes can cause each completed render to be discarded. The nested version-1 settings migration finding is also confirmed. Live-mode growth is confirmed and is more concerning than a simple memory leak: the live spatial index periodically rebuilds an index over all retained history, so cumulative build work grows quadratically with stream length if full history is never bounded or segmented.

No P0 finding was identified. The top actions are to fix and behavior-test layer visibility, make frame publication robust against provider failure, correct pixel-center sampling, decide the live-history retention/index strategy, and make the coordinator tests deterministic. A second CI run also timed out waiting for a materializer callback; the current source exposes a separate same-key completion-handoff window that can suppress the original request's callback. That mechanism is source-backed, but the CI failure's exact interleaving was not captured. Several external Round 2 statements are narrowed below rather than copied forward unchanged.

### Finding register

| ID | Finding | Priority | Confidence | Provenance |
|---|---|---:|---:|---|
| R3-F01 | Labels-only mode can still render annotation box outlines; layer-plan visibility is not enforced by the WPF overlay | P2 | 99% source-level | Net-new / extension |
| R3-F02 | Annotation visual-provider exception can leave frame identity, hit-test frame, overlays, raster, and view model from different frames | P2 | 99% mechanism | Corroboration / extension |
| R3-F03 | Defect patch samples pixel top-left, inconsistent with pixel-center raster coverage | P2 | 99% | Corroboration |
| R3-F04 | Stale render rejection can leave the last raster frozen while input continuously changes | P2 | 99% mechanism; 80% conditional impact | Corroboration |
| R3-F05 | Nested version-1 settings skip the 96-to-zero migration | P3 | 99% | Corroboration; ticket status correction needed |
| R3-F06 | Unbounded live history plus full-history index rebuild creates unbounded memory and quadratic cumulative indexing work | P2 conditional on long-running acquisition | 99% mechanism; 80% operational impact | Extension of external N-2 |
| R3-F07 | Accepted-frame hit testing scans every visible item on each click | P3 | 100% mechanism; impact unmeasured | Corroboration |
| R3-F08 | Annotation brush caches retain every unique provider colour for the control lifetime | P3 | 100% mechanism; 75% impact | Net-new |
| R3-F09 | Live catch-up stages rows in an unbounded loop before publication | P3 | 100% mechanism; 80% conditional impact | Corroboration |
| R3-F10 | Viewport-interest aggregation rebuilds combined sets and priority maps on every pane update | P3 / measure | 100% mechanism; impact unmeasured | Corroboration |
| R3-F11 | Coalescer can strand a request in the gap between worker exit and task completion | P2 | 95% mechanism; rare timing window | Revalidated prior finding; corrects a historical “confirmed clean” audit |
| R3-F12 | Duplicate-key coordinator test assumes an immediate factory is still active when counters are read | P3 (test reliability) | 99% | CI failure / test-design issue; existing owner ICW-386 |
| R3-F13 | Same-key materializer request can replace attempt identity after coordinator retirement but before completion dispatch, suppressing the earlier caller callback | P2 | 99% mechanism; 70% attribution of CI timeout | Source-level race; existing owner ICW-076 + ICW-386 |

---

## 2. Findings

### R3-F01 — Labels-only mode can still draw annotation box outlines

**Priority:** P2
**Confidence:** 99% source-level
**Provenance:** Net-new; extends the layer-visibility contract in ICW-384.

`MainWindow.CreateLayerPlan` publishes separate visibility entries for `CanvasLayerKind.Annotations` and `CanvasLayerKind.Labels`. The raster path also receives `showAnnotationBoxes: _annotationDisplayOptions.ShowBoxes`. However, the WPF annotation overlay is driven separately:

1. `SampleAnnotationVisualProvider.IsEnabled` is true when either labels or boxes are enabled.
2. When labels are enabled and boxes are disabled, `GetVisual` returns `CanvasItemFillMode.Outline`.
3. `CanvasControl.UpdateAnnotationLayer` always assigns `state.Outline.Stroke` and `state.Outline.StrokeThickness`; `Outline` only makes the fill transparent. It does not suppress the stroke.
4. `UpdateAnnotationLayer` does not check `frame.LayerPlan.IsVisible(CanvasLayerKind.Annotations)` or `Labels` before composing the WPF visual and label.

Consequently, labels-only mode can keep WPF annotation rectangles visible even while the raster annotation-box layer is disabled. An external host can also set `Labels=false` in the plan while its provider still returns labels; the control does not enforce that plan entry either. This contradicts the intended separation of box and label visibility and means the layer plan is not the effective visibility authority for this path.

**Recommendation:** make visibility explicit in the neutral presentation contract or have `UpdateAnnotationLayer` apply the frame's annotation/label flags independently. Do not infer “hide shape” from `FillMode.Outline`, because that value means a visible outline. Add a Windows STA regression with labels enabled / boxes disabled, and a consumer-host test where `LayerPlan.Annotations=false` and `LayerPlan.Labels=true`. Assert a label remains and no annotation rectangle is drawn. Add the inverse case as well.

**Existing owner:** ICW-384 (In Progress). No duplicate ticket is needed.

Sources:
- [SampleAnnotationVisualProvider](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.Rendering/AnnotationLabelProvider.cs#L122-L173)
- [CanvasControl.UpdateAnnotationLayer](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.Controls/CanvasControl.Annotations.cs#L80-L202)
- [CanvasControl brush/stroke application](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.Controls/CanvasControl.Annotations.cs#L141-L166)
- [App layer plan](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.App/MainWindow.xaml.cs#L898-L910)
- [Existing provider visibility tests](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/tests/InfiniteCanvas.Windows.Tests/CanvasControlConsumerHostTests.cs#L135-L163)

### R3-F02 — Annotation-provider failure can split the accepted frame

**Priority:** P2
**Confidence:** 99% for the state-ordering mechanism
**Provenance:** Corroboration and extension of the previous audit and ICW-340.

`CanvasControl.PublishFrame` correctly invokes `FrameLayersPublishing` as a preparation callback before assigning `_lastPublishedIdentity` and `_hitTestFrame`. This is an important correction to stale task guidance that says the control commits freshness state before that callback.

The later annotation stage is different. After the preparation callback succeeds, `PublishFrame` assigns `_lastPublishedIdentity` and `_hitTestFrame`, clears item registrations, updates shell/region/selection state, and calls `UpdateAnnotationLayer(frame)`. That method invokes host-supplied code (`CanProvide`, `GetSeverity`, `GetPriority`, and `GetVisual`) while filtering and composing items. Only after it returns does `PublishFrame` set `_frameImage.Source` and call `ViewModel.ApplyFrame`.

If any provider method throws, the control has already moved its accepted identity and hit-test frame to the new frame, and the overlay may be partly mutated, while the displayed raster and view-model item state can still describe the previous frame. The public provider contract does not state that these callbacks are non-throwing, nor does the control isolate their output before publication.

There is a second, narrower callback cleanup issue already identified in the external validation report: the `FrameLayersPublishing` catch calls `ClearRegisteredItemVisuals`, which can clear tooltip registrations from the previously accepted frame as well as temporary registrations associated with the failed preparation callback. Existing test coverage needs to preserve old accepted tooltip registrations while cleaning temporary ones.

**Recommendation:** build and validate a complete annotation presentation snapshot before mutating accepted control state. Then commit identity, hit-test data, raster, view model, and overlay state as one controlled operation. If WPF visual mutation itself can throw, stage or compensate it explicitly. Add failure-injection tests for each provider callback and for a failed `FrameLayersPublishing` callback after an earlier tooltip-bearing frame.

**Existing owner:** ICW-340 (In Progress, P0). Extend its test contract; do not create another task.

Sources:
- [CanvasControl.PublishFrame](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.Controls/CanvasControl.xaml.cs#L241-L300)
- [Provider calls and visual mutation](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.Controls/CanvasControl.Annotations.cs#L80-L202)
- [ICW-340 task](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/54d0491ceaf21ba725023d613999db5b56a6f3b4/docs/tasks/tickets/ICW-340-atomic-material-layer-plan-publication.md)

### R3-F03 — Defect patch sampling uses pixel top-left rather than pixel center

**Priority:** P2
**Confidence:** 99%
**Provenance:** Corroboration; ICW-321 does not own this behavior.

`DrawResidentTile` uses a pixel-center convention: coverage boundaries are derived using `ceil(edge - 0.5)`, and source sampling uses `x + 0.5` / `y + 0.5`. `DrawDefectPatch` instead rasterizes a floor/ceil coverage rectangle and samples world coordinates using `(x - OffsetX) / ScaleX` and `(y - OffsetY) / ScaleY`, which maps to the screen pixel's top-left corner.

With a fractional camera offset, a pixel can be covered because its center lies within the defect patch while its top-left sample lies outside the half-open defect-pixel bounds. `TryGetDefectValue` then returns false and the underlying current value is retained. This creates an edge-sampling inconsistency for translated patches.

**Recommendation:** use one shared world-coordinate-at-pixel-center helper for both background and defect sampling. Add a byte-exact renderer regression with fractional X/Y offsets, anisotropic scale, and a defect patch boundary passing through a pixel.

**Ownership:** ICW-321 only removed the dead GDI+ LockBits read. Keep this as a separate sampling acceptance criterion under the relevant renderer/quality task; do not mark ICW-321 as the fix.

Sources:
- [Background tile pixel-center convention](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.Rendering/ZeroCopyBitmapFactory.Windows.cs#L315-L386)
- [Defect patch sampling](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.Rendering/ZeroCopyBitmapFactory.Windows.cs#L834-L867)
- [Half-open defect bounds](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.Rendering/SampleImageTile.cs#L1012-L1040)

### R3-F04 — Stale render rejection can leave the raster visually frozen during continuous input

**Priority:** P2
**Confidence:** 99% for the rejection mechanism; 80% for user-visible impact under sustained churn
**Provenance:** Corroboration.

After the worker completes, `RenderFrameAsync` returns without publishing if a newer render request exists, the pane/source is no longer current, the pane is hidden, or the camera/viewport/source identity changed during the worker. These guards prevent stale frames from overwriting newer state. However, the old accepted raster remains displayed while the new frame is discarded. If input changes faster than a full render can finish, successive renders can all be rejected; the raster catches up only after a render is allowed to complete against a sufficiently stable camera and source.

The source establishes the possibility, not the duration or frequency in real use. This is not a recommendation to publish semantically stale source content without checks.

**Recommendation:** add a deterministic worker barrier test that changes the camera before each completion. Define a presentation policy that keeps the last raster visually responsive while a newer frame is pending (for example a temporary transform of the last accepted raster), or prove the coalescer guarantees a final latest-state render under continuous input. Preserve source-session and semantic identity checks.

**Existing owners:** ICW-382 and ICW-386.

Source:
- [Render completion and stale-frame guards](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.App/MainWindow.xaml.cs#L773-L797)

### R3-F05 — Nested version-1 settings bypass the legacy pixel-size migration

**Priority:** P3
**Confidence:** 99%
**Provenance:** Corroboration; incomplete closure evidence in ICW-391.

Current `LoadForEditing` applies the `96`-to-default migration only in the flat version-1 branch. If the JSON contains the historical nested `DemoSimulation` / `Display` shape, it takes a separate branch and advances `Version` to the current schema without applying that migration.

This is not a hypothetical schema shape: the historical version-1 `Save` method wrote `{ Version, Display, DemoSimulation }`, and that version's `CanvasUserSettings` contains both `LegacyDefaultMinimumSparseTilePixelSize = 96` and the property. The current migration therefore misses files produced by the old application itself. The current test fixture covers only a flat version-1 record; the Done ticket's implementation evidence explicitly says to keep flat and nested version-1 coverage, but the nested case is absent.

**Recommendation:** reopen ICW-391 and add a fixture produced from the historical nested version-1 layout with `Display.MinimumSparseTilePixelSize = 96`. Assert it migrates exactly once to the current default, while a current-version nested record deliberately set to `96` remains `96`.

**Existing owner:** ICW-391. Reopen rather than creating a duplicate migration task.

Sources:
- [Current nested/flat migration branches](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.Core/CanvasUserSettings.cs#L168-L205)
- [Current flat-only migration test](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/tests/InfiniteCanvas.Tests/CanvasUserSettingsTests.cs#L255-L269)
- [Historical version-1 save shape](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/99bdf4b8cbf6662465359f1ef6ba9baccc7bad72/src/InfiniteCanvas.Core/CanvasUserSettings.cs#L25-L35) and [historical version-1 nested save shape](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/99bdf4b8cbf6662465359f1ef6ba9baccc7bad72/src/InfiniteCanvas.Core/CanvasUserSettings.cs#L141-L214) (historical source; schema v1)

### R3-F06 — Live history retention and periodic full-index rebuild compound over time

**Priority:** P2 if used for long-running acquisition; otherwise an explicit demo limitation
**Confidence:** 99% for the data-structure behavior; 80% for operational impact without a stated retention target
**Provenance:** Extension of external Round 2 N-2.

Live append only grows `_tiles`, `_tileBoundsById`, `_backgroundTileSource`, `_materialReports`, `_spatialIndex`, and the arriving-defect flow. No pruning, archive, or rolling-window boundary is visible in the append path. The spatial index keeps a hot set and periodically merges all previously snapshotted items with the current publishing batch, then rebuilds the index over the entire merged collection. The app requests that full rebuild after each 4,096 newly indexed defects.

The cost is greater than “one O(N) rebuild every 4,096 records.” For M full batches, the total records presented to the builder are proportional to `4096 * (1 + 2 + ... + M)`, i.e. quadratic in the number of batches if all history remains resident. Rebuild runs off-thread, so this is not direct UI-thread blocking, but CPU and retained memory grow with session duration. A concurrent publish attempt can also return early while another publish is active; queries still include publishing/hot items, so this is delayed compaction rather than evidence of lost query data.

**Recommendation:** decide whether live mode is a bounded demo or intended for hours/days of inspection. If all historical queries are required, use immutable index segments with periodic compaction rather than rebuilding one monolithic index every 4,096 additions. If only recent history is required, define a retention/window policy across all scene-owned collections, not only the index. Benchmark cumulative build work and resident memory with a multi-hour-equivalent fixture before choosing thresholds.

**Existing owners:** ICW-368 (live batch invariants), ICW-386 (deterministic/performance evidence), and ADR-0003. This is not a new ticket.

Sources:
- [Live row staging and append-only publication](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.App/MainWindow.LiveSimulation.cs#L36-L105)
- [Live spatial index merge and complete rebuild](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.Spatial/LiveSpatialIndexService.cs#L58-L116)

### R3-F07 — Accepted-frame hit testing is O(N visible items) per click

**Priority:** P3 / profile before changing
**Confidence:** 100% for complexity; impact depends on visible-item count and click frequency.

The current accepted-frame hit tester iterates `frame.Items`, projects every candidate rectangle, and computes tie-break distances. This is correct in that it uses the accepted frame rather than querying a potentially newer source snapshot, and it has deterministic box-distance / center-distance / ordinal-ID resolution. It also makes the UI-thread click path linear in the number of items in that accepted frame.

**Recommendation:** benchmark 1k / 10k / 100k visible items. If material, build an immutable frame-associated spatial candidate index or use a screen-space grid. Do not reintroduce a live-source query unless its identity is proven to match the accepted frame.

**Existing owner:** ICW-394, with ICW-347 as the broader query/index workstream.

Source:
- [Accepted-frame hit test](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.Controls/CanvasControl.Annotations.cs#L31-L78)

### R3-F08 — Annotation brush caches retain every encountered colour

**Priority:** P3
**Confidence:** 100% for unbounded retention; 75% practical impact for high-cardinality providers
**Provenance:** Net-new.

`CanvasControl` caches outline brushes by RGBA and fill brushes by `(FillMode, RGBA)`. Cache misses create frozen brushes and add them to dictionaries. Neither `ClearAnnotationLayer` nor provider replacement clears or bounds these dictionaries. Overlay-state pooling is capped at 256 detached states, but brush caches have no corresponding limit.

The built-in sample provider currently draws from a finite class palette, so this is not a demonstrated default-demo leak. The reusable control accepts a host-supplied visual provider whose colour output is not restricted to that palette; a long-lived host that produces many distinct per-item/per-revision colours can retain every brush until the control is collected.

**Recommendation:** either document a bounded palette requirement for providers or add a bounded cache / cache reset tied to provider revision. Avoid rebuilding the cache every frame; choose an approach with a small deterministic test that exercises many unique colours and confirms the retained cache cannot grow without bound.

**Existing owner:** ICW-384 is the appropriate external-provider boundary; consider linking the narrower pooling work in ICW-054 if it remains active.

Source:
- [Brush cache fields and lifetime](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.Controls/CanvasControl.Annotations.cs#L10-L24)
- [Brush creation and unbounded dictionary insertion](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.Controls/CanvasControl.Annotations.cs#L316-L352)

### R3-F09 — Live catch-up is unbounded within one generation-gate turn

**Priority:** P3
**Confidence:** 100% for loop shape; 80% impact after a long stall or large accumulated backlog
**Provenance:** Corroboration.

`AppendLiveRowsAsync` stages rows in a `while (previous.Bounds.Bottom < bottom)` loop until the target bottom has been generated. It then synchronously appends all staged rows, updates the sources and reports, and emits revision notifications. There is no row or elapsed-time budget for one invocation. The transaction boundary is useful: rows are staged before commit, and `_pendingRows` is decremented only after publication, so a failed or canceled staging pass does not discard accumulated travel.

**Recommendation:** preserve staging semantics but cap the generation/publication budget per turn. Carry remaining travel forward and schedule another bounded turn. Add a large-backlog test that proves UI dispatch returns between batches and that cancellation/failure preserves pending travel.

**Existing owner:** ICW-368. Keep the important transaction behavior; do not “fix” this by publishing partially staged rows.

Source:
- [Live catch-up loop and staged commit](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.App/MainWindow.LiveSimulation.cs#L43-L75)

### R3-F10 — Viewport-interest updates rebuild aggregate collections

**Priority:** P3 / profile before refactoring
**Confidence:** 100% for behavior; practical impact unmeasured.

Every registry update walks all currently registered views, unions their visible/prefetch sets, and reconstructs a priority dictionary before publishing the combined set and cache pins. `RenderFrameAsync` publishes interest for each pane as it captures a render. This is straightforward and gives a deterministic aggregate result, but the work and allocation scale with the sum of all registered key sets on every pane update. With 16 allowed viewports and many visible tiles, rapid camera movement can amplify repeated set reconstruction.

**Recommendation:** measure allocation and UI time at the supported pane limit before changing the design. If material, retain the aggregate snapshot and apply per-view deltas; do not introduce mutable shared state or lock complexity without a measured workload.

**Existing owner:** ICW-381, which already calls for direct registry tests and priority/fairness evidence.

Source:
- [ViewportInterestRegistry aggregation](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.Rendering/ViewportInterestRegistry.cs#L25-L69)
- [Per-pane interest publication](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.App/MainWindow.xaml.cs#L696-L706)

### R3-F11 — Coalescer worker retirement can strand a pending request

**Priority:** P2
**Confidence:** 95% for the race mechanism; occurrence probability is low and not measured
**Provenance:** Revalidation of an older finding; corrects a historical audit's “confirmed clean” verdict.

`RequestAsync` sets `_requested` under `_gate` and starts a worker only if `_processingTask` is null or already completed. `ProcessAsync` checks `_requested` under the same gate and returns when it is false. However, the async method's returned `Task` does not transition to completed until after `ProcessAsync` has exited its final critical section and its async state machine completes. A concurrent `RequestAsync` can acquire `_gate` in that interval: it sets `_requested = true`, observes the retiring `_processingTask` as not yet completed, and returns that old task without starting a successor. The old worker then completes, leaving `_requested` set with no worker scheduled to consume it.

The older Pass 7 audit reasoned that the shared lock makes this impossible. That reasoning does not cover the async method's task-completion transition, which occurs after the method leaves the lock. The current tests cover requests during execution and a follow-up after a handled fault, but do not force the final worker-exit/task-completion boundary.

**Recommendation:** keep ICW-372 as the canonical owner. Add a deterministic completion-boundary seam and test that a request arriving after the exit decision but before task completion is either consumed by the retiring worker or starts/joins a successor. The task returned to that request must not complete before its requested work is serviced. Avoid a probabilistic stress-only test.

**Existing owner:** ICW-372 (Proposed, P2).

Sources:
- [CoalescingAsyncAction.RequestAsync and ProcessAsync](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.Core/CoalescingAsyncAction.cs#L22-L95)
- [Current coalescer tests](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/tests/InfiniteCanvas.Tests/CoalescingAsyncActionTests.cs#L1-L90)
- [Existing owner task](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/54d0491ceaf21ba725023d613999db5b56a6f3b4/docs/tasks/tickets/ICW-372-coalesced-worker-retirement.md)

### R3-F12 — Duplicate-key coordinator test has a timing-dependent active-count assertion

**Priority:** P3 (test reliability)
**Confidence:** 99% for the test race; not evidence of a production coordinator defect
**Provenance:** New finding from the final audit-commit CI run.

`TileWorkCoordinatorTests.Request_CoalescesDuplicateCacheKey` submits a factory that returns a completed `ValueTask<byte[]>` immediately, submits the same key again, then expects `ActiveCount == 1`. The coordinator starts the factory through `Task.Run`; there is no barrier holding that operation open until after the counter snapshot. The duplicate can be correctly coalesced while the first item is running, then the worker can complete and decrement `_activeCount` before `GetCounters()` is called. This matches the observed failure: `CoalescedCount == 1` was not reported as failing, but `ActiveCount` was 0 rather than the timing-dependent expected value of 1.

The test does not establish that active work remains active after an unconstrained scheduling interval. It should hold the factory with a `ManualResetEventSlim` or `TaskCompletionSource`, assert the coalescing counters while the first work item is deterministically blocked, then release it and await completion. This is the same barrier-oriented approach already used by neighboring coordinator tests.

**Existing owner:** ICW-386, which already owns deterministic coordinator race/test seams. Do not create a new ticket.

**CI evidence:** run [47476802979](https://github.com/TheMasonX/InfiniteCanvasWPF/actions/runs/47476802979) for audit commit `9d7b354` built successfully and passed `quality-gates`; Core tests failed 1 of 261 at `TileWorkCoordinatorTests.cs:102` (`ActiveCount` expected 1, actual 0). Windows tests and benchmark build were skipped because the Core test step failed. The same unchanged source fixed point `6ffec78` passed its prior run [47470562442](https://github.com/TheMasonX/InfiniteCanvasWPF/actions/runs/47470562442), including both test projects and benchmark build. This supports a timing-sensitive test, but only a barrier-based correction and rerun can establish stability.

Sources:
- [Duplicate-key test](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/tests/InfiniteCanvas.Tests/TileWorkCoordinatorTests.cs#L87-L105)
- [Synchronous test factory](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/tests/InfiniteCanvas.Tests/TileWorkCoordinatorTests.cs#L16-L23)
- [Coordinator schedules work through Task.Run](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs#L480-L545)


### R3-F13 — Same-key materializer request can replace attempt identity during coordinator completion handoff

**Priority:** P2
**Confidence:** 99% for the source-order race; approximately 70% that this exact interleaving caused the CI timeout described below.
**Provenance:** New source-level correctness finding; extends ICW-076's existing same-epoch completion acceptance criteria.

The materializer and coordinator do not share one atomic terminal-state transition:

1. BackgroundTileMaterializer.Request records the current _inFlightEpochs and _inFlightAttemptIds for a key. If it sees an existing in-flight materialization, it allocates a replacementAttemptId and then asks the coordinator to coalesce the request.
2. A completed coordinator worker enters HandleWorkStopped, decrements _activeCount, and removes the completed TileWorkItem from the coordinator's _items dictionary.
3. Only after HandleWorkStopped returns does StartWorkItem invoke DispatchWorkCompleted, which calls the materializer's Complete callback. The materializer therefore still reports the old attempt as in-flight during this gap.
4. A new same-key BackgroundTileMaterializer.Request entering the gap observes the old materializer attempt, but the coordinator no longer has the old worker in _items. It admits a new worker rather than coalescing with the completed one. Its onWorkAdmitted callback changes _inFlightAttemptIds[key] to the replacement attempt.
5. When the old worker's delayed materializer completion callback finally runs, Complete sees the attempt-ID mismatch and rejects it as stale. The old claimant's NotifyCompleted then also fails the completed-attempt check. The first caller's completion callback can be suppressed even though its source operation succeeded. The replacement work may subsequently complete for the newer caller, but the first caller has no remaining completion path.

This violates the declared equal-key coalescing/callback contract and can leave a render or host operation waiting for a callback that will never arrive. It can also perform duplicate source work in a narrow terminal-handoff interval. The code ordering establishes the race; the CI run does not prove it was the precise cause of the observed timeout.

**CI correlation, not proof:** run [47477496991](https://github.com/TheMasonX/InfiniteCanvasWPF/actions/runs/47477496991) for commit 87f1150 failed one Core test, BackgroundTileMaterializerTests.Request_CoalescesEqualVariantAndCachesValidatedPayload, at line 156 while waiting for the first caller's completed event. Core reported 260/261; Windows tests and benchmark build were skipped. The test submits two equal-key requests against an immediately completing CountingSource, which makes the terminal-handoff window reachable but does not control it. Earlier and subsequent documentation-only runs passed; no trace captured the exact interleaving.

**Recommendation:** keep ICW-076 as the canonical implementation owner and use ICW-386 for the deterministic barrier seam. Add a barrier after HandleWorkStopped removes the terminal item but before DispatchWorkCompleted invokes the materializer. Submit another same-key request while the barrier is held, then release it. Assert the original and new claimant callbacks are both delivered exactly once, the coalescing contract does not silently lose a waiter, the resident payload is correct, and reservation accounting releases exactly once. Prefer an atomic terminal handoff or a coordinator/materializer state protocol that keeps terminal completion discoverable until all callback ownership has transferred. Do not fix the test by increasing its timeout.

**Existing owners:** ICW-076 (In Progress, P0) and ICW-386 (Proposed, deterministic test seams). Do not create a new task key.

Sources:
- [Materializer request and attempt replacement](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.Rendering/BackgroundTileMaterializer.cs#L179-L260)
- [Materializer complete/notify attempt checks](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.Rendering/BackgroundTileMaterializer.cs#L329-L394)
- [Coordinator completion order](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs#L490-L539)
- [Coordinator removes the work item before callback dispatch](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs#L572-L608)
- [Current equal-variant materializer test](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/6ffec788c20d078d2ae398caf54f1ed70104425e/tests/InfiniteCanvas.Tests/BackgroundTileMaterializerTests.cs#L144-L167)

---

## 3. External Round 2 audit — independent reconciliation

| External Round 2 claim | Round 3 verdict | Rationale |
|---|---|---|
| N-1 `MainWindow` growth / shared state across partials | **Confirmed architectural pressure** | The partial files share one stateful window module. Keep extraction tied to a concrete responsibility such as live append or pane lifecycle; do not split files again and call that modularization. |
| N-2 live scene grows without bound | **Confirmed and extended** | Append path has no retention. Full-history spatial-index rebuild each 4,096 items adds quadratic cumulative builder work if the session is unbounded (R3-F06). |
| N-3 visible-tile lookup assumes a uniform row-major grid | **Partly accepted; scope narrower** | This is the sample app's `GetVisibleTiles`/`TileGridIndexLookup` optimization. It is not a requirement imposed by `ICanvasSceneSource` on all external hosts. Keep the assumption explicit at that sample-host boundary. |
| N-4 three failures stop retry until scene advance | **Mechanism confirmed; impact wording corrected** | Three attempts are bounded and explicitly tested. The render path uses a placeholder when a resident payload is absent, and the coordinator logs materialization failure; “blank” is too strong. Terminal user-visible status and explicit retry remain in ICW-392. |
| N-5 registry cross-thread `Dispose` throws | **Not a defect** | Registry documentation explicitly requires register/update/dispose on the owning host thread. The per-update aggregation allocation concern is real and retained as R3-F10. |
| N-6 encoded image path is Gray8 and reads first frame | **Contract limitation, not a demonstrated bug** | `BackgroundTilePayload` and resident pixel read contracts are Gray8. `EncodedImageTileSource` performs conversion explicitly. Multi-frame or 16-bit preservation requires a product-level payload/data-contract decision. |
| N-7 no dependency vulnerability scan / actions use tags | **CI hardening opportunity, not an identified vulnerability** | Absence of a scan does not demonstrate a vulnerable package. Add a vulnerability gate if desired, but select its policy and severity thresholds separately. SHA pinning is a supply-chain hardening decision. |
| N-8 mojibake comment | **Confirmed as text-quality issue** | A visible `â€”` sequence exists in source comments. The separate assertion in ICW-386 about an invalid UTF-8 byte was not independently verified from byte-preserving repository data in this pass; do not treat the byte offset as established evidence. |
| N-9 docs volume exceeds code volume | **Not promoted to defect** | High documentation volume is not itself evidence of code quality loss. Task/report governance should prevent duplication and keep active recommendations mapped to canonical owners. |

The registry's explicit thread-affinity contract and Gray8 payload contract should be retained; changing either based only on the external report would introduce unnecessary complexity.

---

## 4. Previous compositor/hit-testing audit — status

| Previous finding | Round 3 status |
|---|---|
| Defect patch pixel-center mismatch | **Still open** — R3-F03. ICW-321 only removed the unused bitmap read. |
| Provider exception can split publication state | **Still open** — R3-F02. Extend ICW-340 to include `ICanvasItemVisualProvider` callbacks and preserve prior tooltip registrations. |
| Stale render completion discarded after camera/viewport changes | **Still open** — R3-F04. Mechanism confirmed; timing/impact needs deterministic reproduction. |
| O(N visible items) accepted-frame hit test | **Still open** — R3-F07. Measure before indexing. |
| Nested v1 settings migration | **Still open** — R3-F05. Reopen ICW-391; nested fixture is absent. |
| Unbounded live catch-up | **Still open** — R3-F09. Preserve staging and add per-turn budget. |
| CoalescingAsyncAction lost-wakeup window | **Reconfirmed** — R3-F11. Historical Pass 7 “confirmed clean” reasoning misses the async Task-completion interval after lock exit; ICW-372 owns the deterministic test. |
| Per-render tile-grid row/column HashSet allocation | **Still present** | Cache unique boundaries on tile-set change if profiling shows it matters. |

Additional older findings not re-proven in this round are not silently promoted to “confirmed current” status. Non-LRU cache eviction, settings-save/shutdown ordering, and DPI behavior remain in earlier audit records and should be revalidated when their owning tasks are next addressed.

---

## 5. Architecture review

### Deepen the accepted-frame boundary

`CanvasFrame` copies the `IReadOnlyList<ICanvasItem>` container, but it is a shallow copy. `ICanvasItem` only requires `Id` and `Bounds` getters; it does not state that implementations must be immutable for the lifetime of the frame. The control later reads item bounds during hit testing and annotation layout, while the raster was composed earlier. A host that mutates an item object after publication can therefore change interaction geometry without changing the accepted raster. The built-in `SampleAnnotation` is getter-only, so this is a reusable-host contract gap rather than a demonstrated default-app fault.

**Recommendation:** ICW-382 should either require frame-lifetime immutability for each item object (documented and tested at the consumer boundary) or snapshot the properties the control needs into immutable frame item records. Do not create another wrapper interface unless the existing contract cannot state the rule cleanly.

### Keep the layer-plan as the visibility authority

The visibility plan currently controls only selected paths; it is not a complete publication/rendering authority. R3-F01 is a concrete symptom. Make every frame-driven control layer consume its visibility entry, or narrow the plan/documentation so it does not promise more than the renderer applies. Prefer one explicit state preparation step before mutating the WPF tree.

### Extract behavior, not files

The `MainWindow` partial split does not create module boundaries because its state remains shared. The best extraction candidate is the live-scene append transaction: it already has a defined input, staged-row operation, commit boundary, and scene-revision output. A separate pane-lifecycle module is another plausible seam. Replace source-text tests with behavior tests before extraction; otherwise tests will preserve implementation shape rather than the contract.

### Measure shared-session costs before incremental complexity

`ViewportInterestRegistry` rebuilding and O(N) accepted-frame hit testing are measurable workload questions, not reasons to introduce speculative generic abstractions. Establish representative tile/item/pane counts, measure UI-thread time and allocations, then optimize only the demonstrated bottleneck.

---

## 6. Task reconciliation and recommended order

1. **ICW-384:** add the labels-only / boxes-only visibility regression and make the WPF overlay obey the frame plan. No new ticket.
2. **ICW-340:** update the stale agent guidance. Current source invokes `FrameLayersPublishing` before freshness/hit-test commit; the post-commit `UpdateAnnotationLayer` provider callbacks are the separate exception boundary. Test preservation of previously accepted tooltip registrations.
3. **ICW-391:** reopened to In Progress in this audit update; add the historical nested v1 migration test. The ticket already requires nested v1 coverage.
4. **ICW-321 / renderer quality owner:** keep the pixel-center sampling mismatch separate from the dead LockBits removal; add an exact pixel regression.
5. **ICW-372:** add a deterministic coalescer retirement-boundary test.
6. **ICW-382 / ICW-386:** add the deterministic stale-render barrier test and specify item immutability across frame lifetime.
7. **ICW-368 / ADR-0003:** decide live-history retention and/or segmented index architecture; bound catch-up work per UI turn without breaking its transaction.
8. **ICW-394 / ICW-347:** measure accepted-frame hit-test costs at high visible item counts.
9. **ICW-381:** measure registry allocation and fairness with 2, 8, and 16 panes.
10. **ICW-384 / ICW-054:** bound or document annotation colour-cache cardinality.
11. **ICW-386:** replace the duplicate-key active-count timing assumption with a blocked-factory barrier; rerun the full CI suite to confirm stability.
12. **ICW-076 / ICW-386:** reproduce the same-key materializer terminal-handoff window with a barrier between coordinator item removal and materializer completion dispatch; preserve every registered callback and reservation invariant.

No duplicate task key is recommended. This report does not claim the above changes are implemented.

---

## 7. CI and validation evidence

- Documentation publication commit `37b52f2d0b1adbca05ac7f38c5a41129bf511ea2` initially failed only `quality-gates` because the newly published own audit contained trailing Markdown spaces. Its `build-and-test` job passed.
- The trailing whitespace was removed without changing report substance in commit `54d0491ceaf21ba725023d613999db5b56a6f3b4`. The follow-up task-reconciliation commit is `93352be91344c2b4a7a464baed14e9fa3987c5ef`; it only changes ICW-340/384/391 and the two trackers.
- CI run [47474959830](https://github.com/TheMasonX/InfiniteCanvasWPF/actions/runs/47474959830) for the correction commit passed both jobs: task-tracker validation, whitespace check, solution restore/build, Core tests, Windows tests, FastNoise native provisioning, and benchmark build.
- The task-reconciliation commit `93352be` passed both CI jobs in run [47476353441](https://github.com/TheMasonX/InfiniteCanvasWPF/actions/runs/47476353441).
- The final audit publication commit `9d7b354` passed `quality-gates` and the Release solution build in run [47476802979](https://github.com/TheMasonX/InfiniteCanvasWPF/actions/runs/47476802979), but Core tests failed 1/261 at `TileWorkCoordinatorTests.Request_CoalescesDuplicateCacheKey` (`ActiveCount` expected 1, observed 0). The Windows test and benchmark steps were skipped after that failure. R3-F12 explains why the test has no deterministic guarantee that the worker remains active until its counter assertion.
- A subsequent documentation-only commit `05015a4` made no source or test changes; run [47477217597](https://github.com/TheMasonX/InfiniteCanvasWPF/actions/runs/47477217597) passed both CI jobs, all Core and Windows tests, and benchmark build. Run [47477347749](https://github.com/TheMasonX/InfiniteCanvasWPF/actions/runs/47477347749) for 05d92e9 also passed the same test and benchmark jobs after the ICW-386 documentation update.
- Run [47477496991](https://github.com/TheMasonX/InfiniteCanvasWPF/actions/runs/47477496991) for 87f1150 passed quality-gates, restore, and Release build, then failed 1/261 Core tests: BackgroundTileMaterializerTests.Request_CoalescesEqualVariantAndCachesValidatedPayload timed out waiting for its first completion callback at line 156. Windows tests and benchmark build were skipped. R3-F13 describes a source-level completion-handoff race consistent with that timeout; the exact interleaving was not captured, so this remains a strong hypothesis requiring deterministic reproduction, not a proven attribution.
- The repeated documentation-only runs change no application or test code. The intermittent coordinator counter failure (R3-F12) and this callback timeout (R3-F13) should be treated as two separate test/concurrency signals, not collapsed into one flaky-test explanation.
- No local build, WPF runtime reproduction, performance benchmark, dependency vulnerability scan, or byte-preserving invalid-UTF-8 check was performed as part of this pass.

---

## 8. Assumptions and open questions

1. `6ffec78` is the current application/source fixed point. `54d0491` adds audit documents only; no source files changed between them.
2. Live-mode retention is intentionally unbounded in the current sample implementation. Product intent (demo-only versus production inspection) is not stated by source and must be decided.
3. The 16-pane settings ceiling is representative of the intended multi-viewport load; actual target tile counts and item counts are unknown.
4. The new labels-only finding follows directly from provider output and WPF stroke assignment. It was not visually reproduced in a live WPF window during this pass.
5. The publication-failure finding establishes source ordering, not how often external providers throw. The public provider methods are host code and have no non-throwing guarantee in the interface.
6. Performance priorities for hit testing, registry aggregation, brush caches, and live indexing require representative measurements.
7. It is unknown whether 16-bit, floating-point, colour, or multi-frame source imagery is a product requirement. The current tile payload contract is byte-based Gray8.
8. The alleged invalid UTF-8 byte in `MainWindow.xaml.cs` was not verified with a byte-preserving checkout; only the mojibake comment text was observed.
9. R3-F13's race is established by source ordering, but the CI timeout's precise cause is not proven without a deterministic interleaving trace.

---

## 9. Coverage and limitations

**Read in detail:** `MainWindow.RenderFrameAsync`, `MainWindow.LiveSimulation`, `CanvasControl.PublishFrame`, annotation overlay composition and hit testing, `SampleAnnotationVisualProvider`, `CanvasFrame`, `CanvasLayerPlan`, `CanvasUserSettingsStore`, `LiveSpatialIndexService`, `BackgroundTileMaterializer` request/attempt/completion paths, `TileWorkCoordinator` work-item retirement and callback dispatch, retry and eviction, `ViewportInterestRegistry`, `EncodedImageTileSource`, focused consumer-host/materializer/coordinator/settings tests, owning task records, CI workflow results, and relevant prior audit reports.

**Not exhaustively re-read:** every source file, every historical audit, all test bodies, the complete XAML visual tree, benchmark implementations, or all external adapter hosts. No complete security audit or static analyzer run was performed.

**No repository application code was changed.** The publication and reconciliation changes are documentation/task-record changes only. This report was prepared against the pre-audit documentation HEAD above; the publication commit also updates the canonical ICW-340, ICW-384, and ICW-391 task records and both trackers.
