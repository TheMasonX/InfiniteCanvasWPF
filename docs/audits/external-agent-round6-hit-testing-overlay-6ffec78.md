# InfiniteCanvasWPF: round 6, frame-based hit testing and overlay architecture

**Code fixed point:** `6ffec78` (2026-12-04 19:00), one source commit after `d3fbbcd`: *Use accepted frames for defect hit testing and pane overlays* (8 files, +183/-109). **Mode:** static; I read the full diff and the surrounding compositor, overlay and scene-source code. Nothing built or run; the agent's test results were not reproduced.

## 1. Verdict

| Item | Result | Confidence |
| --- | --- | --: |
| The new commit | Sound in intent; four small gaps (U-01..U-04) | 85% |
| Architecture finding | Overlay data is a host singleton shared by every pane (U-05) | 90% |
| Round-5 findings | S-01..S-04 all still open; none touched by this commit | 95% |
| Compositor loops reviewed | No defect beyond a sampling-phase inconsistency (U-03) | 85% |

## 2. What the commit fixes (verified in the diff)

| Change | Evidence | Effect |
| --- | --- | --- |
| Hit testing uses the **accepted frame**, not the live camera | `CanvasControl.xaml.cs` click path calls `HitTestFrame(_hitTestFrame, ...)`; `_hitTestFrame` set in `PublishFrame`, cleared in `ClearFrame` and `DetachFrameShell` | A click selects what is on screen, even while follow-live moves the camera under a slow render |
| Selection picks by distance to the clipped box, then center distance, then Id; visible boxes get an 8 px minimum hit size | `HitTestFrame` in `CanvasControl.Annotations.cs` | Partial answer to T-06 (see U-01) |
| Tile grid is per pane | New `TileGridOverlay`; `AttachMapOverlays` creates one per map pane; the primary-only canvas and its host-side camera cache are gone | Second and later views get a grid; host no longer keeps `_lastPublishedCamera`/`_lastGridTileIds` |
| Layer plan is per pane | `CreateLayerPlan(pane, identity)`: raster, annotations, selection and readout reflect that pane's own state | Hidden layers are reported correctly per view |
| `CanvasLayerPlan.IsVisible` no longer throws for an omitted layer | `First` replaced with `Any` | Hosts may omit layers |
| Frame revision is `long` | `CanvasFrame.Revision` and constructor; `checked((int)...)` removed | Closes the 32-bit render-sequence overflow |
| Scene-source change clears the frame | `OnSceneSourceChanged` calls `ClearFrame()` when the old source was non-null, so the hit-test frame cannot point at the previous source | Checked; no defect |

## 3. Round-5 findings, re-checked

| ID | State |
| --- | --- |
| S-01 freshness guard can starve publishing | Open: the guard at `RenderFrameAsync` (camera, size, identity) is unchanged, and the control still has no reprojection |
| S-02 nested v1 settings lose the legacy-96 migration | Open |
| S-03 live catch-up unbounded | Open |
| S-04 input consistency gaps | Open |
| T-03, T-04, T-05, T-07 (first half), T-08, R-01, R-05, R-06, R-08, R-09 | Open: files unchanged. T-06 is partly addressed (U-01). |

## 4. New findings

