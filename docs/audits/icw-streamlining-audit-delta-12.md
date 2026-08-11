# InfiniteCanvasWPF — Audit Delta #12

**Scope of this pass:** No new commits since Delta #11 (`63e8c43` still `origin/main` HEAD). This pass covered `CameraTransform.cs`/`CanvasViewModel.cs` (the zoom/pan/viewport math), `CanvasItemHitTesting.cs`, `AnnotationLabelSelector.cs`, and the diagnostics layer (`RenderingDiagnostics.cs`, `TileCacheDiagnosticsExporter.cs`) — all previously unexamined in this series. **This pass is lighter than recent ones and says so plainly**: the zoom/pan/camera code is genuinely solid (see confirmations below), and the two items found are minor, not the caliber of the last several deltas.

---

## Confirmed solid, no issues found (worth recording so these aren't re-audited from scratch later)

- **`CameraTransform`** (233 lines, full read): thread-safe via `Interlocked.CompareExchange` retry loops on an immutable `TransformState` record, every public entry point validates `double.IsFinite`, and `ClampOffset`'s min/max derivation is provably non-inverted in the branch where it matters (`maximum - minimum = contentLength - screenLength`, which is positive exactly when that branch executes) — no `Math.Clamp`-throws-on-inverted-bounds risk here, unlike `BoundedNumeric` in Delta #11. Zoom-in/out extremes (`1e-10`–`10000`) are explicitly, deliberately wide per an in-code comment, with the real content-aware limits enforced separately in `ClampToBounds`/`CanvasViewModel.ApplyZoomFloor`. Clean.
- **`CanvasViewModel.ApplyFrame`**: validates count-consistency (`VisibleItemCount <= TotalItemCount`, list length matches count) and publishes all four backing fields before raising any `PropertyChanged` — genuinely can't be observed half-applied. Matches its own doc comment's claim exactly.
- **`TileCacheDiagnosticsExporter`**: small, correct, properly `await`-ed at its one call site (no sync-over-async deadlock risk).
- **`CanvasItemHitTesting.Contains`**: uses the same inclusive-both-edges convention as `SpatialBounds.Intersects` (already tracked as one side of the `BUG-023` boundary-convention split) — this doesn't introduce a *third* disagreeing convention as I initially suspected; it's consistent with the existing inclusive family. No new finding here, just confirming the scope of `BUG-023` hasn't grown.

---

## Minor Finding — `RenderingDiagnostics`'s per-mip counters use `Interlocked` operations that are always called from inside an already-held lock

`RenderingDiagnostics.Record` acquires `lock (_mipGate)` before calling into `MutableMipDiagnostics.Record`, which then updates each counter via `Interlocked.Increment`/`Interlocked.Add`/`Interlocked.Exchange`. Since every call site is already inside the lock, the `Interlocked` operations add cost without adding safety — the same "belt-and-suspenders" pattern flagged for `TileCacheBudget` earlier in this series. Not a live bug (nothing currently calls `MutableMipDiagnostics.Record` outside the lock), but worth the same caution as before: this style can read as "this type is safe to touch without the lock," which it currently is not — the four fields a single `Record()` call touches (`sampleCount`, `residentPayloadBytes`, one outcome counter) are individually atomic but not atomic as a group, so a `Snapshot()` call that ever raced this method *without* the shared lock could observe a torn combination. Purely cosmetic today; worth a one-line comment (or dropping the `Interlocked` in favor of plain increments, since the lock already provides the real guarantee) if this file is touched again.

## Minor Note — `AnnotationLabelSelector.SelectTopPriority` can return `maxLabels + 1` items when the selected annotation isn't in the top-N by priority, and this isn't documented

The bounded priority queue never exceeds `maxLabels` entries, but the currently-selected annotation is unconditionally appended afterward if it didn't make the cut — so the caller's own `LabelLimit` setting is a soft cap, not a hard one, off by exactly one in the one case where the user has explicitly clicked something. This is very likely the *intended* UX (never hide the label for what you selected) rather than a bug, but it isn't stated anywhere in the method's contract, and a caller that treats `maxLabels` as a hard ceiling for something else (visual-pool pre-sizing, a performance budget) would be surprised by it. A one-line XML doc addition (`/// Returns at most maxLabels items, plus the selected item if it would otherwise be excluded.`) would close the gap cheaply; not worth a ticket on its own.

---

*This delta report should be read alongside `icw-wave-e-audit.md`, `icw-wave-e-audit-delta-2.md` through `-11.md`, and `icw-viewport-requirements-audit.md`. It does not repeat their content.*
