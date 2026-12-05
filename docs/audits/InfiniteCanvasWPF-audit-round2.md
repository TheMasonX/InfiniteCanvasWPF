# InfiniteCanvasWPF — Audit Round 2 (latest state)

**Repo:** `TheMasonX/InfiniteCanvasWPF` · **Round 1:** `519759b` (2026-12-02) · **Round 2:** `6ffec78` (2026-12-04 19:00 CST)
**Delta:** ~40 commits, 133 files, +11,247 / −671. Of the ~40 commits, roughly 35 are `docs(...)`; source changed in 33 files (+1,992 / −479).
**Method:** `git fetch` + diff against round 1, targeted re-verification of each prior finding, reading of all new/changed behavior-heavy code, public Actions page. No build or test execution (no `dotnet`, NuGet blocked, CI logs gated). Concurrency claims are from reading.
**Architecture lens:** Matt Pocock's `improve-codebase-architecture` / `codebase-design` skills (deletion test, depth, seam, locality). No interfaces proposed.

---

## 1. Executive summary

The project moved fast and **fixed the most important thing in round 1: CI is green.** Runs 106–130 show 24 of 25 passing (only run 118 failed). The new work (multi-pane viewports, live follow, transactional scene append, a source-neutral encoded-image adapter) is generally careful. The structural problems from round 1 are mostly untouched, and one got worse.

**Top points**

1. **CI fixed** by `dc5094f` (provisions `FastNoise.dll` via `scripts/Install-FastNoiseNative.ps1`; adds task-tracker validation and whitespace gates; Release build; both test projects; benchmark build). (Was F-01.)
2. **`MainWindow` is still the bottleneck and grew:** 1,541 → 1,704 lines in the main file, **2,128 across four partial files**; ~58 → ~76 fields and ~72 → ~113 methods (regex estimate, ±10%). Partial classes split the *file*, not the *module*: all state is still shared private fields. (A-2 strengthened.)
3. **Round-1 race F-04 is fixed well** (immutable interest snapshot + default-struct guard), and `ViewportInterestRegistry` cleanly extends that to multiple panes.
4. **Unchanged:** `Dispose` non-idempotent, `CoalescingAsyncAction` lost-wakeup window, no DPI handling, ADR-0004/README drift, 39 source-text tests, legacy pipeline files still present.
5. **New risks:** live mode grows the scene without bound; tiles that fail 3 times stay blank until the next scene; `ViewportInterestRegistry` rebuilds all key sets on every pane update; encoded-image path quantizes everything to 8-bit.

**Honest correction to round 1:** I reported "37/37 CI runs failed" from the first Actions page. The run counter is now at 130 two days later, which I could not fully reconcile (batch pushes of docs commits would explain it, but I did not verify). Treat "never passed" as true for the runs I saw, not as a precise lifetime statistic.

---

## 2. Status of round-1 findings

| ID | Round-1 finding | Status at `6ffec78` | Evidence |
|---|---|---|---|
| F-01 | CI red | **Fixed** | Runs 106–130: 24 success, 1 failure (118). `ci.yml` now provisions the native DLL. Root cause attribution (missing DLL) is consistent but unproven. |
| F-02 | Legacy tile pipeline production-dead | **Persists** (presence confirmed) | `FrameBufferPool.Windows.cs` and `TileCacheBudget` still exist; `GenerateFrozenBitmap` call still passes `residentPayloads` and no `tryReserve`. Reachability of `DrawTile` not re-traced beyond that. |
| F-03 | ADR-0004 drift | **Persists** | Header "Accepted", body "remains Proposed", index "Proposed"; unchanged. |
| F-04 | `_interestSet` torn-read race | **Fixed** | `Volatile.Read` of an immutable `InterestSnapshot`; `IsInitialized` guard rejects `default`. |
| F-05 | `CoalescingAsyncAction` lost-wakeup | **Persists** | `IsCompleted` check unchanged (Core file untouched). |
| F-06 | Non-LRU eviction | **Likely persists** (75%) | Materializer diff doesn't touch eviction. |
| F-07 | No DPI handling | **Persists** | Zero DPI APIs in `src`. |
| F-08 | Per-frame O(all tiles) | **Partly fixed** | `GetVisibleTiles` now uses row-index arithmetic; completed-tile stats use visible tiles only. Still allocates per frame; now assumes a uniform row-major grid (see N-3). |
| F-09 | Silent `catch { }` | **Persists** | 4 in coordinator, 2 in `SampleImageTile`. |
| F-10 | Vestigial modules | **Partly fixed** | `IsVisible` no longer throws; `RenderRequestTracker` widened to `long`. `IsCurrent` still can't be false (rendering is serialized through `RenderPanesAsync`); `FrameBufferPool` remains. |
| F-11 | Docs drift | **Persists** | README still names `CanvasViewportViewModel<T>`; ADR index lacks 0008; 51 of 284 tickets (18%) are stubs; 539 `.md` vs 131 `.cs`. |
| F-13 | Source-text tests | **Persists** | Still 39 assertions. |
| F-15 | Settings gaps | **Improved** | Nested versioned schema (`Display` / `DemoSimulation`), bounds on version. Still: fixed `.tmp` name, unwrapped `Save`, demo-simulation settings live in Core. The tracker already has tasks for these. |
| F-16 | `Dispose` not idempotent | **Persists** | `Cancel()` then `Dispose()` on the CTS, then `_disposed = true`, unchanged. |
| F-18 | Camera nits | **Partly fixed** | `HasFiniteOrigin` checks added to pan/zoom; `FitRegion` added. |
| F-12, F-14 | Mega-commit; static Serilog | Not re-assessed | — |

