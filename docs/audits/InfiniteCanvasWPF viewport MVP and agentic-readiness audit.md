# InfiniteCanvasWPF: viewport MVP and agentic-readiness audit

**Repo:** TheMasonX/InfiniteCanvasWPF, `main` @ `9737722` (149 commits, 2026-12-02) **Mode:** static. I cloned HEAD and read source, CI, requirements, board and today's peer audit. My sandbox has no .NET toolchain, so nothing was built or run. GitHub API was rate-limited, so CI status is derived from repo contents, not run logs.

## 1. Verdict

| Axis | Result | Confidence |
| --- | --- | --: |
| Demo MVP (README: pan/zoom, tiles, defects, selection, live strip) | Met | 90% |
| Consumer viewport MVP contract (registry, 2026-08-22) | 1 met / 3 partial / 2 not met, of 6 rows | 80% |
| CI as a gate | Structurally red: a clean checkout cannot build | 98% |
| Agentic-friendliness | Strong process scaffolding, weak mechanical gates | 85% |

Missing-feature calls are grep-based on the names the registry uses. A feature built under a different name would be a false negative.

## 2. MVP scorecard (registry section "Target consumer viewport MVP contract")

| Row | Status | Evidence | Gap |
| --- | --- | --- | --- |
| Viewport compatibility: visible/navigable/inspection/target/focus areas, fit-to-width/height state, manual-operation notifications | **Not met** | 0 hits in `src` for `NavigableArea\|InspectionArea\|TargetArea\|FocusArea\|ManualOperation`. `FitToWidth/Height` appears only in `MainWindow.xaml.cs` (host, 5 hits), not in `CanvasControl`. | Area model and fit state live outside the reusable control. |
| Interaction modes: wheel, modifier, drag-pan, anchor-pan, region-select, keyboard via bounded options | **Partial** | Wheel, drag and anchor pan live in `CanvasControl`. Region selection and keyboard exist in new `CanvasControl.Region.cs`. No options type. ICW-313 is Proposed/P3. | Behavior exists; the host cannot select it through an options model. |
| Frame context: one immutable context for coordinate conversion, units, calibration, device scale, identity | **Partial** | `CanvasFrame` carries raster, viewport, items, identity and revision. 0 hits for `Units\|Calibration\|PhysicalUnit` in `src`. Projection math is duplicated: README formula, `Region.cs` `ToWorld/ToScreen`, host tile-grid code. | Identity done; conversion and units not unified. |
| Minimum feature layers (8): raster, display mapping, annotations, sparse imagery, tile grid, rulers, readout, plot/profile | **Partial, 5 of 8** | Present: raster, annotations, sparse imagery, tile grid (host overlay), pixelometer. 0 `src` hits for `Ruler`, `Plot`, `Threshold\|Colormap\|DisplayMapping`. | Rulers, plot/profile and display mapping absent. |
| Display mapping: raw, threshold, colormap, physical units | **Not met** | Gray8 raw only. | Needs a contract and a place in the `DrawTile` hot path. |
| Inspection workflow: point and region select, feature values, labels, tooltips, readout, clear on regen | **Mostly met** | ICW-334 and ICW-314 Done. Region selection is new. Only 1 STA test covers it (`CanvasControlConsumerHostTests.cs:715-731`). | No visible `SelectedRegion` change notification in the 80 lines I read (60%). Verify the rest of the file. |

**Other MVP-adjacent state**

| Item | State | Confidence |
| --- | --- | --: |
| Sample-type isolation (ICW-343/349) | Board says active composition still consumes sample tile and annotation types. Zero-reference boundary test exists for `Controls`. | 85% |
| 100k boxes @ 60 fps / 1M boxes > 1 fps (ICW-347) | Benchmarked locally: 4.678 ms and 44.535 ms. Runtime-matched Release run still pending. Benchmark met, runtime unproven. | 90% |
| Frame stability HARD CONSTRAINT | Delivery mechanism no longer in production path (V-02). | 97% |

## 3. Verified findings

