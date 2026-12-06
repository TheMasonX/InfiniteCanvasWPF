I'll start by pulling up the repo.

The API is rate-limited, so I'll try the tarball route instead.

Got the full repo. Extracting and surveying structure and size.

~12k LOC of source plus 481 markdown files (a lot of prior audit history). Let me see the source files by size, project references, and CI.

Noted several things to verify (e.g. `inc/FastNoise2` native DLL referenced but not in the tree). Now let me find Matt Pocock's architecture skill so I apply the right framework.

Let me pull the actual skill text (and the `codebase-design` vocabulary it depends on) from the source repo.

The skill's method is clear: deletion test, depth/seam/locality vocabulary, hot-spot weighting via git history, and respect ADRs. The tarball has no history, so I'll try a real clone for churn data.

Clone worked — I'll pin the audit to commit `519759b` (HEAD, Dec 2 2026). Now churn hot spots and project docs.

Two early leads: the ADR index lists 7 ADRs but the tree has 8, and `inc/FastNoise2` isn't tracked. Let me verify both before going into code.

ADR-0008 missing from the index is confirmed. The native `FastNoise.dll` path needs a closer look — let me see how it's supposed to be provisioned.

That's a major lead: recent CI runs are **failing**. Let me get the full run history to see when it broke.

All 25 visible runs (13–37) failed. Let me check older runs and see whether the failure reason is publicly visible.

CI has failed on **all 37 runs**, ever. The run page mentions "1 error and 1 warning" — let me pull the annotation text.

Missed a closing brace. Rerunning.

`LayerPlan` is carried on every frame but nothing in `src` reads it — a deletion-test candidate. Before reading the big files, I'll run a pattern sweep to prioritize risk areas.

Notable: 1 `async void`, 66 `Interlocked` sites (heavy lock-free design), and several swallowed exceptions in the coordinator. Let me read `TileWorkCoordinator` — the most concurrency-dense file.

`MainWindow` has 58 fields, 72 methods, and a 206-line `RenderFrameAsync`, and imports every layer. Let me read the render pipeline closely — that's where correctness bugs most likely hide.

# InfiniteCanvasWPF: Code Audit Report

I ran out of tool calls before I could write this to a `.md` file, so it's inline and copyable. The audit covers roughly 60% of the high-risk code, and the coverage section at the end lists what I did not read. If you want a file, say so and I'll generate it and finish the unread areas.

**Scope:** `TheMasonX/InfiniteCanvasWPF`, commit `519759b` (main, 2026-12-02), plus the repo's Actions page. I could not build or run anything, so every concurrency finding comes from static reading.

---

## 1. Executive summary

This is a well-engineered 4-month-old codebase (144 commits, about 12k LOC of source) with unusually disciplined documentation and some genuinely careful low-level work. Its biggest problems are around the code, not in it.

**Top findings**

1. **CI has never passed.** All 37 workflow runs failed (confidence 97%). The failing step isn't publicly visible, but two verified causes exist (F-01).
2. **ADR-0004 is contradicted by HEAD.** Today's mega-commit replaced the documented `FrameBufferPool` design with a per-frame full-bitmap copy, and the ADR still describes the old design (F-02).
3. **`MainWindow.xaml.cs` is the architectural bottleneck.** It has 1,541 lines, 58 fields, 72 methods, 65 commits and imports every layer. Meanwhile 39 test assertions string-match its source text, so those tests will resist the refactor it needs (A-1).
4. **The tile-work pipeline holds together by comments.** The lock order is correct today, but only a code comment keeps it that way (F-03 to F-06).
5. **No DPI handling exists.** On scaled displays this likely means blurry rasters in a pixel-inspection tool (F-07).

**Strengths** (verified, not assumed)
- `CameraTransform` is a clean lock-free CAS design.
- Unsafe pixel writes are consistently clamped to `[0, Width/Height]`.
- SIMD paths are guarded by `Sse2.IsSupported`.
- Native handles use `SafeHandle`.
- Settings validation is thorough, and saves go through a temp file and move.
- The `Controls` project has zero references to `Sample*`, `Rendering` or `Spatial`, which backs up ADR-0007.

---

## 2. Findings

| ID | Finding | Severity | Confidence |
|---|---|---|---|
| F-01 | CI red on 37/37 runs | High | 97% (fact) / 65% (DLL cause) |
| F-02 | ADR-0004 vs code drift, plus per-frame copy | High | 95% facts / 60% perf impact |
| F-03 | Data race on `_interestSet` | Low-Med | 80% |
| F-04 | `CoalescingAsyncAction` lost-wakeup window | Low-Med | 75% |
| F-05 | `TileWorkCoordinator.Dispose` not idempotent | Low | 90% |
| F-06 | `TileCacheBudget` eviction not LRU | Medium | 90% |
| F-07 | No DPI awareness | Medium | 90% / 70% visible |
| F-08 | Per-frame O(all tiles) scans | Medium | 90% |
| F-09 | Silent `catch { }` blocks | Medium | 95% |
| F-10 | Dead or vestigial modules | Low | 85% |
| F-11 | Documentation drift | Low | 95% |
| F-12 | 79-file commit | Low | 100% |
| F-13 | Source-text "wiring" tests | Medium | 95% |
| F-14 | Static Serilog in Core and Rendering | Low | 95% |
| F-15 | Settings reset and migration gaps | Low | 90% |
| F-16 | Spatial and camera nits | Low | 85% |

