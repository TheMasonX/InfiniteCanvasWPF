---
id: ICW-076-background-tile-mip-levels
key: ICW-076
title: Add background tile mip-level fetching for zoomed-out views
status: In Progress
type: Task
priority: P0
tags:
  - icw
  - task-tracker
dependsOn: []
related:
  - ICW-337
  - ICW-339
  - ICW-343
  - ICW-386
links:
  - docs/tasks/README.md
  - src/InfiniteCanvas.Rendering/BackgroundTileMaterializer.cs
  - tests/InfiniteCanvas.Tests/BackgroundTileMaterializerTests.cs
  - docs/audits/viewport-material-inspection-readiness-delta-2026-08-07.md
  - docs/audits/external-material-inspection-readiness-audit-26-08-08-12-35-58.md
  - docs/audits/external-material-source-annotation-readiness-audit-26-08-08.md
created: 2026-07-25
updated: 2026-12-04
---

# ICW-076 - Add background tile mip-level fetching for zoomed-out views

## Summary

Add zoom-dependent mip selection to the background tile path so zoomed-out views load lower-resolution tile variants instead of always fetching the full-resolution source. The canvas and renderer must consume source-neutral descriptors, requests, and Gray8 payloads so a future external API can replace the synthetic generator without changing canvas inputs. Preserve complete tile identity through raster composition so equal tile IDs cannot select the wrong source, revision, or mip. This reduces memory pressure and CPU cost while keeping coarse tile appearance stable across mip levels.

## Scope

- Define `BackgroundTileDescriptor`, `BackgroundTileCacheKey`, `BackgroundTileRequest`, `BackgroundTilePayload`, and `IBackgroundTileSource` in the rendering boundary; descriptors must carry a source-scoped stable identity and immutable content revision, not synthetic delegates, `System.Drawing.Bitmap`, external API types, or annotation ownership.
- Add a source-neutral asynchronous materializer/cache between the render coordinator and `IBackgroundTileSource`. It selects the mip from the captured camera, coalesces equal requests, owns reservations and completion, and gives the synchronous rasterizer only a resident payload or placeholder.
- Support canonical mip levels 0 through 8, where each level reduces the source image resolution by half in each dimension (4x fewer pixels).
- Clamp each per-axis LOD at mip 0, then select anisotropic mips from their average. The selected level must remain between the zoomed-in-axis level and the zoomed-out-axis upper bound.
- Use bilinear interpolation whenever the rasterizer displays a selected or fallback resident mip above level 0. Preserve exact mip-zero sampling.
- Require canonical mip dimensions of `max(1, ceil(nativeDimension / 2^level))`; reject payloads that do not match the requested level and dimensions rather than silently caching an API-selected substitute.
- Key cache entries, reservations, and visible-frame pins by source identity, tile identity, content revision, and mip level, using the payload's actual byte cost rather than the native tile cost.
- Keep the selection path compatible with both synthetic tile generation and real-world external tile sources.
- Keep one materialization owner in the active path. Legacy tile-owned generation must not remain an alternate active raster path.
- Use deterministic low-pass reduction for synthetic mips; point-sampled floor-coordinate decimation is not acceptable because it aliases sparse content.
- Keep pixelometer sampling source-neutral through an explicit mip-zero materializer request; it must not synchronously generate or decode native payloads on hover.

## Acceptance Criteria

