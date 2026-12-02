# Viewport MVP Handoff, High ROI Quick Fixes

Date: 2026-08-22
Status: In progress
Owner: Next implementation agent
Fixed point: `2de89b56e5faee2e8aaa41f179d5a64e3b861d53`

## Objective

Implement the small correctness fixes that reduce the highest viewport MVP risks.
Keep the public boundary and existing architecture unchanged unless a test proves that a boundary blocks the target consumer.

The target consumer requires a compatibility-oriented inspection viewport.
The quick-fix batch must improve lifecycle, cache identity, reset isolation, callback visibility, and evidence.
It must not claim external viewport readiness until ICW-341 passes its evidence gates.

## Current Evidence

- The repository has source-neutral tile contracts and an active materializer path.
- Legacy tile-owned materialization remains reachable.
- Source identity is not proven consistent across every request path.
- Reset and same-key re-request ordering lacks deterministic coverage for both completion orders.
- A successful worker completion after coordinator disposal lacks terminal cleanup proof.
- Host ownership for materializer disposal and frame CTS disposal remains incomplete.
- Layer callback failure has no approved rollback or containment contract.
- The target consumer contract now exists in ICW-337 and the requirements registry.
- Existing layer-plan, selection, tooltip, stale-frame, buffer, and completed coordinator fixes remain valid.

## Execution Order

### 1. Normalize tile source identity

Owner: ICW-076

Inspect `BackgroundTileContracts`, `BackgroundTileMaterializer`, `SampleImageTile`, `SampleImageTileSource`, and direct request construction.
Use one canonical source identity for equivalent requests.
Remove or isolate legacy request paths that construct a different source identity.

Add a focused test that creates one logical tile through the materializer and direct request path.
Assert equal complete cache keys and one cache admission.

Validation:

```text
dotnet test tests/InfiniteCanvas.Tests/InfiniteCanvas.Tests.csproj --configuration Release --filter "FullyQualifiedName~BackgroundTile"
```

### 2. Make worker terminal cleanup unconditional

Owner: ICW-029

Inspect the coordinator success path after disposal.
Ensure success, cancellation, failure, and disposal use one idempotent terminal cleanup path.
Always release active count, remove the work item, and dispose the reservation.
Suppress callbacks after disposal without skipping bookkeeping.

Add a test that completes a successful worker after coordinator disposal.
Assert zero active work, zero work items, and zero reserved bytes.
Create a child task only if ICW-029 cannot own this test and invariant.

Validation:

```text
dotnet test tests/InfiniteCanvas.Tests/InfiniteCanvas.Tests.csproj --configuration Release --filter "FullyQualifiedName~TileWorkCoordinator|Disposed"
```

### 3. Prove reset epoch isolation

Owner: ICW-076, ICW-341

Add a deterministic interleaving test.
Start request A for a complete key.
Block the test between materializer invalidation and coordinator cancellation.
Submit request B for the same key after reset begins.
Complete A and B in both orders.

Assert that B owns the current resident result, A cannot publish stale data, and each reservation releases exactly once.
Use named test gates.
Do not use delays, retries, or scheduler timing.

Also define the policy for a canceled factory that returns pixels.
The policy must prevent canceled work from installing a resident payload without current ownership.

Implementation update, 2026-08-22:

- Both reset completion orders pass deterministic tests.
- A canceled-success source cannot install a resident payload.
- Focused materializer reset and cancellation tests pass 3/3.

Validation:

```text
dotnet test tests/InfiniteCanvas.Tests/InfiniteCanvas.Tests.csproj --configuration Release --filter "FullyQualifiedName~BackgroundTileMaterializer|Reset|ReRequest"
```

### 4. Define and test callback failure behavior

Owner: ICW-340

Choose one contract for `FrameLayersPublishing` failure.
Use rollback, containment, or explicit partial-publication reporting.
Record the chosen contract in ICW-340 before implementation.

Add a mutating callback failure test.
Mutate host-owned layer state, throw, and assert the documented result for raster, layers, selection, tooltip registrations, frame identity, and view-model state.
Log or surface the failure through the approved error path.

Validation:

```text
dotnet test tests/InfiniteCanvas.Windows.Tests/InfiniteCanvas.Windows.Tests.csproj --configuration Release --filter "FullyQualifiedName~CanvasControl|Frame|Layer"
```

