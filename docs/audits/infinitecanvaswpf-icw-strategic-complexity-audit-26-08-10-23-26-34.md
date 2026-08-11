# InfiniteCanvasWPF — Strategic Report: Complexity Trend Check — Is This Converging on a Maintainable MVP?

**Previous reports:** thirty prior audits, all in `docs/audits/`.
**This report's commit:** `main` tip — no code changes since the last session. This report is a deliberate departure from this series' usual line-item findings: it answers a direct question — is the codebase trending toward a lean, maintainable viewport MVP, or accumulating complexity faster than it's shedding it — with numbers, not impressions.

---

## 1. The headline number: documentation and process artifacts now outweigh the application by roughly 7x

`src/` (all production code, six projects) is **652 KB**. `docs/` is **4.5 MB**. That's not a rounding difference — the tracking, audit, and handoff apparatus around this codebase is now nearly seven times larger, by raw size, than the codebase itself. Concretely: **11,021 lines of production C# across 61 files**, versus **243 ticket files** and **113 audit documents**. This isn't a criticism of any single document — most of what's in there is good, precise work, including a fair amount of this series' own output — but at this ratio, the process overhead itself becomes a maintainability risk independent of the code: a new contributor (human or agent) now has to wade through more than 300 documents to figure out what's already true before touching 11,000 lines of code. This series has hit that exact cost directly and repeatedly — sessions 8, 9, 11, 12, and 13 all found this series' own earlier findings were either already known in an unread document or had already been fixed without anyone updating the record. That's not a one-off; it's what happens structurally once the document count gets this far ahead of the code it's documenting.

**Recommendation:** once `ICW-081` (ticket-corpus reconciliation) executes, its scope should explicitly include *archiving*, not just *deduplicating* — closed/superseded tickets and audit passes whose findings have been fully folded into a current, canonical document (the requirements registry, the master findings list, `ADR-000X` files) should move to a clearly-labeled `docs/audits/archive/` rather than staying in the main search path indefinitely. The goal isn't fewer historical records — it's a smaller *active* search space, so "is this already tracked?" stays a fast question instead of a 300-document one.

---

## 2. The concrete symptom: `MainWindow.xaml.cs` is bigger now than before the flagship simplification effort began

ADR-0007 (canvas reusable component boundary) was this project's biggest deliberate simplification effort — pulling pan, zoom, scrollbars, frame publication, and overlay hosting out of `MainWindow` into a dedicated `CanvasControl`/`CanvasViewModel` in their own assembly. It succeeded on its own terms (verified across reports 16–25: clean project boundaries, no stray references, a genuine `internal`/`InternalsVisibleTo` escape hatch instead of a leaky public surface). **And `MainWindow.xaml.cs` is larger today than it was when that effort started, not smaller.** This series tracked it at roughly 1,700 lines across its early sessions; it's **2,281 lines, 119 methods, and 77 fields today** — comfortably past the size most style guides flag as a maintainability risk on its own, extraction or no extraction.

This isn't a contradiction of the extraction's success — it's evidence that **new feature work has been landing in `MainWindow` faster than the extraction removed things from it.** Every wave since the extraction began (tile-count expansion, annotation label budgeting, cache-diagnostics export, the material-inspection pivot, `SafeAsyncEventHandler` migration) has added to this one file, and the file has grown net-positive despite genuinely losing several hundred lines of canvas-ownership logic along the way. If the pattern continues, the next extraction (whatever it removes) will face the same fate unless new work is deliberately routed to the *new* homes rather than the old monolith by default.

**Concretely, at least one more extraction is already scheduled and would help here directly**: `ICW-314` (selection and tooltip ownership) is explicitly the next step in the same sequence, and its own scope note already says selection state, tooltip construction, and selection writeback still live in `MainWindow` today. This is worth stating plainly: **`ICW-314` isn't just a feature-completeness ticket for the viewport (making the canvas hit-testable on its own) — it's also the single highest-leverage remaining simplification available, because it's already scoped, already has a clear acceptance bar, and directly attacks the file that's grown the most.** Prioritizing it ahead of new feature work, if that's a choice being made, would do double duty on both fronts.