| ID | Finding | Sev | Conf | Evidence |
| --- | --- | --- | --: | --- |
| V-01 | **CI cannot build a clean checkout.** `inc/` is untracked (`git ls-files` shows 0 DLL or `inc/` entries). Three projects copy `inc/FastNoise2/bin/FastNoise.dll`: Rendering.csproj:13, App.csproj:20, Tests.csproj:37 (the peer audit named two). `ci.yml` has no step that builds or fetches it. Every tracker "passes" line is local-machine evidence. ICW-335 is Done, but its next step ("verify the next GitHub Actions run") never closed. | P1 | 98% | csproj lines above; `ci.yml` |
| V-02 | **Frame-stability invariant points at unused code.** `FrameBufferPool` has 0 references in `src` outside its own file. `MainWindow.xaml.cs:731` does `new WriteableBitmap(bitmap)`. The registry rows "Frame surface reuse" and "Frame stability" cite the pool and ICW-318 as DELIVERED. `FrameBufferPoolTests` (7) validate a class nothing ships. Copy cost is unmeasured. Independently confirms peer F-07. | P2 | 97% (non-use) | grep across `src`; registry |
| V-03 | **Coordinator `Dispose` is racy and not idempotent.** Order is `CancelAll()` → `_disposeCts.Cancel()` → `.Dispose()` → lock → `_disposed = true`. Admission stays open through the CTS teardown. A second `Dispose` calls `Cancel` on a disposed CTS (ODE per BCL behavior). Confirms peer F-03. | P2 | 90% | `TileWorkCoordinator.cs:461-471` |
| V-04 | **`CoalescingAsyncAction` lost wakeup.** `RequestAsync` restarts the worker only if `_processingTask.IsCompleted`. `ProcessAsync` decides to exit under the lock, but the Task flips to completed afterward. A request in that gap sets `_requested` and gets the old task back. Confirms peer F-05. | P2 | 88% | `CoalescingAsyncAction.cs` `RequestAsync`/`ProcessAsync` |
| V-05 | **Live append commits per row, publishes per batch.** Inside the loop: `_tiles.AddRange`, `AppendTiles`, `_tileBoundsById`, `_arrivingDefects`, `_webEdges.AppendReport`. After the loop: `_pendingRows`, `_sceneBounds`, revisions, `SceneChanged`. The `return` after `await` (live disabled) leaves earlier rows committed. Nuance beyond peer F-02: `_pendingRows` is not decremented and queued defects are retained, so the next successful tick converges. It is demo-host code, not the reusable control. I rate it **P3 for MVP**, rising to P2 if this pattern is copied into a consumer's acquisition path. 0 tests cover live append. | P3 | 90% (mechanism) | `MainWindow.xaml.cs` `AppendLiveRowAsync` |
| V-06 | **Withdrawn: "Release compiles the fallback rasterizer".** Previously reported in this series. `Rendering.csproj:35` defines `WINDOWS` only for `Debug\|net10.0-windows`, but the .NET SDK defines `WINDOWS` implicitly for any `-windows` TFM in every configuration. The manual define is redundant. Corroboration: all of `ZeroCopyBitmapFactory.Windows.cs` is wrapped in `#if WINDOWS`, and the board repeatedly reports App Release builds and Windows tests passing. Recommend deleting the misleading conditional group and adding a one-line Windows-test assertion that the symbol is defined. | n/a | 85% | csproj; `#if WINDOWS` at file line 1 |
| V-07 | **Done with red tests.** ICW-363 is Done with Core at 244/246 (disk-space failures in two settings-persistence tests). | P3 | 95% | board row ICW-363 |
| V-08 | **Board contradicts itself.** ICW-021 To Do (superseded by ICW-318 Done). ICW-028 To Do (ICW-317 Done). ICW-019 To Do (ICW-007 Done). ICW-110 To Do with evidence "all entry points delegate". ICW-142 In Progress with next step "Keep complete". ICW-141 Proposed with "all waves complete". ICW-104 and ICW-305 duplicate each other. I read only the first \~120 lines of the 266-line board, so there may be more. This is board text, not code-traced. | P3 | 85% | `active-tasks.md` |

**Peer items I did not independently trace.** F-04 (claimant registration disposal under lock, peer 91%) and F-06 (non-atomic `ViewportInterestSet` read, peer 91%). I assign no confidence of my own. Peer F-01 is covered by V-01.

## 4. Agentic-friendliness

**Present and working**

| Mechanism | Note |
| --- | --- |
| In-repo agent contract + 7 skills | `.github/agents/infinitecanvas.agent.md`; skills for task-tracker, council, codebase-audit, profiling-evidence and others |
| Requirements registry with invariants and ticket links | Highest-value artifact for agents; regression-checklist step exists |
| ADRs (8), handoffs (62), schema-validated tickets (252) | `Validate-TaskTracker.ps1` runs in CI |
| Nullable warnings as errors | `Directory.Build.props` |
| Consumer-host and boundary tests | `CanvasControlConsumerHostTests` (26), `CanvasBoundaryZeroReferenceTests` |

**Missing or weak (all verified in repo)**

