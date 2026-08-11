# InfiniteCanvasWPF — Delta Report: `RenderFrameAsync` Recomputes the Same Per-Tile Request Three Times a Frame — Concrete Guidance for `ICW-342`

**Previous reports:** twenty-seven prior audits, all in `docs/audits/`.
**This report's commit:** `main` tip after the 2026-08-09 mip-policy handoff. A very large amount of work has landed since the last session (Waves I through AF, a new "external material inspection" epic, CI infrastructure, a benchmark harness with real run output, and a full audit-corpus terminology cleanup, `ICW-331`). This session focused specifically on this turn's request — bugs *and* simplification opportunities — by verifying and sharpening an already-proposed but still-vague ticket (`ICW-342`) rather than re-surveying everything that changed.

---

## 1. Finding: `RenderFrameAsync` scans `visibleTiles` (and calls `CreateBackgroundTileRequest`) three separate times per frame, plus one full `_tiles` scan every frame purely for a status-bar average — `ICW-342` already names this problem in general terms; this is the precise, line-level breakdown

`ICW-342` ("Measure and reduce repeated scene-wide tile scans in `RenderFrameAsync`... Reuse one visible tile snapshot for interest publication, cache pinning, composition, and publication," status **Proposed**) already correctly identifies that this method does more scanning than it needs to. I read the current method in full and can now give the exact shape of the problem, which the ticket's own text doesn't yet spell out:

1. **`visibleTiles`** is computed once (`_tiles.Where(tile => tile.Bounds.Intersects(viewport)).ToArray()`, line 554) — good, this part is already a single pass.
2. **`tile.CreateBackgroundTileRequest(mipLevel)` is then called on every visible tile, separately, three different times**:
   - Once building `visibleTileKeys` (line 557, inside a `.Select(...)`).
   - A second time inside the `foreach (var tile in visibleTiles)` loop that issues materializer requests (line 594).
   - A third time inside a *different* `foreach (var tile in visibleTiles)` loop, running inside the `Task.Run` background task, to build `residentPayloads` (line 617).
   
   Whatever `CreateBackgroundTileRequest` actually costs (constructing a request/key value, presumably including the mip-selection math), it's paid three times per visible tile per frame instead of once — and at the tile counts this project now explicitly supports (`ICW-344`/`ICW-348`: up to 131,072 total tiles, with tile-count ranges intentionally raised specifically to stress this path), "three times per visible tile per frame" is a real, scaling cost, not a rounding error.
3. **A full, separate scan of *all* tiles — not just visible ones — runs unconditionally every single frame** (line 652: `_tiles.Where(tile => tile.GenerationDuration.HasValue).ToArray()`), purely to compute `averageGenerationMilliseconds`/`averageConversionMilliseconds` for the status-bar string (line 667). This is the one that scales worst: it's `O(total tile count)`, not `O(visible tile count)`, and it runs every frame regardless of whether the diagnostics-logging block (gated behind `_diagnosticsFrameCount >= 120`, line 683) actually needs it that often. The 120-frame-gated block recomputes a *second*, nearly-identical average from the *same* `completedTiles` array a few lines later (line 689-691) — so `completedTiles` itself is reused correctly across the two consumers, but the whole thing is still an unconditional full-tile-array scan on every frame just to feed a status string that's only actually re-read by a human roughly once every "however often someone glances at the window."

**Concrete recommendation, precise enough to implement directly rather than re-derive:**
- Build the per-tile request once, up front: `var visibleRequests = visibleTiles.Select(t => (Tile: t, Request: t.CreateBackgroundTileRequest(mipLevel))).ToArray();` (or a small local record/tuple), then have the key-building, materializer-request, and resident-payload loops all iterate `visibleRequests` and read `.Request` instead of recomputing it. This alone removes two of the three redundant computations per visible tile.
- Move the `completedTiles`/`averageGenerationMilliseconds` computation (lines 652-661) to only run when it's actually needed: either gate it behind the same `_diagnosticsFrameCount >= 120` condition the logging block already uses (accepting that the status-bar string's timing numbers update less often — almost certainly fine for a human-readable status line), or maintain a running/exponential-moving average incrementally as each tile completes instead of re-scanning the full array every frame.
- If the status bar's per-frame numbers are considered important enough to need every-frame freshness, restrict that scan to `visibleTiles` (already computed) rather than all of `_tiles` — `GenerationDuration` for an off-screen tile isn't relevant to what's currently displayed anyway.

