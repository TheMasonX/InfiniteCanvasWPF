# InfiniteCanvasWPF — Deep Code Audit

**Repo:** `TheMasonX/InfiniteCanvasWPF` · **Commit:** `519759b` (main, 2026-12-02) · **History:** 144 commits, 2026-07-23 → 2026-12-02
**Method:** static reading of a full clone + `git log`/`git diff --check` analysis + public GitHub Actions page. No build or test run was possible (no `dotnet`; NuGet blocked; CI logs login-gated). Every concurrency claim is therefore from reading, not execution.
**Architecture lens:** Matt Pocock's `improve-codebase-architecture` and `codebase-design` skills (module / interface / depth / seam / adapter / leverage / locality, deletion test, churn weighting). Per the skill, no interfaces are proposed here.
- https://raw.githubusercontent.com/mattpocock/skills/HEAD/skills/engineering/improve-codebase-architecture/SKILL.md
- https://raw.githubusercontent.com/mattpocock/skills/HEAD/skills/engineering/codebase-design/SKILL.md

---

## 1. Executive summary

A disciplined, well-documented 4-month-old codebase (~12k LOC source, 302 tests, 8 ADRs) with genuinely careful low-level work. Its largest problems are the *delivery pipeline* and *accumulated dead weight*, not hidden crashes.

**Five things that matter most**

1. **CI has never passed** (37/37 runs failed). Nothing is gated. (F-01)
2. **A large legacy tile pipeline is unreachable from the shipped app** yet still carries the bulk of the documented lock-chain hazards, churn, and test pinning. The live path is `BackgroundTileMaterializer` + `DrawResidentTile`. (A-1, F-02)
3. **`MainWindow.xaml.cs` is the god module**: 1,541 lines, 58 fields, 72 methods, 65 commits, imports every layer. 39 test assertions string-match its source, blocking refactor. (A-2, F-13)
4. **ADR-0004 contradicts HEAD**: it documents `FrameBufferPool`; today's commit replaced it with a per-frame full-bitmap copy. (F-03)
5. **No DPI handling anywhere** in `src`, in a pixel-inspection tool. (F-07)

**Verified strengths** (so the criticism is calibrated)
- `CameraTransform`: clean lock-free CAS with immutable snapshots.
- Every unsafe draw rectangle is clamped to `[0, Width/Height]` before pixel loops; SIMD loops are guarded by `Sse2.IsSupported` with correct `x + 3 < right` bounds and a scalar fallback.
- Native handle wrapped in `SafeHandle`; `kernel32` P/Invokes are KnownDLLs (no search-order hijack).
- Settings: range validation on load, `long` tile-count math, temp-file + move save.
- Lock order is consistent in the paths I scanned (mechanical scan of every `_cacheGate` block found no calls out to coordinator/budget/logging).
- `Controls` project has zero references to `Sample*`, `Rendering`, or `Spatial` (ADR-0007 boundary holds).
- Nullable warnings as errors; ADR habit; benchmarks exist.

---

## 2. Findings register

Severity reflects likely real-world impact. Confidence is my probability the finding is accurate as stated (fact-level confidence given first where impact is separate).

| ID | Finding | Sev | Conf |
|---|---|---|---|
| F-01 | CI red on all 37 runs | High | 97% fact; DLL cause 65% |
| F-02 | Legacy tile pipeline unreachable from production | High | 80% |
| F-03 | ADR-0004 vs code drift; per-frame copy + clear | High | 95% fact; perf impact 60% |
| F-04 | `_interestSet` multi-word struct read without lock | Low–Med | 80% |
| F-05 | `CoalescingAsyncAction` lost-wakeup window; sync action under lock | Low–Med | 75% / 85% |
| F-06 | Non-LRU eviction in the *live* materializer | Medium | 90% |
| F-07 | No DPI awareness | Medium | 90% none; 70% visible |
| F-08 | Per-frame O(all tiles) work on UI thread | Medium | 90% |
| F-09 | Silent `catch { }` in callback dispatch | Medium | 95% |
| F-10 | Vestigial modules fail the deletion test | Low | 85% |
| F-11 | Docs drift | Low | 95% |
| F-12 | 79-file mega-commit | Low | 100% |
| F-13 | Source-text "wiring" tests | Medium | 95% |
| F-14 | Static Serilog in Core/Rendering | Low | 95% |
| F-15 | Settings reset/migration gaps | Low | 90% |
| F-16 | Coordinator `Dispose` not idempotent | Low | 90% |
| F-17 | Materializer convention-only invariants | Low | 75% |
| F-18 | Spatial/camera nits | Low | 85% |