---

## 3. New findings

| ID | Finding | Sev | Conf |
|---|---|---|---|
| N-1 | `MainWindow` growth despite partial-class split | Medium | 90% (counts) |
| N-2 | Live mode grows scene state without bound | Medium | 90% |
| N-3 | Tile visibility now coupled to a uniform grid layout | Low | 85% |
| N-4 | Retry policy: 3 failures → tile blank until next scene | Medium | 60% |
| N-5 | `ViewportInterestRegistry` per-update rebuild cost; throwing `Dispose` | Low–Med | 85% |
| N-6 | `EncodedImageTileSource` is 8-bit only | Medium | 70% |
| N-7 | CI gaps: no vulnerability scan, tag-pinned actions | Low | 85% |
| N-8 | Mojibake in source comments | Low | 95% |
| N-9 | Docs/audit volume vs code | Low | 90% |

### N-1 `MainWindow` growth
`MainWindow.xaml.cs` 1,704 lines + `.LiveSimulation` 106 + `.Panes` 134 + `.Views` 184 = 2,128. `LiveSimulation` embeds row generation, staged publication, spatial-index publishing and report updates inside the window class. Deletion test: the pieces (live-row staging, pane lifecycle, view feeds) each have a clear job, but they share the window's private state, so none has an interface you could test without the window. 39 tests still pin the old shape by source text, so extraction remains blocked.

### N-2 Unbounded live growth
`AppendLiveRowsAsync` only adds: `_tiles`, `_tileBoundsById`, `_backgroundTileSource`, `_materialReports`, `_spatialIndex`, `_arrivingDefects`. No trimming or windowing. `PublishSnapshotAsync` rebuilds the STR-tree every 4,096 defects over *all* items (O(N) each time, off-thread). Fine for a demo; a 24/7 inspection line would need a retention policy. If the simulation is demo-only, this is an accepted limitation; if the pattern is meant to be reused, it is a design gap.

*Strength:* the append is transactional. Rows are staged, then published without yielding, and a stopped or failed generator leaves the scene at the prior revision.

