---
id: ICW-P0-TRANSACTIONAL-REGEN
author: External Audit (Integration-1)
key: ICW-P0-TRANSACTIONAL-REGEN
title: Add transactional guard for RegenerateSceneAsync with fallback
status: Proposed
type: Bug
priority: P0
tags:
  - lifecycle
  - safety
  - regen
  - rollback
dependsOn:
  - ICW-102
related:
  - ICW-029
  - ICW-P0-SPATIAL-INDEX-SAFETY
links:
  - src/InfiniteCanvas.App/MainWindow.xaml.cs
  - docs/audits/infinitecanvaswpf-icw-implementation-audit-26-07-30-16-40-49.md
created: 2026-07-30
updated: 2026-08-10
---

# ICW-P0-TRANSACTIONAL-REGEN — Add transactional guard for `RegenerateSceneAsync` with fallback to previous scene

## Summary

**Critical gap:** `RegenerateSceneAsync` (`MainWindow.xaml.cs:163-244`) mutates `_spatialIndex`, `_camera`, `_tileCacheBudget`, `_tiles`, and `_annotations` — all before the only `try`/`finally` in the method, which merely re-enables UI and releases the semaphore. If `GenerateSet` throws (e.g., `ObjectsPerTile` out of range from a corrupted settings file), or the lifetime token fires mid-await, the method exits with partially-initialized state: `_tiles` unassigned relative to `_spatialIndex`/`_sceneBounds`, or a cleared spatial index with no annotations published.

**Confidence:** 93% for the missing rollback mechanism. Runtime impact remains unverified without failure injection.

Audit synthesis at fixed point `267e8c13e5decafa9150d4141067700511139643` confirms the current method still clears the published frame, initializes spatial state, advances materializer state, cancels tile work, and disposes prior defect pools before asynchronous generation and publication. The enclosing `finally` restores UI and gate state only. A WPF failure-injection scenario was not executed.

## Root Cause

`RegenerateSceneAsync` has this structure (simplified):

```
await _generationGate.WaitAsync();
try {
    CancelAll coordinator work
    InitializeSpatialState()  // creates new _spatialIndex, clears _sceneBounds
    GenerateSet(...)           // can throw
    PublishSnapshotAsync(...)  // can throw
    Assign _tiles, _annotations
    Update UI state
} finally {
    _generationGate.Release();
    Re-enable UI controls
}
```

If `GenerateSet` throws `ArgumentOutOfRangeException` (e.g., `ObjectsPerTile = 500`), the method exits with:
- A new (empty) `_spatialIndex` already swapped in.
- `_sceneBounds` set to default/empty.
- `_tiles` still pointing at the old tiles (from before `InitializeSpatialState`), OR partially assigned — depends on exact call order at line 163-244.
- `_annotations` unassigned.
- UI re-enabled but showing a broken scene.

If `_lifetime.Token` fires mid-await, `OperationCanceledException` propagates out of the `try`/`finally` and the same partially-initialized state is left behind.

## Scope

### Required Changes

1. **Snapshot previous scene state** before any mutation:
   ```csharp
   var previousTiles = _tiles;
   var previousAnnotations = _annotations;
   var previousSceneBounds = _sceneBounds;
   var previousSpatialIndex = _spatialIndex;  // snapshot reference, not deep copy
   var previousViewModel = _mainViewModel;
   ```
   Note: `_spatialIndex` is a `LiveSpatialIndexService` which uses immutable snapshots internally — snapshotting the reference is sufficient since the old tree remains valid for readers.

2. **Wrap generation + publish in try/catch** — on any exception other than `OperationCanceledException` during shutdown:
   - Restore `_tiles`, `_annotations`, `_sceneBounds`, `_spatialIndex`, `_mainViewModel` to their pre-regenerate values.
   - Set `StatusText.Text = "Regeneration failed: {exception.Message}"` instead of leaving the UI in a half-initialized state.
   - Log the full exception.

3. **On `OperationCanceledException` during active shutdown** (`_lifetime.IsCancellationRequested`):
   - Do not attempt rollback (disposed objects). Let the exception propagate to `OnClosed`.

4. **Integration test:** Inject a `GenerateSet` that throws on the second call (use a test seam or mock), call `RegenerateSceneAsync` twice, assert:
   - The second call leaves `_tiles`/`_annotations` at the *first* call's values (not empty, not null, not partially applied).
   - `StatusText` contains "failed" or equivalent error signal.

### Dependency on ICW-102

The rollback path needs the old defect template pool to not have been disposed prematurely. ICW-102 (defect bitmap pool disposal fencing) must be implemented first, because:
- `DisposeDefectTemplatePools(_tiles)` currently runs before the try/catch in `RegenerateSceneAsync`.
- If rollback tries to restore old tiles whose defect bitmaps were already disposed, the scene will be broken even after "successful" rollback.
- **Fix:** Move `DisposeDefectTemplatePools` into a post-rollback cleanup step, or snapshot the old pools before disposal so they can be re-attached on rollback.

### Acceptance Criteria

- If `RegenerateSceneAsync` throws or is canceled mid-flight, the previous scene (tiles, annotations, spatial index, scene bounds, view model) remains intact.
- A user-visible error message is displayed on failure.
- The app does not enter a partially-initialized state from which no subsequent `RegenerateSceneAsync` call can recover.
- Integration test covers the throw-and-rollback scenario.

## Files to Change

| File | Change |
|---|---|
| `src/InfiniteCanvas.App/MainWindow.xaml.cs` | Add snapshot/rollback around `RegenerateSceneAsync`, move `DisposeDefectTemplatePools` to safe location |
| `tests/InfiniteCanvas.Tests/MainWindowTests.cs` (or equivalent) | Add integration test for regen failure rollback |

## Validation

```
dotnet test tests/InfiniteCanvas.Tests --configuration Release --filter "RegenRollback|RegenerateFailure"
```

## Evidence Update, 2026-08-10

Focused background-tile tests pass 16/16. The Core Release suite passes 229/229. The Windows Release suite passes 45/45. The App Release build passes.

No test matched `RegenRollback` or `RegenerateFailure`. The existing suites therefore do not prove rollback. Keep this P0 task Proposed until ICW-102 permits restoration of the previous bitmap pools.

### Agent Guidance

Add a deterministic generation failure seam before changing `RegenerateSceneAsync`. First establish one valid scene. Then cause only the second generation operation to fail after pre-publication mutation begins.

Assert the original tile references, annotations, bounds, spatial index, displayed raster, and settings remain observable after failure. Assert one error status and one logged exception. Assert a later successful regeneration still works.

Test shutdown cancellation separately. Do not infer cancellation behavior from the ordinary exception path. Do not dispose the previous defect pool before rollback becomes impossible.

## Notes

This ticket is causally linked to ICW-102: defect bitmap pool disposal must be fenced before rollback can restore old tiles safely. The dependency is real — do not implement this before ICW-102 lands.

## Related Tasks

- ICW-102: defect bitmap pool disposal fencing (prerequisite)
- ICW-029: shutdown lifecycle race (related but separate — this covers mid-flight regen failure, not shutdown)
- ICW-P1-SETTINGS-VALIDATION: one concrete trigger for this bug (ObjectsPerTile = 500 crashes GenerateSet)

## Implementation update 2026-12-04

Replacement generation and index publication now precede active scene mutation and old pool disposal.
Preparation failure preserves the old tile and index references, bounds, and visible items.
The failure path restores active generation geometry controls and reports an error.
A running application probe injects an invalid second generation and verifies preservation and subsequent recovery.
Full transactional acceptance remains open for source installation, first frame publication, and shutdown cancellation failures.
