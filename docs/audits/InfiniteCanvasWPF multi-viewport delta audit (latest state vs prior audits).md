# InfiniteCanvasWPF: multi-viewport delta audit

**Repo:** TheMasonX/InfiniteCanvasWPF, `main` @ `6f2fd3f` (2026-12-03 01:13), 5 commits after the earlier fixed point `9737722` **Compared against:** my first audit; the in-repo *Viewport MVP, Multi-Viewport, and Agentic Readiness* audit (22:37, called **Audit-B** below); the requirements registry; today's proof-first sprint handoff **Goal:** drive the next steps for many viewport kinds (two side-by-side web-map views of top and bottom, close-up defect viewer(s)), with flexible overlays and data sources, sustained performance, easy testing and agentic engineering **Mode:** static. I read source, CI, registry, tickets and handoffs. I did not build or run anything. The handoff's test counts (Core 247, Windows 60) and manual-acceptance results are the team's local evidence, not reproduced by me, and I took no status from them.

## 1. Verdict

| Axis | State at HEAD | Confidence |
| --- | --- | --: |
| Single consumer viewport | Improved: material-to-compositor proof landed, `CanvasFrame` gained raster/world projection, CI builds and provisions the native DLL with hash pinning | 90% |
| Multi-viewport over one session | **Not ready.** None of the five structural prerequisites has started (frame context, region event, shared session with interest aggregation, spec reconciliation, add-on seam) | 95% |
| Adding overlays | WPF overlays are open; raster-rate overlays are closed (N-03) | 88% |
| Adding data sources | Tile side is open (`IBackgroundTileSource` has one method, and a second real source now exists); annotation/item side is closed to raster (N-03) | 88% |
| Performance with N viewports | Unmeasured. No benchmark or test uses more than one compositor or one shared cache (N-05) | 85% |
| Testability / agentic gates | Better CI. Remaining friction: whitespace gate vs agent markdown (N-01), 26 sleep sites, 9 source-text test files, no two-viewport fixture | 90% |

I withdraw my earlier "core is 5 of 5 layers" claim. It counted layer-plan descriptors, but the tile grid is host-composed and the compositor's annotation inputs are still sample types (see N-03). Audit-B was right on that point (82%).

## 2. Status of earlier findings at HEAD

| Finding | Status | Evidence at `6f2fd3f` |
| --- | --- | --- |
| B-V01 Shared scheduling not multi-viewport aware | **Open, confirmed independently** | `TileWorkCoordinator.cs:117` holds one `_interestSet`. `PublishInterestSet` (:389) replaces it, then cancels every **queued** item outside the new set. The loop does not check claimants, so a waiting claimant does not protect a queued tile. No test or session type exists (0 grep hits for two-viewport or session). ICW-373/374 are Proposed and do not add aggregation. 95% |
| B-V02 Frame context | **Partial** | `CanvasFrame.WorldToRaster` / `RasterToWorld` added (tested at `ExternalViewportHostTests.cs:36-37`). Still no DIP size, device scale, coordinate-space ids or units (registry row 81 requires them). `WorldToRaster` rejects an empty viewport but `RasterToWorld` divides by `Width`/`Height` unguarded, so zero gives NaN. 95% |
| B-V03 Region change event | **Open** | 0 hits for `SelectedRegionChanged` or `RegionChanged` in `src`. 95% |
| B-V04 / A: spec says rulers and plot are mandatory | **Open** | Registry line 82 and `ICW-337` lines 70-71 still list rulers, mapping and plot as minimum layers. The optional-add-on decision is not recorded anywhere canonical. 95% |
| B-V05 Gray8 contract | **Worse in one specific way** | The new `EncodedImageTileSource` converts anything non-Gray8 silently (N-04) |
| B-V06 Source-to-raster proof | **Closed for one source, one viewport** | `RenderMaterialSnapshot` (`ZeroCopyBitmapFactory.Windows.cs:212`) is source-neutral and used by `ExternalViewportHostTests`. Overlap, priority and two-viewport cases remain. 85% |
| B-V07 Add-on lifecycle | **Open** | Single `BackgroundOverlay` / `ForegroundOverlay` element per control; no attach/detach contract. 90% |
| B-V08 Area, fit state, options | **Open** | ICW-313 still Proposed. 85% |
| B-V09 Test gates | **Unchanged** | 308 test attributes, 26 `Thread.Sleep`/`Task.Delay` sites, 9 test files reading source text. 95% |
| B-V10 CI | **Closed in substance** | `Install-FastNoiseNative.ps1` pins SHA-256 for both archive and DLL (:12-13). `ci.yml` has parallel `quality-gates` (10 min) and `build-and-test` (30 min) jobs, `--blame-hang-timeout 5m`. Residual: N-01. ICW-377 and ICW-378 Done. 90% |
| A-V02 `FrameBufferPool` unused in production | **Open** | Referenced only by its own file, `FrameBufferPoolTests` and `FrameShellWiringTests`. ICW-375 is Proposed and waits for an owner decision. 95% |
| A-V03/04/05 coordinator races, live append | **Deferred by team policy** | ICW-368 to 372 Proposed. The handoff gates fixes on deterministic reproduction. I agree; see section 6 for the reproductions that should come first. |

