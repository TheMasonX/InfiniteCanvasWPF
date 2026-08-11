# InfiniteCanvasWPF — Delta Report: Wave H — Canvas Assembly Extraction Landed (`ICW-316`); ADR-0007 Accepted

**Previous reports:** twenty-four prior audits, all in `docs/audits/`.
**This report's commit:** `main` tip. "Wave H: Canvas Assembly Extraction" landed — `CanvasControl`/`CanvasFrame` moved into a new `InfiniteCanvas.Controls` library, `ADR-0007` marked Accepted, and `ICW-316` (the final step of the extraction sequence this series has tracked since report 16) is Done.

---

## 0. What landed, verified directly rather than taken from the handoff

This is the capstone of a sequence this series has followed closely (reports 16, 18, 20, 21, 23): `CanvasControl.xaml`/`.xaml.cs` and `CanvasFrame.cs` are now in their own project, `src/InfiniteCanvas.Controls`, targeting `net10.0-windows` with WPF enabled. I checked the new `.csproj` directly: it has exactly two `ProjectReference`s, `InfiniteCanvas.Core` and `InfiniteCanvas.ViewModels` — no App, Rendering, or Spatial reference, matching the handoff's claim and closing the loop on the "zero-reference gate" theme this series raised in reports 18 and 20 (both of which found stray references slipping past narrower content-only scans). `ADR-0007` is now marked Accepted.

---

## 1. Verified: the `CanvasOverlayHost` escape hatch is a well-reasoned, correctly-scoped interim design, not a regression of the raw-element-exposure pattern this series flagged in report 16

The handoff states `CanvasOverlayHost` "stays internal... This honors `ICW-319` (no raw element surface on the public API)." I checked this precisely rather than accepting the claim: `internal CanvasOverlayHost GetOverlayHost() => new(_tileGridLayer, _annotationLayer);` and `internal sealed class CanvasOverlayHost` are both genuinely `internal`, with `[assembly: InternalsVisibleTo("InfiniteCanvas.App")]` scoping access to exactly the one consumer that currently needs it. `MainWindow` calls `CanvasSurface.GetOverlayHost().TileGridLayer!`/`.AnnotationLayer!` directly — which is, in isolation, the same "reach through to a raw `Canvas` element" pattern report 16 flagged as a problem — but the critical difference is that a genuine third-party consumer (the actual audience `ADR-0007` is written for) cannot do this at all; it would be a compile error outside this solution. This is a legitimate, explicitly-labeled stopgap (the handoff and the code comment both name `ICW-314` as the ticket that will eventually move this composition into the library itself), not a quiet reintroduction of the problem under a different name. Good design, confirmed rather than assumed.

**Confidence:** 95% (accessibility modifiers, the `InternalsVisibleTo` attribute, and both call sites read directly).

---

## 2. New finding, narrow and tied to an already-tracked concern: `MainWindow`'s null-forgiving overlay-layer access could throw if a queued interaction event fires during or after `DetachFrameShell()`

**Checked directly, not assumed.** `_tileGridLayer`/`_annotationLayer` are declared `Canvas?` and have a real, non-degenerate null lifecycle: they're `null` until the frame shell is first built (lazily, on first frame publication) and are explicitly set back to `null` by `DetachFrameShell()` ("for example on host shutdown," per its own doc comment). `MainWindow`'s two call sites — `CanvasSurface.GetOverlayHost().TileGridLayer!` and `...AnnotationLayer!` — both use the null-forgiving operator, asserting these are never null at the point of use, with no runtime guard backing that assertion.

**In ordinary operation this is safe**: both call sites are reached only in response to a user interacting with already-rendered content (selecting an annotation, building the tile-grid overlay), which can't happen before the first frame exists. The narrower question is what happens if either call is reached **after** `DetachFrameShell()` has already run — e.g., a mouse-click event that was already queued on the dispatcher firing during window shutdown, after `OnClosed` has started tearing things down. This is the same general shutdown-ordering risk this series' very first report flagged as `ICW-029` (`OnClosed` disposing the render pipeline without waiting for in-flight work) — this session's finding is a fresh, narrow instance of that same risk category, now present in the freshly-extracted overlay code, rather than a new independent defect.

**Recommendation:** either guard both call sites (`if (CanvasSurface.GetOverlayHost() is { TileGridLayer: not null } host) { ... }`, avoiding the null-forgiving operator), or note explicitly in `ICW-029`'s scope that `DetachFrameShell()`'s null-reset is one more concrete case that ticket's eventual shutdown-ordering fix needs to cover, alongside whatever it already tracks.

**Confidence:** 85% (the null lifecycle and both call sites are directly confirmed; whether a queued interaction event can actually still be pending at the moment `DetachFrameShell()` runs during real shutdown is a timing question this session's static reading can't fully settle — consistent with how this series has always calibrated confidence for concurrency/ordering findings that would need a live repro to prove conclusively).

---

## 3. Corrections Summary Table

| Item | Status | Finding | Basis |
|---|---|---|---|
| `InfiniteCanvas.Controls` project references | Done (`ICW-316`) | **Confirmed correct** — exactly Core + ViewModels, no stray references, closing the theme raised in reports 18/20. | §0 |
| `CanvasOverlayHost` internal-escape-hatch design | Done, per handoff | **Confirmed sound** — correctly `internal`, correctly scoped via `InternalsVisibleTo`, explicitly labeled as an `ICW-314`-pending interim state rather than a silent regression. | §1 |
| `MainWindow`'s null-forgiving `GetOverlayHost()` access | Not yet flagged anywhere | **New, narrow finding**: no runtime guard behind the two `!` assertions; ties to the already-open `ICW-029` shutdown-ordering concern rather than standing alone. | §2 |

---

## 4. Assumptions & Open Questions

- I did not read `CanvasControlConsumerHostTests.cs` (the new consumer-host gate test) or `CanvasFrame.cs`'s current full content this session, both good candidates for a near-future session, particularly the consumer-host test given it's the one artifact that would most directly prove or disprove ADR-0007's "another application can host this" claim in practice.
- `icw-wave-e-audit-delta-7.md` and the two external-audit-review documents, flagged as still unread across the last two sessions, remain unread — this session's time went to verifying the new Wave H work directly given its significance as the sequence's capstone.
- §2's severity is deliberately calibrated low/narrow — this is worth fixing cheaply, not treated as urgent, given the ordinary-operation path is genuinely safe and the risk window is specifically shutdown-adjacent, the same category `ICW-029` already exists to eventually address holistically.

---

*Methodology note: this session verified the Wave H handoff's two most specific, checkable claims (project references, `CanvasOverlayHost`'s accessibility) directly against source before accepting them, then, while reading `CanvasControl.xaml.cs` for that verification, noticed the `_tileGridLayer`/`_annotationLayer` null lifecycle and traced both of `MainWindow`'s consuming call sites to determine whether the null-forgiving operators there are actually safe, rather than assuming a freshly-extracted, well-tested new library was free of the kind of gap this series has repeatedly found in exactly this file's history.*