### N-3 Grid-coupled visibility
`GetVisibleTiles` computes rows from `_sceneBounds.Y` and `layout.PixelHeight` and indexes `tiles[index]` directly. Correct for the regular sample grid, but it silently assumes row-major order, uniform row height, and `tiles.Count` consistent with `Columns`. A non-uniform tile source (which ADR-0008's external adapters allow) would yield wrong visibility with no error.

### N-4 Retry policy
`BackgroundTileMaterializer`: `MaxAttempts = 3`, delay `250ms × failureCount`, reset on success or scene advance. After three failures `Request` returns false and `GetRetryDelay` returns null, so the tile is refused until the scene changes. I read only the first line of the consumer (`MainWindow:542`, `RetryBackgroundTileAsync`), so I don't know whether anything surfaces a permanently failed tile. A transient storage hiccup (network share, antivirus lock) could blank a tile for a whole scene. Corrupt tiles failing fast is reasonable; the gap is no distinction between permanent and transient errors, and no escape hatch.

### N-5 `ViewportInterestRegistry`
Positive: thread-affinity check, clean per-pane registration, `Priorities` precomputed so the coordinator never calls back into UI-thread delegates.
Concerns: every `Publish` from any pane rebuilds two `HashSet`s and a `Dictionary` over all panes' keys, then calls `SetPinnedKeys` and `PublishInterestSet` (which rebuilds the coordinator queue). With N panes updating per frame that is O(N·K) allocations. And `View.Dispose()` calls `VerifyThread`, so disposing from another thread throws from `Dispose`.

### N-6 `EncodedImageTileSource` (new ADR-0008 adapter)
*Strengths:* it checks decoded dimensions against the descriptor *before* allocating the output buffer, disposes the stream via `using`, and honors cancellation at each stage. *Limit:* the pipeline is Gray8 only. 16-bit TIFF, color, or float inputs go through `FormatConvertedBitmap` to Gray8, quantizing silently. For inspection/measurement use, that may be the real fidelity ceiling. `Frames[0]` only; multi-frame images are ignored.

### N-7 CI gaps
Present: tracker validation, whitespace gate, Release build, both test projects, benchmark build. Absent (from the file): dependency vulnerability scan, test coverage, `permissions:` block, SHA-pinned actions (`@v4` tags).

### N-8 Encoding
`RenderFrameAsync` comment contains `â€”` (UTF-8 em dash double-encoded). The tracker lists UTF-8 gates, so this is known.

### N-9 Docs vs code
539 `.md` files vs 131 `.cs`; 151 files in `docs/audits`; roughly 35 of ~40 commits since round 1 are docs-only. The audit docs themselves caused the only recent CI failure class (trailing whitespace in two audit commits; fixed in `f5d670c`). Not wrong, but review attention is going to docs faster than to the code that the docs describe.

---

## 4. Hypotheses investigated and refuted this round

| Hypothesis | Result |
|---|---|
| Removed panes leak their native buffer (`_paneBuffers`) | Refuted: `RenderPanesAsync` retires buffers of removed panes after the worker returns. A deliberate lifetime design. |
| `_otherViews` leaks feeds on pane removal | Refuted: keyed by view number, removed at `MainWindow.Views.cs:112`. |
| Removed pane stays subscribed to `SceneChanged` | Refuted: `Unloaded` → `DisconnectLiveSource`, and `Loaded` → `ConnectLiveSource`. |
| `VerticalViewportLink` ping-pongs forever | Refuted for synchronous events (`_updating` guard). Theoretical if a host raises `ViewportChanged` asynchronously. |
| 604 whitespace findings explain current CI | Refuted: findings are in `docs/audits` from two commits; tip is clean. (Also: they are real trailing spaces, not CR artifacts; I checked with `cr-at-eol`.) |

---

## 5. Architecture view (Pocock vocabulary)

- **A-1 Retire the legacy tile pipeline: Strong, unchanged.** `FrameBufferPool`, `TileCacheBudget`, self-generating `SampleImageTile` paths. Confirm benchmarks/tooling don't need them, then delete.
- **A-2 Deepen `MainWindow`: Strong, urgency up.** Growth rate (+~590 lines across partials in 2 days) outpaces cleanup. The real seams already exist: `ICanvasSceneSource`, `CanvasFrame`, `ViewportInterestRegistry`, `IBackgroundTileSource`. Candidate modules: live-scene appender (has a clear transactional contract), pane lifecycle, view feeds. Prerequisite: replace the 39 source-text tests with behavior tests.
- **A-3 `ViewportInterestRegistry` as a model:** small interface, real locality, resolved the lock-snapshot race. A good template for the extractions above.
- **A-4 Vestigial `RenderRequestTracker`:** still dead logic; delete or give it a real reason (it only matters if renders become concurrent).

**Suggested order:** (1) add `dotnet list package --vulnerable` and SHA-pin actions; (2) fix `Dispose` idempotency and the `CoalescingAsyncAction` gap (small, isolated); (3) behavior-test replacement; (4) delete the legacy pipeline; (5) extract live-append from `MainWindow`; (6) decide DPI intent.

---

## 6. Assumptions
1. `6ffec78` is the latest main at audit time; my clone matches it.
2. The Actions page lists all runs accurately; run 118 is the only failure in 106–130.
3. The sample inspection domain is representative of intended use.
4. Regex-based field/method counts are accurate to about ±10%.
5. Findings marked "persists" were re-verified by grep or diff on the specific lines; F-06 and F-02 reachability were inferred from unchanged diffs.

## 7. Open questions
1. Is DIP-resolution rendering deliberate (ICW-005 is still a stub)?
2. What happens to a tile after the third failed attempt: is it surfaced in UI/logs, and does anything retry on scene change?
3. Is the live-simulation growth pattern meant to be reused for real acquisition, or demo-only?
4. Are 16-bit/float tile sources in scope for the encoded-image adapter?
5. Do benchmarks or tooling still use the legacy `SampleImageTile` generation path?
6. Why did the Actions run counter jump from 37 to 130 in two days?

## 8. Coverage
**Read this round:** `ViewportInterestRegistry`, `EncodedImageTileSource`, `MainWindow.LiveSimulation`, `.Panes`, new `RenderFrameAsync`, `GetVisibleTiles`, materializer diff, coordinator/camera/core diffs, `CanvasControl.Live`, `VerticalViewportLink`, `ci.yml`, settings structure.
**Not read:** `RetryBackgroundTileAsync` body, `MainWindow.Views.cs`, `DemoMaterialReports`, overlay classes, the +143-line `ZeroCopyBitmapFactory` diff (`interpolateMinifiedNativePixels`), `CanvasControl.Region`/`Annotations` diffs, `CanvasUserSettings` body, most tests, benchmark code.
**Not possible:** build/test execution, NuGet advisory lookup, CI logs.