| ID | Gap | Why it slows agents |
| --- | --- | --- |
| A-01 | Single serial Windows job. Order: build → tests → benchmark build → tracker → whitespace. | Cheap checks run last, after the 5-minute step that already failed. |
| A-02 | No `timeout-minutes`, `--blame-hang-timeout`, or `--blame-crash` in `ci.yml`. | A deadlock (peer F-04) hangs the job to the platform default instead of failing fast. |
| A-03 | `coverlet.collector` is referenced but CI never passes `--collect`. | Coverage tooling is inert; no coverage signal exists. |
| A-04 | No `TreatWarningsAsErrors`, no `.editorconfig`, no `global.json` (CI uses floating `10.0.x`), no `Directory.Packages.props`, no format check. | Agents get no style or analyzer feedback loop; SDK drift can change results. |
| A-05 | 9 test files read source text (24 `ReadAllText/ReadAllLines` sites): `EpochWiringTests`, `FrameShellWiringTests`, `LayerVisibilityWiringTests`, etc. | They pass when behavior is broken and fail on harmless refactors. Two handoffs/tickets (AGT-009, ICW-206) were repairs of stale wiring assertions. They exist because `MainWindow.xaml.cs` (1,653 LOC) has no behavior-level seam. |
| A-06 | 26 `Thread.Sleep/Task.Delay` sites in tests; no injected barrier seams in coordinator or `CoalescingAsyncAction`. | The races in V-03/V-04 cannot be pinned deterministically, so they stay unfixable-with-evidence. |
| A-07 | Benchmarks are built in CI, never run or gated. | Perf requirements in the registry have no regression tripwire. |
| A-08 | `Validate-TaskTracker.ps1` checks schema only. | V-07/V-08 pass validation. |
| A-09 | Board rows are often 1-2 KB each; 252 tickets, 132 audit files, 62 handoffs. | High context cost per agent session; weak signal about what is live. |

## 5. Proposed gate stack (cheapest first)

| # | Gate | Catches | Cost | Notes |
| --- | --- | --- | --- | --- |
| G0 | MSBuild `Error` target in `Directory.Build.targets`: fail with a targeted message if `inc/FastNoise2/bin/FastNoise.dll` is absent | V-01 locally and in CI, in seconds | Trivial | Pair with the pinned native provisioning step under ICW-129 |
| G1 | Separate fast job (ubuntu or windows): tracker validate, whitespace, `dotnet format --verify-no-changes`, doc link check | A-01, A-04 | \~30 s | Runs in parallel with the build |
| G2 | Semantic tracker checks: unique IDs; `Done` requires no failing counts in evidence; a "superseded by" link requires `Done/Archived`; next step "Keep complete" requires `Done` | V-07, V-08 | Small script | Extend existing validator |
| G3 | Job `timeout-minutes` plus `--blame-hang-timeout 2m --blame-crash`; upload TRX | A-02 | Config | Makes deadlocks fail in minutes |
| G4 | `TreatWarningsAsErrors` with a baselined `.editorconfig`; add `global.json` and central package versions | A-04 | One-time cleanup | Introduce at current warning count, then ratchet down |
| G5 | Pure-logic test split (`[Category]` or a separate project): coordinator, coalescing, camera, zoom policy, spatial, bounded numeric. Run on any OS in seconds. | Faster inner loop for agents | Medium | Confirm these do not touch the native noise DLL (not verified) |
| G6 | Deterministic interleaving seams (internal test hooks or injected scheduler) for V-03, V-04, peer F-04/F-06, plus a live-append failure-injection test for V-05 | The race class itself | Medium | Fix and test together, not separately |
| G7 | Replace source-text wiring tests with behavior tests as `MainWindow` logic is extracted (ICW-022); keep structural rules as reflection-based architecture tests | A-05 | Ongoing | Delete each wiring test when its behavior test lands |
| G8 | Allocation-budget benchmark gate (BenchmarkDotNet `MemoryDiagnoser` bytes, not wall time) on the aggregate annotation path; turn on `--collect` coverage and report only | A-03, A-07 | Medium | Allocation is stable across machines; frame time is not |

## 6. Recommended order

1. **G0 + V-01 fix + G3.** Until CI builds, nothing else is corroborated.
2. **G1 + G2.** Cheap, and they stop board drift.
3. **G6 with V-03 and V-04 fixes.** Then peer F-04 and F-06 once re-traced.
4. **V-02 decision.** Either wire `FrameBufferPool` back in, or retire it, `FrameBufferPoolTests` and the two registry rows, and rewrite ADR-0004. Benchmark the copy path first.
5. **MVP slices, in dependency order:**
   1. A single `FrameContext` that replaces the three duplicated projections and carries units and calibration.
   2. A display-mapping contract (threshold/colormap) in the raster path. Coordinate with ICW-004 SIMD work.
   3. Rulers as an overlay layer on `FrameContext` (the overlay API already exists).
   4. A host-fed profile plot layer.
   5. A viewport area model with fit state and a manual-operation notification.
6. **G4, G5, G7, G8** as capacity allows.

## 7. Open questions

- Live append paused mid-batch: discard staged rows or keep each completed row? Either is fine if applied uniformly (V-05).
- Do rulers, plot and display mapping belong in `InfiniteCanvas.Controls`, or in a host-supplied layer package? The registry says the viewport "must support" them, but ADR-0008 keeps domain mapping outside reusable contracts.
