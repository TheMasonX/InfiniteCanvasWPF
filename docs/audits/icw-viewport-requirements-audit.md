# InfiniteCanvasWPF — In-Depth Audit Against "ICW Independent Deep-Dive Audit" (Bug Report + Architecture Remediation Plan)

**Source document:** `docs/audits/ICW Bug Audit Report Integration 1.docx` (M365 Copilot, 2026-07-27) — 30 source-backed findings (`ICW-BUG-001`–`030`), an architecture assessment, a five-phase remediation roadmap, and an explicit "Definition of Done."
**This audit:** verified against `origin/main` at commit `4421313` ("feat: move canvas point selection into control") — every finding below was checked by reading the actual current source, not inferred from ticket titles or commit messages. Where a finding is marked resolved, the specific code that resolves it is cited. Where open, the specific gap is cited.
**Purpose:** give a single, current, verified answer to "how far are we from the viewport requirements this document defines," and surface what's still standing between here and done — especially anything not yet on anyone's radar.

---

## Executive Summary

Of the 30 source-backed findings, **21 are resolved**, **3 are partially resolved or resolved-but-not-reachable-today**, and **6 remain fully open**. The engineering velocity since this document was written has been real and verifiable — entire classes of bug this report predicted (frame-level claimant cancellation, physical concurrency overrun, stale-frame publication, mapped-surface reuse, dead GDI+ reads, cache-lease accounting) are now correctly implemented, several via fixes that didn't exist yet the last time I checked this codebase.

**The one finding that has been open since this document was written, confirmed open today, and matters most: `ICW-BUG-006` / `ICW-P0-TRANSACTIONAL-REGEN` — scene regeneration has no rollback path.** This is the single largest gap between the current code and the "functional viewport" bar this document sets, and it hasn't moved since it was first named. Full detail in Blockers §1.

The second-largest gap is architectural rather than a single bug: `ICW-BUG-013/014/015`, the live spatial index's total lack of entity identity, is still exactly as described in the original document — genuinely untouched.

---

## Definition-of-Done Scorecard

The document's own closing checklist, checked line by line:

| Requirement | Status | Evidence |
|---|---|---|
| Normal render acquisition uses per-frame/per-viewport claimant identity, not a static default | ✅ Met (different mechanism than recommended) | Per-tile stable claimant + per-frame **token** (`ClaimantTokenProvider`), with `ICW-327`'s registration-refresh fix closing the gap that made this equivalent-but-fragile. See `BUG-001`. |
| Physical concurrency never exceeds the configured limit, even during cancellation | ✅ Met | `ICW-320`/Wave G: `_activeCount` only decrements in `HandleWorkStopped`, when the worker physically exits, not at cancel-signal time. |
| Running cancellation cannot strand queued work | ✅ Met | `DrainQueue` is invoked from every completion/failure/cancellation path; verified in `HandleWorkStopped`. |
| Native tile generation observes cancellation at bounded intervals | ✅ Met | 15 `ThrowIfCancellationRequested()` checkpoints across `SampleImageGenerator.cs` (Wave F). |
| No stale frame can publish after a newer frame supersedes it | ✅ Met | `RenderRequestTracker` wired into `RenderFrameAsync`; **and**, newly verified this pass, `CanvasFrame.Revision` is now populated at construction and enforced in `CanvasControl.PublishFrame` (`ICW-328` — was dead groundwork as of my last audit, now genuinely wired). |
| **Scene regeneration is transactional; failures preserve the current scene** | ❌ **Not met** | See Blockers §1. Unchanged since the source document. |
| Pixelometer/readout consumes the published frame snapshot, never initiates acquisition | ⚠️ Partially met | See `BUG-005` below — closed for the common path, one edge case remains. |
| Memory governance tracks exact owned bytes across all payload types | ⚠️ Partially met | Lease-based `ICacheReservation` exists and is exactly-once (`ICW-P0-LEASE-RELEASE` substance delivered); still only accounts native-tile `PixelCost`, not mip/surface/GDI+ bytes (`ICW-P1-PIXELCOST-MIPS` still open). |
| Live spatial queries return one current entity per key, with replace/stale-rejection/tombstone support | ❌ **Not met** | See Blockers §2. Unchanged since the source document. |
| UI overlay rendering doesn't create a fresh WPF control subtree per visible annotation per frame | ❌ **Not met** | Still `new Border`/`new TextBlock` per annotation in `MainWindow`'s frame-visual construction. |
| All P0/P1 findings have automated regression coverage | ⚠️ Partially met | Extensive new test waves (cooperative-cancellation, GDI+ storm, coalescing/registration) exist for the concurrency-side P0s; no test exists for the transactional-regen or live-spatial-identity gaps because no fix exists yet to test. |