---

## 3. Already-identified "orphaned complexity" that should be resolved one way or the other before more is added

This series has found three cases this cycle alone where a system was fully built, fully tested, and then never actually connected to anything — not bugs exactly, but exactly the kind of complexity-without-payoff the user's concern is about:

- **`RenderingDiagnostics`** (report 29): a complete, well-designed per-stage timing apparatus, instrumented throughout the real rendering pipeline, whose only activator anywhere in the solution is its own unit test — not the benchmark suite it was explicitly built to feed.
- **`ICanvasSpatialQuerySource`** (report 20, since deleted): an entire interface, dependency property, and dual-implementation wiring for a capability nothing ever called.
- **`CanvasViewModel.Zoom`** (report 17): a wrapper method built to encapsulate zoom, bypassed by every real caller including its own test.

Two of these three have already been resolved (deleted or superseded); `RenderingDiagnostics` is still open. The pattern itself is worth naming as a standing practice, not just three isolated findings: **when a piece of infrastructure is built ahead of its consumer, it's worth either wiring the consumer in the same change, or explicitly marking the infrastructure as "not yet activated, tracked under ticket X" — rather than leaving three files, tests, and doc comments describing a capability that provides zero actual value today.** Each of these, individually, is small. Collectively, they're exactly the kind of thing that makes a codebase feel more complex than its actual delivered functionality justifies — which is precisely the risk being asked about.

---

## 4. What this does *not* mean

To be clear about scope: this isn't a finding that the architecture itself is wrong. The canvas extraction, the materializer/provider abstraction replacing tile-owned generation, the coordinator's claimant-token model — all of these are sound, deliberately-designed responses to real requirements (multiple render surfaces, cancellable multi-frame generation, a genuinely reusable viewport control), and this series has verified most of them working correctly across thirty sessions. The concern isn't "too much architecture" in the abstract — it's specifically: (a) the file that was supposed to shrink hasn't, and (b) the volume of tracking artifacts has outgrown what's practical to search before adding more. Both are fixable without touching the architecture itself — one by finishing the already-scoped `ICW-314` extraction and holding new feature work to a "does this belong in `MainWindow` or its new home" discipline going forward, the other by archiving what's already resolved.

---

## 5. Recommendations, in priority order

1. **Prioritize `ICW-314`** (selection/tooltip ownership) as both a functionality gap and the highest-leverage available simplification — it's already scoped, already has an acceptance bar (no `SampleAnnotation` reference inside `InfiniteCanvas.Controls`), and directly reduces the file that's grown the most.
2. **Set an explicit ceiling or review trigger for `MainWindow.xaml.cs`** (e.g., "flag for a decomposition pass if it exceeds N lines") so growth is a visible signal going forward rather than something only an outside audit notices every so often.
3. **Resolve `RenderingDiagnostics`'s disconnection** (report 29) one way or the other — wire it into the benchmark suite it was built for, or remove the now-unconsumed production instrumentation — before adding any further diagnostics infrastructure.
4. **Scope `ICW-081` to include archiving**, not just deduplication, so the audit/ticket corpus's search cost stops growing unbounded relative to the code it documents.
5. **Adopt a lightweight "new code goes in the new home" discipline** for any feature that touches canvas rendering, selection, or viewport state — the extraction only pays off if new work respects the boundary it created.

None of this requires slowing down or reworking what's already shipped — it's entirely about where the *next* increment of work lands, which is the cheapest possible time to correct a growth trend.

---

*Methodology note: this report used direct measurement (file counts, line counts, byte sizes via `wc`/`du`) rather than code-reading to answer a strategic question this series hadn't been asked before — whether the project's complexity trend, not any single defect, is the thing worth worrying about. The three "orphaned complexity" examples in §3 are drawn from this series' own prior verified findings rather than freshly re-derived, to avoid re-litigating settled results while still making the pattern visible as a standing concern.*