| ID | Finding | Sev | Conf | Evidence |
| --- | --- | --- | --: | --- |
| U-01 | **Nested defects are still chosen heuristically, not by size.** Every box containing the pointer has distance 0, so the tie goes to the smaller center distance, then to `Id` ordinal. For concentric boxes the center distances are equal, so the winner is whichever `Id` sorts first, not the smaller box. A rule that prefers the smallest containing area, then center distance, would make the inner defect selectable. | P3 | 85% | `HitTestFrame` comparison chain |
| U-02 | **Hidden layers stay selectable.** `HitTestFrame` uses `rasterBoxesVisible` and overlay state only to inflate the minimum hit size. It never skips items whose boxes and labels are both off, so a click on empty-looking area can select an invisible defect and move the detail viewer. | P3 | 85% | `HitTestFrame` |
| U-03 | **Nearest-neighbour sampling uses a different pixel phase from the rest of the compositor.** `GetResidentTilePixelValue` and the row setup (`worldY = (y - offsetY) / scaleY`) sample at the pixel's top-left corner, while tile membership (`Ceiling(x - 0.5)`) and the interpolated path (`+ 0.5`) use pixel centers. At fractional pan offsets the image shifts by up to half a screen pixel when a tile switches between the nearest and interpolated paths, and the displayed texel can differ from the one the readout probes. | P3 | 90% | `ZeroCopyBitmapFactory.Windows.cs:396-416, 637-655` |
| U-04 | **Grid overlay is updated outside the publish step.** `TileGrid.Update(...)` runs before `pane.PublishFrame(...)`, whereas the slit and edge overlays update from the `FramePublished` event and so stay in step by construction. If the control rejects or throws on the frame, the grid shows the new tiles over the old raster. The grid lines are also drawn with a plain 1 px `Pen` and no pixel snapping, where the old `Line` elements used `SnapsToDevicePixels`. | P3 | 70% (desync), 90% (snapping) | `MainWindow.xaml.cs` `RenderFrameAsync`; `TileGridOverlay.OnRender` |
| U-05 | **Overlay data is a host singleton, not bound to the pane's source.** `AttachMapOverlays` builds `SlitOverlay` and `WebEdgeOverlay` for every pane from the same `_materialReports`. View 1 and View 2 draw identical edge and slit data even though their imagery differs. For the intended use (a top view and a bottom view of one material, plus defect viewers) each view needs its own report data, and an add-on needs a data-source seam keyed by the pane's `SceneSource`. This is the most important gap for flexible overlays and data sources. `SlitOverlay` itself I did not read. | P2 | 90% | `MainWindow.Panes.cs`, `WebEdgeOverlay` constructor |
| U-06 | **Edge overlay re-renders every pane on every live tick.** `SetViewport` invalidates whenever `reports.Revision` changes, which happens on each appended row, whether or not new rows intersect that pane's viewport. A paused or distant pane redraws its overlay for nothing, adding to N-09. | P3 | 85% | `WebEdgeOverlay.SetViewport` |

**Checked and sound.** Box and patch clipping in the compositor (items are culled to the viewport before drawing, so double-to-int casts cannot overflow in practice). Interpolation fast paths and their bounds checks. `OnSceneSourceChanged` clearing. `HitTestFrame` bounds checks and coordinate translation from the viewport host to the frame presenter. `BinarySearch` start index in the edge overlay.

## 5. Tests to add

| # | Test | Covers |
| --- | --- | --- |
| G1 | Concentric boxes, click at center: the smaller box is selected | U-01 |
| G2 | Boxes and labels off, click over a defect: nothing is selected (or the policy is documented) | U-02 |
| G3 | Nearest and interpolated paths at the same fractional offset: output pixels agree within one level; readout probe returns the displayed texel | U-03 |
| G4 | Frame rejected by the control: grid overlay keeps the previous viewport | U-04 |
| G5 | Two panes with different report data: each overlay draws its own edges (this fails today) | U-05 |
| G6 | Live append with a paused pane whose viewport shows no new rows: overlay is not invalidated | U-06 |
| G7 | The round-5 list: starvation under sustained camera motion (S-01), nested v1 settings with 96 (S-02) | S-01, S-02 |

## 6. Suggested order

1. **S-01.** Still the only regression-class item, and each added pane raises its odds.
2. **U-05**, before real data sources or add-ons are built: give overlays a data-source binding from the pane's `SceneSource`, and make the report store per source. This is the seam the add-on contract needs.
3. **U-01, U-02, T-05** as one hit-testing and label pass.
4. **U-03** with the existing projection agreement test, so the sampling phase is fixed once.
5. **U-04, U-06** alongside the N-09 invalidation work.
6. **S-02 to S-04** as a small cleanup PR.

## 7. Limits

Static review of the one commit and the code it touches. U-04's desync depends on the control rejecting or throwing on a frame, which I did not provoke. U-05 describes the demo host; a real consumer supplying its own overlay data would not hit it, but the add-on seam would still need the binding. I did not read `SlitOverlay` or `DemoMaterialReports` beyond how they are constructed.