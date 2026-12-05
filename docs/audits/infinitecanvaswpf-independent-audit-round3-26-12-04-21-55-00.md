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

No P0 finding was identified. The top actions are to fix and behavior-test layer visibility, make frame publication robust against provider failure, correct pixel-center sampling, and decide the live-history retention/index strategy. Several external Round 2 statements are narrowed below rather than copied forward unchanged.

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

