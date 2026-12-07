---
id: ICW-410
author: Copilot
key: ICW-410
title: Dispose tile work cancellation sources after terminal cleanup
status: Done
type: Bug
priority: P1
tags:
  - rendering
  - cancellation
  - lifecycle
  - sonarcloud
dependsOn: []
related:
  - ICW-381
links:
  - src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs
  - tests/InfiniteCanvas.Tests/TileWorkCoordinatorTests.cs
created: 2026-12-06
updated: 2026-12-06
---

# ICW-410 - Dispose tile work cancellation sources after terminal cleanup

## Summary

SonarCloud reports that each tile work item leaves its cancellation source undisposed. Dispose it after worker or queued-item cleanup.

## Scope

- `src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs`
- `tests/InfiniteCanvas.Tests/TileWorkCoordinatorTests.cs`

## Acceptance Criteria

- Dispose each work cancellation source exactly once.
- Do not dispose the source while a worker or cancellation callback can still use it.
- Preserve queued cancellation, running cancellation, and late-worker cleanup behavior.
- Pass the focused coordinator tests.

## Validation

- `dotnet test tests/InfiniteCanvas.Tests -c Release --filter "FullyQualifiedName~BackgroundTileMaterializerTests|FullyQualifiedName~TileWorkCoordinatorTests"`: passed, 73 tests.
- `dotnet build src/InfiniteCanvas.App -c Release`: passed with 0 warnings and 0 errors.
- `git diff --check`: passed.

## Notes

- Main branch reports this issue as a blocker.
- A worker can finish while another thread is still invoking cancellation callbacks. Cleanup must wait for active cancellation calls.

## Related Tasks

- ICW-381
