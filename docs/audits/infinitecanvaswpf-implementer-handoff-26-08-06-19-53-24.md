# InfiniteCanvasWPF — Implementer Handoff: Viewport Progress, Confirmed Fixes, and Active Priorities

**Purpose:** this is a handoff document, not another delta-only audit — it's meant to be read by whoever picks up the next slice of work. It summarizes where the viewport actually stands right now, confirms what's genuinely fixed (verified directly against source, not taken from any commit message), and lays out what's actually left to do, in priority order, with enough detail to start without re-discovering context.
**As of:** `main` tip after Wave I ("Cancellation Registration, Boundary Revision Wiring, and Allocation Cleanup," 2026-08-06). Core suite 183/183, Windows suite 22/22.

---

## 1. Where things stand

The canvas extraction (ADR-0007) is functionally complete. `CanvasControl`, `CanvasViewModel`, and `CanvasFrame` live in their own `InfiniteCanvas.Controls` assembly, referencing only `InfiniteCanvas.Core` and `InfiniteCanvas.ViewModels` — verified directly, no stray references. Pan, zoom, scrollbars, tile-grid/annotation overlays, defect-patch rendering, mip-level background generation, viewport culling, and the zero-copy raster handoff (including triple-buffering, closing this series' oldest tracked finding) are all working end to end.

**What's not done yet, and matters most:** the canvas can display a scene, but it still can't be selected in or hovered on *by itself* — `MainWindow` still owns selection state, tooltip construction, and selection writeback (confirmed at `MainWindow.xaml.cs:43`, `:793`, `:896`). `ICanvasItem` only carries an `Id` and `Bounds` today; it doesn't yet carry what a host would need to hit-test or show a tooltip without knowing about `SampleAnnotation` directly. This is `ICW-314`, and it's explicitly flagged (by the project's own most recent reconciliation pass, not just this audit) as **the highest-priority remaining functional slice on the path to a reusable viewport** — everything else that's left is either lower-priority polish or a product decision waiting on someone, not a blocker to functionality.

---

## 2. Confirmed fixed this wave — verified directly, safe to build on

Four findings surfaced across the last two audit sessions were fixed in Wave I. Each was re-checked against current source before being listed here as closed:

- **`AddClaimant` re-coalesce never refreshed its cancellation registration** (`ICW-327`). A claimant that survived past one frame boundary — the normal case for any generation taking longer than a single frame — kept a registration bound to an already-fired token, making it permanently uncancellable. Confirmed fixed: the re-coalesce branch now disposes the stale registration and registers against the current token. **Why this mattered:** this silently defeated the whole point of `ICW-204`'s claimant-token cancellation for exactly the workloads it was built to handle. It's fixed now, but it's worth knowing it existed if you see old profiling data or bug reports describing "tiles keep generating after scrolling away" — that's almost certainly what was happening.
- **`CanvasFrame.Revision` was documented as a stale-frame guard but never actually wired to anything** (`ICW-328`). Every frame the app ever published had `Revision == 0`, and nothing checked it. Confirmed fixed: `MainWindow` now threads the render-request version into the frame, and `CanvasControl.PublishFrame` discards any frame older than the last one displayed (`frame.Revision < _lastPublishedRevision`, equal revisions accepted as an idempotent republish, first frame always accepted via `_lastPublishedRevision` starting at `int.MinValue`).
- **Pixelometer mip-fallback allocated a `List` and sorted it while holding `_cacheGate`** (`ICW-329`). This was reachable from the pixelometer's own "clean," non-generation-triggering read path — meaning fixing the acquisition-triggering half of that problem hadn't touched this allocation half. Confirmed fixed: replaced with a single-pass scan, same tiebreak order preserved (smallest mip distance, then higher resolution on ties).
- **`CancelWorkItem` had no documentation of its caller-must-hold-`_lock` contract, and `SetRunning()` was reused as a mutating method purely to query state** (`ICW-330`). This one had survived two prior hardening waves that touched the same file for the same general reason. Confirmed fixed: both `StartWorkItem` and `CancelWorkItem` now carry an explicit `/// <c>_lock</c>` contract comment, and a new non-mutating `IsRunning()` replaced the query-via-mutation pattern.

If you're implementing something new in `TileWorkCoordinator.cs` or `CanvasControl.PublishFrame`, these four are now safe assumptions, not things to re-verify.

---

## 3. Active priority queue

### 3.1 `ICW-314` — extend `ICanvasItem`, then move selection/tooltip ownership into the canvas (highest priority)

**Do this next.** Two-phase, contract-first:
1. Extend `ICanvasItem` (currently `{ string Id; SpatialBounds Bounds; }`) with whatever the interaction layer actually needs — a hit-test contribution beyond the bounding box if items aren't simple rectangles, and a tooltip payload shape that doesn't require the consumer to know about `SampleAnnotation`. `ICanvasItem`'s own doc comment already says ICW-314 is expected to do this — the contract just hasn't caught up yet.
2. Move `_selectedAnnotationId`, tooltip construction (`DeferredAnnotationToolTip`), and selection writeback out of `MainWindow` and into `CanvasControl`/`CanvasViewModel`. `CanvasViewModel.VisibleItems` already exists as the bridge the control needs for hit-testing (`CanvasViewModel.cs:59-64`).

**Acceptance bar:** selection/tooltip logic should no longer reference `SampleAnnotation` anywhere in `InfiniteCanvas.Controls`. That's the actual test of whether this is "a reusable viewport" versus "a viewport that happens to work for this one app."

**Known dependency:** the tooltip half is explicitly waiting on `ICW-031` (typed metrics) per an existing council decision — don't block the hit-testing/selection half on that, they can land separately.

**Not this ticket:** `ICW-313` (input-handler abstraction) is a separate, already-deferred concern. Don't fold it in.

### 3.2 Small, precise documentation fix (cheap, do opportunistically)

`SampleImageTile.EvictCacheEntry` (the eviction path) does **not** bump `_generationEpoch` when it clears an entry. This means the "epoch guards discard the stale result" explanation in the `ICW-320`/Wave G commit comments doesn't actually describe what protects the eviction-and-immediately-re-request case — the real protection there is `OnCoordinatorPixelsGenerated`'s separate `_pixels is null` first-writer check, not an epoch comparison. **Nothing is broken** — verified no corruption, no double-publish — this is purely a comment-accuracy issue that could mislead someone debugging a real epoch-related problem later into looking for a bump that isn't part of this path. Fix: either bump the epoch in `EvictCacheEntry` for consistency, or correct the comment to name the actual mechanism.

### 3.3 Already correctly deferred, no action needed right now

`ICW-324` (seamless-noise seed decision) and `ICW-325` (anisotropic mip selection) are both blocked on product decisions, not code — don't pick these up expecting a pure implementation task. `ICW-144` needs fresh fast-scroll benchmark evidence on real target hardware before its own next step makes sense — not something to simulate or guess at.

---

## 4. Process notes worth knowing before you start

- **The tracker had real hygiene problems** (duplicate IDs across `ICW-055`, `-064`, `-100`, `-004`; a couple of malformed YAML frontmatters; `ICW-313`/`-314` missing from `JIRA.md` until this same recent pass added them). Most of the specific issues found so far have been fixed as they were found, but if something in `active-tasks.md` or `JIRA.md` looks internally inconsistent, don't assume it's you misreading it — check the ticket file directly, and check for a duplicate ID before filing a new one.
- **A recent council review rejected several findings as "stale" without individual justification, and at least three of those four turned out not to hold up under direct re-verification** — one was genuinely still open at the time and got fixed later by unrelated work, one is still open today (`ICW-329`, now fixed this wave), and one (the lock-contract documentation, `ICW-330`, also now fixed) sat unaddressed through two entire hardening waves after being dismissed. If you see a claim rejected as "stale" anywhere in `docs/audits/` with no evidence attached, it's worth a two-minute direct check before trusting the rejection.
- **`ICW-072`** (an "independent zoom-floor" behavior change) was tried and reverted, keeping the original policy — worth knowing before re-proposing something similar without checking why it didn't work out the first time.

---

*This document synthesizes two chat-based review sessions (viewport-progress review and blocker audit) plus direct verification of the subsequent Wave I fixes against current source, cross-checked against the project's own most recent audit-synthesis-reconciliation pass to avoid re-flagging anything already fixed or already correctly tracked.*
