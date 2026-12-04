# InfiniteCanvasWPF: bug-hunt round 4 (input, annotations, region)

**Code fixed point:** `4c26ccc`. `main` is now `da21772`: six commits since my last round, all docs (the *deep architecture audit* C-01..C-05, B-01..B-04, S-01, plus task records). No source, test or CI change since the last round. **Mode:** static; nothing built or run. Timing and cost claims are risks to reproduce, not observed failures. **Scope:** the parts of `CanvasControl` no audit has examined: pointer input state machine, region drag and keyboard cycling, annotation layer, zoom-floor math. Plus corrections to my own earlier calls.

## 1. Verdict

| Item | Result | Confidence |
| --- | --- | --: |
| New defects | 9 (T-01..T-09): 3 at P2, 6 at P3 | 90% |
| Earlier open lead closed | `RegionChanged` now exists (`CanvasControl.Region.cs`, `CanvasRegionChangedEventArgs`) | 100% |
| Agent audit claim re-traced | B-02 is correct (section 2) | 98% |
| Source churn since last round | none | 100% |

## 2. Corrections to my earlier rounds

| Earlier statement | Correction | Evidence |
| --- | --- | --- |
| "Camera zoom/clamp/fit math sound" | Too broad. `Pan` validates the **inputs** are finite, then stores `OffsetX + deltaX` unchecked (`CameraTransform.cs`, `Pan`). I confirmed finite inputs but not finite results, so the agent's **B-02** stands. Practical reach is low (pixel-sized deltas), but the invariant is not enforced. | `Pan` body; 15 `IsFinite` sites, none on results |
| "No visible region change event" (round 1/2 lead) | Resolved at HEAD by `RegionChanged`. Not re-opened. | `CanvasControl.Region.cs:12-20` |

Not re-traced from the new architecture audit: C-01..C-05, B-01, B-03, B-04, S-01.

## 3. New findings