### F-01 CI has never passed
- **Evidence:** Actions page lists runs 1–37, all "failed"; public annotation: "Process completed with exit code 1" (1 error, 1 warning). Logs not accessible.
- **Verified cause A:** `git diff --check` on `2a67885` → 126 whitespace findings; CI runs a whitespace check.
- **Hypothesis B:** four csproj files copy `..\..\inc\FastNoise2\bin\FastNoise.dll`; no `inc/` is tracked, `.gitignore` doesn't mention it, and the submodule `submodules/FastNoise2Bindings` provides C# bindings only. The reference was added `2026-07-26` (before any CI run). Run 10 ("restore submodules") didn't fix it. A missing `None Include` source with `CopyToOutputDirectory` normally fails the build (MSB3030) — plausible but unverified.
- **Impact:** zero regression gating; every other finding is harder to act on safely.
- **Also:** actions pinned by tag not SHA; no `permissions:` block; no vulnerability scan (assumption: defaults apply).

### F-02 / A-1 Legacy tile pipeline is production-dead (revised from earlier draft)
Production (`MainWindow.xaml.cs:606`) calls only the `GenerateFrozenBitmap(..., residentPayloads, ...)` overload (`ZeroCopyBitmapFactory:187`), which draws via `DrawResidentTile`. The other overloads route to `DrawTile` → `SampleImageTile.TryGetPixelsNonBlocking` → self-generation through the coordinator with a `TileCacheBudget` reservation. Grepping `src`:
- `tryReserveCacheEntry` is never supplied by `App`.
- `TileCacheBudget` is used in production only for the constant `DefaultMaxBytes` (`MainWindow:134`); the class (~250 lines) is otherwise exercised by tests.
- `SetPinnedTiles` is called only from a test; `FrameBufferPool` only from its own tests.

Consequences: the documented "REENTRANT-LOCK CHAIN" (coordinator → budget → tile) and most of `SampleImageTile`'s 1,304 lines (42 commits, #2 hot spot) describe code the app doesn't run. Tests keep it alive. **Caveat:** benchmarks or an unseen caller could use it; confidence 80%.

### F-03 ADR-0004 vs HEAD
- ADR-0004 header: **Accepted**; body: "remains Proposed"; ADR index: **Proposed**.
- It specifies `FrameBufferPool` + composition fence. Commit `2a67885` (message: "replace the frame buffer pool with a copy-on-completion frozen raster snapshot") switched to `new WriteableBitmap(bitmap)` every frame (`MainWindow:620`), plus `NativeMemory.Clear` of the whole section every frame.
- Worst case at the 4096² clamp: ~64 MiB cleared + ~64 MiB copied per frame. Class is still named `ZeroCopyBitmapFactory`.
- **Unmeasured.** No benchmark found for this handoff at large sizes.