- The background tile system automatically selects a lower-resolution mip variant when the viewport is zoomed out far enough.
- The background tile system accepts and generates canonical mip levels 0 through 8.
- An anisotropic camera selects a weighted mip that reduces work relative to the zoomed-in-axis rule and remains finer than the zoomed-out-axis bound.
- The rasterizer interpolates a selected or fallback resident mip above level 0.
- Mip-zero sampling remains byte exact.
- The implementation supports at least eight reduction levels in the mip chain.
- Each mip step halves the image resolution in each dimension, reducing the pixel count by approximately 4x.
- Lower-resolution tiles are generated or fetched from a stable sampling path that remains visually coherent across mip transitions.
- Canvas and renderer inputs depend only on the source-neutral tile request/payload contracts, and a synthetic provider remains a replaceable implementation.
- The rasterizer performs no asynchronous source call, cache admission, or mip-policy decision; it samples only an available validated payload using that payload's dimensions.
- Cache keys, reservations, and active-frame pins include source identity, tile identity, content revision, and mip level; byte accounting uses each validated payload's actual byte cost.
- The active resident payload map and raster lookup preserve source identity, tile identity, content revision, and mip level. Equal tile IDs cannot collide across those fields.
- The materializer coalesces concurrent equal requests. Cancellation or scene replacement cannot leave a reservation behind, cancel another frame's shared fill, or publish a completion into a replacement scene.
- A deterministic same-epoch cancel-and-re-request test proves completion ordering, one resident result, one reservation release, and the correct callback.
- A deterministic same-key request at the coordinator terminal-handoff boundary proves that every accepted claimant receives exactly one completion callback even when the prior work item has been removed from coordinator tracking but its materializer completion callback has not yet run.
- Synthetic mip generation is deterministic and low-pass filtered; regression coverage distinguishes it from floor-coordinate point sampling.
- Pixelometer sampling remains mip-zero and non-blocking until a separately designed point-sampling source capability exists.
- The behavior is documented in the tracker and linked from the requirements registry.

## Validation

- Command: `dotnet test tests/InfiniteCanvas.Tests/InfiniteCanvas.Tests.csproj --configuration Release --filter "FullyQualifiedName~BackgroundTile"`; `dotnet test tests/InfiniteCanvas.Windows.Tests/InfiniteCanvas.Windows.Tests.csproj --configuration Release --filter "FullyQualifiedName~ZeroCopyBitmapFactory"`; `dotnet build src/InfiniteCanvas.App/InfiniteCanvas.App.csproj --configuration Release`; `pwsh -File scripts/Validate-TaskTracker.ps1 -Path docs/tasks`
- Result: The active materializer owns requests, cache admission, source adaptation, and resident payloads. Focused materializer and adapter tests pass 10/10. Focused resident raster tests pass 2/2. The Windows consumer-host suite passes 14/14. The Release app build passes. Full same-epoch completion evidence, item ownership, and runtime stress remain pending.

## Notes

- ADR-0005 records the chosen boundary and migration sequence.
- The pure mip policy clamps each per-axis LOD at mip 0, then averages the values. It clamps the result to levels zero through eight and evaluates it before rasterization from the captured `CameraSnapshot`.
- The rasterizer uses bilinear interpolation for a resident mip above level 0. This applies to selected and fallback payloads.
- External providers must honor canonical dimensions for a requested mip. A future server-side negotiation API is a separate contract, not an implicit exception to payload validation.
- Pixelometer reads retain an explicit non-blocking mip-zero inspection path unless a dedicated source-neutral point-sampling capability replaces it.

## Findings

- Current code stores a single full-resolution `Func<byte[]>`/Windows bitmap factory on `SampleImageTile`, so canvas inputs are coupled to the synthetic implementation.
- `ZeroCopyBitmapFactory.DrawTile` calls the tile's non-blocking generation path and samples `tile.PixelWidth` and `tile.PixelHeight` directly. It must become a payload-only consumer; an async external source cannot be introduced inside this synchronous raster loop.
- `TileCacheBudget` keys and pins by tile ID and budgets one full-resolution tile cost, which would undercount and incorrectly protect multiple mip payloads.
- The prior floor-coordinate sampling proposal aliases high-frequency source details. Canonical low-pass reduction is required for stable mip transitions.

## Wave AE Update, 2026-08-07

Added `BackgroundTileMaterializer` as the first source-neutral materializer slice. The materializer uses `TileWorkCoordinator` for equal-key coalescing and claimant cancellation. It validates returned payloads through `BackgroundTilePayload`, accounts actual variant bytes, supports variant pinning, and rejects stale scene completions. Focused tests pass 3/3.

The existing `SampleImageTile` and Windows raster path still use their established synthetic adapters. This wave does not claim the full ICW-076 migration.

## Readiness Delta, 2026-08-07

Current source review confirms that `MainWindow` and `SampleImageTile` still construct `BackgroundTileCacheKey` values with the `synthetic` source identity. `BackgroundTileMaterializer` is not the active source for the Windows raster path. This blocks external material source replacement even though the source-neutral materializer tests pass.