| ID | Finding | Sev | Conf | Evidence |
| --- | --- | --- | --: | --- |
| T-01 | **A lost pointer capture leaves runaway pan and a stuck cursor.** Only region drag has cleanup: `ViewportHost.LostMouseCapture += CancelRegionDrag` (`CanvasControl.xaml.cs:41`). Right-button anchor pan and left drag have none. If capture is lost while the right button is held (Alt-Tab, window deactivation, another element capturing), `_anchorPanOrigin` stays set and `_anchorPanTimer` keeps calling `ViewModel.Pan` at the last pointer offset, so the camera drifts until the next right-click. `Mouse.OverrideCursor` is process-wide and stays `ScrollAll` or `SizeAll` over the whole app, toolbar included. `OnControlUnloaded` resets neither the cursor nor region state. With several panes this is more reachable. | P2 | 90% | `xaml.cs:41, 419-443, 544-616`, `OnControlUnloaded` |
| T-02 | **A slow drag-pan ends by changing the selection.** `_pointerMovedDuringDrag` is set only when one move event exceeds 2 px (`Math.Abs(current - previous) > 2`, with `previous` refreshed every event). Slow drags and high-rate mice or trackpads deliver events of 1 to 2 px, so after dragging any distance the flag stays false, and mouse-up calls `SelectAtViewportPoint`. That selects whatever is under the cursor, or **clears the selection**, fires `SelectionChanged` (which refocuses the defect viewer) and calls `NotifyManualNavigation()`. | P2 | 95% | `xaml.cs:472-507, 445-470, 509-530` |
| T-03 | **The annotation layer sorts every visible item before its cache check.** `UpdateAnnotationLayer` builds `frame.Items.Where.Where.OrderByDescending(priority).ThenBy(Id, Ordinal).Take(MaxItems).ToArray()` first, and only then compares layout and items with the previous pass. `frame.Items` is the full visible set (the registry targets 100k). An identical republish, a selection change, or another pane's change (N-09 makes every pane re-render) still costs an O(n log n) sort plus delegate calls on the UI thread, per pane. | P2 | 95% (mechanism) | `CanvasControl.Annotations.cs` `UpdateAnnotationLayer` |
| T-04 | **Keyboard selection cycling is O(total items) per keypress.** `CycleSelection` queries `QueryVisible(SelectedRegion ?? SceneBounds)`. With no region that is the whole scene, materialised as an array, then scanned with tuple center keys. At 100k to 1M items each Up or Down is a full pass. | P3 | 90% | `CanvasControl.Region.cs` `CycleSelection` |
| T-05 | **Labels can be invisible for visible items.** The label is anchored at the box's top-left with a fixed `-22` px offset, no clamping and no flip, and the offset ignores `LabelSize` (8 to 20 pt). Items within 22 px of the viewport top, or whose top-left corner is off-screen while the box is visible, have a clipped label. The selected box gets z-index `int.MaxValue` but its label panel keeps the default, so another box can cover it. | P3 | 90% | `UpdateAnnotationLabel`, `Canvas.SetZIndex` use |
| T-06 | **Click picks the first index match, not the topmost or smallest.** `QueryPoint(...).FirstOrDefault(Contains)`: with nested or overlapping defects the pick follows index order, so a small defect inside a larger box can be impossible to select by click. | P3 | 90% | `SelectAtViewportPoint` |
| T-07 | **Regions can be committed outside the material, and a mid-drag collapse throws.** `CommitRegion` does no clamping or minimum size, so downstream users (keyboard cycling, the planned area export ICW-380, the defect viewer) get out-of-scene regions. Separately, `ToWorld`/`ToScreen` divide by `RegionLayer.ActualWidth/Height` inside the mouse-move handler. If the layer collapses to zero mid-drag, the result is NaN or infinity and `new SpatialBounds(...)` throws from an input handler. | P3 | 85% (second part) | `CanvasControl.Region.cs` `ToWorld`, `UpdateRegionDrag`, `CommitRegion` |
| T-08 | **A failed publish leaves overlay and raster out of step.** If `FrameLayersPublishing` throws, the catch runs `ClearRegisteredItemVisuals()` and rethrows, but the previous raster stays on screen. The exception then aborts the rest of the multi-pane pass (agent finding N-04). | P3 | 85% | `PublishFrame` catch block |
| T-09 | **The zoom-floor equality test is absolute.** `ApplyZoomFloor` takes the uniform branch when `Math.Abs(currentScaleX - currentScaleY) <= 0.0001`. At the small scales this control permits (`MinimumScale` down to 1e-10; a very tall strip's floor can sit near 1e-5) scales differing by orders of magnitude compare equal, and one axis can stay below its floor. Latent at today's demo scales. | P3 | 85% | `CanvasViewModel.cs:169-190` |

**Checked and sound.** `OnKeyDown` (`e.Key is Key.Up or Key.Down` is a single pattern, not a precedence slip). Wheel zoom and Shift-wheel smoothing (subscription is removed in `StopWheelPan` and on unload). `CommitRegion` equality short-circuit. Annotation state pooling bounded at 256, and the sweep removes label panels with their boxes. Scrollbar policy for collapsed viewports.

## 4. Tests and gates

| # | Test | Covers | Cost |
| --- | --- | --- | --- |
| G1 | Simulate capture loss with the right button held: assert anchor pan stops, cursor resets and `ViewportHost.IsMouseCaptured` is false (add a `LostMouseCapture` path that calls `StopAnchorPan`, clears `_lastPointerPosition`, resets the cursor) | T-01 | Small |
| G2 | Drag in 1 px steps for 50 px, release, assert `SelectedItem` unchanged and no `SelectionChanged` | T-02 | Small |
| G3 | Allocation and time benchmark for `UpdateAnnotationLayer` with 1k, 10k, 100k visible items, second call with identical frame | T-03 | Small |
| G4 | Cycle selection with 100k items, no region; assert bounded work (neighbor query or cached order per scene revision) | T-04 | Medium |
| G5 | Label placement: item at y=5 and item with top-left at x=-200 both have a visible label | T-05 | Small |
| G6 | Two nested defects: click inside the inner one selects it | T-06 | Small |
| G7 | Region commit clamps or flags out-of-scene regions; collapse `RegionLayer` mid-drag does not throw | T-07 | Small |
| G8 | Throwing `FrameLayersPublishing` handler leaves visuals consistent with the previous frame | T-08 | Small |
| G9 | Zoom floor with scales near 1e-5 that differ by 10x | T-09 | Small |
| G10 | Camera: `Pan` and `Zoom` reject or clamp non-finite results (agent B-02) | B-02 | Small |

## 5. Suggested order

1. **T-02 and T-01** together as a pointer state machine fix: track cumulative drag distance, add one capture-loss cleanup path used by anchor pan, left drag and region drag. User-visible and small.
2. **T-03** with the layout-key-first reorder and top-K selection. It multiplies with N-09 (global invalidation) and with every added pane.
3. **T-06, T-05** (selection pick order and label placement) as one pass over the annotation layer.
4. **T-07, T-08, T-09, B-02** as a robustness batch with G7 to G10.
5. **T-04** when the scene index gets an ordered view; it overlaps the spatial work already planned.

## 6. Limits

Static read of `CanvasControl.xaml.cs`, `.Region.cs`, `.Annotations.cs`, `CanvasViewModel.cs` and `CameraTransform.cs` at `4c26ccc`. I did not run the app. T-01 depends on WPF delivering `LostMouseCapture` without a button-up, which is documented behavior but untested here. T-03 and T-04 cost depends on how many items the host actually puts in `frame.Items`; I did not measure it.