## 3. New findings

| ID | Finding | Sev | Conf | Evidence |
| --- | --- | --- | --: | --- |
| N-01 | **The whitespace gate rejects agent-written markdown.** `git diff --check HEAD~5 HEAD` flags about 297 lines across 8 files (3 synthesis audits, the council review, Audit-B, ICW-364/366/367). Almost all are trailing double-space hard breaks on metadata lines such as ` **Axis:** Spec   `. `HEAD~1..HEAD` alone is clean, so the gate fails only when a push range spans these commits, which is how the handoff's earlier red run happened. Hand-trimming each audit will recur every time an agent writes one. | P1 | 90% | `git diff --check` output; `ci.yml` `quality-gates` step |
| N-02 | **Interest publication is also a priority and cost problem.** `PublishInterestSet` calls `RebuildQueue()` under the coordinator lock on every publish (:420 region). With N viewports publishing per frame the lock hold and heap rebuild scale with N times queue depth. Ranking (`_interestSet.IsVisible`, `SquaredDistanceFromCenter`, `SelectedMipLevel`) is single-center, so merged interest has no meaningful single center or single mip. | P2 | 85% | `TileWorkCoordinator.cs:389-430, 676-700` |
| N-03 | **Raster layers are a closed set.** Three compositor entry points exist: `GenerateFrozenBitmap` (11 parameters, six of them layer flags or enums, takes `SampleImageTile` and `SampleAnnotation` lists), `ComposeResidentTiles` (10 parameters), and `RenderMaterialSnapshot` (neutral tiles only, no annotations). Any new raster-rate layer means editing these signatures. `ICanvasItem` exposes only `Id` and `Bounds`; the only way an external item reaches the screen is the WPF visual provider (`CanvasControl.Annotations.cs:29`), which is right for labels and wrong for 10^5 boxes. An external annotation source therefore cannot use the raster path that carries the registry's 100k-item target without converting to `SampleAnnotation`. | P2 | 88% | `ZeroCopyBitmapFactory.Windows.cs` (`GenerateFrozenBitmap`, `ComposeResidentTiles`, `RenderMaterialSnapshot` :212); `ICanvasItem.cs` |
| N-04 | **`EncodedImageTileSource` silently narrows pixel data.** Any decoded format other than Gray8 goes through `FormatConvertedBitmap` to Gray8, so 16-bit and RGB tiles lose data with no error or diagnostic. Audit-B recommended rejecting unsupported formats at the adapter edge. Each `ResolveAsync` also opens and decodes the stream per request and scales to the requested mip, so the same tile at three mips is three decodes; two viewports at different zoom multiply that. Decode cost is unmeasured. | P2 | 90% (mechanism) | `EncodedImageTileSource.Windows.cs` |
| N-05 | **Per-viewport render cost is unmodeled.** `ZeroCopyBitmapFactory` owns one memory section per instance, serialises on `_lifetimeGate`, clears and redraws the full raster each frame, and `RenderMaterialSnapshot` allocates a new `WriteableBitmap` (W x H x 4 bytes) per call. N viewports means N factories, N full passes, and N times the per-frame allocation on that path. Benchmarks exist (`MaterialSnapshotBenchmarks`, `TileDrawBenchmarks`, `TileWorkCoordinatorBenchmarks`) but none uses more than one viewport. I am not claiming it is slow, only unmeasured. | P2 | 85% | `ZeroCopyBitmapFactory.Windows.cs:212-240`; benchmarks directory |
| N-06 | **Three projection conventions with one agreement test.** `CameraSnapshot.WorldToScreen`, `CanvasFrame.WorldToRaster` (continuous edge mapping), and the compositor's pixel-center rule (`Ceiling(x - 0.5)` in `DrawResidentTile`) all convert world to pixels. The only test touching `WorldToRaster` is the single fixed-case at `ExternalViewportHostTests.cs:36-37`. Rulers, region handles and readout will each pick one. | P2 | 85% | grep of `tests`; `DrawResidentTile` |