The active migration must also preserve semantic source and layer identity from the viewport frame contract. ICW-339 tracks that adjacent contract extension. The readiness audit is [viewport-material-inspection-readiness-delta-2026-08-07.md](../../audits/viewport-material-inspection-readiness-delta-2026-08-07.md).
The active migration must preserve arbitrary tile bounds and complete source identity through overlap-aware composition. ICW-343 tracks the external adapter boundary. The delta audit is [external-material-source-annotation-readiness-audit-26-08-08.md](../../audits/external-material-source-annotation-readiness-audit-26-08-08.md).

## Readiness Audit Extension, 2026-08-08

The materializer is now active in the `MainWindow` request path, so the 2026-08-07 statement about an inactive materializer is no longer current.
The full migration remains incomplete because `MainWindow` and `ZeroCopyBitmapFactory` reduce resident payload identity to `tile.Id`, and `SampleImageTile` retains legacy tile-owned materialization paths.
The same-epoch duplicate-worker completion behavior remains an unverified evidence gap because scene epochs reject old scene results and normal claimant cancellation removes callbacks.

## Correctness Review Extension, 2026-08-08

The current working tree adds work-level completion and failure callbacks with attempt-aware reservation release.
The Release Core suite passes 84/84 selected tests, and the Release App build passes.
The old committed-HEAD reservation leak after last-claimant cancellation is therefore corrected in the current working tree, but it is not validated in the pinned commit.

One scene-reset race remains. `AdvanceScene` clears materializer reservations before it calls `TileWorkCoordinator.CancelAll`.
A same-key request can enter that interval and coalesce onto the old coordinator item.
The old work-level callback then carries the old attempt ID, so the new reservation does not release when the old worker stops.
The focused tests cover scene invalidation and cancel-and-re-request, but they do not cover this reset and re-request interleaving.

The historical canceled-success callback finding also remains current. A factory that returns pixels after cancellation still reaches `DispatchWorkCompleted`.
The materializer can then install a resident payload for work with no claimant or interest-set protection.
This finding is an extension of existing coordinator audit evidence, not a new task.

Add a deterministic reset-and-re-request test. It must block the coordinator cancellation boundary, re-request the same key, release the old worker, and assert zero used bytes after cancellation.
Define terminal success behavior for a worker that returns after cancellation before closing the materializer migration.
The current audit is [external-material-inspection-readiness-audit-26-08-08-12-35-58.md](../../audits/external-material-inspection-readiness-audit-26-08-08-12-35-58.md).

The materializer now has deterministic reset completion tests for old-before-replacement and replacement-before-old ordering.
A canceled-success source test proves that returned pixels do not become resident after cancellation.
The focused reset and cancellation tests pass 3/3.

## Wave AF Update, 2026-08-08

The app now requests the selected mip when its exact payload is missing. The raster path uses a complete `BackgroundTileCacheKey` map and nearest resident fallback. The pixelometer reads an exact materializer mip-zero payload without starting work. `SampleImageTileSource` has focused registration, source, missing-tile, and revision tests.

## Mip Policy Update, 2026-08-09

`BackgroundTileMipPolicy` now supports canonical levels 0 through 8.
It clamps each axis at mip 0, averages both LOD values, floors the result, and clamps it at level 8.
The focused policy tests pass 3/3. The Core suite passes 229/229.
The Release App builds to `artifacts/build-validation/mip-policy`.
The running App locks the default output DLL, so the default-output build cannot complete its final copy.

## Mip Interpolation Update, 2026-08-09

`ZeroCopyBitmapFactory` now uses bilinear interpolation for every selected or fallback resident mip above level 0.
Mip-zero sampling retains the existing exact path.
A `2x2` resident mip regression proves interpolated values in a `4x4` tile.
The focused interpolation test passes 1/1. The Windows suite passes 40/40.
The Release App builds to `artifacts/build-validation/mip-interpolation`.

## Next Step

Remove or isolate the legacy tile-owned materialization path. Coordinate scene reset with coordinator cancellation. Add deterministic same-epoch and reset-and-re-request completion tests. Keep item stability and WPF stress work in ICW-338 and ICW-341.

## Evidence Update, 2026-08-10

The focused background-tile test group passes 16/16. The Core Release suite passes 229/229. The Windows Release suite passes 45/45. The App Release build passes.

These results do not exercise the reset-and-re-request interval. Test discovery found no deterministic materializer reset and re-request interleaving test. Keep the task In Progress.

### Agent Guidance

Add the reset test before changing `AdvanceScene`. Do not use delays, retries, or scheduler timing.