### F-01: CI has never passed
- **Evidence:** the Actions page lists runs 1–37, all marked failed. The public annotation says only "Process completed with exit code 1" (logs are login-gated).
- **Cause 1 (verified locally):** the whitespace check (`git diff --check`) reports 126 findings on `2a67885`.
- **Cause 2 (hypothesis):** four csproj files copy `..\..\inc\FastNoise2\bin\FastNoise.dll`. No `inc/` directory is tracked, and the submodule at `submodules/FastNoise2Bindings` provides only C# bindings. Run 10, "restore submodules", didn't turn CI green.
- **Impact:** nothing is gated, including the 302 tests, so regressions go unseen.

### F-02: ADR-0004 vs HEAD
- ADR-0004's header says **Accepted**, its body says it "remains Proposed", and the ADR index says **Proposed**.
- It describes `FrameBufferPool` plus a composition fence. Commit `2a67885` replaced that with `new WriteableBitmap(bitmap)` on every frame (`MainWindow.xaml.cs` ~line 600). Only `FrameBufferPoolTests` still use the pool.
- At the 4096×4096 clamp, that copy is about 64 MiB per frame. The class is still named `ZeroCopyBitmapFactory`.
- **Unmeasured:** whether the copy matters at real viewport sizes. I didn't see a benchmark for it.

### F-03: `_interestSet` data race
- `ViewportInterestSet` is a multi-field `record struct`. `TileWorkItem.RemoveClaimant` reads it without `_lock`. It is reached from the `claimantToken.Register(...)` callback in `AddClaimant`, while `PublishInterestSet` overwrites it under the lock.
- A torn read can mis-decide a cancellation, which is the "no-flash" rule the code is trying to protect.
- `default(ViewportInterestSet)` also bypasses the null-guard constructor, so a later `Contains` throws a `NullReferenceException`.

### F-04: `CoalescingAsyncAction`
- `RequestAsync` checks `_processingTask.IsCompleted`, but `ProcessAsync` decides to exit under the lock *before* its task completes. A request landing in that gap sets `_requested` and is never started.
- Separately, the first action invocation runs synchronously inside `lock (_gate)`, because `ProcessAsync()` is called under the lock and runs to its first `await`. A blocking action therefore stalls other callers.

### F-05: Dispose
- A second `Dispose()` calls `_disposeCts.Cancel()` on a disposed source, which throws.
- `_disposed = true` is set *after* the CTS is disposed, leaving a window where `Request` throws `ObjectDisposedException` at `_disposeCts.Token`.

### F-06: Cache budget
- Eviction is `FirstOrDefault` over dictionary order. There is no recency tracking, so scrolling back can evict the tile you just left. Each eviction is O(N) under the lock, and `IsCacheEntryGenerated` is invoked under the budget lock.
- `SetPinnedTiles` and `SetPinnedKeys` each clear the *other's* set. `SetPinnedTiles` is only called from a test.
- `DescribeStatus()` enumerates all entries under the same lock that `Request` needs.

### F-07: DPI
- There are zero DPI API calls in `src`. The raster size comes from `ViewportHost.ActualWidth/Height` (DIPs), displayed through `Viewbox Stretch=Fill`.
- ICW-005 ("dpi-aware resize") is an unfilled template stub.
- Whether this is intentional is an open question.

### F-08: Scalability
- Each frame runs `_tiles.Where(...)` over all tiles and `completedTiles.Average(...)` over all tiles, on the UI thread.
- Fine for 64 tiles, but the README advertises growing live strips.

### F-09: Observability
- `TileWorkItem.Dispatch*` has four bare `catch { }` blocks, and `SampleImageTile` has two more. A failing completion callback leaves no trace.

### F-10: Deletion-test failures
- `RenderRequestTracker.IsCurrent` can never be false, because rendering is single-flight through `CoalescingAsyncAction`.
- `CanvasLayerPlan` is built on every frame but never read in `src`. `IsVisible` also throws if a kind is absent from the plan.
- `CanvasFrame.Revision` duplicates `Identity.RenderSequence`, and a runtime check enforces that they match.
- `checked((int)RenderSequence)` overflows at 2³¹ frames.
- `FrameBufferPool` is production-dead.