**Strengths worth preserving**

| Property | Why it matters for many viewports | Confidence |
| --- | --- | --: |
| No mutable statics in `src` | Control, camera and view-model instances do not share hidden state | 90% |
| `IBackgroundTileSource` is one method; a second real source (`EncodedImageTileSource`) exists | The tile-source seam has been exercised by something other than the sample generator | 90% |
| Native dependency hash-pinned, CI job split with timeouts | Fast, honest failure | 90% |
| Cache key is `(SourceId, TileId, ContentRevision, MipLevel)` | Two viewports can share a payload without display-mapped copies | 85% |
| `RenderMaterialSnapshot` takes descriptors, camera and a payload dictionary | Natural basis for the defect viewer and for ICW-380 area export | 85% |

## 4. MVP registry comparison, viewed through the multi-viewport use case

| Registry row / ticket | Registry says | State at HEAD | Gap for two overview views plus a defect viewer |
| --- | --- | --- | --- |
| Frame context (row 81) | One immutable context: conversions, DIP size, device scale, calibration, units, identity | Raster/world only | Every add-on and the second viewport depend on this. Smallest viable subset: world, raster, DIP, device-pixel conversions plus device scale. Units stay optional. |
| Minimum feature layers (row 82) | Includes rulers, mapping, plot as mandatory | Not implemented, and now contradicts the product decision | Rewrite as base capabilities plus optional add-ons (spec edit, no code). |
| Shared session | Not in registry | Does not exist | Must be added as a requirement: N viewports, one scene, one coordinator, one cache budget. |
| Region selection (ICW-314/337) | Draw, edit, clear | Works; no event | The defect viewer cannot follow it without polling. |
| ICW-380 viewport and area export | New | Proposed | The area export (detailed tiles at 1:1 for a selected region) is the same render problem as the defect viewer. Build it on `RenderMaterialSnapshot` so one pipeline serves both. |
| ICW-347 performance targets | Benchmarked locally | Runtime-matched run pending | Add a two-viewport variant before claiming the targets hold for the full inspection layout. |

## 5. Target shape for next steps

A minimal set of contracts. Each is justified by a failing or missing test above; none is a framework.

| Contract | Owner layer | Shape | Driven by |
| --- | --- | --- | --- |
| `InspectionSession` | host/service layer | Owns scene, source(s), materializer, coordinator, cache budget. `Attach(viewportId)` returns a lease; `lease.PublishInterest(set)`; disposing the lease removes that contribution. | B-V01, N-02 |
| Interest aggregation | coordinator | Per-viewport contributions with reference counts on keys. Cancel a queued key only when zero contributions want it. Ranking uses the union plus per-contribution rank (best rank wins). | N-02 |
| `FrameContext` | Core | Immutable. Spaces: world, raster px, DIP, device px. Conversion methods with defined edge semantics. Optional unit mapper supplied by host. Replaces the three conventions in N-06. | B-V02, N-06 |
| Viewport options | Controls | Small immutable record: navigable bounds, optional focus region, fit mode, interaction toggles. Typed change event with reason. Plus `SelectedRegionChanged`. | B-V03, B-V08 |
| Raster layer stage | Rendering | `IRasterLayer`: draws into the pixel buffer given the frame context and an ordered position. Tile compositing becomes the first stage. Move sparse patches and annotation boxes into layers first, behavior-preserving. | N-03 |
| Item raster style | Core | A small struct (color, thickness, kind) the item or a provider supplies so external `ICanvasItem` sources can draw through the raster path without `SampleAnnotation`. | N-03 |
| Pixel format in the descriptor | Rendering | Declare the format. v1 is Gray8; reject anything else with an actionable error at the adapter edge. | N-04, B-V05 |
| Add-on seam | Controls | Define after one real add-on (a ruler) is built against the frame context. Not before. | B-V07 |

Per-viewport display mapping stays a compositor-time parameter on the viewport (window/level, threshold), never baked into the shared raw payload cache.

## 6. Tests and gates to add (cheapest, most diagnostic first)

These double as the deterministic reproductions the handoff requires before coordinator work.