None of this changes behavior or drops functionality — it's the exact "streamline without losing anything" ask this turn. The ticket already exists and already has the right instinct; this gives it a concrete, checkable implementation plan instead of a general directive.

**Confidence:** 95% (every line cited is read directly from current source; the "three redundant `CreateBackgroundTileRequest` calls" count and the "full unconditional `_tiles` scan every frame" claim are both exact, not estimated).

---

## 2. Confirmed, not new: the "legacy tile-owned materialization" duplication is real, large, and already fully owned by an in-progress epic

The 2026-08-09 handoff's own "Next Step" states plainly: *"Remove the legacy tile-owned materialization path."* This confirms, in the project's own words, that `SampleImageTile`'s original generation-triggering methods (`EnsurePixelsGenerationStarted` and everything built on it, read in depth across many earlier sessions of this series) currently coexist with the new `BackgroundTileMaterializer`/`SampleImageTileSource` provider-based path this session found evidence of throughout `RenderFrameAsync` (`_backgroundTileMaterializer.TryGetResident`, `.Request`, `.TryGetBestResident`, `.SetPinnedKeys`, all visible in the method body read for §1). This is a large, active, already-tracked simplification effort (`ICW-338`–`341`, `ICW-349`, all In Progress or Proposed) — not something this session is adding to, just confirming is real, correctly scoped, and already has its own epic rather than needing a new one. Worth noting only so a future session doesn't rediscover this duplication as if it were unowned.

**Confidence:** 85% (based on the explicit handoff statement plus the materializer call sites visible in the code already read for §1; I did not do a full side-by-side read of `SampleImageTile`'s current generation methods against `BackgroundTileMaterializer`'s to independently verify the full extent of the overlap this session).

---

## 3. Corrections Summary Table

| Item | Status | Finding | Basis |
|---|---|---|---|
| `ICW-342` | Proposed, general scope | **Sharpened with a precise implementation plan**: exact line numbers, exact redundant computation (`CreateBackgroundTileRequest` called 3x per visible tile), exact full-`_tiles`-scan location and its actual consumer (a status string, not a hot path), and a concrete fix shape. | §1 |
| `ICW-338`–`341`/`349` (legacy materialization removal) | In Progress/Proposed | **Confirmed already correctly scoped and owned** — no new ticket needed, just noted so it isn't rediscovered as unowned duplication later. | §2 |

---

## 4. Assumptions & Open Questions

- Given the scale of what landed since the last session (roughly 100 new/changed files across a dozen-plus waves), this session deliberately narrowed to one well-verified finding rather than attempting a shallow pass across everything. Strong candidates for a focused follow-up, given this turn's "bugs and simplification" framing specifically: `ICW-347`'s annotation dual-path (WPF visual vs. raster, for high-count scenes) for leftover complexity once the gating logic settles; the new `RenderingDiagnostics.cs`/`TileCacheDiagnostics.cs`/`TileCacheDiagnosticsExporter.cs` trio for potential overlap with the inline diagnostics logging already in `RenderFrameAsync` (both exist now — worth checking whether they duplicate responsibility rather than cleanly dividing it); and the new `SafeAsyncEventHandler.cs`, which by its name may be a good candidate to consolidate several of the `async void` handler patterns this series flagged all the way back in report 1.
- I did not measure the actual cost of the three redundant `CreateBackgroundTileRequest` calls (no runtime available through this session's tooling) — the recommendation's value rests on "don't do the same computation three times" being self-evidently worth doing regardless of its measured cost, not on a specific performance claim.
- `ICW-331`'s audit-corpus terminology cleanup means a large number of historical audit files changed content (neutralized product-specific terms) without changing their underlying findings — worth knowing so a future session doesn't mistake those diffs for new substantive content when checking `docs/audits/` history.

---

*Methodology note: given the very large volume of change since the last session, this round intentionally traded breadth for depth — reading `RenderFrameAsync` in full (a method already flagged as having a scanning-efficiency problem by the project's own `ICW-342`) to turn a general "this could be more efficient" ticket into a specific, line-cited implementation plan, which is the most direct way to serve this turn's explicit request for simplification guidance rather than a fresh raw bug hunt.*
