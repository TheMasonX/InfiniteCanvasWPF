# InfiniteCanvasWPF — Delta Report: `RenderingDiagnostics` (`ICW-132`) Is Never Activated by Its Own Stated Consumer (`ICW-133`) — Two "Done" Tickets That Don't Actually Connect

**Previous reports:** twenty-eight prior audits, all in `docs/audits/`.
**This report's commit:** `main` tip — full recursive diff against the last session's tree confirms **zero changes since the last report**. This round follows up on last session's flagged candidates: confirmed `SafeAsyncEventHandler` is a clean, fully-migrated success (no finding needed there), then dug into `RenderingDiagnostics.cs`/`TileCacheDiagnostics.cs`/`TileCacheDiagnosticsExporter.cs`.

---

## 0. Confirmed clean, no finding needed: `async void` consolidation via `SafeAsyncEventHandler`

Last session flagged this as worth checking given its name. Verified: `MainWindow.xaml.cs` has **zero** remaining `async void` methods (`grep -c "async void"` returns 0) and 22 call sites routing through `SafeAsyncEventHandler.Handle(handler, reportError, operation)` — a small, well-designed shared utility (try/catch around one `await`, `OperationCanceledException` logged at `Debug`, everything else at `Error` with an optional caller-supplied reporter). This is a genuine, completed simplification of exactly the pattern this series flagged as a gap in its very first report (21 `async void` handlers, none with local exception handling). No action needed; recorded so a future session doesn't re-check it.

---

## 1. Finding: `RenderingDiagnostics`'s per-stage instrumentation, built specifically to feed the benchmark matrix, is never activated by the benchmark project — the dependency the ticket graph claims doesn't exist in code

**`ICW-132`** ("Add stage-level rendering performance instrumentation," Done) built `RenderingDiagnostics` — an `AsyncLocal`-scoped, opt-in apparatus that measures time spent in each `RenderingStage` (`NativeNoiseGeneration`, `Gray8Normalization`, `CircleRasterization`, `TileComposition`, `SparseComposition`) and records per-mip outcome counters (`Requested`/`Generated`/`Reused`/`Rejected`/`Failed`/`Evicted`/sample counts/resident bytes). It's genuinely well-built — the `Measure`/`Record`/`Snapshot` API is clean, thread-safe (`Interlocked` counters, a locked mip dictionary), and its own ticket explicitly labels it "opt-in," meaning it's expected to sit inert unless something calls `RenderingDiagnostics.Activate(...)`. That's a reasonable design: don't pay measurement overhead by default in the shipped app.

**`ICW-132`'s own "Next steps" column names the intended activator explicitly**: *"use the ICW-133 benchmark matrix for repeated hardware measurements."* **`ICW-133`** ("Build a stage-isolated rendering benchmark matrix," Done, `dependsOn: [ICW-132]`) is exactly the ticket that should call `Activate`. I checked directly: **a repo-wide grep for `RenderingDiagnostics` inside `benchmarks/InfiniteCanvas.Benchmarks/` returns zero matches.** The only place `RenderingDiagnostics.Activate` is ever called anywhere in the entire solution is `RenderingDiagnosticsTests.cs` — a unit test that proves the mechanism works in isolation, not the benchmark workflow it was built to serve. `ICW-133`'s own summary text even hints at awareness of a related gap without naming this one directly: *"Wave P review also found that stage sample counts were not exposed by the diagnostics snapshot, so the benchmark evidence could not report sample volume"* — someone was already looking at the seam between these two tickets and found a related, narrower problem (a missing field), without catching that the whole activation link is missing.

**What this means concretely:** every `SampleImageTile.cs`/`ZeroCopyBitmapFactory.Windows.cs`/`SampleImageGenerator.cs` call site instrumented with `RenderingDiagnostics.MeasureCurrent`/`RecordCurrent` pays a small but nonzero cost (a `Current` null-check, and when active, `Stopwatch.GetTimestamp()` calls plus `Interlocked` increments at every stage boundary) on **every single tile generation, forever**, for a capability that currently produces output nowhere — not in the running app (correctly, by design), and not in the benchmark suite either (the one place the ticket graph says it should). Two tickets are marked Done, their dependency relationship is declared in the tracker, and the actual code doesn't realize that dependency.