| # | Test or gate | Fails today? | Proves | Owner |
| --- | --- | --- | --- | --- |
| T0 | Set `whitespace=-trailing-space` for `*.md` in `.gitattributes` (keep the check for source), or have agent templates use `\` or `<br>` for line breaks | Yes (N-01) | Stops the recurring red run | ICW-377 follow-up |
| T1 | Two-viewport interest test using `TaskCompletionSource` gates: publish A, publish B, assert A's queued keys survive; detach A, assert B's survive | **Yes** (B-V01) | Reproduction for ICW-373 and the aggregation design | ICW-373 |
| T2 | Projection agreement property test across `CameraSnapshot`, `CanvasFrame`, compositor pixel-center rule: random cameras, anisotropic scale, fractional sizes, high DPI, zero-size guards | Likely (N-06, `RasterToWorld` zero guard) | One convention for all consumers | ICW-339 |
| T3 | Region-change event test in the consumer host: drag, edit corner, clear, source replacement, unload removes subscription | Yes (B-V03) | Defect viewer can follow region | ICW-314 |
| T4 | Core-only consumer project that references only `InfiniteCanvas.Controls`, asserted on the compiled reference graph, replacing the source-text boundary test | No | Base control stays add-on free | ICW-337 |
| T5 | `EncodedImageTileSource` with a 16-bit and an RGB fixture: assert the chosen policy (reject, or documented conversion with a diagnostic) | Yes (N-04) | Pixel-format contract | ICW-343 |
| T6 | Allocation-budget benchmarks: `RenderMaterialSnapshot` bytes per frame; `PublishInterestSet` with 1, 2, 4 contributions on a fixed queue | Establishes baseline | N-02, N-05 budget | ICW-347 |
| T7 | Add-on lifecycle: attach, frame update, failure, detach twice, `WeakReference` on the view after unload | Not yet written | No leak when a viewport closes | with first add-on |
| T8 | Replace the 26 sleep sites in coordinator tests with gates, starting with the ones guarding ICW-369 to 372 | Partially | Race tests that prove interleaving, not timing | ICW-369 to 372 |

## 7. Recommended order

This stays inside the handoff's proof-first rule: reproduce, then change.

| Step | Work | Depends on |
| --- | --- | --- |
| 1 | Finish the handoff's current lanes. Add **T0** (small, unblocks every later push) and **T1**, **T2**, **T3** as failing characterization tests marked explicit or ignored with ticket links | none |
| 2 | Reconcile the spec: registry rows 81-82, `ICW-337` lines 70-71, and an ADR for the add-on boundary and the session ownership split | decision O-1 |
| 3 | `FrameContext` (T2 goes green), folding in ICW-005 DPI scope | 2 |
| 4 | `InspectionSession` plus interest aggregation (T1 goes green); extract it from `MainWindow` under ICW-349 | 3 |
| 5 | Viewport options and region event (T3 goes green) | 3 |
| 6 | Pixel-format policy (T5) and the item raster style | decision O-2 |
| 7 | Raster layer stage, starting with the behavior-preserving move of existing layers, pinned by `AnnotationRasterBenchmarks` | 3 |
| 8 | First add-on (ruler) in its own assembly, attached to one of two views; then the defect viewer on the `RenderMaterialSnapshot` path, with ICW-380 area export sharing it | 4, 5, 7 |
| 9 | Two-viewport variants of the performance benchmarks and the ICW-347 runtime check (T6) | 4 |

## 8. Decisions needed

| ID | Decision | Recommended default |
| --- | --- | --- |
| O-1 | Confirm base-versus-add-on split for registry rows 81-82 | Base: raster, items, selection, region, frame context, navigation, optional-layer seam. Add-on: rulers, plots, profiles, mapping UI and presets. |
| O-2 | Is v1 strictly Gray8? | Yes; reject other formats at the adapter edge until a consumer needs more. |
| O-3 | Is the defect viewer driven only by host policy from `SelectedRegionChanged`? | Yes. The control publishes, the host decides whether to follow or fit. |
| O-4 | Who approves the first consumer matrix (handoff open question) | Needed before new contracts beyond T0 to T3 and T6. |

## 9. Limits

Static review. I did not run the build, tests or benchmarks, so every performance statement is a risk to measure, not a finding. I did not re-fetch CI run history (the API was rate-limited earlier), so CI status comes from the workflow file, the pinned install script and the handoff's cited run. I did not trace the coordinator races in this pass; their status is taken from ticket state and my earlier source reads.