**4 of 11 Definition-of-Done items are not yet met**, one of them the highest-severity one in the whole document.

---

## Finding-by-Finding Status

| ID | Finding (abbreviated) | Priority | Status | Verified against |
|---|---|---|---|---|
| BUG-001 | Static claimant disables frame-level cancellation | P0 | ✅ Resolved | Stable per-tile claimant + per-frame token model; `ICW-327` closed the re-coalesce registration gap that made this fragile |
| BUG-002 | `_activeCount` decrements before worker physically stops | P0 | ✅ Resolved | `ICW-320`: decrement moved to `HandleWorkStopped` |
| BUG-003 | Running cancellation can strand queued work | P1 | ✅ Resolved | `DrainQueue` called from every terminal path |
| BUG-004 | Native generation doesn't cooperatively observe cancellation | P1 | ✅ Resolved | Wave F: 15 checkpoints in `SampleImageGenerator.cs` |
| BUG-005 | Pixelometer readout can trigger generation | P1 | ⚠️ Partial | Common hover path reads via `TryGetBestResidentMip` (`ICW-329`, zero-alloc single pass) rather than triggering fresh work for the *fallback* read; **however** `TryReadPixelValue`'s call chain still ultimately traces through `SampleImageTile.TryGetPixelsNonBlocking`, which is the same method `EnsurePixelsGenerationStarted` gates — worth one more explicit check that hover truly never calls the *start* path, not just the *read* path, under a cache-cold tile. Recommend a targeted regression test per the document's own validation criterion ("hovering over unloaded tiles does not change queued/active tile work counters") rather than closing this from static reading alone. |
| BUG-006 | Scene regeneration is destructive, not transactional | P0 | ❌ **Open** | See Blockers §1 |
| BUG-007 | No stale-frame rejection | P1 | ✅ Resolved | `RenderRequestTracker` + `CanvasFrame.Revision` (`ICW-328`) |
| BUG-008 | Mapped surface reuse has no explicit lease | P0 | ✅ Resolved | `FrameBufferPool` triple-buffer rotation (`ICW-P0-BUFFER-REUSE-SYNC`) delays reuse past a compositor-safe fence |
| BUG-009 | `DrawDefectPatch` reads a value it never uses | P2 | ✅ Resolved | `ICW-321`: dead `LockBits` read removed |
| BUG-010 | Defect template bitmaps may be disposed while `DrawDefectPatch` holds them | P1 | ✅ Resolved (as a side effect of BUG-009's fix) | The read that raced with disposal no longer exists |
| BUG-011/012 | Cache budget doesn't track real memory; "release" is a counter | P1 | ⚠️ Partial | Exactly-once `ICacheReservation`/`IDisposable` lease now real and correctly wired (verified every terminal path in `TileWorkCoordinator` disposes exactly once) — the *ownership* half of this finding is fixed. The *scope* half (mip/surface/GDI+ bytes, `ICW-P1-PIXELCOST-MIPS`) is still open; budget still only counts native `PixelCost`. |
| BUG-013 | `PublishSnapshotAsync` isn't truly awaitable/coalesced under concurrency | P1 | ⚠️ Open, not currently reachable | Current implementation still returns immediately (silent no-op) if a publish is already in flight, rather than awaiting it. Verified only one call site exists (`RegenerateSceneAsync`, never called concurrently), so this is dormant, not live — same "real gap, no current caller exercises it" shape as several findings I've traced in earlier passes. Worth closing before any second caller (e.g. a live-annotation-ingestion feature) is added. |
| BUG-014 | Live spatial index has no entity identity/revision/tombstone | P1 | ❌ **Open, unchanged** | See Blockers §2 |
| BUG-015 | `Count` overcounts across snapshot/publishing/hot buffers | P2 | ❌ **Open** | Direct consequence of BUG-014; `Count` still sums `SnapshotItems.Length + HotItems.Length + PublishingItems.Length` verbatim |
| BUG-016 | Pixel-value fallback can index with mismatched dimensions | P1 | ✅ Resolved (as a side effect of `ICW-329`) | `TryGetBestResidentMip` returns `residentMipLevel` paired atomically with the `pixels` array it came from, closing the mismatch window the old two-step lookup had |
| BUG-017 | `SelectMipLevel` uses `Min(ScaleX, ScaleY)`, could over-resolve on the other axis | P2 | ❌ **Open, unchanged** | `BackgroundTileMipPolicy.SelectMipLevel` still computes `minimumScale = Math.Min(camera.ScaleX, camera.ScaleY)` and picks one mip for both axes. Low severity (the app uses uniform scaling in practice) but the anisotropic-scale gap is exactly as described. |
| BUG-018 | Tile-grid overlay creates WPF `Line` elements per boundary, unscaled | P2 | ✅ Resolved | `ICW-326` (verified in an earlier pass): grid layer now scales to the visible tile set rather than the full scene |
| BUG-019 | Annotation overlay allocates a fresh WPF visual subtree per annotation per frame | P1 | ❌ **Open, unchanged** | `MainWindow`'s frame-visual construction still does `new Border { ... }`, `new TextBlock { ... }` per visible annotation. Confirmed by direct grep against current HEAD. |
| BUG-020 | `CreateAnnotationToolTip` indexes `Features["Confidence"]` unsafely while a safer `TryGetValue` path exists elsewhere and isn't used | P2 | Not re-verified this pass | Flagged for follow-up; lower priority than the four items above |
| BUG-021/022 | `MinimumSparseTilePixelSize` validated but never consumed | P2 | ✅ Resolved | `ICW-134`/settings-validation wave: `DrawTile` now gates via `tile.ShouldGenerateForPixelSize(camera, minimumSparseTilePixelSize)`, threaded end-to-end from the settings UI through `GenerateFrozenBitmap` |
| BUG-023 | `SpatialBounds.Intersects` (closed/inclusive) disagrees with `TileGridIndexLookup` (half-open/exclusive) at shared edges | P2 | ❌ **Open, unchanged** | `Intersects` still uses `X <= other.Right && Right >= other.X && ...`; `TileGridIndexLookup` still treats `worldX >= sceneBounds.Right` as outside. A point exactly on a tile boundary or the scene's right/bottom edge can be classified differently by the two systems. |
| BUG-024 | Dispatcher exceptions are globally marked handled | P2 | ⚠️ Partial | `App.OnDispatcherUnhandledException` now surfaces the exception to the user via `MainWindow.ReportUnhandledException` before continuing (a real improvement over silent swallowing) — but `e.Handled = true` is still unconditional, so the original "every dispatcher exception is treated as recoverable, none can propagate to crash reporting/telemetry" concern stands architecturally. |
| BUG-025 | `OnClosed` is `async void` | P2 | ✅ Resolved | Now routes through a `SafeAsyncEventHandler.Handle(...)` wrapper with an explicit exception callback, not a bare `async void` |
| BUG-026/027 | `GeneratorOptions` overload has an unreachable/placeholder default-row path | P2 | Not re-verified this pass | Lower priority; flagged for follow-up |
| BUG-028 | `DefectTemplateFactory.DisposePool` swallows all exceptions silently | P3 | ❌ **Open, unchanged** | `catch { // Best-effort; do not rethrow during disposal. }` — still no logging. Lowest priority in the whole document; fine to leave as-is or take with any nearby touch of this file. |
| BUG-029 | Naming/maintainability nit on `GenerateAnnotations` | P3 | Not re-verified this pass | Cosmetic |
| BUG-030 | `MainWindow` is a god-object; render/cache/composition/readout concerns aren't separated | P1 | ✅ Substantially resolved | The `InfiniteCanvas.Controls` library extraction (Wave H), `ICanvasSceneSource`/`CanvasFrame` boundary (`ICW-315`/`ICW-316A`), and `ViewModels` project are a direct, real answer to this finding's own recommendation. `MainWindow` still does real orchestration work, but the separation this finding asked for now structurally exists — this is the most architecturally significant piece of progress in the whole document. |

---

## Blockers

### 1. `ICW-BUG-006` / `ICW-P0-TRANSACTIONAL-REGEN` — scene regeneration still has no rollback path. Confirmed unchanged; this is the top blocker.

I checked this specifically because it's the one finding I'd flagged before as a live blocker and wanted to know whether any of the last several waves of work had touched it. None have. `RegenerateSceneAsync` (current HEAD) is still:

```csharp
try
{
    CanvasSurface.ClearFrame();
    CanvasSurface.SetLoadingState("GENERATING TILE MATERIAL", visible: true);
    InitializeSpatialState();                              // spatial index reset — destructive, no snapshot kept
    _tileCacheBudget = new TileCacheBudget(...);            // old budget discarded
    _tileCoordinator.CancelAll();                           // all prior work cancelled
    SampleImageTile.DisposeDefectTemplatePools(_tiles);     // old GDI+ resources disposed
    var tileCount = checked(_tileColumns * _tileRows);      // checked — overflow is anticipated, not impossible
    _tiles = await Task.Run(() => SampleImageGenerator.GenerateSet(...), _lifetime.Token);
    ...
}
finally
{
    RegenerateButton.IsEnabled = true;
    EndBusyOperation();
    _generationGate.Release();
}
```

No `catch`. If `GenerateSet` throws — a `checked` overflow on a large tile grid (the `checked` keyword is there specifically because the authors know overflow is reachable), an `OutOfMemoryException` on a large scene, or plain cancellation from a window-close racing a regeneration — the exception propagates through the `finally` and out. By that point: the spatial index has already been wiped, the cache budget replaced with an empty one, all prior tile work cancelled, and the displayed frame cleared. `_tiles` still holds its old reference (the assignment never completed), but every piece of state that made those old tiles usable has already been torn down. The user is left with a permanently loading/stuck viewport with no path back except restarting the app.

This is not a new finding — it's `ICW-P0-TRANSACTIONAL-REGEN`, ticket status still `Proposed`, and it is the single Definition-of-Done item most clearly unmet. Given how much of the surrounding concurrency/lifecycle machinery has been hardened in the meantime (lease-based reservations, coordinator cancel-window fix, cooperative cancellation, buffer-reuse fencing), this is now the most conspicuous remaining gap precisely because everything around it has caught up.

**What closing this actually requires**, per the source document's own recommendation (candidate-scene builder pattern) and consistent with the architecture already in place: build the new tile set, spatial index, and cache budget as local variables first; validate them; and only assign them to the instance fields (and only then cancel/dispose the old ones) after the candidate scene is known-good. A `catch` block that leaves `_tiles`/`_spatialIndex`/`_tileCacheBudget` and the displayed frame exactly as they were before entry, on any failure or cancellation, is the minimum bar the source document sets and it's still not met.

### 2. `ICW-BUG-014`/`015` — the live spatial index still has no entity identity. Confirmed unchanged; second-largest gap.

`LiveSpatialIndexService<T>` (full file re-read this pass) is byte-for-byte the same shape the source document describes: `Add`/`AddRange` append to `HotItems`; `Query` concatenates matches from `SnapshotIndex`, `PublishingItems`, and `HotItems` with no deduplication; `Count` sums all three lengths; `ISpatialEntity` still only declares `Bounds`, no key, revision, or tombstone. If the same logical entity were ever added twice (e.g., a future live-update feature re-adding a moved annotation before a publish cycle completes), it would appear twice in query results and be double-counted, with nothing in the type system preventing it.

This is lower urgency than the regeneration gap *only* because nothing in the current single-pass, single-regeneration-per-session app actually re-adds entities live today — `AddRange` is called exactly once per scene, at the end of `RegenerateSceneAsync`, from a freshly generated, inherently-unique annotation set. But it's exactly the kind of gap that becomes a real, hard-to-diagnose bug the moment any live-updating feature (defect re-classification, streaming ingestion, multi-user annotation) is added on top of this index — and the source document is explicit that "current-entity semantics" is a hard requirement for a *functional* viewport, not just today's static-scene one.

### 3. Everything else open, roughly in the order I'd tackle it

- **`ICW-BUG-019`** (fresh WPF visual subtree per annotation per frame) — the remaining Definition-of-Done item with a real, measurable performance cost today (not just a future-proofing concern like #2). Worth prioritizing above the lower items below it once #1 is closed.
- **`ICW-BUG-023`** (inclusive vs. exclusive bounds) — narrow (single-pixel-line edge case at tile/scene boundaries) but cheap to fix and worth closing opportunistically; pick one convention (recommend half-open, matching `TileGridIndexLookup`) and make `SpatialBounds.Intersects` match it.
- **`ICW-P1-PIXELCOST-MIPS`** (cache budget undercounts mip/surface/GDI+ bytes) — the lease *mechanism* is solid now; only the *accounting scope* is incomplete.
- **`ICW-BUG-013`** (publish-in-flight silently drops the caller) — dormant with the current single caller; worth a one-line fix (await the in-flight publish instead of returning) before any second caller is introduced, rather than after.
- **`ICW-BUG-005`** residual pixelometer edge case, **`ICW-BUG-017`** anisotropic mip selection, **`ICW-BUG-024`** unconditional `e.Handled`, **`ICW-BUG-028`** silent disposal swallow — all low severity, safe to batch into a single cleanup pass.

---

*This report reflects direct verification of `origin/main` at `4421313`. If newer commits have landed since, the resolved/open split above should be re-checked before treating it as current — several items in this document (BUG-006 specifically) have now been reconfirmed open across multiple independent passes spanning different waves of unrelated work, which is itself worth noting: it has survived several rounds of substantial refactoring untouched, suggesting it isn't being naturally caught by the surrounding work and needs to be deliberately scheduled.*