### F-04 `_interestSet` data race
`ViewportInterestSet` is a multi-field `readonly record struct`. `TileWorkItem.AddClaimant` registers `claimantToken.Register(() => RemoveClaimant(id))`; that callback runs on the cancelling thread and reads `_interestSet` (via `ShouldCancelWhenNoClaimants`) without the coordinator `_lock`, while `PublishInterestSet` overwrites it under the lock. Torn read → wrong cancel decision (violates the project's own "no flash" rule). Also `default(ViewportInterestSet)` bypasses the null-guard constructor → later NRE. Mostly relevant to coordinator work the live materializer path also uses.

### F-05 `CoalescingAsyncAction`
- `RequestAsync` starts a new run only if `_processingTask.IsCompleted`; `ProcessAsync` decides to exit under the lock *before* its task completes. A request in that gap sets `_requested` and is never started. Tiny window, real.
- The first `ProcessAsync()` call executes synchronously inside `lock (_gate)` until its first `await`, so the action's synchronous prefix runs under the gate.

### F-06 Eviction is not LRU (live path)
`BackgroundTileMaterializer.EvictForAdmission` evicts `_resident.FirstOrDefault(...)` not pinned and not the requested key: dictionary order, no recency. O(N) per eviction under `_gate`. Pinned (visible) keys are protected, so impact is prefetch/behind-viewport thrash on scroll-back. Also `TryGetBestResident` does up to ~16 dictionary probes keyed by a two-string struct under `_gate`, per tile, per frame.

### F-07 No DPI handling
Zero DPI APIs in `src` (`GetDpi`, `PixelsPerDip`, `TransformToDevice`, `DpiScale` — none). Raster is sized from `ViewportHost.ActualWidth/Height` (DIPs) and shown via a stretching `Viewbox`; no `BitmapScalingMode`/`SnapsToDevicePixels` handling; no manifest found. ICW-005 ("dpi-aware-resize-and-surface-policy") is an unfilled template stub (Status "Proposed" vs "To Do"). At 125–200% scaling the raster is likely upscaled → blur and non-integer mapping. Unknown: whether DIP-resolution rendering is intentional.

### F-08 Per-frame scaling
On the UI thread each frame: linear `_tiles.Where(Intersects)` over *all* tiles; `completedTiles.Average` over all tiles; `tiles.OrderBy().ThenBy()` (alloc + sort) inside the factory under `_lifetimeGate`; whole-section clear + copy (F-03). Fine at 64 tiles; the README targets growing live strips.

### F-09 Observability
`TileWorkItem.Dispatch*` has four bare `catch { }`; `SampleImageTile` two more. A throwing completion callback leaves no log or counter. (Note: I verified these swallow, so a throwing callback does **not** cause double `HandleWorkStopped`.)

### F-10 Deletion-test failures
- `RenderRequestTracker.IsCurrent` cannot be false: render is single-flight via `CoalescingAsyncAction`, and `BeginRequest` is only called in `RenderFrameAsync`. (The control-side `CanvasFrameIdentity.CanReplace` guard *is* live.)
- `CanvasLayerPlan` is constructed per frame (8 descriptors) but never read in `src`; `IsVisible` uses `First()` and throws for absent kinds.
- `CanvasFrame.Revision` duplicates `Identity.RenderSequence`, policed by a runtime equality check; `checked((int)RenderSequence)` overflows at 2³¹ frames.
- `FrameBufferPool` (146 lines), `TileCacheBudget`, `SetPinnedTiles` (see F-02).

### F-11 Docs drift
README names `CanvasViewportViewModel<T>` (no such type; `CanvasViewModel`/`MainViewModel` exist). ADR index omits ADR-0008 (file exists). 53 of 252 tickets (21%) are boilerplate stubs. 481 markdown files vs ~119 `.cs` files. Prior audit docs not reconciled against HEAD (not verified by me).

### F-12 Commit hygiene
`2a67885`: 79 files, +5,909 / −891, ~10 unrelated changes (labels, taxonomy, ordering, materializer gating, buffer pool replacement, annotation extraction, zoom UX, mip lookup, docs). Unreviewable as a unit; source of the 126 whitespace failures.

### F-13 Source-text tests
39 `Does.Contain`/`Does.Not.Contain` assertions on production *source text* across 9 test files, e.g. asserting `MainWindowCodeBehind` contains `"_backgroundTileMaterializer.SetPinnedKeys(visibleTileKeys);"`. These pin implementation shape and will fail on the refactor in A-2. The boundary tests are similarly text-based.

### F-14 Logging
`Serilog.Log` static used directly in Core, Rendering, and App; `ILogger` appears only in the host wiring. No injection seam; tests can't observe logs without touching global state. `Log.Verbose` with >3 args likely allocates a params array even when disabled (60%, unverified).

### F-15 Settings
Good validation, but: one bad field resets *all* settings and the next save overwrites the evidence (no backup); `CurrentVersion` mismatch discards everything (no migration chain; legacy handled ad hoc); fixed `settings.json.tmp` name races across two instances; `Save` isn't wrapped (IOException at shutdown); `Core` holds generator settings (seed, noise octaves, objects-per-tile), mild leakage against ADR-0007's "reusable canvas" story.

### F-16 `TileWorkCoordinator.Dispose`
Second call → `_disposeCts.Cancel()` on a disposed CTS throws `ObjectDisposedException`. `_disposed = true` is set after the CTS is disposed, leaving a window where `Request` throws at `_disposeCts.Token`.

### F-17 Materializer invariants held by convention
`onWorkAdmitted` mutates `_inFlightAttemptIds` without taking `_gate`; it's safe only because its sole call site (`TileWorkCoordinator:234`) is inside `Request`, invoked while the same thread holds `_gate` (reentrant). `Request` releases `_gate` between reservation and `_coordinator.Request`, so `AdvanceScene` can interleave → one wasted generation for a stale epoch (stale-count path handles it safely). Lock order: `_gate` → coordinator `_lock`; I found no reverse acquisition.

### F-18 Nits
`LiveSpatialIndexService.PublishSnapshotAsync` silently returns when a publish is in flight (no re-run flag; items wait for the next call); `Query` makes ~3 copies; `CameraTransform` allocates closures per pan/zoom, has no finiteness check on computed offsets, and duplicates projection logic in `CameraSnapshot`. (The extreme scale constants carry a "do not touch" comment; I treated them as intentional and did not flag them.)

---

## 3. Architecture opportunities (Pocock vocabulary)

Churn hot spots (commits): `MainWindow.xaml.cs` 65 · `SampleImageTile.cs` 42 · `ZeroCopyBitmapFactory.Windows.cs` 29.

**A-1 — Retire the legacy tile pipeline (Strong).** Deletion test: removing `TileCacheBudget`, `tryReserve` plumbing, `SampleImageTile` self-generation, `DrawTile`, and `FrameBufferPool` would *not* make complexity reappear in callers, because production doesn't call them. Gain: locality (one live path: `BackgroundTileMaterializer` behind the `IBackgroundTileSource` seam, which already has real adapters per ADR-0008), removal of the documented lock-chain foot-gun, and a smaller `SampleImageTile`. Prerequisite: decide whether any benchmark/tooling legitimately needs it.

**A-2 — Deepen `MainWindow` (Strong).** It is composition root + scene source + render orchestrator + settings store + UI handlers. A real seam exists (`ICanvasSceneSource` / `CanvasFrame`, two adapters: the app and the external-host tests). Blockers: F-13 tests. Sequence: replace source-text tests with behavior tests at the control/host seam first.

**A-3 — Split rasterization from native memory in `ZeroCopyBitmapFactory` (Worth exploring).** 1,007 lines mixing section lifetime, compositing, and drawing. Reopen ADR-0004 since it is already stale (F-03).

**A-4 — Delete or justify vestigial modules (Worth exploring, cheap):** `RenderRequestTracker`, `CanvasLayerPlan`, duplicate `Revision` (F-10).

**A-5 — Logging seam (Speculative).**

**Recommended order:** F-01 (green CI) → split/clean `2a67885`-style changes going forward → A-1 → test rewrite → A-2.

---

## 4. Hypotheses investigated and refuted

| Hypothesis | Result |
|---|---|
| Use-after-free of the scratch section on shutdown | Refuted: `Task.Run(token)` doesn't abort a started delegate; `DisposeAsync` awaits the worker before `_scratchBuffer.Dispose()`. |
| Throwing callback double-decrements active count | Refuted: `Dispatch*` swallow exceptions. |
| ABBA deadlock coordinator/budget/tile | Not present at HEAD; and the chain isn't on the live path. |
| SIMD crash on ARM64 | Refuted: guarded + scalar fallback (perf gap only). |
| Byte-accounting drift in materializer | Refuted: payload length validated against canonical dimensions. |
| `WINDOWS` constant defined only in Debug | Likely benign (80%): SDK defines it for `-windows` TFMs; couldn't build to confirm. The explicit Debug-only define is redundant. |

---

## 5. Assumptions
1. HEAD at audit time is `519759b`; the tarball matched the clone.
2. The Actions page showed the complete run list and statuses accurately.
3. The sample inspection domain is representative of intended use (growing strips, pixel readout).
4. Windows is the only runtime target; no ARM64 requirement stated.
5. No reflection/XAML/benchmark path reaches the legacy pipeline (F-02).

## 6. Open questions
1. Which CI step fails? (Please open a failing run's log.)
2. Where should `FastNoise.dll` come from in CI and on a fresh clone?
3. Is the per-frame clear+copy acceptable at target resolutions? Any measurements?
4. Target tile counts and live-strip lengths?
5. Is DIP-resolution rendering deliberate?
6. Do benchmarks or tooling need the legacy `SampleImageTile` generation path?
7. Are `docs/audits/` findings resolved at HEAD?
8. Is ARM64 supported (SIMD is x86-only)?

## 7. Coverage and limits
**Read in full or targeted:** Core (most), Spatial (all), `TileWorkCoordinator`, `TileCacheBudget`, `BackgroundTileMaterializer`, `CanvasFrame`, `CanvasControl.PublishFrame`, `ZeroCopyBitmapFactory` (interop, bounds, production overload), `RenderFrameAsync`, settings persistence, ADR-0004/0007/index, CI config, churn/commit analysis.
**Not read:** most of `CanvasControl*` and annotation UI, bulk of `SampleImageTile` and `SampleImageGenerator`, ViewModels internals, most tests, benchmark code, contents of the audit corpus.
**Not possible:** build/test execution, NuGet advisory lookup, CI logs.