### 5. Complete host shutdown ownership

Owner: ICW-029, ICW-341

Trace `MainWindow` close, render disposal, generation cancellation, materializer disposal, coordinator disposal, frame CTS rotation, and callback detachment.
Create one awaitable close sequence.
Cancel work first.
Await render and materializer quiescence.
Detach callbacks.
Dispose materializer, coordinator, current and deferred frame CTS objects, and native resources in dependency order.

Add repeated close stress during active generation.
Assert no callback after disposal, no native disposal exception, zero active work, zero reservations, and no unhandled exception.

Validation:

```text
dotnet test tests/InfiniteCanvas.Windows.Tests/InfiniteCanvas.Windows.Tests.csproj --configuration Release --filter "CloseStress|ShutdownRace|Lifecycle"
```

## Consumer Contract Checks

Run these checks after the quick fixes.

- Verify that the first-host matrix covers visible, navigable, inspection, target, and focus areas.
- Verify fit-to-width and fit-to-height behavior.
- Verify the approved interaction options for wheel, modifier, drag-pan, anchor-pan, region selection, and keyboard input.
- Verify material, raster, and screen coordinate conversion uses one frame identity.
- Verify the minimum feature layers are raster, display mapping or threshold, annotations, sparse imagery, tile grid, rulers, readout, and one plot or profile.
- Verify point selection, region selection, feature values, labels, tooltips, readout, and clear-on-regeneration behavior.
- Verify external tile priority, equal-priority tile-ID tie breaking, arbitrary bounds, heterogeneous annotations, and source-session separation.

These checks belong to ICW-337, ICW-341, and ICW-343.
Do not add a new frame-context task until ICW-337 approves the consumer matrix.

## Do Not Expand This Batch

- Do not create a broad interaction policy or plugin framework.
- Do not replace the existing ordered layer plan.
- Do not add rich domain layer types before the host matrix defines a required consumer.
- Do not implement Gray8 transfer mapping before the source defines units and mapping.
- Do not re-file ICW-320, ICW-327, ICW-328, ICW-316, ICW-346, or ICW-348.
- Do not copy private audit names, paths, or prose into repository files.
- Do not change unrelated worktree changes.

## Required Records

Update these records with actual implementation and test results:

- [ICW-029](../tasks/tickets/ICW-029-shutdown-lifecycle-race-hardening.md)
- [ICW-076](../tasks/tickets/ICW-076-background-tile-mip-levels.md)
- [ICW-340](../tasks/tickets/ICW-340-atomic-material-layer-plan-publication.md)
- [ICW-341](../tasks/tickets/ICW-341-external-host-parity-and-runtime-stress.md)
- [ICW-337](../tasks/tickets/ICW-337-external-material-inspection-readiness.md)
- [ICW-343](../tasks/tickets/ICW-343-external-material-and-annotation-adapters.md)
- [active-tasks.md](../tasks/active-tasks.md)
- [task-tracker.md](../tasks/task-tracker.md)

Do not mark a task complete from source inspection alone.
Record focused test output and remaining evidence gaps.

## Completion Gates

The quick-fix batch is complete when all of these statements are true:

- The focused Core and Windows tests pass.
- The task validator passes.
- `git diff --check` passes.
- Source identity has one focused equality and one-admission test.
- Disposed-success completion leaves no active work or reservation.
- Reset and same-key re-request pass in both completion orders.
- Callback failure follows the documented contract.
- Repeated close leaves no callback, exception, active work, or reservation.
- ICW-341 records the results and keeps readiness blocked for any remaining gate.

## Validation Commands

Run from the repository root:

```text
dotnet test tests/InfiniteCanvas.Tests/InfiniteCanvas.Tests.csproj --configuration Release
dotnet test tests/InfiniteCanvas.Windows.Tests/InfiniteCanvas.Windows.Tests.csproj --configuration Release
dotnet build src/InfiniteCanvas.App/InfiniteCanvas.App.csproj --configuration Release
pwsh -NoProfile -File scripts/Validate-TaskTracker.ps1 -Path docs/tasks
git diff --check
```

## Next Step

Start with the source identity test and disposed-worker cleanup test.
Run the bounded close-during-generation Windows test.
Then complete external adapter and consumer matrix evidence.