1. Start old same-key work with a factory that blocks at a named test gate.
2. Advance the materializer scene and block the test between materializer invalidation and coordinator cancellation.
3. Submit a replacement request with the same cache key during that interval.
4. Release the old factory and complete its coordinator callback.
5. Assert one valid resident payload for the replacement scene, no stale callback result, and zero in-flight reservation bytes after cancellation or cleanup.

The test must fail when the old coordinator work coalesces the replacement request. It must not assert only that the current scene epoch rejects stale pixels.

Decide the terminal policy for a canceled factory that returns pixels. Record the policy in the test name and assertions. Do not permit a canceled worker to install a resident payload merely because it returned successfully.

## Latest Audit Findings

- [S-001, dual materialization ownership remains](../../audits/external-material-inspection-readiness-audit-26-08-08-12-35-58.md)
- [F-001, full tile identity is fixed in the current working tree and remains part of the migration acceptance contract](../../audits/external-material-inspection-readiness-audit-26-08-08-12-35-58.md)
- [F-003, same-epoch duplicate completion lacks direct proof](../../audits/external-material-inspection-readiness-audit-26-08-08-12-35-58.md)
- [Correctness review, scene-reset coalescing can strand a replacement reservation](../../audits/infinitecanvaswpf-correctness-review-26-08-08-13-58-10.md)

## Source and Annotation Readiness Extension, 2026-08-08

The materializer contracts remain source-neutral internally, but active composition still accepts sample tiles and sample annotations.
Tile overlap has no explicit `Priority` ordering or deterministic tile ID tie breaker.
ICW-343 owns the adapter boundary and sample-data extraction.

## Related Tasks

- ICW-386

## Audit Synthesis Update, 2026-08-22

Require canonical source identity equality across requests, cache keys, payloads, and callbacks.
Add reset epoch isolation tests for both completion orders, reset before completion and completion before reset.
Each reservation must release exactly once, including cancellation, callback failure, disposal, and late completion.

Legacy `SampleImageTile` request emitters now use the canonical `sample-image` source identity used by `CreateBackgroundTileRequest`.
The materializer now holds its gate while `AdvanceScene` cancels coordinator work, so a same-key request cannot coalesce onto pre-reset work.
The disposed-success, one-admission identity, and same-key reset/re-request tests pass.
Both completion-order assertions and broader host stress remain open.

## Materializer Reset Validation, 2026-12-03

The focused `BackgroundTileMaterializerTests` suite passes 14/14.
The suite covers same-key re-request, both reset completion orders, and canceled-success suppression.
External adapter evidence and broader host stress remain open.

- ICW-047
- ICW-066
- ICW-074

## Same-epoch completion handoff audit extension, 2026-12-04

A source-level race exists between coordinator worker retirement and materializer completion publication. TileWorkCoordinator.StartWorkItem calls HandleWorkStopped before DispatchWorkCompleted. HandleWorkStopped removes the terminal worker from coordinator _items, while the materializer still records its _inFlightEpochs and _inFlightAttemptIds until Complete later acquires the materializer gate.

A same-key request in that interval sees the old materializer attempt but no corresponding coordinator item. The coordinator admits new work, and onWorkAdmitted replaces the materializer's attempt ID. The old completion callback then fails the attempt-ID check; the original claimant's NotifyCompleted also fails the completed-attempt check. The original caller can therefore miss its completion notification even though its source operation succeeded. The source ordering establishes the race mechanism; it is not yet proven that this was the exact interleaving behind CI run 47477496991's callback timeout.

Add a deterministic barrier after coordinator item removal and before DispatchWorkCompleted. Submit a same-key request while the barrier is held, then release it. Assert both the original and new claimant callbacks are delivered exactly once, the intended equal-key coalescing contract is preserved without silently losing a waiter, the correct payload becomes resident, and reservation bytes are released exactly once. Do not increase the existing two-second test timeout as a substitute for testing this interleaving.

**Existing owners:** ICW-076 owns the materializer and completion semantics; ICW-386 owns deterministic scheduler/barrier seams. No duplicate task is required.

## December 6 implementation

Keep materializer ownership through the same-key terminal handoff. A held completion tests requests that arrive during publication.

See [batch review](../../handoffs/2026-12-06-viewport-audit-batch.md) for verification and remaining scope.