**Recommendation, either direction is legitimate — pick based on what the team actually still wants from this:**
1. **If per-stage benchmark evidence is still wanted** (and `ICW-133`'s own text, plus `ICW-064`/`ICW-134`'s pixel-transfer-technology-evaluation dependencies elsewhere in this series' history, suggest it is): wire `RenderingDiagnostics.Activate(new RenderingDiagnostics())` into the relevant `[GlobalSetup]`/`[IterationSetup]` of `TileMaterializationBenchmarks.Windows.cs` (the benchmark that already exercises the real generation pipeline, per report 7's earlier finding that `ProjectionAndBitmapBenchmarks` does not), and have the benchmark report `Snapshot()`'s per-stage durations alongside its existing timing output. This closes the actual gap `ICW-132`→`ICW-133` was supposed to close.
2. **If BenchmarkDotNet's own per-method timing already gives the team what it needs** (plausible — `[Benchmark]`-per-stage methods achieve stage isolation a different way), then `RenderingDiagnostics`'s production call sites are pure unused overhead and are a legitimate simplification target: remove the `MeasureCurrent`/`RecordCurrent` calls from the three rendering files, and either delete `RenderingDiagnostics.cs` entirely or keep it test-only if there's a reason to preserve the type.

Either way, the current state — instrumented in production, tested in isolation, connected to nothing — is the one option that isn't actually serving anyone, and it's worth a deliberate choice rather than leaving it as an accidental third state.

**Confidence:** 95% (every claim — the zero benchmark-project references, the sole test-only activation, the explicit "next steps" text naming `ICW-133`, and `ICW-133`'s own `dependsOn: [ICW-132]` — is confirmed by direct grep/read; the recommendation is presented as a genuine either/or rather than a single prescribed answer, since which option is correct depends on the team's actual current priorities, which this audit can't determine from the code alone).

---

## 2. Corrections Summary Table

| Item | Status | Finding | Basis |
|---|---|---|---|
| `SafeAsyncEventHandler` migration | Complete | **Confirmed clean**, no action needed. | §0 |
| `RenderingDiagnostics` (`ICW-132`) / benchmark matrix (`ICW-133`) | Both Done | **New finding**: the declared `dependsOn` relationship isn't realized in code — `RenderingDiagnostics.Activate` is called nowhere in `benchmarks/`, only in its own unit test. Recommend a deliberate choice: wire it into the benchmark suite as originally intended, or remove the now-purposeless production instrumentation if BenchmarkDotNet's own method-level isolation already covers the need. | §1 |

---

## 3. Assumptions & Open Questions

- I did not measure the actual per-call overhead of the inert `MeasureCurrent`/`RecordCurrent` call sites (no runtime available) — the recommendation doesn't depend on this being expensive, only on it being currently purposeless if option 2 above is the right call.
- `TileCacheDiagnostics.cs`/`TileCacheDiagnosticsExporter.cs` (the *other* new diagnostics pair flagged last session) turned out to be a genuinely separate, correctly-wired system — confirmed via `MainWindow.xaml.cs:1836`'s real export-to-file call sourced from `_backgroundTileMaterializer.GetDiagnosticsSnapshot(...)`, unrelated to `RenderingDiagnostics`. No finding there; this report's title should not be read as implicating that pair.
- Still outstanding from last session's list, not reached this round: `ICW-347`'s annotation dual-path for leftover complexity, and a fuller side-by-side read of `SampleImageTile`'s legacy generation path against `BackgroundTileMaterializer` to independently size the `ICW-338`–`341` cleanup rather than taking the handoff's word for its scope.

---

*Methodology note: this session followed up on two specific candidates flagged in the prior report rather than surveying new ground — `SafeAsyncEventHandler` (confirmed clean via direct grep) and the new diagnostics files (read in full, then traced their activation call sites across the entire solution to determine whether the two new diagnostics systems found were the same system or two genuinely separate ones, and whether either was actually connected to a real consumer).*