### F-11 to F-16 (brief)
- **Docs drift (F-11):** the README names `CanvasViewportViewModel<T>`, which does not exist. The ADR index omits ADR-0008. 53 of 252 tickets (21%) are boilerplate stubs.
- **Commit hygiene (F-12):** `2a67885` has 79 files, +5,909/−891, and bundles about ten unrelated changes.
- **Test brittleness (F-13):** 39 `Does.Contain` assertions on production source text across 9 test files.
- **Logging (F-14):** Serilog's static `Log` is called directly from Core, Rendering and App, with no injection seam.
- **Settings (F-15):** one invalid field resets *all* settings, and the next save overwrites the bad file. A version mismatch also discards everything.
- **Spatial and camera nits (F-16):**
  - `PublishSnapshotAsync` silently returns when a publish is in flight.
  - `Query` makes about 3 copies.
  - `CameraTransform` allocates closures per pan or zoom and has no finiteness check on computed offsets.

---

## 3. Architecture candidates

These use the vocabulary from Matt Pocock's `improve-codebase-architecture` skill: module, interface, depth, seam, adapter, leverage, locality, and the deletion test. The skill scans for "deepening opportunities". Source: [skill](https://raw.githubusercontent.com/mattpocock/skills/HEAD/skills/engineering/improve-codebase-architecture/SKILL.md) and [codebase-design](https://raw.githubusercontent.com/mattpocock/skills/HEAD/skills/engineering/codebase-design/SKILL.md). Following the skill, I propose no interfaces here.

- **A-1, Strong: the `MainWindow` module.**
  - It acts as composition root, scene source, render orchestrator, settings store and UI.
  - Churn: 65 commits, the top hot spot.
  - A seam already exists at `ICanvasSceneSource` and `CanvasFrame`, and it has two adapters (`MainWindow` and the external-host test), which makes it a real seam.
  - Deleting `MainWindow` would scatter its complexity across several callers, so it is earning its keep as a module but is far too wide.
  - **Blocker:** the 39 source-text tests (F-13).
- **A-2, Strong/Worth exploring: the tile-work pipeline.**
  - It spans `TileWorkCoordinator`, `TileCacheBudget`, `BackgroundTileMaterializer` and `SampleImageTile`.
  - `Request` takes 10 parameters, callbacks run under the lock, and locality is poor. Admit, cancel and evict semantics are spread across four modules.
  - Lock order (coordinator → budget → tile) holds today; I mechanically scanned every `_cacheGate` block and found no reverse calls. The only guard is a comment.
  - **Caveat:** I did not read `BackgroundTileMaterializer`.
- **A-3, Worth exploring: `ZeroCopyBitmapFactory`.**
  - At 1,007 lines it mixes rasterization with native memory. Reopening ADR-0004 is warranted because the ADR is already stale.
- **A-4, Worth exploring (cheap): delete or justify the F-10 modules.**
- **A-5, Speculative: a logging seam.**

**Top recommendation:** fix CI first (F-01), because every refactor needs a green gate. Then replace the source-text tests with behavior tests at the control/host seam, and start A-1.

---

## 4. Hypotheses I investigated and refuted

I'm listing these so you can see how I calibrated.
- **Use-after-free on shutdown: refuted.** `Task.Run(token)` doesn't abort a running delegate, so `DisposeAsync` waits for the worker.
- **Double `HandleWorkStopped` via a throwing callback: refuted.** `Dispatch*` swallows exceptions.
- **ABBA deadlock: not present at HEAD**, though only convention protects it.
- **SIMD crash on ARM64: refuted.** There is a guard and a scalar fallback, so the cost is performance only.
- **`WINDOWS` defined only in Debug: likely benign, 80%.** The SDK should auto-define it for `-windows` TFMs. I couldn't build to confirm.

---

## 5. Assumptions
- HEAD at audit time is `519759b`, and the tarball matches the clone.
- The Actions page lists all runs.
- The sample inspection domain is representative of the intended product.
- Windows is the only runtime target.

## 6. Open questions
1. Which CI step actually fails? Please check the run log.
2. Where is `FastNoise.dll` supposed to come from?
3. Is the per-frame snapshot copy acceptable at your target resolution?
4. What are the expected tile counts and live-strip lengths?
5. Is DIP-resolution rendering a deliberate choice?
6. Are the findings in `docs/audits/` resolved? I did not cross-check them.
7. Is ARM64 a supported target?

## 7. Coverage and limits
- **Read in full or targeted:**
  - Core (most files)
  - the Spatial project
  - `TileWorkCoordinator`
  - `TileCacheBudget`
  - `CanvasFrame`
  - `ZeroCopyBitmapFactory` (interop, bounds and lifecycle only)
  - `RenderFrameAsync`
  - settings persistence
  - ADRs 0004 and 0007
  - CI configuration
- **Not read:**
  - `CanvasControl*`
  - `BackgroundTileMaterializer`
  - the bulk of `SampleImageTile` and `SampleImageGenerator`
  - annotation and label code
  - ViewModels internals
  - most tests
  - the contents of the audit corpus
- **Not possible here:**
  - building or running tests
  - NuGet advisory checks (the network was blocked)
  - CI logs

**Sources:** repo at `github.com/TheMasonX/InfiniteCanvasWPF` (commits `519759b`, `2a67885`, `e8fb440`, `a03bbfc`); its Actions page; and the Pocock skill files linked above.