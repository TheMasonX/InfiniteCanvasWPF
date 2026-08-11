# InfiniteCanvasWPF — Audit Delta #10: The in-flight "source-neutral tile" migration is live on one side and dead on the other

**Scope of this pass:** No new commits landed since Delta #9 (`63e8c43` is still `origin/main` HEAD). This pass went deeper into `ccc5bdf` ("feat: add source-neutral background tile materializer"), which Delta #9 hadn't opened yet, specifically hunting for the duplication/legacy-migration pattern that Delta #9 found in `CanvasControl`/`CanvasFrame` — on the theory that a project doing one large incomplete extraction is likely doing others. It was.

---

## Finding — `BackgroundTileMaterializer`, a 461-line tile-caching subsystem with its own test suite, is fully constructed and fed live data every frame, but nothing ever calls it — the actual rendering path still runs entirely on the old `SampleImageTile`/`TileCacheBudget` code it was built to replace

`MainWindow` constructs and maintains **two independent, parallel tile-caching implementations** side by side:

**The live one** (unchanged, previously audited at length): each `SampleImageTile` owns its own embedded `TileCacheBudget`, generation-epoch counter, and coordinator claimant — this is what `RenderFrameAsync`/`DrawTile`/the pixelometer actually call, every frame.

**The dormant one:** `BackgroundTileMaterializer` — a from-scratch reimplementation of the same problem (resident-tile tracking, byte-budget admission with eviction, in-flight attempt/epoch tracking via `_inFlightEpochs`/`_inFlightAttemptIds`/`_completedAttemptIds`, pinning, scene-epoch invalidation, and its own diagnostics snapshot type) written against a new, generic `IBackgroundTileSource` contract instead of being hardcoded to the synthetic generator. It has a real adapter (`SampleImageTileSource : IBackgroundTileSource`, wrapping the same `SampleImageTile` instances) and a real, dedicated test file (`BackgroundTileMaterializerTests.cs`).

Traced the wiring precisely:

```csharp
private readonly SampleImageTileSource _backgroundTileSource = new();
private readonly BackgroundTileMaterializer _backgroundTileMaterializer;
...
_backgroundTileMaterializer = new BackgroundTileMaterializer(
    _backgroundTileSource, _tileCoordinator, TileCacheBudget.DefaultMaxBytes);
```

`_backgroundTileMaterializer` **appears exactly twice in the whole 2282-line file — its field declaration and this constructor call.** No render path, no cache-diagnostics export, nothing ever calls a method on it. Its data source, `_backgroundTileSource`, *is* kept live (`_backgroundTileSource.SetTiles(_tiles)` after every regeneration) — so the plumbing into the materializer is fresh, correctly-fed data, feeding a consumer that never asks for anything. This is a project mid-migration, not a bug in the traditional sense: `ICW-349` (`status: In Progress`, epic, created 2026-08-08 — i.e., this is current, active work, not abandoned) confirms the intent is to extract the demo-owned tile/annotation adapters behind these new source-neutral contracts. The materializer is step one of that migration, built and unit-tested in isolation, with the actual cutover (routing `RenderFrameAsync`/`DrawTile`/the pixelometer through it instead of through `SampleImageTile`'s embedded budget) still pending.

### Why this is worth flagging now rather than waiting for the cutover

Two independent implementations of the same problem, evolving in parallel while only one is live, is exactly the situation that produces silent behavioral drift — a fix or a new requirement lands in the live path and nobody remembers (or is expected, mid-migration) to port it to the dormant one, so the "finished" migration ships a regression nobody caught because the dormant code was never being run in CI against real behavior, only against its own isolated unit tests. I checked whether this has *already* started happening on the one axis I have the most context on — the `TileCacheBudget` eviction-preference gap this audit has tracked since Delta #3 (`ICW-064`'s "skip still-generating entries" promise that the live code still doesn't keep):

```csharp
// BackgroundTileMaterializer.EvictForAdmission — the new implementation
var candidate = _resident.FirstOrDefault(pair =>
    !pair.Key.Equals(requestedKey) && !_pinnedKeys.Contains(pair.Key));
```

This one's actually **better** by construction, not worse: `_resident` only ever holds completed payloads — in-flight work lives in a separate `_inFlightEpochs`/`_inFlightCosts` tracking structure that `EvictForAdmission` never scans, so it's structurally incapable of evicting a tile that's still generating, no explicit `IsGenerationQueued` check needed. That's a genuine point in favor of finishing this migration rather than second-guessing it — the new design already closes a gap the old one has carried for several audit passes. But it also means the two systems' eviction behavior **already disagrees** in a way nobody has had to reconcile yet, because only one of them is actually reachable by a user. That gap will need to be understood (not necessarily changed — the new behavior is arguably correct) before or during cutover, not discovered by it.

**Recommendation:** Not "delete the dormant code" — this one is intentional, tracked, in-progress work, unlike the two Delta #9 findings. Instead: (1) make the half-migrated state visible where it isn't already — a one-line comment at `_backgroundTileMaterializer`'s declaration noting it's not yet in the render path would save the next person (or audit) from re-deriving this; (2) prioritize finishing `ICW-349`'s cutover over starting new parallel-track work, since every sprint this stays half-done is a sprint where a live-path fix can silently fail to reach the dormant path; (3) before cutover, explicitly decide (and write down) whether the new eviction behavior (never touching in-flight work) is the intended final behavior, since it's a real, deliberate divergence from what's shipping today, not an incidental implementation detail.

---

*This delta report should be read alongside `icw-wave-e-audit.md`, `icw-wave-e-audit-delta-2.md` through `-9.md`, and `icw-viewport-requirements-audit.md`. It does not repeat their content.*
